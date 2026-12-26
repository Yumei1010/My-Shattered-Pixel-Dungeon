"""Exercise the desktop inventory against isolated P5-03 slots, auditing even zero-turn commands."""
import argparse
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
from uuid import UUID

from p507_evidence import audit_sequence

PROJECT = Path(__file__).resolve().parents[2]
P5 = PROJECT / "artifacts/p5"
THROW = ["ThrowItem"]
AIM = {
    "plain": THROW, "tab": THROW, "tab-bag": THROW, "quick": THROW, "same": THROW,
    "edges": THROW * 2, "frost": THROW,
    "refill": THROW + ["WalkToCell"] * 4 + ["PickUp"],
    "angle": THROW, "angle-bag": THROW, "blocked": THROW, "death": THROW,
    "middle": THROW, "right": [], "alt": [], "escape": [], "empty": [], "primary": THROW,
}


INVENTORY = {case: ["BindQuickSlot"] for case in ("select", "window", "hold", "filled", "same-bind")}
INVENTORY.update({case: [] for case in ("pages", "quick-bag", "legacy", "edge", "cancel")})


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
RELOAD = {"catalyst": ["ChooseTrinket"], "paid": ["ResolveScroll"], "notes": ["WriteItemNote"] * 2}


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
    if case == "pages":
        name = "full"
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
    slots = data["dungeon"]["hero"]["quickSlots"]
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
        slots[0], slots[6] = dict(slots[6], slotIndex=0), dict(slots[0], slotIndex=6)
    if case == "filled":
        for i, name in enumerate(("potion_healing", "potion_frost", "scroll_upgrade", "scroll_identify"), 2):
            item = add_item(data, name)
            slots[i].update(kindId="item", itemId=item["itemId"], definitionId=name)
    return data


def run(engine, output, case, script, expected):
    folder = output / case
    slot = folder / "saves"
    slot.mkdir(parents=True)
    before = fixture(case)
    (folder / "before.json").write_text(json.dumps(before), encoding="utf-8")
    shutil.copyfile(folder / "before.json", slot / "slot_1.json")
    prefs = dict(Language="zhs", Zoom=2, Grid=1, Follow=4, MusicMuted=True)
    (slot / "desktop.json").write_text(json.dumps(prefs), encoding="utf-8")
    launch(engine, folder, case, script, expected, before)
    if case in RELOAD:
        saved = slot / "slot_1.json"
        shutil.copyfile(saved, folder / "checkpoint.json")
        resumed = json.loads(saved.read_text(encoding="utf-8-sig"))
        if resumed["run"]["runId"] != before["run"]["runId"]:
            raise ValueError("Run changed across continue")
        launch(engine, folder, case + "-reload", script, RELOAD[case], resumed)


def launch(engine, folder, case, script, expected, before):
    slot = folder / "saves"
    command = [engine, "--path", str(PROJECT), "--resolution", "960x600", "--max-fps", "120",
               "--rendering-method", "gl_compatibility", "--audio-driver", "Dummy", "--quit-after", "6000",
               "--script", f"res://tests/godot/p508_{script}_smoke.gd", "--", case]
    log = folder / ("reload-godot.log" if case.endswith("-reload") else "godot.log")
    print(f"{case} {log}", flush=True)
    with log.open("wb") as stream:
        subprocess.run(command, env=dict(os.environ, SPD_SAVE_DIR=str(slot)), check=True,
                       stdout=stream, stderr=subprocess.STDOUT, timeout=110)
    raw = log.read_text(encoding="utf-8", errors="replace")
    marker = "P508 PASS " + case
    marks = [i for i, line in enumerate(raw.splitlines()) if line == marker]
    if len(marks) != 1:
        raise ValueError(f"{case} missing or duplicate success marker")
    audit_sequence(raw, marker, expected, marks[0], run_id=UUID(before["run"]["runId"]).hex)
    print(f"P508 VERIFIED {case}", flush=True)


if __name__ == "__main__":
    scenarios = {case: ("aim", actions) for case, actions in AIM.items()}
    scenarios.update({case: ("inventory", actions) for case, actions in INVENTORY.items()})
    scenarios.update({case: ("alchemy", actions) for case, actions in ALCHEMY.items()})
    scenarios.update({case: ("ghost", actions) for case, actions in GHOST.items()})
    scenarios.update({case: ("notes", actions) for case, actions in NOTES.items()})
    scenarios.update({case: ("scroll", actions) for case, actions in SCROLL.items()})
    parser = argparse.ArgumentParser()
    parser.add_argument("--godot", required=True, help="Path to the Godot .NET console executable")
    parser.add_argument("--case", choices=scenarios, action="append")
    args = parser.parse_args()
    base = P5 / "P5-08"
    base.mkdir(parents=True, exist_ok=True)
    out = Path(tempfile.mkdtemp(prefix="desktop-", dir=base))
    for scenario in args.case or scenarios:
        run(args.godot, out, scenario, *scenarios[scenario])
