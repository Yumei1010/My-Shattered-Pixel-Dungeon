"""Verify P5-10 desktop saves, live command traces and checkpoint provenance offline."""
from argparse import ArgumentParser
from collections import Counter, deque
import csv
from dataclasses import dataclass
import gzip
import json
from pathlib import Path
import re

from p505_evidence import require
from p507_evidence import COMPLETE, DISPATCH, runtime_errors


_RESULT = re.compile(COMPLETE.pattern + r" BeforeRevision=([0-9]+); AfterRevision=([0-9]+)\.")


def load(file):
    with (gzip.open(file) if file.suffix == ".dat" else file.open("rb")) as stream:
        return json.load(stream)


@dataclass
class Stage:
    seed: int
    run: str
    depth: int
    time: float
    turns: int
    cell: int
    hp: int
    gold: int
    hero: dict
    floor: dict


def stage(folder, name):
    d = folder / name
    if folder.name == "java":
        game = load(d / "game1/game.dat")
        require(game["version"] == 937, f"release {d}")
        h = game["hero"]
        level = load(d / f"game1/depth{game['depth']}.dat")["level"]
        return Stage(game["seed"], "", game["depth"], game["duration"], game["duration"],
                     h["pos"], h["HP"], game["gold"], h, level)
    data = load(d / "slot_1.json")
    dungeon, run = data["dungeon"], data["run"]
    h, depth = dungeon["hero"], run["currentFloor"]["depth"]
    require(depth == dungeon["currentFloor"]["depth"], f"wrong floor {d}")
    level, = [f for f in dungeon["floors"] if f["depth"] == depth and not f.get("branch")]
    return Stage(int(data["random"]["rootSeedHex"], 16), run["runId"].replace("-", ""), depth,
                 run["simulationNow"], dungeon["turnCount"], h["cell"], h["hp"], h["gold"], h, level)


def route(folder, seed, expected):
    stages = {}
    for name, depth, cell, turns, hp, gold in expected:
        s = stage(folder, name)
        require((s.seed, s.depth, s.cell, s.turns, s.hp, s.gold) ==
                (seed, depth, cell, turns, hp, gold), f"checkpoint {folder}/{name}")
        stages[name] = s
    require(len({s.run for s in stages.values()}) == 1, f"changed run {folder}")
    print(folder.parent.name, folder.name, seed, *stages)
    return stages


def paired_intents(raw):
    """Match each completion to an earlier dispatch in order, allowing overlapping publication."""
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


def commands(folder, expected, rejected=0, reason_code="invalid_target"):
    results = paired_intents((folder / "app.log").read_text(encoding="utf-8-sig"))
    require(Counter(row[1] for row in results) == expected, f"wrong run or request count {folder}")
    reasons = rejected if isinstance(rejected, dict) else ({reason_code: rejected} if rejected else {})
    revisions = {}
    for _, run, token, status, reason, before, after in results:
        # Resume can advance a run's revision without a hero intent. Restart uses a different RunId.
        require(int(before) >= revisions.get(run, 0), f"wrong revisions {folder} {token}")
        revisions[run] = int(after)
        delta = int(after) - int(before)
        require((status, reason, delta) == ("Accepted", "none", 1)
                or (status == "Rejected" and reason in reasons and delta == 0), f"mutation {folder} {token}")
    actual = Counter(reason for _, _, _, status, reason, *_ in results if status == "Rejected")
    require(actual == reasons, f"rejections {folder}")
    return [kind for kind, *_ in results]


def pair(base):
    clients = base / "java", base / "godot"
    traces = []
    for d in clients:
        require((d / "exit.log").read_text().strip() == "0", f"exit {d}")
        with (d / "input.tsv").open(encoding="utf-8") as stream:
            events = [event for _, _, event in csv.reader(stream, delimiter="\t")]
        traces.append([t for t in events if not t.startswith(("$", "~")) and t != "min"])
    require(traces[0] == traces[1] and traces[0][-1] == "alt+F4", f"input pair {base}")
    return clients


def frontier(root):
    for case, points, count in (
        ("control", [("initial", 553, 15), ("stop", 592, 16)], 1),
        ("replay", [("initial", 516, 12), ("door", 553, 15), ("stop", 592, 16), ("final", 592, 17)], 5),
        ("cjn", [("initial", 476, 0), ("early", 516, 12), ("door", 553, 15), ("stop", 706, 28)], 29),
    ):
        java, godot = pair(root / case)
        states = [(key, 1, cell, t, 20, 0) for key, cell, t in points]
        j, g = [route(d, 494175135946, states) for d in (java, godot)]
        for key, cell, t in points:
            left, right = j[key].floor, g[key].floor
            require(g[key].time == t and left["width"] == right["width"] == 40, f"{case} clock or width")
            for a, b in (("map", "terrain"), ("visited", "visited"), ("mapped", "mapped")):
                require(len(left[a]) == 1320 and left[a] == right[b], f"{case} {key} {a}")
            if cell == 553:
                require(not left["visited"][668] and not left["mapped"][668] and left["visited"][669],
                        "expected unknown endpoint adjacent to known terrain")
        kinds = commands(godot, {g["initial"].run: count}, int(case == "cjn"))
        if case == "cjn":
            require(sum(j["initial"].floor["visited"]) == 47 and kinds.count("ThrowItem") == 2, case)
            stones = [heap["pos"] for heap in j["stop"].floor["heaps"] for item in heap["items"]
                      if item["__className"].endswith(".ThrowingStone")]
            project = [item["cell"] for item in g["stop"].floor["items"] if item["definitionId"] == "throwing_stone"]
            require(sorted(stones) == sorted(project) == [629, 630], "stone positions")
        else:
            require(kinds == (["WalkToCell"] if case == "control" else ["WalkToCell"] * 4 + ["RestStep"]), case)


def death(root):
    java, godot = pair(root)
    require((java / "dead/game1/game.dat").stat().st_size == 1
            and not list((java / "dead/game1").glob("depth*"))
            and not list((godot / "dead").glob("slot*")), "dead slot can still be restored")
    for folder in (java, godot):
        initial = stage(folder, "initial")
        hunger = (next(b["level"] for b in initial.hero["buffs"] if b["__className"].endswith(".Hunger"))
                  if folder == java else initial.hero["hungerLevel"])
        require((initial.seed, initial.cell, initial.turns, initial.hp, hunger) == (20260401, 1037, 0, 1, 449),
                "death fixture")
        new = stage(folder, "birth")
        require(new.seed != initial.seed, "old seed")
        restarted = route(folder, new.seed, [(name, 1, new.cell, turn, 20, 0)
                                             for turn, name in enumerate(("birth", "step", "final"))])
        require([s.time for s in restarted.values()] == [0, 1, 2], "resume clock")
        if folder == godot:
            require(new.run != initial.run and commands(folder, {initial.run: 1, new.run: 2}) == ["RestStep"] * 3,
                    "death / restart commands")


def full(root):
    java, godot = root / "full-fresh/java", root / "full-fresh/godot"
    branch = root / "origin-five/godot"
    for folder in (java, godot, branch):
        require((folder / "exit.log").read_text().strip() == "0", f"exit {folder}")
    j = route(java, 468708163345, [
        ("birth", 1, 344, 0, 20, 0), ("d2a", 2, 870, 133, 17, 0), ("d3save", 3, 932, 402, 30, 688),
        ("d4ghost", 4, 1028, 585, 28, 828), ("d4seal", 4, 940, 837, 20, 955),
        ("d5enter", 5, 700, 1094, 45, 955), ("d5attack", 5, 702, 1102, 42, 955),
        ("jpump1", 5, 703, 1105, 39, 955), ("d5recover", 5, 703, 1105, 39, 955),
        ("d5reset", 5, 705, 1107, 37, 955), ("d5release", 5, 707, 1113, 29, 955),
        ("d5impact", 5, 707, 1125, 50, 955), ("d5secret", 5, 840, 1136, 50, 955),
        ("d5vault", 5, 834, 1178, 50, 1179), ("cleared2", 5, 1060, 1221, 50, 1179),
        ("boundary6", 6, 632, 1222, 50, 1179), ("final", 6, 632, 1222, 50, 1179),
    ])
    require(load(java / "d3save/game1/game.dat")["energy"] == 11, "Java alchemy")
    for tag, won in (("d4ghost", False), ("d4seal", True)):
        quest = load(java / tag / "game1/game.dat")["quests"]["sadGhost"]
        require((quest["depth"], quest["type"], quest["given"], quest["processed"]) == (4, 3, True, won), tag)
    for tag, hp, charge in (("d5attack", 59, 2), ("jpump1", 45, 1), ("d5recover", 45, 1),
                            ("d5reset", 45, 0), ("d5release", 45, 0)):
        floor = j[tag].floor
        goo, = [mob for mob in floor["mobs"] if mob["__className"].endswith(".Goo")]
        require(floor["locked"] and (goo["HP"], goo["pumpedup"]) == (hp, charge), tag)
    floor = j["d5impact"].floor
    drops = Counter(item["__className"].split(".")[-1] for heap in floor["heaps"] for item in heap["items"])
    require(not floor["locked"] and drops["Gold"] == 17 and drops["WornKey"] == 1 and drops["GooBlob"] == 2,
            "Java Goo aftermath")
    require(not j["d5vault"].floor["heaps"], "uncleared Java vault")

    g = route(godot, 2666391431013, [
        ("birth", 1, 1155, 0, 20, 0), ("d2", 2, 816, 98, 20, 0), ("d3", 3, 1468, 149, 23, 0),
        ("hunt3", 3, 582, 316, 17, 176), ("craft", 3, 558, 362, 21, 295), ("settle", 3, 558, 362, 21, 295),
        ("burn", 3, 722, 515, 2, 358), ("prize", 3, 414, 747, 22, 358),
        ("gstylus", 4, 724, 831, 19, 358), ("crabs4", 4, 865, 1085, 32, 358),
        ("readyboss", 5, 975, 1260, 40, 358), ("g-pump", 5, 722, 1275, 40, 358),
        ("danger45", 5, 1046, 1302, 17, 358),
    ])
    require(not g["hunt3"].hero["quests"]["hunt"]["processed"] and g["prize"].hero["quests"]["hunt"]["processed"],
            "quest state")
    pending, chosen = g["craft"].hero, g["settle"].hero
    require(pending["alchemy"]["choice"]["second"] == "salt_cube" and chosen["alchemy"]["choice"] is None
            and sum(i["definitionId"] == "salt_cube" for i in chosen["backpack"]) == 1
            and pending["alchemyEnergy"] == chosen["alchemyEnergy"] == 5, "paid choice")
    before = g["readyboss"]
    require(g["g-pump"].floor["isLocked"] and g["danger45"].floor["isLocked"]
            and not list((godot / "fatal").glob("slot*")), "fatal branch")
    reborn = stage(godot, "reborn")
    require(reborn.run != before.run, "stale run")
    route(godot, reborn.seed, [("reborn", 1, 375, 0, 20, 0), ("final", 1, 375, 1, 20, 0)])
    commands(godot, {before.run: 1370, reborn.run: 1}, 47)

    # 胜利支线沿用死亡前的真实节点，核对槽、进度与设置，禁止替换英雄或补充资源。
    for name in ("slot_1.json", "desktop.json", "profile/progress.json"):
        require((godot / "readyboss" / name).read_bytes() == (branch / "before" / name).read_bytes(),
                f"modified checkpoint: {name}")
    v = route(branch, before.seed, [
        ("initial", 5, 975, 1260, 40, 358), ("postfight", 5, 436, 1344, 5, 358),
        ("vault", 5, 953, 1396, 9, 494), ("return5", 5, 639, 1417, 10, 552), ("final", 5, 674, 1418, 10, 552),
    ])
    require(v["initial"].run == before.run, "different branch")
    commands(branch, {before.run: 163}, 2)
    post, end = v["postfight"], v["return5"]
    require(not post.floor["isLocked"]
            and [(m["cell"], m["hp"]) for m in post.floor["mobs"] if m["kindId"] == "goo"] == [(434, 0)],
            "boss alive or floor sealed")
    loot = post.floor["items"]
    piles = [i["quantity"] for i in loot if i["definitionId"] == "gold"]
    require(len(piles) == 18 and sum(piles) == end.gold - before.gold == 194, "treasury")
    require([(i["definitionId"], i["quantity"]) for i in loot if i["definitionId"] in ("worn_key", "goo_blob")]
            == [("worn_key", 1), ("goo_blob", 2)], "key or blobs")
    for s in (end, v["final"]):
        require(s.floor["exitCell"] == 639 and s.floor["terrain"][639] == 22
                and not any(i["definitionId"] in ("gold", "worn_key", "goo_blob") for i in s.floor["items"])
                and not any(i["depth"] == 5 for i in s.hero["keys"])
                and [i["quantity"] for i in s.hero["backpack"] if i["definitionId"] == "goo_blob"] == [2]
                and s.hero["milestones"]["enemiesSlain"] == before.hero["milestones"]["enemiesSlain"] + 1,
                "exit or repeated award")
    require(v["final"].time > end.time, "next input lost")


def continuous(live, name):
    """Follow one hero from the birth save through both previews and the unlocked exit."""
    folder = live / name / "godot"
    birth = live / "full-fresh/godot"
    branch = live / "origin-five/godot"
    require((folder / "exit.log").read_text().strip() == "0", f"exit {folder}")
    for relative in ("slot_1.json", "desktop.json", "profile/progress.json"):
        require((folder / "before" / relative).read_bytes() == (birth / "birth" / relative).read_bytes(),
                f"modified birth save {folder}/{relative}")
    with (folder / "input.tsv").open(encoding="utf-8") as stream:
        events = [event for _, _, event in csv.reader(stream, delimiter="\t")]
    checkpoints = ("initial d2 back2 d3 hunt hunt3 resumed3 pos3 craft settle gheal fight3 healed burn grest "
                   "questdone prize new4 gstylus almost5 crabs4 readyboss v-initial v-postfight v-vault "
                   "v-return5 v-final").split()
    require([event[1:] for event in events if event.startswith("$")] == checkpoints
            and events[-1] == "alt+F4", f"checkpoint order {folder}")
    frames = ("blocked-dialog gpweapon gpback d4preview gpicked gpclaimed v-boundary v-finish").split()
    for frame in frames:
        require(f"@{frame}" in events and (folder / f"{frame}.png").stat().st_size > 0, f"{folder}/{frame}")
    initial = stage(folder, "initial")
    kinds = commands(folder, {initial.run: 1484}, 44)
    for action, count in (("ClaimGhostReward", 1), ("Brew", 1), ("ChooseTrinket", 1),
                          ("DescendStairs", 5), ("AscendStairs", 1), ("PickUp", 63)):
        require(kinds.count(action) == count, f"{folder} {action}")
    for tag in checkpoints:
        ref = (branch / tag[2:] if tag.startswith("v-") else birth / ("birth" if tag == "initial" else tag))
        actual, expected = (load(d / "slot_1.json") for d in (folder / tag, ref))
        # 载入出生档比原新开局多一次恢复。时间戳与曾修订的本地化日志不参与规则状态比对。
        if tag != "initial":
            expected["run"]["stateRevision"] += 1
        for data in (actual, expected):
            del data["savedAtUtc"], data["dungeon"]["logs"], data["dungeon"]["logMessages"]
        require(actual == expected, f"changed world, actor, RNG or hero at {folder}/{tag}")
    print(f"{name}: {len(checkpoints)} checkpoints, {len(kinds)} commands, from birth through resumed exit")


def audit(live):
    frontier(live / "frontier")
    death(live / "death-restart")
    full(live)
    continuous(live, "natural-route")
    print("P510 ROUTES PASS")


if __name__ == "__main__":
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("live", type=Path)
    audit(parser.parse_args().live)
