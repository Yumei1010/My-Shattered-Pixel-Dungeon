"""Audit the second-floor tutorial, remains and sacrificial room on both P5-10 clients."""
from argparse import ArgumentParser
from collections import Counter
from pathlib import Path

from p505_evidence import require
from p510_interactions import ground, inventory, kind
from p510_route import commands, load, pair, stage

SEED = 494175135946
STONE = ("StoneOfDeepSleep", "stone_of_deep_sleep")


def sample(root, case, events, frames, points, different_inputs=False):
    directory = root / case
    if different_inputs:
        # The guide page occupies different cells. Only the approach and the crossing change.
        folders = [directory / side for side in ("java", "godot")]
        for client, page, bridge in zip(folders, ("352,311", "512,247"), ("448,407", "288,471"), strict=True):
            require((client / "exit.log").read_text().strip() == "0", str(client))
            tokens = [line.split("\t")[-1] for line in (client / "input.tsv").read_text().splitlines()]
            controls = [t for t in tokens if not t.startswith(("~", "@", "$"))]
            require(controls == ["368,317", "480,268", "420,411", page, "916,58", "916,28", "Escape", bridge,
                                 "e", "e", "448,311", "Escape", "480,322", "alt+F4"], f"search inputs {client}")
    else:
        folders = pair(directory)
    for client in folders:
        for name in frames.split():
            require((client / (name + ".png")).stat().st_size > 0, f"frame {client}/{name}")
    states = {}
    for marker, depth, cells, java_time, godot_time, turns, hp, diffs in points:
        location = f"{case}/{marker}"
        j, g = states[marker] = [stage(folder, marker) for folder in folders]
        require(j.seed == g.seed == SEED and j.depth == g.depth == depth and j.gold == g.gold == 0,
                f"run {location}")
        require((j.cell, g.cell) == cells and (j.hp, g.hp) == hp, f"hero {location}")
        require((j.time, g.time, g.turns) == (java_time, godot_time, turns), f"cost {location}")
        require(g.run == states["initial"][1].run, f"save lineage {location}")
        for key, other, count in zip(("map", "visited", "mapped"), ("terrain", "visited", "mapped"), diffs, strict=True):
            left, right = j.floor[key], g.floor[other]
            require(len(left) == len(right) == 1320 and sum(a != b for a, b in zip(left, right)) == count,
                    f"{key} {location}")
    run = states["initial"][1].run
    require(commands(folders[1], Counter({run: len(events)})) == events, f"commands {case}")
    print(case, len(states), "save pairs,", len(events), "commands")
    return states


def tutorial(root):
    for case, page, door in (("stairs32", (181, 145), 5), ("stairs-green", (221, 146), 16)):
        states = sample(root, case, ["DescendStairs"], "start entered", [
            ("initial", 1, (783, 783), 32, 32, 32, (20, 20), (0, 0, 0)),
            *[(tag, 2, (225, 225), 32, 32, 32, (20, 20), (int(door != 16), 0, 0)) for tag in ("below", "final")],
        ])
        for tag in ("below", "final"):
            j, g = states[tag]
            require((j.floor["map"][147], g.floor["terrain"][147]) == (16, door) and
                    j.floor["map"][339] == g.floor["terrain"][339] == 16, f"doors {case}/{tag}")
            for state, cell, page_kind in zip((j, g), page, ("GuidePage", "guide_page"), strict=True):
                require(ground(state, cell) == [page_kind], f"page {case}/{cell}")
    actions = ["WalkToCell"] * 2 + ["PickUp", "ReadJournalPage"] + ["WalkToCell"] * 6 + ["SearchAround", "WalkToCell"]
    search = sample(root, "search", actions, "page journal bridge examine found through", [
        ("initial", 2, (225, 225), 32, 32, 32, (20, 20), (0, 0, 0)),
        ("final", 2, (339, 339), 43, 44, 43, (20, 20), (0, 0, 0)),
    ], different_inputs=True)
    # Java serializes the level's set of mobs in a different order when it reloads.
    for j, _ in (search["initial"], states["final"]):
        j.floor["mobs"].sort(key=lambda mob: mob["pos"])
    require(search["initial"] == states["final"], "changed tutorial checkpoint")
    j, g = search["final"]
    require(j.floor["map"][339] == 6 and j.floor["map"][147] == 16, "wrong revealed door")
    require(not ground(j, 221) and not ground(g, 146), "page still on floor")
    journal = load(root / "search/java/final/journal.dat")
    require(journal["documents"]["ADVENTURERS_GUIDE"]["Searching"] == 2 and
            g.hero["quests"]["pages"] == g.hero["milestones"]["readPages"] == 195, "guide not read")


def remains(root, case):
    fixed = case.endswith("green")
    direct = case.startswith("direct")
    events = ["StepOrAttack", "StepOrAttack" if direct else "WalkToCell", "OpenHeap" if fixed else "WalkToCell",
              "WalkToCell"] + (["PickUp"] if fixed else []) + ["RestStep"]
    states = sample(root, case, events, "view closed reach resume take step" + ("" if direct else " look"), [
        ("initial", 2, (893, 893), 43, 44, 43, (20, 20), (0, 88, 0)),
        ("opened", 2, (891, 891 if fixed else 890), 46, 47, 46, (20, 20), (0, 0, 0)),
        ("final", 2, (890, 890 if fixed else 889), 49, 50 if fixed else 49, 49 if fixed else 48,
         (20, 20), (0, 0 if fixed else 1, 0)),
    ])
    for index, stone in enumerate(STONE):
        start, opened, end = [states[tag][index] for tag in ("initial", "opened", "final")]
        heaps = [heap for heap in start.floor["heaps"] if heap.get("cell", heap.get("pos")) == 890]
        require(len(heaps) == 1 and (heaps[0].get("type") or heaps[0]["kindId"]).lower() == "skeleton" and
                [kind(item) for item in heaps[0]["items"]] == [stone], f"skeleton {case}")
        require(ground(opened, 890) == [stone] and inventory(opened)[stone] == 0, f"opened {case}")
        picked = fixed or not index
        require(ground(end, 890) == ([] if picked else [stone]) and inventory(end)[stone] == int(picked),
                f"pickup {case}")


def altar(root):
    for case, health in (("altar", 18), ("altar-clear", 20)):
        sample(root, case, ["RestStep"] + ["StepOrAttack"] * 7, "rest open inner leave", [
            ("initial", 2, (906, 906), 43, 44, 43, (20, 20), (0, 92, 0)),
            ("final", 2, (946, 946), 51, 52, 51, (20, health), (0, 0, 0)),
        ])


def audit(live):
    root = live / "isolation"
    tutorial(root)
    for case in ("heap-red", "heap-green", "direct-red", "direct-green"):
        remains(root, case)
    altar(root)
    print("P510 SEARCH PASS")


if __name__ == "__main__":
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("live", type=Path)
    audit(parser.parse_args().live)
