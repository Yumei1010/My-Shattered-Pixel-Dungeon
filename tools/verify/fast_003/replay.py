"""Replay FAST-003 in the unmodified Windows export and compare production saves."""
import argparse
import csv
from hashlib import sha256
import json
from pathlib import Path
import re
import time
import xml.etree.ElementTree as ET

from window import Game, SAVE, require

ROOT = Path(__file__).resolve().parents[3]
SEEDS = {"straight": 295, "cold": 295, "death": 295, "ghost": 51, "return": 11, "fall": 138}


def references(trx):
    root = ET.parse(trx).getroot()
    counters = root.find(".//{*}Counters")
    require(counters is not None and counters.get("passed") == counters.get("total"), "Incomplete reference run")
    matches = re.findall(r"FAST003 seed=(\d+) step=(\d+) sha256=([0-9A-F]{64})", "\n".join(root.itertext()))
    result = {(int(seed), int(i)): h for seed, i, h in matches}
    require(len(matches) == len(result) and {s for s, i in result} == set(SEEDS.values()), "Invalid reference set")
    return result


def fingerprint(payload, loads):
    # Match RunSaveCodec output byte for byte, except for cross-run metadata.
    text = payload.decode("utf-8").replace("\r\n", "\n")
    text = re.sub(r'("(?:savedAtUtc|runId)": )"[^"]+"', r'\1""', text)
    text = re.sub(r'"stateRevision": (\d+)', lambda m: f'"stateRevision": {int(m[1]) - loads}', text, count=1)
    return sha256(text.encode()).hexdigest().upper()


def route(name):
    if name == "fall":
        return "21221221412P2" + "5" * 18
    file = name if name in ("ghost", "return") else "goo"
    with (ROOT / f"tests/godot/sewer_{file}.tsv").open(encoding="utf8") as f:
        keys = "".join(row["key"] for row in csv.DictReader(f, delimiter="\t"))
    require(len(keys) == {"ghost": 98, "return": 104, "goo": 413}[file], "Unexpected route length")
    return ("5F6Q5" if file == "return" else "") + keys


def snapshot(game, refs, seed, step, run_id=None, loads=0, tag=""):
    raw = game.slot.read_bytes()
    doc = json.loads(raw)
    identity = doc["run"]["runId"].replace("-", "")
    dungeon = doc["dungeon"]
    hero = dungeon["hero"]
    require(re.fullmatch("[a-f0-9]{32}", identity) and (run_id is None or identity == run_id)
            and hero["heroClassId"] == "warrior"
            and int(doc["random"]["rootSeedHex"], 16) == seed, "Unexpected run, class or seed")
    dest = game.folder / f"{tag}{step:03}.json"
    dest.write_bytes(raw)
    digest = fingerprint(raw, loads)
    require(digest == refs[seed, step], f"{dest}: expected {refs[seed, step]}, got {digest}")
    depth = dungeon["currentFloor"]["depth"]
    floor = next(f for f in dungeon["floors"] if f["depth"] == depth)
    boss = next((m for m in floor["mobs"] if m["isBoss"]), {})
    worn = sum(k["count"] for k in hero["keys"] if k["kindId"] == "worn")
    if seed == 295 and depth == 5:
        dropped = sum(x["quantity"] for x in floor["items"] if x["definitionId"] == "worn_key")
        require((dropped, worn, floor["bossDefeated"], floor["terrain"][floor["exitCell"]]) ==
                (int(step == 391), int(392 <= step < 412), step >= 391, 22 if step >= 412 else 21),
                f"Key or boss settlement mismatch at {dest}")
        if step == 413:
            require(hero["cell"] == floor["exitCell"] == 1020 and "下水道出口" in dungeon["logs"][-1]
                    and len(dungeon["floors"]) == 5, "Exit not reached")
    if seed == 51 and step in (67, 85, 98):
        expected = {67: "腐臭老鼠", 85: "呼唤你", 98: "请选择一件装备"}
        hunt = hero["quests"]["hunt"]
        require(hunt["processed"] == (step >= 85) and not hero.get("ghostQuestCompleted")
                and expected[step] in "".join(dungeon["logs"][-2:]), f"Unexpected quest progress at {dest}")
    with (game.folder / "states.tsv").open("a", encoding="utf8", newline="") as f:
        writer = csv.writer(f, delimiter="\t", lineterminator="\n")
        if not f.tell():
            writer.writerow("file runId depth turn cell hp hunger exp gooHP pump locked worn sha256 normalized".split())
        writer.writerow([dest.name, identity, depth, dungeon["turnCount"], hero["cell"], hero["hp"],
                         hero["hungerLevel"], hero["exp"], boss.get("hp", "-"), boss.get("pumpedUp", "-"),
                         floor["isLocked"], worn, sha256(raw).hexdigest(), digest])
    return identity


def play(exe, folder, name, refs):
    seed, keys = SEEDS[name], route(name)
    folder.mkdir()
    actions = []
    run_id = None
    stops = {"ghost": {67, 85}, "fall": {11, 13}, "cold": {296, 301, 391, 392, 412},
             "death": {301}}.get(name, set())
    segments = [(1, 300), (301, 413)] if name == "cold" else [(1, 301 if name == "death" else len(keys))]
    for loads, (first, last) in enumerate(segments):
        with Game(exe, folder, f"game-{loads}") as game:
            if loads:
                require(game.slot.read_bytes() == (folder / "300.json").read_bytes(), "Checkpoint changed on exit")
                game.resume(run_id, seed)
            else:
                game.start(seed)
                run_id = snapshot(game, refs, seed, 0)
            for i in range(first, last + 1):
                key = keys[i - 1]
                kind = {"E": "AscendStairs" if name == "return" and i == last else "DescendStairs",
                        "F": "SearchAround", "P": "UseItem", "5": "WaitTurn", "Q": "UseQuickItem"}
                mark = game.mark()
                actions.append(game.action(key, kind.get(key, "StepOrAttack"), run_id))
                if name == "fall" and i == last:
                    game.wait(SAVE, mark)
                    time.sleep(.3)
                if key == "E" or i in stops or i == last:
                    if i in stops or i == last:
                        game.save(i == last and name != "death")
                    snapshot(game, refs, seed, i, run_id, loads)
            if name == "death":
                mark = game.mark()
                for _ in range(8):
                    actions.append(game.action("5", "WaitTurn", run_id))
                game.wait(b"Completed command: DeleteSaveSlotCommand.", mark)
                require(not list(game.slot.parent.iterdir()), "Defeat left a primary, backup or temporary file")
                time.sleep(.45)
                game.start(seed, restart=True)
                require(game.log.read_bytes().count(f"Completed EndRun. RunId={run_id};".encode()) == 1,
                        "Missing or repeated end of defeated run")
                fresh = snapshot(game, refs, seed, 0, tag="restart-")
                require(fresh != run_id, "Restart reused the defeated run")
                actions.append(game.action("9", "StepOrAttack", fresh))
                game.save(True)
                snapshot(game, refs, seed, 1, fresh, tag="restart-")
        print(f"{name} PID={game.proc.pid} exit=0 actions={len(game.keys)}", flush=True)
    require(len({a[3] for a in actions}) == len(actions), "Duplicate request")
    with (folder / "actions.tsv").open("w", encoding="utf8", newline="") as f:
        writer = csv.writer(f, delimiter="\t", lineterminator="\n")
        writer.writerow("step key command runId requestId status before after".split())
        for index, action in enumerate(actions, 1):
            writer.writerow([index, *action])
    return {a[2] for a in actions}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("package", type=Path)
    parser.add_argument("trx", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--only", choices=SEEDS, nargs="+")
    args = parser.parse_args()
    package, output = args.package.resolve(), args.output.resolve()
    exe, pck = package / "Sewer.exe", package / "Sewer.pck"
    dll, = package.glob("data_*/My-Shattered-Pixel-Dungeon.dll")
    require(not any((package / f).exists() for f in ("project.godot", ".godot", "override.cfg")),
            "Use the clean release directory")
    assembly = dll.read_bytes()
    require(not any(s in assembly for s in [b"SewerLab", b"SewerCase", b"PrepareSewerCase", b"SewerLab.Catalog"]),
            "Development entry in exported assembly")
    refs = references(args.trx)
    output.mkdir(parents=True)
    hashes = {f.name: sha256(f.read_bytes()).hexdigest() for f in (exe, pck, dll, args.trx)}
    (output / "hashes.json").write_text(json.dumps(hashes, indent=2), encoding="utf8")
    runs = set()
    for name in args.only or SEEDS:
        identities = play(exe, output / name, name, refs)
        require(runs.isdisjoint(identities), "Run identity leaked between routes")
        runs.update(identities)
    print("FAST-003 ROUTES PASS", ", ".join(args.only or SEEDS))


if __name__ == "__main__":
    main()
