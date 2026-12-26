"""Recheck paired P5-08 desktop captures, including the original 4.0.4 game.dat files."""
import argparse
from pathlib import Path

from p507_desktop import check_game, check_log, read

THROWS = ("plain", "tab", "tab-bag", "quick", "same", "middle", "angle", "angle-bag", "blocked")
NO_SHOT = ("right", "alt", "escape", "empty")
QUICK = ("plain", "tab", "quick", "angle", "blocked")
FAR = ("tab", "tab-bag", "angle", "angle-bag")
SCENARIOS = {
    **{case: ["ThrowItem"] for case in THROWS},
    **{case: [] for case in NO_SHOT},
    "keys": ["BindQuickSlot"], "final": ["ThrowItem"] * 3,
    "armor": ["UseItem", "ResolveScroll", "UseItem", "DetachSeal", "EquipItem", "AffixSeal"],
    "check": ["WriteItemNote"] * 3, "reload": [],
    "ghost": ["ClaimGhostReward"], "full": ["ClaimGhostReward"],
    "first": ["Brew", "EnergizeItem", "Brew", "ChooseTrinket"],
    "multiple": ["EnergizeItem", "Brew"], "reserved": ["EnergizeItem", "Brew"],
}


def require(ok, label):
    if not ok:
        raise ValueError(label)


def java_name(item):
    return item["__className"].split(".")[-1]


def inventory(container):
    for item in container.get("inventory", []):
        yield item
        yield from inventory(item)


def quantity(hero, player, java, godot, count):
    totals = (sum(i["quantity"] for i in inventory(hero) if java_name(i) == java),
              sum(i["quantity"] for i in player["backpack"] if i["definitionId"] == godot))
    require(totals == (count, count), f"Expected {count} {godot}, got {totals}")


def markers(folder, case):
    import numpy as np
    from PIL import Image

    def frame(tag):
        with Image.open(folder / (tag + ".png")) as image:
            require(image.size == (960, 600), image.filename)
            return np.array(image.convert("RGB"))

    def yellow(img):
        return (img[:, :, 0] > 212) & (img[:, :, 1] > 191) & (img[:, :, 2] < 59)

    aim = yellow(frame("2-aim"))
    quick = case in QUICK
    require(aim[500:535, 596:628].sum() == (0 if quick else 128), "Inventory source marker")
    require(aim[391:427, 596:628].sum() == (56 if quick else 0), "Quick slot marker")
    _, x = np.where(aim[245:377, 380:741])
    center = 480 if case in FAR or case == "blocked" else 608
    require(len(x) >= 60 and abs(x.mean() + 380 - center) < 3, "Target framing")
    end = frame("3-end")
    require(yellow(end)[500:535, 596:628].sum() == (128 if case in ("empty", "right") else 0),
            "Unexpected selection after confirmation or cancel")
    b = end[540:580, 640:885]
    red = (b[:, :, 0] > 105) & (b[:, :, 1] < 70) & (b[:, :, 2] < 70)
    require((red.sum() > 3000) == (case == "alt"), "Ration details")


def aim(case, folder, level, floor, after):
    near = (1039 if case in ("angle", "angle-bag") else 1041, 1)
    far = (1042 if case == "blocked" else 1075, 8)
    hit = after and case in THROWS
    for side, mobs, actor, cell, hp, ids in (
            ("java", level["mobs"], "id", "pos", "HP", (30, 32)),
            ("godot", floor["mobs"], "actorId", "cell", "hp", (1, 3))):
        actors = {m[actor]: (m[cell], m[hp]) for m in mobs}
        first = actors.get(ids[0], (None, 0))
        require(first[1] == 0 if hit and case not in FAR else first == near, f"{side} near rat {first}")
        if case in FAR or case in ("plain", "blocked"):
            other = actors[ids[1]]
            require(0 < other[1] < 8 if hit and case in FAR else other == far, f"{side} far rat {other}")
        if after:
            markers(folder / side, case)


def armor(hero, player, after):
    quantity(hero, player, "ScrollOfUpgrade", "scroll_upgrade", 0 if after else 2)
    require(player["equippedArmor"]["itemId"] == (21 if after else 13), "Equipped armor changed identity")
    require(player["equippedArmor"]["seal"]["itemId"] == 14, "Wrong seal")
    for equipped, rest, identity in (
            (hero["armor"], inventory(hero), lambda item: java_name(item) == "ClothArmor"),
            (player["equippedArmor"], player["backpack"], lambda item: item["definitionId"] == "armor_cloth")):
        spare, = [item for item in rest if identity(item)]
        require((equipped["level"], equipped["seal"]["level"], spare["level"]) == (int(after),) * 3
                and not spare.get("seal"), "Two upgraded armors should share just one removable seal")


def notes(game, player):
    names = ["Worn_7", "Spare", "Share"]
    records = game["records"]
    require([r["title"] for r in records] == names and [r["type"] for r in records] ==
            ["SPECIFIC_ITEM", "SPECIFIC_ITEM", "ITEM_TYPE"], "Java note types")
    spare, = [i for i in inventory(game["hero"]) if java_name(i) == "ClothArmor"]
    require([game["hero"]["armor"]["custom_note_id"], spare["custom_note_id"]] ==
            [records[0]["id_number"], records[1]["id_number"]] and records[2]["item_class"].endswith(".Food"),
            "Java note bindings")
    require([(n["title"], n["itemId"], n["definitionId"]) for n in player["itemNotes"]] ==
            list(zip(names, [13, 21, 0], ["armor_cloth", "armor_cloth", "ration"])), "Godot note bindings")


def ghost(game, player, level, floor, full, after):
    quest = game["quests"]["sadGhost"]
    require(quest["processed"] and player["quests"]["hunt"]["processed"], "Unfinished ghost task")
    require(bool(player.get("ghostQuestCompleted")) == after, "Ghost quest completion")
    if not after:
        require((java_name(quest["weapon"]), java_name(quest["armor"])) == ("Sai", "LeatherArmor"),
                "Unexpected reward candidates")
    else:
        require(not quest.get("weapon") and not quest.get("armor"), "Claimed rewards still available")
    java = [(java_name(i), i["level"], cell)
            for cell, items in [(None, inventory(game["hero"]))] + [(h["pos"], h["items"]) for h in level["heaps"]]
            for i in items if java_name(i) in ("Sai", "LeatherArmor")]
    native = [(i["itemId"], i["definitionId"], i["level"], i.get("cell"))
              for i in player["backpack"] + floor["items"] if i["itemId"] in (22, 23)]
    cell = 426 if full else None
    require(java == ([("LeatherArmor", 1, cell)] if after else []), f"Java rewards {java}")
    require(native == ([(23, "armor_leather", 1, cell)] if after else []), f"Godot rewards {native}")


def alchemy(case, folder, game, player, after):
    first, reserved = case == "first", case == "reserved"
    energy = ({"first": 4, "multiple": 17, "reserved": 18}[case] if after else 5 if first else 6)
    require(game["energy"] == player.get("alchemyEnergy", 0) == energy, "Energy balance")
    quantity(game["hero"], player, "ScrollOfRecharging", "scroll_recharging",
             int(first) if after else (3 if reserved else 2))
    cooked = int(after and not reserved)
    quantity(game["hero"], player, "MysteryMeat", "mystery_meat", 4 - cooked)
    quantity(game["hero"], player, "StewedMeat", "stewed_meat", cooked)
    quantity(game["hero"], player, "StoneOfShock", "stone_of_shock", 2 if after and reserved else 0)
    quantity(game["hero"], player, "TrinketCatalyst", "trinket_catalyst", int(not (first and after)))
    if not after:
        return
    require(player["alchemy"]["sequence"] == (4 if first else 2) and not player["alchemy"]["choice"],
            "Unexpected number of alchemy operations")
    require(game["ScrollOfRecharging_known"] and "scroll_recharging" in player["identifiedTypes"],
            "Conversion failed to identify scroll")
    if first:
        paid = read(folder / "paid.json")
        pending = paid["dungeon"]["hero"]
        require(paid["run"]["runId"] == read(folder / "godot/slot_1.json")["run"]["runId"]
                and pending["alchemyEnergy"] == 4 and pending["alchemy"]["sequence"] == 3, "Catalyst payment")
        choice = pending["alchemy"]["choice"]
        options = [choice[key] for key in ("first", "second", "third", "fourth")]
        require(len(set(options)) == 4 and [i["definitionId"] for i in player["backpack"] if
                i["definitionId"] in options] == [choice["fourth"]], "Fourth trinket")
        require(sum(i["quantity"] for i in inventory(game["hero"]) if ".trinkets." in i["__className"]) == 1,
                "Expected one Java trinket")


def check_pair(case, folder):
    depth = 2 if case in ("ghost", "full") else 1
    start = 122 if depth == 2 else 0
    cost = {"armor": 4, "ghost": 1, "final": 3}.get(case, int(case in THROWS))
    for after in (False, True):
        root = folder if after else folder / "before"
        game = read(root / "java/game.dat")
        level = read(root / f"java/depth{depth}.dat")["level"]
        slot = read(root / "godot/slot_1.json")
        check_game(game, slot, depth)
        dungeon = slot["dungeon"]
        hero, player = game["hero"], dungeon["hero"]
        floor = dungeon["floors"][-1]
        if not after:
            seed, run = game["seed"], slot["run"]["runId"]
            require(level["map"] == floor["terrain"] and level["width"] == floor["width"] == (42 if depth == 2 else 33)
                    and level["height"] == floor["height"],
                    "Starting terrain differs")
            require(hero["HP"] == player["hp"] == (5 if depth == 2 else 20), "Starting health")
        require(seed == game["seed"] and run == slot["run"]["runId"], "Run changed")
        require(hero["pos"] == player["cell"] == (427 if depth == 2 else 1037), "Hero position")
        require(game["duration"] == slot["run"]["simulationNow"] == start + cost * after, "Elapsed time")
        require(dungeon["turnCount"] == start + (3 if case == "armor" else cost) * after, "Hero turns")
        if depth == 1:
            used = 2 if case == "final" else int(case in THROWS)
            quantity(hero, player, "ThrowingStone", "throwing_stone", 3 - used * after)
        if case in THROWS + NO_SHOT:
            aim(case, folder, level, floor, after)
        elif case == "keys" and after:
            require([i.get("quickslotpos") for i in inventory(hero) if java_name(i) == "Food"] == [2]
                    and player["quickSlots"][2]["definitionId"] == "ration", "Third quick slot")
        elif case == "final":
            quantity(hero, player, "PotionOfFrost", "potion_frost", 2 - after)
        elif case == "armor":
            armor(hero, player, after)
        elif case == "reload" or (case == "check" and after):
            notes(game, player)
        elif depth == 2:
            ghost(game, player, level, floor, case == "full", after)
        elif case in ("first", "multiple", "reserved"):
            alchemy(case, folder, game, player, after)
    check_log((folder / "godot/app.log").read_text(encoding="utf-8"), run, SCENARIOS[case])
    print(case, "OK", "elapsed", cost, "requests", len(SCENARIOS[case]), "HP", hero["HP"], player["hp"])


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folder", type=Path, help="Extracted paired/ directory")
    args = parser.parse_args()
    for name in SCENARIOS:
        check_pair(name, args.folder / name)
    for file in ("java/game.dat", "java/depth1.dat", "godot/slot_1.json"):
        require(read(args.folder / "check" / file) == read(args.folder / "reload/before" / file), "Note restart")
    print(f"P508 DESKTOP PASS ({len(SCENARIOS)} pairs)")
