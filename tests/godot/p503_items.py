"""Build the one-hit rat sample from p502_room.py's disposable starting slot."""
import json
from copy import deepcopy
from pathlib import Path

root = Path(__file__).resolve().parents[2] / "artifacts/p5"
data = json.loads((root / "P5-02-A-01/test-saves/slot_1.json").read_text(encoding="utf8"))
dungeon = data["dungeon"]
floor = dungeon["floors"][0]
hero = dungeon["hero"]
assert dungeon["turnCount"] == 0 and hero["cell"] == 1037 and hero["hp"] == hero["maxHp"]
hero["dewCharges"] = 5
rat = next(m for m in floor["mobs"] if m["kindId"] == "rat" and m["cell"] == 1050)
rat.update(cell=1041, hp=1)
for item in floor["items"]:
    if item["cell"] in (1039, 1045):
        item["cell"] += 10

def write_slot(name, state):
    folder = root / "P5-03" / name
    folder.mkdir(parents=True, exist_ok=True)
    (folder / "slot_1.json").write_text(json.dumps(state), encoding="utf8")
    (folder / "desktop.json").write_text('{"Zoom":2,"Grid":1,"Follow":4}', encoding="utf8")


def save_variant(name, items):
    variant = deepcopy(data)
    state = variant["dungeon"]
    player = state["hero"]
    for definition, quantity, container in items:
        item_id = state["nextItemId"]
        state["nextItemId"] += 1
        player["backpack"].append(dict(player["backpack"][1], itemId=item_id, definitionId=definition,
                                       quantity=quantity, containerId=container))
    write_slot(name, variant)


write_slot("test", data)
save_variant("full", [(name, 1, 0) for name in ("potion_bandolier", "scroll_holder", "magical_holster")]
             + [("worn_shortsword", 1, 0)] * 18 + [("seed_sungrass", 2, 15)])
save_variant("convert", [("magical_infusion", 1, 0), ("seed_sungrass", 2, 15), ("dart", 4, 0)])

# A farther rat survives a manual hit. The closer rat must not steal the next quick shot.
multiple = deepcopy(data)
mobs = multiple["dungeon"]["floors"][0]["mobs"]
next(m for m in mobs if m["kindId"] == "rat" and m["cell"] != 1041).update(cell=1075, hp=8)
write_slot("multiple", multiple)
