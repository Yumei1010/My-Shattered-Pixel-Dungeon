"""Recheck paired P5-08 desktop captures, including the original 4.0.4 game.dat files."""
import argparse
import csv
from math import isfinite
from pathlib import Path

from p507_desktop import check_game, check_log, read

THROWS = ("plain", "tab", "tab-bag", "tab-bag-near", "quick", "same", "middle",
          "angle", "angle-near", "angle-bag", "blocked")
NO_SHOT = ("right", "alt", "escape", "empty")
QUICK = ("plain", "tab", "quick", "angle", "blocked")
FAR = ("tab", "tab-bag", "angle", "angle-bag")
SCENARIOS = {
    **{case: ["ThrowItem"] for case in THROWS},
    **{case: [] for case in NO_SHOT},
    "keys": ["BindQuickSlot"], "final": ["ThrowItem"] * 3,
    "pages": [], "holster": ["BindQuickSlot", "ThrowItem"],
    "refill": ["ThrowItem"] + ["WalkToCell"] * 4 + ["PickUp"],
    "discard": ["UseItem", "ResolveScroll"],
    "armor": ["UseItem", "ResolveScroll", "UseItem", "DetachSeal", "EquipItem", "AffixSeal"],
    "check": ["WriteItemNote"] * 3, "reload": [],
    "ghost": ["ClaimGhostReward"], "full": ["ClaimGhostReward"], "quiet": ["ClaimGhostReward"],
    "first": ["Brew", "EnergizeItem", "Brew", "ChooseTrinket"],
    "multiple": ["EnergizeItem", "Brew"], "reserved": ["EnergizeItem", "Brew"],
    "manual": ["Brew"],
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


def frame(folder, tag):
    import numpy as np
    from PIL import Image

    with Image.open(folder / (tag + ".png")) as image:
        require(image.size == (960, 600), image.filename)
        return np.array(image.convert("RGB"))


def yellow(img):
    return (img[:, :, 0] > 212) & (img[:, :, 1] > 191) & (img[:, :, 2] < 59)


def tab_far(folder, case, tag):
    # The 1/5 HP rat's red bar is either under the reticle or offset by its
    # known displacement from the other rat. Do not infer selection from damage.
    r, g, b = frame(folder, tag).transpose(2, 0, 1)
    red = (r >= 130) & (g < 80) & (b < 80)
    left = 360 if case.startswith("angle") else 428
    row = 275 if case == "blocked" else 242
    offset = red[row:row+15, left:left+43].sum() > 20
    centered = red[275:287, 465:496].sum() > 40
    require(offset != centered, f"{folder.name} {tag} ambiguous rat selection")
    return bool(offset)


def markers(folder, case, far_selected):
    aim = yellow(frame(folder, "2-aim"))
    quick = case in QUICK
    require(aim[500:535, 596:628].sum() == (0 if quick else 128), "Inventory source marker")
    require(aim[391:427, 596:628].sum() == (56 if quick else 0), "Quick slot marker")
    _, x = aim[245:377, 380:741].nonzero()
    center = 480 if case in FAR or case == "blocked" else 608
    require(len(x) >= 60 and abs(x.mean() + 380 - center) < 3, "Target framing")
    if case in FAR or case == "blocked":
        if (folder / "1-first-tab.png").exists():
            require(folder.name == "java" and tab_far(folder, case, "1-first-tab") != far_selected,
                    "Unexpected extra Tab")
        for tag in ("1-tab", "2-aim"):
            require(tab_far(folder, case, tag) == far_selected, f"{folder.name} {tag} selected rat")
    end = frame(folder, "3-end")
    require(yellow(end)[500:535, 596:628].sum() == (128 if case in ("empty", "right") else 0),
            "Unexpected selection after confirmation or cancel")
    b = end[540:580, 640:885]
    red = (b[:, :, 0] > 105) & (b[:, :, 1] < 70) & (b[:, :, 2] < 70)
    require((red.sum() > 3000) == (case == "alt"), "Ration details")


def aim(case, folder, level, floor, after):
    hit = after and case in THROWS
    variant = case.endswith("-near")
    case = case.removesuffix("-near")
    near = (1039 if case in ("angle", "angle-bag") else 1041, 1)
    far = (1042 if case == "blocked" else 1075, 8)
    for side, mobs, actor, cell, hp, ids in (
            ("java", level["mobs"], "id", "pos", "HP", (30, 32)),
            ("godot", floor["mobs"], "actorId", "cell", "hp", (1, 3))):
        actors = {m[actor]: (m[cell], m[hp]) for m in mobs}
        far_selected = case in FAR and not (side == "java" and variant)
        if after:
            markers(folder / side, case, far_selected or case == "blocked")
        first = actors.get(ids[0], (None, 0))
        require(first[1] == 0 if hit and not far_selected else first == near, f"{side} near rat {first}")
        if case in FAR or case in ("plain", "blocked"):
            other = actors[ids[1]]
            require(0 < other[1] < 8 if hit and far_selected else other == far, f"{side} far rat {other}")


def bag_screens(folder):
    # At zoom 2 the bag itself occupies the first cell. Check both selectors and the virtual waterskin.
    for page, red_pixels in enumerate((344, 20, 288, 72, 20), 1):
        pane = frame(folder, f"{page+1}-F{page}")
        dialog = frame(folder, f"{page+8}-W{page}")
        for icon, contents in ((pane[495:546, 593:629], pane[495:546, 630:666]),
                               (dialog[213:269, 336:391], dialog[213:269, 389:449])):
            require((icon[:, :, 0] > 147).sum() == red_pixels, f"Unexpected bag on F{page}")
            r, g, b = contents.transpose(2, 0, 1).astype(int)
            water = ((r > 108) & (r - g > 36)).sum() > 250
            stone = ((r == g) & (r == b) & (r > 69)).sum() > 250
            require((water, stone) == (page == 4, page == 5), f"Unexpected contents on F{page}")


def containers(case, folder, hero, player, after):
    bag, = [i for i in inventory(hero) if java_name(i) == "MagicalHolster"]
    missile, = bag["inventory"]
    linked = after and case == "holster"
    require(java_name(missile) == "ThrowingStone" and missile["quickslotpos"] == 0
            and bag.get("quickslotpos") == (3 if linked else None), "Java holster contents or slots")
    slots = player["quickSlots"]
    require(slots[0]["itemId"] == 17 and slots[3]["itemId"] == (22 if linked else 0)
            and [i.get("containerId") for i in player["backpack"] if i["itemId"] == 17] == [22]
            and [i["itemId"] for i in player["backpack"] if i["definitionId"] == "magical_holster"] == [22],
            "Godot holster contents or slots")
    if after:
        for side in ("java", "godot"):
            if not linked:
                bag_screens(folder / side)
            else:
                aim = yellow(frame(folder / side, "4-aim"))
                require(aim[392:427, 596:628].sum() == 0 and aim[392:427, 700:745].sum() == 72
                        and aim[170:390, 580:637].sum() == 128, "Holster source and target markers")


def refill(folder, hero, player, after):
    stone, = [i for i in inventory(hero) if java_name(i) == "ThrowingStone"]
    require(stone["quickslotpos"] == 0 and player["quickSlots"][0]["itemId"] == 17
            and [i["itemId"] for i in player["backpack"] if i["definitionId"] == "throwing_stone"] == [17],
            "Stone no longer in slot 1")
    if not after:
        return
    for side in ("java", "godot"):
        for tag in ("2-empty", "3-picker", "4-stayed", "5-restored", "6-aim"):
            image = frame(folder / side, tag)
            # The prompt replaces the gold icon. After pickup, free aim must not mark the dead rat.
            gold = yellow(image)
            require((gold[444:462, 773:926].sum() < 35) == (tag == "3-picker"), f"{side} picker at {tag}")
            if tag == "6-aim":
                r, g, b = image[492:514, 529:551].transpose(2, 0, 1)
                require(((r > 128) & (g < 80) & (b < 80)).sum() == 352
                        and gold[235:385, 390:665].sum() == 0, f"{side} aim after pickup")


def flight(folder):
    # The two cancel corners keep three stones. Each click just outside consumes one.
    badges = []
    for tag in ("0-aim", "1-aim", "2-aim", "3-aim", "6-frost"):
        shot = frame(folder, tag)
        r, g, b = shot[492:514, 529:551].transpose(2, 0, 1)
        require(((r > 128) & (g < 80) & (b < 80)).sum() == 352, f"{tag} cancel button")
        require(yellow(shot)[391:427, 596:628].sum() == (0 if tag == "6-frost" else 56),
                f"{tag} quick slot marker")
        badges.append(shot[398:406, 614:624].tobytes())
    result = frame(folder, "8-result")
    require(badges[0] == badges[1] == badges[2] and len(set(badges)) == 3
            and badges[-1] == result[398:406, 614:624].tobytes(), "Cancel or throw order")
    with (folder / "flight.csv").open(encoding="ascii", newline="") as capture:
        samples = list(csv.DictReader(capture))
    require(len(samples) == 8, "Incomplete flight capture")
    end, dimmed = 0, False
    for i, sample in enumerate(samples):
        begin, finish = float(sample["before_seconds"]), float(sample["after_seconds"])
        require(int(sample["frame"]) == i and end <= begin < finish and isfinite(finish), "Flight sampling order")
        end = finish
        shot = frame(folder, f"7-flight-{i}")
        # The empty slot backgrounds stay bright even when the ration and search icons fade.
        for y, x in ((slice(553, 570), slice(780, 918)), (slice(400, 418), slice(728, 751))):
            require((shot[y, x] == result[y, x]).all(), f"Slot background faded in frame {i}")
        dimmed |= 105 <= int(shot[502:530, 638:663].max()) <= 120 and 165 <= int(shot[395:424, 852:877].max()) <= 180
    require(dimmed and result[502:530, 638:663].max() > 190 and result[395:424, 852:877].max() > 245,
            "Missing dimmed or restored foreground")


def discard(folder, game, player, after):
    quantity(game["hero"], player, "ScrollOfUpgrade", "scroll_upgrade", 2 - after)
    require(game["ScrollOfUpgrade_known"] == ("scroll_upgrade" in player["identifiedTypes"]) == after
            and not player.get("pendingScroll"), "Scroll knowledge or payment")
    for equipped, spare in ((game["hero"]["armor"], next(i for i in inventory(game["hero"])
                             if java_name(i) == "ClothArmor")),
                            (player["equippedArmor"], next(i for i in player["backpack"] if i["itemId"] == 21))):
        require(equipped["level"] == spare["level"] == equipped["seal"]["level"] == 0
                and not spare.get("seal"), "Discard upgraded or moved armor")
    if after:
        for side in ("java", "godot"):
            for tag in ("2-confirm", "3-blocked", "4-outside", "5-discard"):
                r, g, b = frame(folder / side, tag)[505:572, 639:916].transpose(2, 0, 1)
                buttons = ((r > 128) & (g < 80) & (b < 80)).sum() > 12000
                require(buttons == (tag != "5-discard"), f"{side} discard prompt at {tag}")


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


def bubbles(folder, *steps):
    # Sample unobstructed water above and to the sides of the bench, outside ambient bubbles.
    for tag, active in steps:
        light = frame(folder, tag).min(axis=2) > 125
        count = light[60:355, :180].sum() + light[50:150, 180:510].sum() + light[55:370, 820:950].sum()
        require(count > 20 if active else count == 0, f"{folder.name} bubbles at {tag}: {count}")


def paid_bench(folder):
    # On the split bench, neither popup covers the catalyst or the left part
    # of the ready arrow. Compare to the actual pre-payment slot on this side.
    initial = frame(folder, "21-esc")[216:255, 208:247]
    for tag in ("14-low", "21-esc", "22-choices", "23-esc", "25-back", "27-claimed"):
        shot = frame(folder, tag)
        retained = (shot[216:255, 208:247] == initial).all()
        ready = yellow(shot[278:317, 301:346]).sum() > 120
        require(retained == (tag != "27-claimed"), f"{folder.name} catalyst at {tag}")
        require(ready == (tag not in ("14-low", "27-claimed")), f"{folder.name} recipe arrow at {tag}")
    # The previous conversion burst can still be fading as the prompt opens.
    bubbles(folder, ("23-esc", False), ("25-back", False), ("27-claimed", True))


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
        for side in ("java", "godot"):
            paid_bench(folder / side)
            bubbles(folder / side, ("8-slot", False), ("9-cooked", True), ("10-again", True),
                    ("14-low", False), ("27-claimed", True))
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


def guide(root, game, player, after):
    journal = read(root / "java/journal.dat")["documents"]["ALCHEMY_GUIDE"]
    require(len(journal) == 9 and all(value == 2 for value in journal.values())
            and (player["quests"]["pages"] >> 14) & 511 == 511, "Guide pages")
    require(game["energy"] == player["alchemyEnergy"] == (3 if after else 5), "Guide recipe energy")
    quantity(game["hero"], player, "MysteryMeat", "mystery_meat", 1 if after else 4)
    quantity(game["hero"], player, "StewedMeat", "stewed_meat", 3 if after else 0)
    if not after:
        return
    require(player["alchemy"]["sequence"] == 1, "Repeat should not issue a second brew")
    for side in ("java", "godot"):
        bubbles(root / side, ("3-recipe", False), ("4-cook", True), ("5-repeat", True))
        for tag, units, arrows in (("2-Food", 0, 3), ("3-recipe", 3, 1), ("4-cook", 0, 1), ("5-repeat", 1, 0)):
            shot = frame(root / side, tag)
            r, g, b = shot.transpose(2, 0, 1)
            meat = (r > 215) & (g > 75) & (g < 185) & (b > 62) & (b < 168)
            occupied = [meat[y:y+55, 196:258].sum() >= 28 for y in (205, 265, 325)]
            require(occupied == [i < units for i in range(3)], f"{side} {tag} reserved units")
            gold = yellow(shot)[273:396, 517:780].sum()
            require(160 * arrows <= gold <= 240 * arrows, f"{side} {tag} available recipes")


def check_pair(case, folder):
    depth = 2 if case in ("ghost", "full", "quiet") else 1
    start = 122 if depth == 2 else 0
    cost = {"armor": 4, "ghost": 1, "quiet": 1, "final": 3, "holster": 1,
            "discard": 1, "refill": 6}.get(case, int(case in THROWS))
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
        pos = 427 if depth == 2 else 1041 if case == "refill" and after else 1037
        require(hero["pos"] == player["cell"] == pos, "Hero position")
        require(game["duration"] == slot["run"]["simulationNow"] == start + cost * after, "Elapsed time")
        require(dungeon["turnCount"] == start + (3 if case == "armor" else cost) * after, "Hero turns")
        if depth == 1:
            used = 2 if case == "final" else int(case in THROWS or case == "holster")
            quantity(hero, player, "ThrowingStone", "throwing_stone", 1 if case == "refill" else 3 - used * after)
        if case in THROWS + NO_SHOT:
            aim(case, folder, level, floor, after)
        elif case in ("pages", "holster"):
            containers(case, folder, hero, player, after)
        elif case == "refill":
            refill(folder, hero, player, after)
        elif case == "discard":
            discard(folder, game, player, after)
        elif case == "keys" and after:
            require([i.get("quickslotpos") for i in inventory(hero) if java_name(i) == "Food"] == [2]
                    and player["quickSlots"][2]["definitionId"] == "ration", "Third quick slot")
        elif case == "final":
            quantity(hero, player, "PotionOfFrost", "potion_frost", 2 - after)
            if after:
                for side in ("java", "godot"):
                    flight(folder / side)
        elif case == "armor":
            armor(hero, player, after)
        elif case == "reload" or (case == "check" and after):
            notes(game, player)
        elif depth == 2:
            ghost(game, player, level, floor, case == "full", after)
            if case == "quiet":
                require(hero["HP"] == player["hp"] == 5, "Reward without adjacent attack")
        elif case == "manual":
            guide(root, game, player, after)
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
        for test in ("tab-bag", "angle"):
            require((args.folder / test / "before" / file).read_bytes() ==
                    (args.folder / (test + "-near") / "before" / file).read_bytes(), "Different starting slots for Tab")
    print(f"P508 DESKTOP PASS ({len(SCENARIOS)} pairs)")
