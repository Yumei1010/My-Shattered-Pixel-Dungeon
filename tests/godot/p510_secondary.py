"""P5-10. Check the later live run separately from the controlled CJN desktop pairs."""
from argparse import ArgumentParser
from collections import Counter
from math import isclose
from pathlib import Path

from p505_evidence import require
from p510_interactions import buffs, ground, inventory, kind
from p510_route import commands, load, pair, route, stage
from p510_search import SEED


def later_run(live):
    d = live / "sewers11/godot"
    require((d / "exit.log").read_text().strip() == "0", "late run exit")
    for file in ("slot_1.json", "desktop.json", "profile/progress.json"):
        require((d / "before" / file).read_bytes() == (live / "full-fresh/godot/birth" / file).read_bytes(),
                f"modified initial conditions {file}")
    points = route(d, 2666391431013, [
        ("initial", 1, 1155, 0, 20, 0), ("d2", 2, 816, 98, 20, 0), ("detour", 2, 672, 115, 20, 0),
        ("back2", 2, 325, 168, 19, 0), ("d3", 3, 1468, 168, 19, 0), ("rivers", 3, 554, 297, 14, 173),
        ("tele", 3, 372, 302, 15, 246), ("swarm", 3, 375, 327, 8, 246), ("postswarm", 3, 458, 355, 15, 365),
        ("hunt3late", 3, 582, 358, 15, 365), ("craft", 3, 582, 358, 15, 365),
        ("choose3", 3, 559, 401, 12, 446), ("settle3", 3, 559, 401, 12, 446), ("latest3", 3, 629, 427, 30, 446),
        ("entry4", 4, 519, 449, 21, 446), ("path4", 4, 655, 453, 22, 446), ("crisis4", 4, 834, 470, 7, 446),
        ("rest4", 4, 873, 504, 15, 446), ("book4", 4, 494, 559, 16, 546), ("home4", 4, 458, 718, 25, 546),
        ("entry5", 4, 1004, 744, 28, 546), ("real5", 5, 975, 744, 28, 546), ("ready5", 5, 722, 873, 40, 546),
        ("win5", 5, 793, 896, 22, 546), ("gate5", 5, 639, 921, 16, 546), ("final", 5, 674, 922, 16, 546),
    ])
    events = [line.split("\t")[-1] for line in (d / "input.tsv").read_text().splitlines()]
    frames = [d / (t[1:] + ".png") for t in events if t.startswith("@")]
    require([t[1:] for t in events if t.startswith("$")] == list(points) and events[-1] == "alt+F4"
            and len(frames) == 621 and all(f.stat().st_size > 0 for f in frames), "late run trace")
    actions = commands(d, {points["initial"].run: 969}, {"invalid_target": 28, "jump_confirmation_required": 2})
    require(actions.count("DescendStairs") == 6 and actions.count("AscendStairs") == 2
            and actions[-1] == "StepOrAttack", "late run inputs")
    require(points["choose3"].hero["alchemy"]["choice"]["first"] == "eye_of_newt"
            and points["settle3"].hero["alchemy"]["choice"] is None
            and inventory(points["settle3"])["eye_of_newt"] == 1 and not points["settle3"].hero["quests"]["hunt"]["processed"]
            and points["latest3"].hero["quests"]["hunt"]["processed"]
            and inventory(points["entry4"])["scimitar"] == 1, "alchemy and quest")
    require(not points["ready5"].floor["bossDefeated"] and points["win5"].floor["bossDefeated"]
            and ground(points["win5"], 758) == ["worn_key"], "boss transition")
    for tag, time in (("gate5", 928), ("final", 929)):
        s = points[tag]
        require(s.time == time and s.floor["bossDefeated"] and not s.floor["isLocked"]
                and s.floor["terrain"][639] == 22 and inventory(s)["goo_blob"] == 2
                and not any(k["depth"] == 5 for k in s.hero["keys"])
                and s.hero["milestones"]["enemiesSlain"] == 43, tag)
    print("late run: 26 saves, 621 frame markers, 969 commands")


def monsters(s, name):
    return {m.get("cell", m.get("pos")): m.get("hp", m.get("HP")) for m in s.floor["mobs"]
            if kind(m).replace("_", "").lower() == name and m.get("hp", m.get("HP")) > 0}


def check_pair(root, name, actions, frames, points, rejected=0):
    folders = pair(root / name)
    for folder in folders:
        for frame in frames.split():
            require((folder / (frame + ".png")).stat().st_size > 0, f"{name}/{frame}")
    checks = {}
    for tag, depth, cell, turn, hp in points:
        j, g = checks[tag] = [stage(side, tag) for side in folders]
        expected = cell if isinstance(cell, tuple) else (cell, cell)
        health = hp if isinstance(hp, tuple) else (hp, hp)
        require(j.seed == g.seed == SEED and j.depth == g.depth == depth and g.run == checks["initial"][1].run
                and (j.cell, g.cell) == expected and (j.hp, g.hp) == health, f"{name}/{tag} hero")
        # The second-floor page took Godot one extra time unit. Java saves the fractional offset on the actor.
        duration = j.time + j.hero.get("time", 0)
        require(j.turns == g.turns == turn and isclose(g.time, duration + (name != 'back2'), abs_tol=0.0001), f"{name}/{tag} clock")
        left, right = j.floor["map"], g.floor["terrain"]
        require(len(left) == len(right), f"{name}/{tag} dimensions")
        changed = [i for i, (a, b) in enumerate(zip(left, right)) if a != b]
        if name == "stairs-old" and tag == "initial":
            require(len(changed) == 252, "pre-fix floor was regenerated")
        elif name == "trick-hide" and tag == "final":
            require(changed == [1537] and left[1537] == 5 and right[1537] == 6 and g.cell == 1537, "occupied door")
        else:
            require(not changed, f"{name}/{tag} terrain")
        if tag != "initial":
            # The original client observes the relocated hero on load. The other client recomputes on movement.
            missing = {"slime4": [337, 338, 339, 340], "snake3": [830, 1173, 1174], "swarm3": [1301]}
            extra = [i for i, (a, b) in enumerate(zip(j.floor["visited"], g.floor["visited"], strict=True)) if a and not b]
            require(extra == missing.get(name, []) and sum(j.floor["visited"]) - sum(g.floor["visited"]) == len(extra)
                    and j.floor["mapped"] == g.floor["mapped"], f"{name}/{tag} visibility")
    kinds = actions.split()
    require(commands(folders[1], Counter({checks["initial"][1].run: len(kinds)}), rejected) == kinds, f"actions {name}")
    print(name, len(checks), "save pairs,", len(kinds), "commands")
    return checks



def stairs(root):
    for name, depth, start, end, t in (("back2", 2, 225, 783, 32), ("back4", 4, 840, 529, 45)):
        check_pair(root, name, "AscendStairs RestStep", "arrived step", [
            ("initial", depth, start, t, 20), ("upper", depth - 1, end, t, 20), ("final", depth - 1, end, t + 1, 20)])
    check_pair(root, "sewer3", "RestStep DescendStairs", "ready entered", [
        ("initial", 2, 749, 43, 20), ("below", 3, 1023, 44, 20), ("final", 3, 1023, 44, 20)])
    over = "RestStep StepOrAttack StepOrAttack StepOrAttack WalkToCell"
    for name in ("stairs-ready", "stairs-old"):
        checks = check_pair(root, name, over + " DescendStairs RestStep", "ready near over center stairs after", [
            ("initial", 4, 1227, 45, 20), ("below", 5, 186, 50, 20), ("final", 5, 186, 51, 20)])
        creation = checks["initial"][1].floor["generation"]
        require(creation.get("laboratoryPage") == (0 if name == "stairs-ready" else None), f"lab history {name}")
    check_pair(root, "cross4", over + " StepOrAttack" * 4, "near over center stairs north edge cross", [
        ("initial", 4, 1227, 45, 20), ("final", 4, 803, 54, (14, 11))])


def laboratory(root):
    for label, number, title, cell, count in (("zero", 0, "Potions", 840, 9), ("one", 1, "Stones", 840, 9),
                                             ("four", None, None, 842, 8)):
        name = "lab4-" + label
        actions = "RestStep DescendStairs"
        points = [("initial", 3, 529, 44, 20), ("below", 4, cell, 45, 20)]
        if number == 0:
            actions += " RestStep"
            points.append(("through", 4, cell, 45, 20))
        points.append(("final", 4, cell, 46 if number == 0 else 45, 20))
        checks = check_pair(root, name, actions, "ready entered", points)
        j, g = checks["below"]
        require(len(g.floor["terrain"]) == 1749 and g.floor["exitCell"] == 1015, name)
        enemies = sorted((m["pos"], m["HP"]) for m in j.floor["mobs"])
        require(len(enemies) == count and enemies == sorted((m["cell"], m["hp"]) for m in g.floor["mobs"]),
                f"enemy layout {name}")
        pages = [(h["pos"], item["page"]) for h in j.floor["heaps"] for item in h["items"] if kind(item) == "AlchemyPage"]
        require(pages == ([] if title is None else [(432, title)]), f"original page {name}")
        for tag in list(checks)[1:]:
            s = checks[tag][1]
            require(s.floor["generation"].get("laboratoryPage") == number
                    and [item["cell"] for item in s.floor["items"] if kind(item) == "alchemy_page"]
                    == ([] if number is None else [432]), f"page {name}/{tag}")
    checks = check_pair(root, "lab4-read", "RestStep WalkToCell PickUp ReadJournalPage RestStep",
                        "ready take guide closed resume step", [
                            ("initial", 4, 431, 45, 20), ("through", 4, 432, 48, 20), ("final", 4, 432, 49, 20)])
    for tag in ("through", "final"):
        j, g = checks[tag]
        docs = load(root / "lab4-read/java" / tag / "journal.dat")["documents"]
        require(docs["ALCHEMY_GUIDE"]["Potions"] == 2 and g.hero["quests"]["pages"] & (1 << 14)
                and g.hero["milestones"]["readPages"] & (1 << 14) and g.floor["generation"].get("laboratoryPage") == 0
                and not ground(j, 432) and not ground(g, 432), f"journal {tag}")


def cold(root):
    actions = "RestStep" + 3 * " StepOrAttack" + 5 * " RestStep" + " StepOrAttack StepOrAttack RestStep"
    checks = check_pair(root, "cold-clear", actions, "chill door exit resume wait doorback second again last", [
        ("initial", 4, 998, 45, 20), ("through", 4, 1157, 49, 20),
        ("reenter", 4, 1051, 56, 20), ("final", 4, 1051, 57, 20)])
    for tag in ("through", "reenter", "final"):
        j, g = checks[tag]
        active = {b["start"] + i: v for b in j.floor["blobs"] if kind(b) == "Freezing"
                  for i, v in enumerate(b.get("cur", [])) if v}
        require(active == {int(k): v for k, v in g.floor.get("freezing", {}).items()}
                == (dict.fromkeys([998, 999, 1051, 1052], 6) if tag == "through" else {}), f"cold field {tag}")
        require(not ({"chill", "frost"} & (buffs(j) | buffs(g)))
                and isclose(j.hero["time"], .33108, abs_tol=.0001), f"unexpected chill {tag}")


def spear(root):
    checks = check_pair(root, "spear-green", "RestStep ThrowItem WalkToCell WalkToCell WalkToCell PickUp PickUp",
                        "ready aim hit recover resume step", [
                            ("initial", 5, 464, 46, 20), ("through", 5, 560, 52, 25), ("final", 5, 560, 53, 25)])
    for s in checks["initial"]:
        require(monsters(s, "goo") == {560: 2}, "boss fixture")
    for tag in ("through", "final"):
        j, g = checks[tag]
        require(not monsters(j, "goo") and not monsters(g, "goo")
                and inventory(j)["ThrowingSpear"] == inventory(g)["throwing_spear"] == 1, f"spear {tag}")
        records = load(root / "spear-green/java" / tag / "game1/game.dat")["records"]
        have_key = any("key" in record and kind(record["key"]) == "WornKey" for record in records)
        require(have_key == ({"depth": 5, "kindId": "worn", "count": 1} in g.hero["keys"]) == (tag == "final")
                and ground(j, 560) == ([] if have_key else ["WornKey"])
                and ground(g, 560) == ([] if have_key else ["worn_key"]), f"pickup order {tag}")



def encounters(root):
    four_steps = "StepOrAttack " * 4
    snake = check_pair(root, "snake3", four_steps, "gas rat fight finish", [
        ("initial", 3, 1129, 44, 20), ("final", 3, 1131, 47, (13, 12))], rejected=1)
    for s in snake["initial"]:
        require(monsters(s, "snake") == {1131: 1} and 1168 in monsters(s, "rat"), "gas setup")
    for s in snake["final"]:
        require(not monsters(s, "snake") and 1168 in monsters(s, "rat"), "rat after gas")
    for case, action, frames, cell, turn, hp, count in (
        ("swarm3", four_steps, "startfight hit split next", (1266, 1303), 48, (14, 11), 2),
        ("swarm-wait", "RestStep" + 2 * " StepOrAttack", "wait fight split", 1303, 47, (18, 12), 3),
    ):
        checks = check_pair(root, case, action, frames, [("initial", 3, 1303, 44, 20), ("final", 3, cell, turn, hp)])
        for a, b in zip(checks["initial"], checks["final"], strict=True):
            require(monsters(a, "swarm") == {1266: 50} and len(monsters(b, "swarm")) == count, case)
    for case, start, end, turn, health, rejects in (("slime4", 397, 344, 49, (18, 12), 0), ("grass4", 393, 340, 47, 20, 2)):
        checks = check_pair(root, case, four_steps, "forward hit again last", [
            ("initial", 4, start, 45, 20), ("final", 4, end, turn, health)], rejects)
        for a, b in zip(checks["initial"], checks["final"], strict=True):
            if case == "slime4":
                require(monsters(a, "slime")[291] == 20 > monsters(b, "slime")[291] > 0, case)
            else:
                require(monsters(a, "slime")[340] == 3 and 340 not in monsters(b, "slime"), case)


def trickster(root):
    quest = check_pair(root, "trick3", "StepOrAttack", "chat accept", [
        ("initial", 3, 495, 44, 20), ("final", 3, 495, 44, 20)])
    for s in quest["final"]:
        require(list(monsters(s, "gnolltrickster").values()) == [20], "missing trickster")
    start = ("initial", 3, 1538, 44, 20)
    checks = check_pair(root, "trick-green", "PickUp ThrowItem StepOrAttack StepOrAttack",
                        "ready jar aim toss door past", [start, ("final", 3, 1536, 48, 20)])
    for a, b in zip(checks["initial"], checks["final"], strict=True):
        require(monsters(a, "gnolltrickster") == {1541: 20} and not monsters(a, "bee") and b.gold == 102
                and list(monsters(b, "bee").values()) == [20] and 1541 not in monsters(b, "gnolltrickster")
                and list(monsters(b, "gnolltrickster").values()) == [16], "trickster retreat")
    check_pair(root, "trick-hide", "PickUp ThrowItem" + 3 * " StepOrAttack" + " RestStep" + 3 * " StepOrAttack",
               "ready aim shot door hide corner wait back chase pursuit", [start, ("final", 3, (1538, 1537), 53, (15, 11))])
    last = check_pair(root, "trick-last", "PickUp ThrowItem WalkToCell WalkToCell WalkToCell PickUp PickUp",
                      "ready aim shot reach take", [start, ("final", 3, 1541, 51, 20)])
    j, g = last["final"]
    require(all(monsters(s, "gnolltrickster") == {1541: 1} for s in last["initial"])
            and not monsters(j, "gnolltrickster") and not monsters(g, "gnolltrickster")
            and inventory(j)["FishingSpear"] == inventory(g)["throwing_club"] == 2
            and inventory(j)["ThrowingStone"] == inventory(g)["throwing_stone"] == 1, "quest drop and stone")


def audit(live):
    later_run(live)
    for check in (encounters, trickster, laboratory, cold, stairs, spear):
        check(live / "secondary")
    print("P510 SECONDARY PASS")


if __name__ == "__main__":
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("live", type=Path)
    audit(parser.parse_args().live)

