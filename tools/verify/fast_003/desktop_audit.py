"""Check Godot's current desktop routes against a separately generated Release TRX."""
import csv
from datetime import datetime
from uuid import UUID
from functools import cache
from hashlib import sha256
import json
from pathlib import Path
import re
import sys
import xml.etree.ElementTree as ET

from desktop_session import Session, require

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT / "tests/godot"))
from p507_evidence import FAILURE, audit_sequence

# Each stop means Save & Return, followed by a fresh process for the next segment.
# Keep straight and cold separate from the extra mid-battle observations.
ROUTES = {
    "straight": (295, (364,)),
    "cold": (295, (274, 364)),
    "boss": (295, (258, 275, 338, 339, 340, 363, 364)),
    "death": (295, (275,)),
    "ghost": (51, (68, 93, 121)),
    "return": (11, (4, 5, 109)),
    "fall": (138, (11, 12, 14, 32)),
}
TABLES = {295: "goo_p510", 51: "ghost_r11", 11: "return_r7"}
INPUT = re.compile(r"^FAST003 INPUT (\d+) (\S+)$", re.M)
REVISION = re.compile(r"Completed SubmitHeroIntent:\w+\. RunId=\w+; RequestId=([0-9a-f]{32}); "
                      r"Status=(\w+); ReasonCode=\w+; BeforeRevision=(\d+); AfterRevision=(\d+)\.")


@cache
def table(seed):
    path = ROOT / f"tests/godot/sewer_{TABLES[seed]}.tsv"
    with path.open(encoding="utf-8") as stream:
        return list(csv.DictReader(stream, delimiter="\t"))


def keys(seed):
    if seed == 138:
        return list("21221221412CP2" + "5" * 18)
    prefix = list("5F6Q5") if seed == 11 else []
    return prefix + [row["key"] for row in table(seed)]


def checkpoints():
    required = {(295, 1)}  # first input of the fresh run after defeat
    for route, (seed, stops) in ROUTES.items():
        required.add((seed, 0))
        required.update((seed, i) for i, key in enumerate(keys(seed), 1) if key == "E")
        if route != "death":
            required.update((seed, i) for i in stops)
    return required


def references(path):
    doc = ET.parse(path).getroot()
    summary = doc.findall("./{*}ResultSummary")
    require(len(summary) == 1 and summary[0].get("outcome") == "Completed", "Unsuccessful TRX summary")
    counts = summary[0].find("./{*}Counters")
    results = doc.findall(".//{*}UnitTestResult")
    require(counts is not None and all(counts.get(k) == str(len(results)) for k in ("passed", "total", "executed"))
            and all(v == "0" for k, v in counts.items() if k not in ("passed", "total", "executed"))
            and all(r.get("outcome") == "Passed" for r in results), "Incomplete reference tests")
    states, inputs = {}, {}
    for result in results:
        name = result.get("testName", "")
        if "SewerCheckpointTests.FAST003_Desktop" not in name:
            continue
        match = re.search(r"DesktopRoute\(seed: (\d+),", name)
        require(match or name.endswith(".FAST003_DesktopFall"), f"Unknown desktop reference: {name}")
        seed = int(match[1]) if match else 138
        text = result.findtext("./{*}Output/{*}StdOut", "")
        rows = re.findall(r"FAST003-DESKTOP seed=(\d+) step=(\d+) sha256=([A-F0-9]{64})", text)
        actions = re.findall(r"FAST003-ACTIONS seed=(\d+) intents=([\w,]+)", text)
        require(len(actions) == 1 and int(actions[0][0]) == seed and seed not in inputs,
                f"{seed}: missing, duplicate or mismatched action trace")
        commands = actions[0][1].split(",")
        require(len(commands) == len(keys(seed)) + (2 if seed == 295 else 0),
                f"{seed}: unexpected command count")
        inputs[seed] = commands
        for source, step, digest in rows:
            key = seed, int(step)
            require(int(source) == seed and key not in states, f"{key}: duplicate or wrong seed")
            states[key] = digest
    require(set(inputs) == {295, 11, 51, 138} and states.keys() == checkpoints(),
            f"Wrong desktop checkpoints: {states.keys() ^ checkpoints()}")
    return states, inputs


def state(path, refs, seed, step, loads, identity=None):
    raw = path.read_bytes()
    doc = json.loads(raw)
    run = doc["run"]
    identity_value = UUID(run["runId"])
    require(str(identity_value) == run["runId"] and identity_value.int, f"{path}: malformed RunId")
    actual = identity_value.hex
    require(re.fullmatch(r"\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d\.\d{7}\+00:00", doc["savedAtUtc"]),
            f"{path}: malformed savedAtUtc")
    datetime.fromisoformat(doc["savedAtUtc"])
    require(re.fullmatch("[0-9a-f]{32}", actual) and identity in (None, actual), f"{path}: wrong RunId")
    require(int(doc["random"]["rootSeedHex"], 16) == seed and doc["dungeon"]["hero"]["heroClassId"] == "warrior",
            f"{path}: wrong seed or class")
    dungeon = doc["dungeon"]
    hero = dungeon["hero"]
    if seed == 295 and step >= 199:
        floor = next(f for f in dungeon["floors"] if f["depth"] == 5)
        dropped = sum(x["quantity"] for x in floor["items"] if x["definitionId"] == "worn_key")
        worn = sum(x["count"] for x in hero["keys"] if x["kindId"] == "worn")
        require((dropped, worn, floor["bossDefeated"], floor["terrain"][floor["exitCell"]]) ==
                (int(step == 338), int(339 <= step < 363), step >= 338, 22 if step >= 363 else 21),
                f"{path}: wrong key, boss or exit at {step}")
        if step == 364:
            require(hero["cell"] == floor["exitCell"] == 1020 and "下水道出口" in dungeon["logs"][-1]
                    and len(dungeon["floors"]) == 5, f"{path}: exit not reached")
    if seed == 51 and step in (68, 93, 121):
        hunt = hero["quests"]["hunt"]
        require(hunt["processed"] == (step >= 93) and hunt["score"] == (900 if step >= 93 else 0)
                and not hero.get("ghostQuestCompleted"), f"{path}: wrong ghost progress")
    # Exactly the cross-run fields omitted by WriteReference and one revision per actual load.
    text = raw.decode("utf-8").replace("\r\n", "\n")
    for field in ("savedAtUtc", "runId"):
        text = re.sub(r'("' + field + r'": )"[^"]+"', r'\1""', text, count=1)
    text = text.replace(f'"stateRevision": {run["stateRevision"]}', f'"stateRevision": {run["stateRevision"] - loads}', 1)
    require(sha256(text.encode()).hexdigest().upper() == refs[seed, step], f"{path}: save mismatch at {seed}/{step}")
    return actual


def check_process(raw, route, start, stop, commands, identity, fresh, revision, seen):
    marker = f"FAST003 DESKTOP PASS {route} {start} {stop}"
    seed = ROUTES[route][0]
    errors = next((line for line in raw.splitlines() if FAILURE.search(line)
                   or re.search(r"\[ERR\]|Stack overflow", line, re.I)), None)
    require(not errors and [s for s in raw.splitlines() if s.startswith("FAST003 DESKTOP PASS")] == [marker],
            f"{marker}: missing, duplicate or engine error {errors}")
    body, tail = raw.split(marker)
    require("SubmitHeroIntent" not in tail and not re.search(r"FAST003|P4-0[1-4] ", tail) and
            all("QuerySaveSlotSummaryCommand" in line for line in tail.splitlines()
                if re.search(r"(?:Dispatching|Starting|Completed) ", line)),
            f"{marker}: command after exit marker")
    summaries = re.findall(r"Dispatching QuerySaveSlotSummaryCommand\. RequestId=([0-9a-f]{32}); SlotId=slot_1\.", body)
    require(len(summaries) == len(set(summaries)) == 2 + int(route == "death"),
            f"{marker}: missing or duplicate slot summary")
    session = Session(body, seed, seen)
    if start == 1:
        session.enter(identity)
    else:
        session.command("LoadSavedRun", identity, 0, revision, phase="NoRun")
    expected = [(str(i), k) for i, k in enumerate(keys(seed)[start - 1:stop], start)]
    if route == "death":
        expected.extend((str(i), "5") for i in range(stop + 1, stop + 5))
        expected.append(("1", "9"))
        require(body.count("Completed EndRun.") == 1 and f"Completed EndRun. RunId={identity};" in body
                and body.count("Completed command: DeleteSaveSlotCommand.") == 1
                and [s for s in body.splitlines() if s.startswith("P4-04 ")] ==
                ["P4-04 defeat turn=275", "P4-04 DEATH RESTART PASS"], "Incomplete death and restart")
    if route == "return":
        require(body.count("P4-01 SEWER RETURN PASS") == int(stop == 109), "Return marker mismatch")
    require(INPUT.findall(body) == expected and body.count("FAST003 INPUT") == len(expected), f"{marker}: input sequence differs")
    blocks = re.split(r"^FAST003 INPUT \d+ \S+\n", body, flags=re.M)
    require(len(blocks) == len(expected) + 1 and "SubmitHeroIntent" not in blocks[0]
            and " row=" not in blocks[0],
            f"{marker}: commands outside replay")
    entry = "EnterDungeon" if start == 1 else "LoadSavedRun"
    require(f"Completed command: {entry}Command." in blocks[0], f"{marker}: input before entry")
    offset = start - 1 + (sum(start > i for i in (339, 340)) if seed == 295 else 0)
    command_count = 0
    for index, ((number, key), block) in enumerate(zip(expected, blocks[1:])):
        i = int(number)
        count = 2 if seed == 295 and i in (339, 340) else 1
        intents = commands[offset:offset + count]
        offset += count
        if route == "death" and i > stop:
            intents = ["RestStep"]
        if fresh and index == len(expected) - 1:
            session.command("DeleteSaveSlot", identity, revision, revision)
            session.command("EndRun", identity, revision, revision + 1)
            session.enter(fresh, identity, revision + 1)
            identity, revision, intents = fresh, 2, commands[:1]
        label = f"{route} input {i} ({key})"
        row = i - (5 if seed == 11 else 0)
        lines = []
        if seed in TABLES and 0 < row <= stop:
            data = table(seed)[row - 1]
            values = [int(data[k]) for k in ("depth", "turn", "cell", "hunger")]
            task = {11: "P4-01", 51: "P4-02", 295: "P4-03"}[seed]
            lines.append(f"{task} row={row} key={key} state={values}")
        require([s for s in block.splitlines() if " row=" in s] == lines, f"{label}: wrong state row")
        audit_sequence(block, label, intents, len(block.splitlines()),
                       rejected_index=0 if key == "Q" else None, run_id=identity)
        results = REVISION.findall(block)
        require(len(results) == len(intents) == block.count("Completed command: SubmitHeroIntentCommand."),
                f"{label}: missing command or revision")
        require(block.count("Starting SubmitHeroIntent:") ==
                block.count("Dispatching command: SubmitHeroIntentCommand.") == len(intents),
                f"{label}: wrong number of starts")
        stages = ("Dispatching command: SubmitHeroIntentCommand.", "Dispatching SubmitHeroIntentCommand.",
                  "Starting SubmitHeroIntent:", "Completed SubmitHeroIntent:", "Completed command: SubmitHeroIntentCommand.")
        position = 0
        for stage in list(stages) * len(intents) + lines:
            at = block.find(stage, position)
            require(at >= 0, f"{label}: out of order at {stage}")
            position = at + len(stage)
        command_count += len(results)
        for intent, (request, status, before, after) in zip(intents, results):
            require(f"Starting SubmitHeroIntent:{intent}. RequestId={request}; ActionId=; RunId={identity}; "
                    f"Lifecycle=Active; BeforeRevision={before}." in block, f"{label}: wrong request start")
            require(int(request, 16) and request not in seen and int(before) == revision
                    and int(after) == revision + (status == "Accepted"),
                    f"{label}: duplicate request or discontinuous revision")
            seen.add(request)
            revision = int(after)
        if key == "E" or seed == 138 and i == 32:
            session.save(identity, revision)
    session.finish(identity, revision)
    return revision, command_count


def audit(folder, route, refs, traces, runs, seen):
    seed, stops = ROUTES[route]
    identity = state(folder / "0.json", refs, seed, 0, 0)
    require(identity not in runs, f"{route}: run reused")
    runs.add(identity)
    fresh = None
    if route == "death":
        fresh = state(folder / "restart-0.json", refs, seed, 0, 0)
        require(fresh not in runs, "Restart reused a run")
        runs.add(fresh)
    start, revision, count = 1, 2, 0
    table = keys(seed)
    for loads, stop in enumerate(stops):
        log = folder / f"{start}.log"
        require(log.with_suffix(".exit").read_text().strip() == "0", f"{log}: process failed")
        revision, commands = check_process(log.read_text(encoding="utf-8-sig"), route, start, stop, traces[seed],
                                           identity, fresh, revision + (loads > 0), seen)
        count += commands
        for step in range(start, stop + 1):
            if table[step - 1] == "E":
                state(folder / f"{step}.json", refs, seed, step, loads, identity)
        save = folder / ("restart-1.json" if fresh else f"saved-{stop}.json")
        state(save, refs, seed, 1 if fresh else stop, loads, fresh or identity)
        require(json.loads(save.read_bytes())["run"]["stateRevision"] == revision, f"{save}: revision differs")
        start = stop + 1
    require((folder / "saves/slot_1.json").read_bytes() == save.read_bytes(), f"{route}: final slot changed")
    return count
