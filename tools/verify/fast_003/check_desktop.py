"""Prove that the desktop auditor rejects corrupt copies of real runs."""
import argparse
from pathlib import Path
import re
from shutil import copytree
from tempfile import TemporaryDirectory

from desktop_audit import ROUTES, audit, references, require


def replace_line(text, contains, old, new):
    line = next(line for line in text.splitlines() if contains in line)
    return text.replace(line, line.replace(old, new), 1)


def check(trx, source, temp):
    refs, traces = references(trx)
    copy = temp / "reference.trx"
    copy.write_bytes(trx.read_bytes())
    runs, requests = set(), set()
    for route in ROUTES:
        folder = copytree(source / route, temp / route)
        audit(folder, route, refs, traces, runs, requests)
    count = 0

    def reject(name, change, reason):
        nonlocal count
        path = temp / name
        raw = path.read_bytes()
        text = raw.decode("utf-8")
        changed = change(text)
        require(text != changed, f"Mutation not applied: {name} {reason}")
        try:
            path.write_bytes(changed.encode("utf-8"))
            if path == copy:
                references(copy)
            else:
                route = Path(name).parts[0]
                audit(temp / route, route, refs, traces, set(), set())
        except ValueError as exc:
            if reason not in str(exc):
                raise
            count += 1
        else:
            raise AssertionError(f"Accepted corrupt {name}: {reason}")
        finally:
            path.write_bytes(raw)

    def edit(name, old, new, reason):
        reject(name, lambda s: s.replace(old, new, 1), reason)

    def result(name, op):
        reject(name, lambda s: replace_line(s, "Completed " + op + ".", "Status=Accepted", "Status=Rejected"),
               "Lifecycle #")

    edit("reference.trx", 'outcome="Completed"', 'outcome="Failed"', "Unsuccessful TRX")
    edit("reference.trx", 'failed="0"', 'failed="1"', "Incomplete reference tests")
    edit("reference.trx", "FAST003-DESKTOP seed=295 step=122 ", "missing ", "Wrong desktop checkpoints")
    edit("reference.trx", "FAST003-DESKTOP seed=295 step=122 ",
         "FAST003-DESKTOP seed=295 step=31 ", "duplicate or wrong seed")
    edit("reference.trx", "FAST003-ACTIONS seed=51 intents=", "missing ", "action trace")
    log = "straight/1.log"
    edit("straight/1.exit", "0", "1", "process failed")
    for line in ("ERROR: late", "[ERR] command failed", "Stack overflow.", "WARNING: ObjectDB instances leaked at exit.",
                 "FAST003 DESKTOP PASS straight 1 364"):
        reject(log, lambda s: s + "\n" + line + "\n", "missing, duplicate or engine error")
    for line in ("FAST003 INPUT 999 4", "Completed command: DeleteSaveSlotCommand.", "Completed EndRun."):
        reject(log, lambda s: s + "\n" + line + "\n", "command after exit marker")
    edit(log, "FAST003 INPUT 42 3!", "FAST003 INPUT 42 3", "input sequence differs")
    edit(log, "state=[1, 1, 880, 1]", "state=[1, 1, 881, 1]", "wrong state row")
    edit(log, "Intent=StepOrAttack.", "Intent=RestStep.", "straight input 1")
    reject(log, lambda s: re.sub(r"^.*Completed SubmitHeroIntent:PickUp\..*$", "", s, count=1, flags=re.M),
           "straight input 339")
    reject(log, lambda s: re.sub(r"^(.*Starting SubmitHeroIntent:.*)$", r"\1\n\1", s, count=1, flags=re.M),
           "wrong number of starts")
    ids = re.findall(r"Dispatching SubmitHeroIntentCommand\. RunId=\w+; RequestId=(\w+)", (temp / log).read_text())
    reject(log, lambda s: s.replace(ids[1], ids[0]), "duplicate request")
    reject(log, lambda s: replace_line(s, "ResetRandomModelForRunCommand.", "RootSeed=295", "RootSeed=296"),
           "Lifecycle #")
    for op in ("SaveActiveRun", "EnterDungeon", "SuspendRunToMenu"):
        result(log, op)
    reject(log, lambda s: re.sub(r"^.*SaveActiveRun.*$", "", s, flags=re.M), "Missing UI command")
    reject(log, lambda s: re.sub(r"^.*QuerySaveSlotSummaryCommand.*$", "", s, flags=re.M), "slot summary")
    edit("straight/31.json", '"stateRevision": 33', '"stateRevision": 34', "save mismatch")
    edit("straight/0.json", '"hp": 20', '"hp": 19', "save mismatch")
    reject("straight/saves/slot_1.json", lambda s: s + " ", "final slot changed")
    reject("cold/275.log", lambda s: replace_line(s, "Dispatching LoadSavedRunCommand.", "slot_1", "slot_2"),
           "Lifecycle #")
    result("cold/275.log", "ResumeRunInitialization")
    edit("boss/saved-338.json", '"worn_key"', '"other_key"', "wrong key, boss or exit")
    result("death/1.log", "DeleteSaveSlot")
    result("death/1.log", "EndRun")
    edit("death/1.log", "defeat turn=275", "defeat turn=999", "Incomplete death")
    edit("death/1.log", "FAST003 INPUT 277 5", "FAST003 INPUT 277 4", "input sequence differs")
    reject("death/restart-0.json", lambda _: (temp / "death/0.json").read_text(), "Restart reused a run")
    reject("ghost/69.log", lambda s: re.sub(r"^P4-02 row=.*$", "", s, flags=re.M), "wrong state row")
    edit("return/6.log", "P4-01 SEWER RETURN PASS", "", "Return marker mismatch")
    edit("return/1.log", "ReasonCode=invalid_target", "ReasonCode=none", "Conflicting ReasonCode")
    reject("fall/saved-12.json", lambda s: replace_line(s, '"runId":', "-", "--"), "malformed RunId")
    edit("fall/saved-12.json", '"savedAtUtc": "', '"savedAtUtc": "X', "malformed savedAtUtc")
    initial = (temp / "ghost/1.log").read_text()
    resumed = (temp / "ghost/69.log").read_text()

    def request(raw, cmd):
        return re.search(rf"Dispatching {cmd}Command\. [^\n]*?RequestId=(\w+)", raw)[1]

    def swap(raw, first, second):
        lines = raw.splitlines(keepends=True)
        i, j = (next(k for k, line in enumerate(lines) if marker in line) for marker in (first, second))
        lines[i], lines[j] = lines[j], lines[i]
        return "".join(lines)

    old = request(initial, "SaveActiveRun")
    load, hero = request(resumed, "LoadSavedRun"), request(resumed, "SubmitHeroIntent")
    reject("ghost/69.log", lambda s: s.replace(load, old), "duplicate lifecycle request")
    reject("ghost/69.log", lambda s: s.replace(hero, old), "duplicate request")
    reject("ghost/69.log", lambda s: s.replace(hero, "0" * 32), "duplicate request")
    a, b = resumed.index("FAST003 INPUT 69 "), resumed.index("FAST003 INPUT 70 ")
    reject("ghost/69.log", lambda s: s[a:b] + s[:a] + s[b:], "input before entry")
    reject("ghost/69.log", lambda s: swap(s, "Starting SubmitHeroIntent:", "Completed SubmitHeroIntent:"), "out of order")
    reject("ghost/69.log", lambda s: swap(s, "P4-02 row=69 ", "Completed SubmitHeroIntent:"), "out of order")
    reject("ghost/69.log", lambda s: swap(s, "Dispatching command: LoadSavedRunCommand.",
                                          "Completed command: LoadSavedRunCommand."), "UI completed before dispatch")
    print(f"FAST003 NEGATIVE PASS {len(ROUTES)} clean routes, {count} rejected copies")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("trx", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    with TemporaryDirectory(prefix="fast003-") as root:
        check(args.trx, args.output, Path(root))
