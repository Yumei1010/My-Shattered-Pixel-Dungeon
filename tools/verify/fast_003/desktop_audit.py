"""Check Godot's current desktop routes against a separately generated Release TRX."""
import csv
from hashlib import sha256
import json
from pathlib import Path
import re
import sys
import xml.etree.ElementTree as ET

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


def require(condition, detail):
    if not condition:
        raise ValueError(detail)


def keys(seed):
    if seed == 138:
        return list("21221221412CP2" + "5" * 18)
    table = ROOT / f"tests/godot/sewer_{TABLES[seed]}.tsv"
    with table.open(encoding="utf-8") as stream:
        prefix = list("5F6Q5") if seed == 11 else []
        return prefix + [row["key"] for row in csv.DictReader(stream, delimiter="\t")]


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
    counts = doc.find(".//{*}Counters")
    results = doc.findall(".//{*}UnitTestResult")
    require(counts is not None and counts.get("passed") == counts.get("total") == str(len(results))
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
    actual = run["runId"].replace("-", "")
    require(re.fullmatch("[0-9a-f]{32}", actual) and identity in (None, actual), f"{path}: wrong RunId")
    require(int(doc["random"]["rootSeedHex"], 16) == seed and doc["dungeon"]["hero"]["heroClassId"] == "warrior",
            f"{path}: wrong seed or class")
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
    errors = next((line for line in raw.splitlines() if FAILURE.search(line)), None)
    require(not errors and [s for s in raw.splitlines() if s.startswith("FAST003 DESKTOP PASS")] == [marker],
            f"{marker}: missing, duplicate or engine error {errors}")
    body, tail = raw.split(marker)
    require("SubmitHeroIntent" not in tail and body.count("Completed command: LoadSavedRunCommand.") == int(start > 1)
            and body.count("Completed command: EnterDungeonCommand.") == int(start == 1) + int(route == "death")
            and body.count("Completed command: SuspendRunCommand.") == 1, f"{marker}: unexpected lifecycle")
    if start > 1:
        require(f"RestoreRandomModelForRunCommand. RunId={identity}; RootSeed={seed}." in body,
                f"{marker}: wrong resumed run")
    expected = [(str(i), k) for i, k in enumerate(keys(seed)[start - 1:stop], start)]
    if route == "death":
        expected.append(("1", "9"))
        require(body.count("Completed EndRun.") == 1 and f"Completed EndRun. RunId={identity};" in body
                and body.count("Completed command: DeleteSaveSlotCommand.") == 1
                and "P4-04 DEATH RESTART PASS" in body, "Incomplete death and restart")
    require(INPUT.findall(body) == expected and body.count("FAST003 INPUT") == len(expected), f"{marker}: input sequence differs")
    blocks = re.split(r"^FAST003 INPUT \d+ \S+\n", body, flags=re.M)
    require(len(blocks) == len(expected) + 1 and "SubmitHeroIntent" not in blocks[0],
            f"{marker}: commands outside replay")
    offset = start - 1 + (sum(start > i for i in (339, 340)) if seed == 295 else 0)
    for index, ((number, key), block) in enumerate(zip(expected, blocks[1:])):
        i = int(number)
        count = 2 if seed == 295 and i in (339, 340) else 1
        intents = commands[offset:offset + count]
        offset += count
        if route == "death" and i == 275:
            intents += ["RestStep"] * 4
        if route == "death" and index == stop:
            identity, revision, intents = fresh, 2, commands[:1]
        label = f"{route} input {i} ({key})"
        audit_sequence(block, label, intents, len(block.splitlines()),
                       rejected_index=0 if key == "Q" else None, run_id=identity)
        results = REVISION.findall(block)
        require(len(results) == len(intents) == block.count("Completed command: SubmitHeroIntentCommand."),
                f"{label}: missing command or revision")
        for request, status, before, after in results:
            require(request not in seen and int(before) == revision and int(after) == revision + (status == "Accepted"),
                    f"{label}: duplicate request or discontinuous revision")
            seen.add(request)
            revision = int(after)
    return revision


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
    start, revision = 1, 2
    table = keys(seed)
    for loads, stop in enumerate(stops):
        log = folder / f"{start}.log"
        require(log.with_suffix(".exit").read_text().strip() == "0", f"{log}: process failed")
        revision = check_process(log.read_text(encoding="utf-8-sig"), route, start, stop, traces[seed],
                                 identity, fresh, revision + (loads > 0), seen)
        for step in range(start, stop + 1):
            if table[step - 1] == "E":
                state(folder / f"{step}.json", refs, seed, step, loads, identity)
        save = folder / ("restart-1.json" if fresh else f"saved-{stop}.json")
        state(save, refs, seed, 1 if fresh else stop, loads, fresh or identity)
        require(json.loads(save.read_bytes())["run"]["stateRevision"] == revision, f"{save}: revision differs")
        start = stop + 1
    require((folder / "saves/slot_1.json").read_bytes() == save.read_bytes(), f"{route}: final slot changed")
