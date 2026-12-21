"""Produce a disposable warrior slot from p502_canvas_smoke.gd's turn-zero save."""
import json
from pathlib import Path

root = Path(__file__).resolve().parents[2] / "artifacts"
data = json.loads((root / "smoke-saves/slot_1.json").read_text(encoding="utf-8-sig"))
dungeon = data["dungeon"]
hero = dungeon["hero"]
armor = hero["equippedArmor"]
assert dungeon["turnCount"] == 0 and armor["seal"]["itemId"] == 14 and len(hero["backpack"]) == 3
hero["level"] = 7
hero["warrior"]["replacements"] = {"HeartyMeal": "backup_barrier"}
hero["warrior"]["ranks"] = {"IronWill": 1}
armor["glyph"] = {"id": "glyph_swiftness", "grade": 0}
for cursed in (False, True):
    item_id = dungeon["nextItemId"]
    hero["backpack"].append(dict(armor, itemId=item_id, seal=None, cursed=cursed,
                                 glyph={"id": "glyph_flow", "grade": 1}))
    dungeon["nextItemId"] += 1

output = root / "p5/P5-03-hero"
output.mkdir(parents=True, exist_ok=True)
(output / "slot_1.json").write_text(json.dumps(data), encoding="utf-8")
(output / "desktop.json").write_text('{"Zoom":2,"Grid":1,"Follow":4}', encoding="utf-8")
