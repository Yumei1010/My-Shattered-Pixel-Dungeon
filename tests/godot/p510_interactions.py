"""Audit P5-10 controlled desktop interactions against both clients' actual saves."""
from argparse import ArgumentParser
from collections import Counter
from pathlib import Path

from p505_evidence import require
from p510_route import commands, load, pair, stage


def kind(record):
    return record.get("kindId") or record.get("definitionId") or record["__className"].split(".")[-1]


def inventory(s):
    def walk(items):
        for item in items:
            yield item
            yield from walk(item.get("inventory", []))
    contents = Counter()
    for obj in walk(s.hero["backpack"] if s.run else s.hero["inventory"]):
        contents[kind(obj)] += obj["quantity"]
    return contents


def buffs(s):
    return {kind(i).lower() for i in s.hero["buffs"]}


def ground(s, cell):
    if s.run:
        return [kind(i) for i in s.floor["items"] if i["cell"] == cell]
    return [kind(i) for heap in s.floor["heaps"] if heap["pos"] == cell for i in heap["items"]]


def fire(s):
    if s.run:
        return {int(cell): amount for cell, amount in s.floor.get("liquidFire", {}).items()}
    return {b["start"] + i: value for b in s.floor["blobs"] if kind(b) == "Fire"
            for i, value in enumerate(b.get("cur", [])) if value}


def sample(live, name, sequence, points, frames, jump=False):
    java, godot = pair(live / "extras" / name)
    world = {}
    before = stage(godot, "initial")
    kinds = commands(godot, {before.run: len(sequence.split())},
                     3 if jump else 0, "jump_confirmation_required" if jump else "invalid_target")
    require(kinds == sequence.split(), f"command order {name}")
    for folder in (java, godot):
        for frame in frames.split():
            require((folder / f"{frame}.png").stat().st_size > 0, f"frame {folder}/{frame}")
    for tag, time, cell, hp, gold in [("initial", 0, 1037, 20, 0), *points]:
        j, g = (stage(folder, tag) for folder in (java, godot))
        world[tag] = (j, g)
        where = f"{name}/{tag}"
        depth = 2 if jump and tag != "initial" else 1
        require(g.run == before.run, f"changed run {where}")
        cells = cell if isinstance(cell, tuple) else (cell, cell)
        health = hp if isinstance(hp, tuple) else (hp, hp)
        for index, s in enumerate((j, g)):
            require((s.seed, s.depth, s.time, s.cell, s.hp, s.gold)
                    == (20260401, depth, time, cells[index], health[index], gold), f"state {where} #{index}")
        if depth == 1:
            for left, right in (("map", "terrain"), ("visited", "visited"), ("mapped", "mapped")):
                require(len(j.floor[left]) == 1155 and j.floor[left] == g.floor[right], f"{where} {left}")
            require(fire(j) == fire(g), f"fire {where}")
    print(name, len(world), "save pairs,", len(kinds), "commands")
    return world


def flames(live):
    wood = sample(live, "wood", "ThrowItem StepOrAttack RestStep RestStep RestStep "
                  "WalkToCell WalkToCell WalkToCell PickUp WalkToCell PickUp WalkToCell PickUp",
                  [("step1", 1, 1037, (17, 19), 0),
                   *((f"step{t}", t, 1036, (15, 17), 0) for t in range(2, 6)),
                   ("final", 13, 1041, (16, 18), 0)],
                  "check closed flame aim burn water tick3 tick4 tick5 collect1 collect2 collect3")
    for t, count in enumerate((0, 9, 4, 5, 6, 3, 0)):
        j, g = list(wood.values())[t]
        require(len(fire(j)) == count and fire(j).get(1038) == (5 - t if 1 <= t <= 4 else None),
                f"barrier fuel {t}")
        require([g.floor["terrain"][cell] for cell in (970, 1002, 1038)] ==
                ([33, 33, 13] if t < 5 else [29, 29, 9]), f"wood loss {t}")
        for side in (j, g):
            require(("burning" in buffs(side)) == (t == 1), f"hero burning {t}")
    j, g = wood["final"]
    for left, right in (("PotionOfStrength", "potion_strength"), ("StoneOfIntuition", "stone_of_intuition"),
                        ("Honeypot", "honeypot")):
        require(inventory(j)[left] == inventory(g)[right] == 1, f"uncollected {right}")

    water = sample(live, "water-green", "ThrowItem RestStep",
                   [("hot", 1, 1037, (18, 19), 0), ("final", 2, 1037, (16, 17), 0)], "aim")
    first, second = water["initial"]
    require(ground(first, 1039) == ["MysteryMeat"] and ground(second, 1039) == ["mystery_meat"]
            and ground(first, 1005) == ["ScrollOfRage"] and ground(second, 1005) == ["scroll_rage"],
            "missing fire targets")
    for tag, count in (("hot", 9), ("final", 0)):
        j, g = water[tag]
        require(len(fire(j)) == count and j.floor["map"][1039] == 29 and not ground(j, 1005)
                and not ground(g, 1005) and ground(j, 1039) == ["ChargrilledMeat"]
                and ground(g, 1039) == ["chargrilled_meat"] and ground(j, 1072) == ["StoneOfFear"]
                and ground(g, 1072) == ["stone_of_fear"], f"burnt loot {tag}")


def bees(live):
    world = sample(live, "bee-turn", "ThrowItem RestStep RestStep RestStep",
                   [("toss", 1, 1037, 20, 0), ("t3", 3, 1037, 20, 0), ("final", 4, 1037, 20, 0)],
                   "honey aim landed tick2 tick3 tick4")
    for tag, rat_hp, bee_hp in (("toss", (7, 5), (12, 12)), ("t3", (5, 2), (12, 12)), ("final", (3, 1), (10, 12))):
        for index, s in enumerate(world[tag]):
            for species, pos, target, hp in (("bee", 1040, 1041, bee_hp), ("rat", 1041, 1040, rat_hp)):
                mob, = [m for m in s.floor["mobs"] if kind(m).lower() == species
                        and m.get("pos", m.get("cell")) == pos]
                require((mob.get("state", mob.get("aiStateId")).lower(), mob.get("target", mob.get("targetCell")),
                         mob.get("HP", mob.get("hp"))) == ("hunting", target, hp[index]), f"aggro {tag} {species}")


def pickup(live):
    sample(live, "floor-gold", "PickUp StepOrAttack", [("t1", 1, 1037, 20, 28), ("final", 2, 1038, 20, 28)],
           "collected step")
    food = sample(live, "ration", "WalkToCell WalkToCell WalkToCell PickUp",
                  [("t1", 2, 1039, 20, 0), ("final", 4, 1038, 20, 0)], "crossed got")
    for tag, amount in (("t1", 1), ("final", 2)):
        j, g = food[tag]
        require(inventory(j)["Food"] == inventory(g)["ration"] == amount, f"ration {tag}")
    items = sample(live, "items-zhs", "WalkToCell PickUp RestStep WalkToCell PickUp WalkToCell PickUp "
                   "WalkToCell PickUp UseItem StepOrAttack",
                   [("t1", 2, 1038, 20, 28), ("t2", 3, 1038, 20, 28), ("t3", 9, 1041, 20, 28),
                    ("after-eat", 12, 1041, 20, 28), ("final", 13, 1040, 20, 28)],
                   "on-gold gold meat clair fear stew ate resumed next")
    for tag, level, turns in (("t3", 9, 9), ("after-eat", 3, 10), ("final", 4, 11)):
        j, g = items[tag]
        hunger, = [i["level"] for i in j.hero["buffs"] if kind(i) == "Hunger"]
        require(hunger == g.hero["hungerLevel"] == level and g.turns == turns, f"hunger {tag}")
        one, two = inventory(j), inventory(g)
        require(one["StewedMeat"] == two["stewed_meat"] == int(tag == "t3")
                and one["MysteryMeat"] == two["mystery_meat"] == 1
                and one["StoneOfClairvoyance"] == two["stone_of_clairvoyance"] == 1
                and one["StoneOfFear"] == two["stone_of_fear"] == 1, f"inventory {tag}")
    for lang in ("zhs", "zht", "eng"):
        labels = sample(live, f"labels-{lang}", "RestStep", [("final", 1, 1037, 20, 0)],
                        "amber violet honey meat stew")
        for before, after in zip(*labels.values(), strict=True):
            require(inventory(before) == inventory(after), f"consumed during preview {lang}")
        for tag, (_, g) in labels.items():
            java = load(live / f"extras/labels-{lang}/java" / tag / "game1/game.dat")
            known = {kind(i): i["identified"] for i in g.hero["backpack"]}
            require(java["PotionOfLiquidFlame_known"] and known["potion_liquid_flame"]
                    and not java["PotionOfFrost_known"] and not known["potion_frost"]
                    and java["PotionOfFrost_label"] == "indigo", f"identification {lang}/{tag}")


def jump(live):
    world = sample(live, "jump-land", "WalkToCell StepOrAttack StepOrAttack Jump PickUp",
                   [("below", 0, (209, 658), 15, 0), ("final", 1, (209, 658), (13, 14), 0)],
                   "cliff canceled d no reopened landing resumed next", jump=True)
    for tag in ("below", "final"):
        j, g = world[tag]
        require(j.floor["map"][j.cell] == g.floor["terrain"][g.cell] == 2, "grass not pressed")
        for s in (j, g):
            require({"cripple", "bleeding"} <= buffs(s), f"missing fall effect {tag}")
    # 落点不同。同一空格在原版等待，在项目拾取，不能据此要求失血完全相同。
    j, g = world["below"]
    require(not ground(j, j.cell) and ground(g, g.cell) == ["seed_sungrass"]
            and inventory(world["final"][1])["seed_sungrass"] == 1, "landing pickup")


def audit(live):
    flames(live)
    bees(live)
    pickup(live)
    jump(live)
    print("P510 INTERACTIONS PASS")


if __name__ == "__main__":
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("live", type=Path)
    audit(parser.parse_args().live)
