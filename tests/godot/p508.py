"""Exercise the desktop inventory against isolated P5-03 slots, auditing even zero-turn commands."""
import argparse
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
from uuid import UUID

from p507_evidence import audit_sequence, runtime_errors, summary_errors

PROJECT = Path(__file__).resolve().parents[2]
P5 = PROJECT / "artifacts/p5"
THROW = ["ThrowItem"]
AIM = {
    "plain": THROW, "tab": THROW, "tab-bag": THROW, "quick": THROW, "same": THROW,
    "dark-bow": ["Shoot"], "edge-bow": ["Shoot"], "dark-wand": ["ZapWand"],
    "edges": THROW * 2, "frost": THROW,
    "refill": THROW + ["WalkToCell"] * 4 + ["PickUp"],
    "angle": THROW, "angle-bag": THROW, "blocked": THROW, "death": THROW,
    "middle": THROW, "right": [], "alt": [], "escape": [], "empty": [], "primary": THROW,
}


INVENTORY = {case: ["BindQuickSlot"] for case in ("select", "window", "hold", "filled", "same-bind", "liquid-metal")}
INVENTORY.update({case: [] for case in ("pages", "quick-bag", "legacy", "edge", "cancel", "outfit")})
INVENTORY["metal-pack"] = ["BindQuickSlot", "TransferItem"]
INVENTORY["holster"] = ["BindQuickSlot", "ThrowItem"]


SCROLL = {
    "upgrade": ["UseItem", "ResolveScroll", "UseItem", "DetachSeal", "EquipItem", "AffixSeal"],
    "discard": ["UseItem", "ResolveScroll"], "paid": ["UseItem"], "back": [],
    "swap": ["DetachSeal", "EquipItem"],
}
ALCHEMY = {
    "workbench": ["Brew", "EnergizeItem", "Brew", "ChooseTrinket"],
    "recipes": ["EnergizeItem", "Brew"], "reserved": ["EnergizeItem", "Brew"],
    "guide": ["Brew"], "catalyst": ["Brew"],
}
GHOST = {case: ["ClaimGhostReward"] for case in ("ghost", "ghost-full")}
NOTES = {"notes": ["WriteItemNote"] * 4}
RELOAD = {"catalyst": ["ChooseTrinket"], "paid": ["ResolveScroll"], "notes": ["WriteItemNote"] * 2,
          "holster": [], "liquid-metal": ["UseItem"], "metal-pack": ["TransferItem"]}


def add_item(data, name, quantity=1, **attrs):
    state = data["dungeon"]
    items = state["hero"]["backpack"]
    item = dict(items[1], itemId=state["nextItemId"], definitionId=name, quantity=quantity, containerId=0)
    item.update(attrs)
    state["nextItemId"] += 1
    items.append(item)
    return item


def fixture(case):
    name = "multiple" if case in ("plain", "tab", "tab-bag", "angle", "angle-bag", "blocked", "death") else "test"
    source = P5 / "P5-03" / name / "slot_1.json"
    if case in GHOST:
        source = P5 / "P5-08/ghost-source/slot_1.json"
        if not source.is_file():
            raise FileNotFoundError("Run desktop_ui_smoke.gd -- --sewer-ghost --export-ghost first")
    if not source.is_file():
        raise FileNotFoundError(f"Run p502_room.py and p503_items.py first: {source}")
    data = json.loads(source.read_text(encoding="utf-8-sig"))
    mobs = data["dungeon"]["floors"][0]["mobs"]
    if case in ("angle", "angle-bag"):
        next(m for m in mobs if m["actorId"] == 1)["cell"] = 1039
    if case == "blocked":
        next(m for m in mobs if m["actorId"] == 3)["cell"] = 1042
    if case == "outfit":
        hero = data["dungeon"]["hero"]
        hero["ghostQuestCompleted"] = True
        rose = add_item(data, "dried_rose", cursedKnown=True, curCharges=100, maxCharges=100, curChargeKnown=True,
                        artifact=dict(exp=0, timer=0, active=False, warning=False, seed=None, fedSeeds=0))
        hero.setdefault("artifactIds", {})["dried_rose"] = rose["itemId"]
        add_item(data, "worn_shortsword", level=1, cursedKnown=True)
        rose["ghostWeapon"] = hero["backpack"].pop()
        add_item(data, "armor_leather", identified=False, cursedKnown=True)
        rose["ghostArmor"] = hero["backpack"].pop()
    if case == "metal-pack":
        add_item(data, "liquid_metal", 10)
        add_item(data, "potion_bandolier")
    if case == "liquid-metal":
        add_item(data, "liquid_metal", 10)
        next(i for i in data["dungeon"]["hero"]["backpack"] if i["definitionId"] == "throwing_stone")["durability"] = 50
    slots = data["dungeon"]["hero"]["quickSlots"]
    if case in ("dark-bow", "edge-bow", "dark-wand"):
        floor = data["dungeon"]["floors"][0]
        if case == "dark-wand":
            weapon = add_item(data, "wand_magic_missile", curCharges=3, maxCharges=3, curChargeKnown=True)
        else:
            weapon = add_item(data, "spirit_bow")
        slots[0].update(itemId=weapon["itemId"], definitionId=weapon["definitionId"])
        # From (14,31) shoot past three walls on row 32, or aim below the last row (34).
        edge = case == "edge-bow"
        if not edge:
            floor["terrain"][1072:1075] = [4, 4, 4]
        mobs[0]["cell"] = 1104 if edge else 1076
        for key in ("visible", "visited", "mapped"):
            floor[key][1137 if edge else 1079] = False
    if case in ("pages", "holster"):
        add_item(data, "potion_bandolier")
        add_item(data, "scroll_holder")
        holster = add_item(data, "magical_holster")
        stone, = [i for i in data["dungeon"]["hero"]["backpack"] if i["definitionId"] == "throwing_stone"]
        stone["containerId"] = holster["itemId"]
    if case in SCROLL or case in NOTES:
        scroll = add_item(data, "scroll_upgrade", 2)
        slots[2].update(kindId="item", itemId=scroll["itemId"], definitionId=scroll["definitionId"])
        add_item(data, "armor_cloth", cursedKnown=True)
        if case in ("back", "swap"):
            hero = data["dungeon"]["hero"]
            hero["identifiedTypes"].append("scroll_upgrade")
            hero["identification"]["knownTypes"].append("scroll_upgrade")
    if case in ALCHEMY:
        hero = data["dungeon"]["hero"]
        data["dungeon"]["floors"][0]["terrain"][1038] = 28
        hero["alchemyEnergy"] = 6 if case in ("recipes", "reserved", "catalyst") else 5
        add_item(data, "trinket_catalyst")
        add_item(data, "scroll_recharging", 3 if case == "reserved" else 2, identified=False)
        add_item(data, "mystery_meat", 4)
        if case == "guide":
            hero["quests"]["pages"] |= sum(1 << (14 + i) for i in range(9))
    if case == "ghost-full":
        for _ in range(18):
            add_item(data, "armor_cloth", cursedKnown=True)
    if case == "frost":
        add_item(data, "potion_frost", 2)
        hero = data["dungeon"]["hero"]
        hero["identifiedTypes"].append("potion_frost")
        hero["identification"]["knownTypes"].append("potion_frost")
    if case == "refill":
        data["dungeon"]["hero"]["backpack"][2]["quantity"] = 1
    if case == "legacy":
        # Construct the former seven-slot representation from either fixture generation.
        slots[6:] = [dict(slots[0], slotIndex=6)]
        slots[0] = dict(slots[5], slotIndex=0)
    if case == "filled":
        for i, name in enumerate(("potion_healing", "potion_frost", "scroll_upgrade", "scroll_identify"), 2):
            item = add_item(data, name)
            slots[i].update(kindId="item", itemId=item["itemId"], definitionId=name)
    return data


def read_slot(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def run(engine, output, case, script, expected, replay=None, *, resolution="960x600", zoom=2):
    folder = output / case
    slot = folder / "saves"
    slot.mkdir(parents=True)
    before = read_slot(replay / case / "before.json") if replay else fixture(case)
    (folder / "before.json").write_text(json.dumps(before), encoding="utf-8")
    shutil.copyfile(folder / "before.json", slot / "slot_1.json")
    prefs = dict(Language="zhs", Zoom=zoom, Grid=1, Follow=4, MusicMuted=True)
    (slot / "desktop.json").write_text(json.dumps(prefs), encoding="utf-8")
    launch(engine, folder, case, script, expected, before, resolution)
    if case in RELOAD:
        saved = slot / "slot_1.json"
        shutil.copyfile(saved, folder / "checkpoint.json")
        check_resume(folder, before)
        launch(engine, folder, case + "-reload", script, RELOAD[case], before, resolution)
        audit_resume(folder, case, before)


def check_resume(folder, before):
    checkpoint = read_slot(folder / "checkpoint.json")
    if checkpoint["run"]["runId"] != before["run"]["runId"]:
        raise ValueError("Run changed across continue")


def audit_resume(folder, case, before):
    """Check the actual on-disk bindings and paid choices on both sides of a restart."""
    for final in (False, True):
        data = read_slot(folder / ("saves/slot_1.json" if final else "checkpoint.json"))
        dungeon = data["dungeon"]
        hero = dungeon["hero"]
        time = int(case == "holster" or (case == "paid" and final))
        if data["run"]["runId"] != before["run"]["runId"] or not (
                dungeon["turnCount"] == data["run"]["simulationNow"] == time):
            raise ValueError(f"{case} run or time changed across continue")
        items = {i["itemId"]: i for i in hero["backpack"]}
        if case == "paid":
            pending = hero.get("pendingScroll")
            valid = (items[20]["definitionId"] == "scroll_upgrade" and items[20]["quantity"] == 1
                     and hero["equippedArmor"]["level"] == 0 and items[21]["level"] == 0
                     and (pending is None if final else pending and pending["itemId"] == 20))
        elif case == "notes":
            expected = [(13, "Worn_7[color=red]甲", ""), (21, "Updated" if final else "Spare", "一行\n二行")]
            if not final:
                expected.append((0, "Share", ""))
            valid = [(n["itemId"], n["title"], n["body"]) for n in hero["itemNotes"]] == expected
        elif case == "holster":
            valid = (hero["quickSlots"][3]["itemId"] == 22 and hero["quickSlots"][0]["itemId"] == 17
                     and items[22]["definitionId"] == "magical_holster" and items[17]["containerId"] == 22
                     and items[17]["definitionId"] == "throwing_stone" and items[17]["quantity"] == 2)
        elif case == "metal-pack":
            valid = (hero["quickSlots"][3]["itemId"] == 20 and items[20]["definitionId"] == "liquid_metal"
                     and items[20]["quantity"] == 10 and items[21]["definitionId"] == "potion_bandolier"
                     and items[20].get("containerId", 0) == (0 if final else 21))
        elif case == "liquid-metal":
            valid = (hero["quickSlots"][3]["itemId"] == 20 and items[20]["definitionId"] == "liquid_metal"
                     and items[20]["quantity"] == (5 if final else 10) and items[17]["quantity"] == 3
                     and items[17]["durability"] == (100 if final else 50))
        elif case == "catalyst":
            alchemy = hero["alchemy"]
            choice = alchemy["choice"]
            if not final:
                options = [choice[k] for k in ("first", "second", "third", "fourth")]
                valid = (len(set(options)) == 4 and choice["catalyst"] == 20
                         and items[20]["definitionId"] == "trinket_catalyst")
            else:
                rewards = [i["definitionId"] for i in items.values() if i["definitionId"] in options]
                valid = choice is None and 20 not in items and rewards == [options[3]]
            valid = valid and alchemy["sequence"] == 1 + final and hero.get("alchemyEnergy", 0) == 0
        else:
            raise ValueError(f"Missing restart checks for {case}")
        if not valid:
            raise ValueError(f"{case} invalid saved state {'after' if final else 'before'} continue")


def log_path(folder, case):
    return folder / ("reload-godot.log" if case.endswith("-reload") else "godot.log")


def audit(folder, case, expected, before):
    raw = log_path(folder, case).read_text(encoding="utf-8", errors="replace")
    marker = "P508 PASS " + case
    marks = [(i, line) for i, line in enumerate(raw.splitlines()) if line.startswith("P508 PASS ")]
    if len(marks) != 1 or marks[0][1] != marker:
        raise ValueError(f"{case} expected one matching success marker, got {marks}")
    errors = runtime_errors(raw) + summary_errors(raw)
    if errors:
        raise ValueError(f"{marker}: {errors[0]}")
    audit_sequence(raw, marker, expected, marks[0][0], run_id=UUID(before["run"]["runId"]).hex)
    if case == "workbench":
        from p508_desktop import bubbles
        bubbles(folder / "saves", ("manual", False), ("cooked", True), ("settled", False))
    print(f"P508 VERIFIED {case}", flush=True)


def launch(engine, folder, case, script, expected, before, resolution):
    slot = folder / "saves"
    command = [engine, "--path", str(PROJECT), "--resolution", resolution, "--max-fps", "120",
               "--rendering-method", "gl_compatibility", "--audio-driver", "Dummy", "--quit-after", "6000",
               "--script", f"res://tests/godot/p508_{script}_smoke.gd", "--", case]
    log = log_path(folder, case)
    print(f"{case} {log}", flush=True)
    with log.open("wb") as stream:
        subprocess.run(command, env=dict(os.environ, SPD_SAVE_DIR=str(slot)), check=True,
                       stdout=stream, stderr=subprocess.STDOUT, timeout=110)
    audit(folder, case, expected, before)


def guide_sizes(output, engine=None, replay=None):
    from PIL import Image

    for size, zoom in (("720x400", 2), ("640x380", 2), ("960x600", 3), ("1152x720", 3), ("1280x720", 3)):
        root = output / f"{size}-{zoom}"
        case = root / "guide"
        if engine:
            run(engine, root, "guide", "alchemy", ALCHEMY["guide"], replay, resolution=size, zoom=zoom)
        else:
            audit(case, "guide", ALCHEMY["guide"], read_slot(case / "before.json"))
        if read_slot(case / "saves/desktop.json")["Zoom"] != zoom:
            raise ValueError(f"Wrong guide zoom: {root}")
        for tag in ("bench", "guide-food", "guide-filled", "guide-partial"):
            with Image.open(case / "saves" / (tag + ".png")) as image:
                if image.size != tuple(map(int, size.split("x"))):
                    raise ValueError(f"Wrong viewport: {image.filename}")
                image.verify()
        print(f"P508 GUIDE PASS {size} {zoom}x", flush=True)


if __name__ == "__main__":
    scenarios = {case: ("aim", actions) for case, actions in AIM.items()}
    scenarios.update({case: ("inventory", actions) for case, actions in INVENTORY.items()})
    scenarios.update({case: ("alchemy", actions) for case, actions in ALCHEMY.items()})
    scenarios.update({case: ("ghost", actions) for case, actions in GHOST.items()})
    scenarios.update({case: ("notes", actions) for case, actions in NOTES.items()})
    scenarios.update({case: ("scroll", actions) for case, actions in SCROLL.items()})
    parser = argparse.ArgumentParser()
    mode = parser.add_mutually_exclusive_group(required=True)
    mode.add_argument("--godot", help="Path to the Godot .NET console executable")
    mode.add_argument("--audit", type=Path, help="Recheck recorded command logs without starting Godot")
    parser.add_argument("--replay-from", type=Path, help="Use the before.json slots of an earlier recording")
    cases = parser.add_mutually_exclusive_group()
    cases.add_argument("--case", choices=scenarios, action="append")
    cases.add_argument("--guide-sizes", action="store_true", help="Run or audit five additional alchemy guide layouts")
    args = parser.parse_args()
    if args.audit and args.replay_from:
        parser.error("--replay-from requires --godot")
    selected = args.case or scenarios
    if args.replay_from:
        required = ["guide"] if args.guide_sizes else selected
        missing = [case for case in required if not (args.replay_from / case / "before.json").is_file()]
        if missing:
            parser.error(f"Missing before.json in {args.replay_from} for: {', '.join(missing)}")
    output = args.audit
    if args.godot:
        base = P5 / "P5-08"
        base.mkdir(parents=True, exist_ok=True)
        output = Path(tempfile.mkdtemp(prefix="sizes-" if args.guide_sizes else "desktop-", dir=base))
    if args.guide_sizes:
        guide_sizes(output, args.godot, args.replay_from)
    elif args.audit:
        for scenario in selected:
            recorded = args.audit / scenario
            original = read_slot(recorded / "before.json")
            audit(recorded, scenario, scenarios[scenario][1], original)
            if scenario in RELOAD:
                check_resume(recorded, original)
                audit(recorded, scenario + "-reload", RELOAD[scenario], original)
                audit_resume(recorded, scenario, original)
    else:
        for scenario in selected:
            run(args.godot, output, scenario, *scenarios[scenario], replay=args.replay_from)
