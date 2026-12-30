"""Audit production commands, including rejected requests that do not advance the turn."""
import argparse
from collections import deque
import gzip
import json
from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[2] / "artifacts/p5/P5-07"
INTERRUPTS = ("magic", "overlap", "walk", "hold", "focus", "drag", "menu", "touch", "skip", "save")
IDENTITY = r"RunId=([^;]+); RequestId=([^;]+); "
DISPATCH = re.compile(r"Dispatching SubmitHeroIntentCommand\. " + IDENTITY + r"Intent=(\w+)\.")
COMPLETE = re.compile(r"Completed SubmitHeroIntent:(\w+)\. " + IDENTITY + r"Status=(\w+); ReasonCode=(\w+);")
_RESULT = re.compile(COMPLETE.pattern + r" BeforeRevision=([0-9]+); AfterRevision=([0-9]+)\.")
FAILURE = re.compile(
    r"\b(?:ERROR|FATAL|CRITICAL)\b|Unhandled exception|\b\w*Exception:|Handle is not initialized"
    r"|\bFileAppender['\"]? failed\b"
    r"|!rc_owner|\bleak(?:ed|s|ing)?\b|still in use at exit|crash_handler|signal \d+",
    re.IGNORECASE,
)
STEP, WALK, USE = "StepOrAttack", "WalkToCell", "UseArtifact"
EXPECTED = {
    "roll": [STEP] * 4, "diagonal": [STEP] * 5, "arrows": [STEP] * 5, "chord": [STEP],
    "repeat": [STEP] * 3 + [WALK] * 2, "off": [STEP], "held": [STEP] * 5,
    "blocked": [STEP, STEP], "focus": [], "cancel": [WALK], "pointer": [WALK], "threshold": [WALK] * 2,
    "resume": [WALK] * 7, "mapped": [WALK] * 5, "stale": [WALK] * 5,
    "stack": [], "heap": [], "mimic": [], "ebony": [],
    "stairs": [WALK] * 3 + ["DescendStairs"], "transition": [WALK] * 7 + ["DescendStairs"],
    "tome": [USE, USE], "reload": [USE],
}


def _uncolored(line: str) -> str:
    return re.sub(r"\x1b\[[0-9;]*m", "", line)


def runtime_errors(raw: str) -> list[str]:
    """Keep the original failure lines, including colored diagnostics after a success marker."""
    return [line for line in raw.splitlines() if FAILURE.search(_uncolored(line))]


def summary_errors(raw: str) -> list[str]:
    """Only the handler logs a request ID. Anonymous completions may overlap and arrive after PASS."""
    command = "QuerySaveSlotSummaryCommand"
    sent = completed = 0
    seen = set()
    for i, line in enumerate(raw.splitlines(), 1):
        line = _uncolored(line)
        if command not in line:
            continue
        events = list(re.finditer(r"\b(Dispatching(?: command:)?|Completed command:) QuerySaveSlotSummaryCommand\.", line))
        if not events and not any(word in line for word in ("Dispatching", "command:", "Command=")):
            continue
        if len(events) != 1:
            return [f"{command}: malformed event at line {i}"]
        event = events[0]
        tail = line[event.end():]
        fields = {"Command": command}
        if event[1] == "Dispatching command:":
            sent += 1
        elif event[1] == "Completed command:":
            completed += 1
        else:
            request = re.match(r" RequestId=([0-9a-f]{32}); SlotId=(slot_[1-6])\.", tail)
            if not request or not int(request[1], 16) or request[1] in seen:
                return [f"{command}: invalid or duplicate request at line {i}"]
            seen.add(request[1])
            fields.update(RequestId=request[1], SlotId=request[2])
            tail = tail[request.end():]
        for key, value in re.findall(r"\b(Command|RequestId|SlotId)=([^,;\s]*)", tail):
            if key in fields and value != fields[key]:
                return [f"{command}: conflicting {key} at line {i}"]
        if not completed <= len(seen) <= sent:
            return [f"{command}: unexpected event at line {i}"]
    if sent != completed:
        return [f"{command}: dispatched={sent}, handled={len(seen)}, completed={completed}"]
    return []


def paired_intents(raw):
    """Match each completion to an earlier dispatch in order, allowing overlapping publication."""
    def require(ok, message):
        if not ok:
            raise ValueError(message)

    errors = runtime_errors(raw)
    if errors:
        raise ValueError(f"engine error: {errors[0]}")
    pending, seen, results = deque(), set(), []
    for i, line in enumerate(raw.splitlines(), 1):
        if "SubmitHeroIntent" not in line:
            continue
        require("Faulted SubmitHeroIntent:" not in line
                and "Notification subscriber failed after result dispatch began for SubmitHeroIntent:" not in line,
                f"failed intent at line {i}")
        sent = line.count("Dispatching SubmitHeroIntentCommand")
        done = line.count("Completed SubmitHeroIntent:")
        if not sent and not done:
            continue
        match = (DISPATCH if sent else _RESULT).search(line)
        require(sent + done == 1 and match, f"malformed intent at line {i}")
        if sent:
            run, token, kind = match.groups()
            require(all(re.fullmatch("[0-9a-f]{32}", key) and int(key, 16) for key in (run, token)),
                    f"invalid identity at line {i}")
            require(token not in seen, f"duplicate request at line {i}")
            seen.add(token)
            pending.append((run, token, kind))
        else:
            kind, run, token, status, reason, before, after = match.groups()
            require(pending and pending[0] == (run, token, kind),
                    f"unexpected or rejected intent at line {i}")
            pending.popleft()
            results.append(match.groups())

        # Some loggers repeat structured fields after the formatted message.
        fields = dict(RunId=run, RequestId=token, Kind=kind, Intent=kind, Operation=f"SubmitHeroIntent:{kind}")
        if done:
            fields.update(Status=status, ReasonCode=reason, BeforeRevision=before, AfterRevision=after)
        for key, value in re.findall(r"\b(\w+)=([^,;\s\x1b]*)", line[match.end():]):
            if key in fields and fields[key] != value:
                error = "mutation: wrong revisions" if key.endswith("Revision") else "intent mutation"
                raise ValueError(f"{error} at line {i}: conflicting {key}")
    require(not pending, "missing intent completion")
    return results


_SAVE_EVENT = re.compile(r"\b(Dispatching command:|Completed command:|Dispatching|Starting|Completed|Faulted) "
                         r"(SaveActiveRun(?:Command)?)\b")


def _audit_saves(lines, marker):
    """Wrapper messages are anonymous. Match the three inner events by request, even across PASS."""
    sent = finished = returned = 0
    seen, pending = set(), {}
    saves = []
    for number, line in enumerate(lines, 1):
        clean = _uncolored(line)
        if "SaveActiveRun" not in clean:
            continue

        def require(ok):
            if not ok:
                raise ValueError(f"{marker}: invalid SaveActiveRun event at line {number}: {line}")

        events = list(_SAVE_EVENT.finditer(clean))
        if not events and not re.search(r"\b(?:Command|Operation)=SaveActiveRun(?:Command)?\b", clean):
            continue
        require(len(events) == 1)
        event = events[0]
        verb, name = event.groups()
        require(verb != "Faulted" and clean.startswith(".", event.end()))
        require(name == ("SaveActiveRun" if verb in ("Starting", "Completed") else "SaveActiveRunCommand"))
        fields = {"Command": "SaveActiveRunCommand", "Operation": "SaveActiveRun"}
        for key, value in re.findall(r"\b(\w+)=([^,;\s]*)", clean[event.end():]):
            value = value.removesuffix(".")
            require(fields.setdefault(key, value) == value)
        if verb == "Dispatching command:":
            sent += 1
        elif verb == "Completed command:":
            returned += 1
            require(returned <= finished)
        else:
            run, token = fields.get("RunId", ""), fields.get("RequestId", "")
            require(all(re.fullmatch(r"[0-9a-f]{32}", key) and int(key, 16) for key in (run, token)))
            if verb == "Dispatching":
                require(token not in seen and len(seen) < sent and re.fullmatch("slot_[1-6]", fields.get("SlotId", "")))
                seen.add(token)
                saves.append((run, fields["SlotId"]))
                pending[token] = (run, None)
            elif verb == "Starting":
                before = fields.get("BeforeRevision", "")
                require(pending.get(token) == (run, None) and re.fullmatch("[0-9]+", before))
                pending[token] = (run, before)
            else:
                before = fields.get("BeforeRevision")
                require(before and pending.pop(token, None) == (run, before)
                        and fields.get("AfterRevision") == before
                        and fields.get("Status") == "Accepted" and fields.get("ReasonCode") == "none")
                finished += 1
    if sent != returned:
        raise ValueError(f"{marker}: SaveActiveRun dispatched={sent}, handled={len(seen)}, "
                         f"finished={finished}, returned={returned}")
    if marker in ("P507 PASS stairs", "P507 PASS transition", "P507 PASS tome"):
        # Floor changes and the return from the tome always save the active test slot.
        intent = DISPATCH.search("\n".join(lines))
        if not intent or saves != [(intent[1], "slot_1")]:
            raise ValueError(f"{marker}: expected one SaveActiveRun for this run in slot_1")


def audit_output(raw, marker, *, code=0):
    """Check the whole process log, including failures during shutdown after PASS."""
    lines = raw.splitlines()
    first = next((f"{i}: {line}" for i, line in enumerate(lines, 1) if FAILURE.search(_uncolored(line))), None)
    if code != 0 or first:
        raise ValueError(f"{marker}: exit={code}, first error={first}")
    markers = [(i, line) for i, line in enumerate(lines) if re.search(r"\bPASS\b", line)]
    pattern = re.escape(marker) + (r" .+" if marker.endswith(":") else "")
    if len(markers) != 1 or not re.fullmatch(pattern, markers[0][1]):
        raise ValueError(f"{marker}: expected one success marker, got {markers}")
    errors = summary_errors(raw)
    if errors:
        raise ValueError(f"{marker}: {errors[0]}")
    _audit_saves(lines, marker)
    return lines, markers[0][0]


def audit_requests(raw, marker, expected, *, rejected_index=None, code=0):
    """Check one run; another dispatch may occur while the previous result is being published."""
    _, passed_at = audit_output(raw, marker, code=code)
    audit_sequence(raw, marker, expected, passed_at, rejected_index=rejected_index)
    return passed_at


def audit_sequence(raw, marker, expected, finish_at, *, rejected_index=None, run_id=None):
    """Validate intents before a smoke marker or the interactive save commit."""
    lines = raw.splitlines()
    for error in ("ERROR:", "Unhandled exception", "Faulted SubmitHeroIntent:",
                  "Notification subscriber failed after result dispatch began for SubmitHeroIntent:"):
        if error in raw:
            raise ValueError(f"{marker}: {error}")
    starts = [(i, line) for i, line in enumerate(lines) if "Dispatching SubmitHeroIntentCommand" in line]
    ends = [(i, line) for i, line in enumerate(lines) if "Completed SubmitHeroIntent:" in line]
    if len(starts) != len(expected) or len(ends) != len(expected):
        raise ValueError(f"{marker}: expected {expected}, got dispatches {starts} and completions {ends}")
    seen = set()
    for index, ((start_at, start), (end_at, end), intent) in enumerate(zip(starts, ends, expected)):
        dispatch, result = DISPATCH.search(start), COMPLETE.search(end)
        status = ("Rejected", "invalid_target") if index == rejected_index else ("Accepted", "none")
        if (not dispatch or not result or not start_at < end_at < finish_at
                or not dispatch[1].strip() or not dispatch[2].strip()
                or run_id not in (None, dispatch[1]) or dispatch[2] in seen or dispatch[3] != intent
                or result.groups() != (intent, dispatch[1], dispatch[2], *status)):
            raise ValueError(f"{marker} #{index + 1}: {start} -> {end}")
        run_id = dispatch[1]
        seen.add(dispatch[2])


def check_log(case, expected, folder):
    raw = (folder / f"p507_movement--{case}.log").read_text(encoding="utf-8-sig")
    audit_requests(raw, f"P507 PASS {case}", expected, rejected_index=1 if case == "blocked" else None)
    print(case, len(expected), *expected)


def check_interrupts(folder):
    expected = {"walk": [WALK] * 3, "hold": [STEP], "magic": ["ZapWand"]}
    for case in ("focus", "drag", "menu", "skip", "save", "overlap"):
        expected[case] = ["RestStep"]
    for case, intents in expected.items():
        raw = (folder / f"interrupt-{case}.log").read_text(encoding="utf-8-sig")
        audit_requests(raw, f"P507 INTERRUPT PASS {case}", intents)
        print(case, len(intents), *intents)


def check_pair(folder):
    slot = json.loads((folder / "godot/saves/slot_1.json").read_text(encoding="utf-8-sig"))
    run, dungeon = slot["run"], slot["dungeon"]
    hero = dungeon["hero"]
    godot = (run["currentFloor"]["depth"], run["simulationNow"], hero["cell"] - 1037, hero["hp"])
    with gzip.open(folder / "steam/profile/AppData/Roaming/.shatteredpixel/Shattered Pixel Dungeon/game1/game.dat") as f:
        save = json.load(f)
    steam = (save["depth"], save["duration"], save["hero"]["pos"] - 259, save["hero"]["HP"])
    if godot != steam or godot != (1, 7, 7, 20) or dungeon["turnCount"] != 7:
        raise ValueError(f"Unexpected depth, duration, relative cell or HP: {godot}, {steam}")
    print("Steam", steam, "Godot", godot)


def main():
    parser = argparse.ArgumentParser()
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--paired", action="store_true", help="Also check both interactive saves")
    mode.add_argument("--interrupt", choices=INTERRUPTS, help="Check a single R9 interrupt log instead")
    parser.add_argument("--logs", type=Path, default=ROOT, help="Evidence root containing logs and, with --paired, both saves")
    parser.add_argument("--interrupt-logs", type=Path, help="Also audit all nine graphical interrupt logs")
    args = parser.parse_args()
    if args.interrupt:
        raw = (args.logs / f"interrupt-{args.interrupt}.log").read_text(encoding="utf-8-sig")
        marker = f"P507 INTERRUPT PASS {args.interrupt}"
        if args.interrupt == "touch":
            audit_requests(raw, marker, ["RestStep"])
        else:
            audit_output(raw, marker)
        print(f"P507 INTERRUPT VERIFIED {args.interrupt}")
        return
    for variant, sequence in EXPECTED.items():
        check_log(variant, sequence, args.logs)
    if args.interrupt_logs:
        check_interrupts(args.interrupt_logs)
    if args.paired:
        check_pair(args.logs)
    print("P507 EVIDENCE PASS")


if __name__ == "__main__":
    main()
