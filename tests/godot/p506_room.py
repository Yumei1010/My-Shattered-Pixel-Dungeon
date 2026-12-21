"""Build isolated variants from the P5-02 room. Never mutate the source save."""
from pathlib import Path
import json
import sys

root = Path(__file__).resolve().parents[2] / "artifacts/p5"
source = root / "P5-02-A-01/test-saves/slot_1.json"
cases = ("keys", "self", "stairs", "cancel", "danger", "occupied", "menu", "hold",
         "plant", "space", "grass", "pickup", "enter", "modal", "damage", "replay")
for case in (("godot/saves",) if "--interactive" in sys.argv else cases):
    data = json.loads(source.read_text(encoding="utf-8-sig"))
    dungeon = data["dungeon"]
    level = dungeon["floors"][0]
    start = level["entranceCell"]
    assert (start, dungeon["turnCount"], level["width"]) == (1037, 0, 33)
    target = start + {"danger": 6, "godot/saves": 3, "replay": 3}.get(case, 2)
    level["terrain"][level["exitCell"]] = 1
    level["exitCell"] = target
    level["terrain"][target] = 8
    if case in ("plant", "space", "grass", "pickup", "enter"):
        dungeon["hero"]["cell"] = start + 1
        if case in ("plant", "space"):
            level["plants"].append({"cell": start + 1, "kindId": "starflower"})
        elif case == "grass":
            level["terrain"][start + 1] = 30
        else:
            next(i for i in level["items"] if i["cell"] == start + 2)["cell"] = start + 1
    if case == "damage":
        dungeon["hero"]["buffs"].append({"kindId": "poison", "remaining": 4.0})
    if case != "occupied":
        level["items"] = [i for i in level["items"] if i["cell"] != start + 2]
    dest = root / "P5-06" / case
    dest.mkdir(parents=True, exist_ok=True)
    (dest / "slot_1.json").write_text(json.dumps(data), encoding="utf-8")
    (dest / "desktop.json").write_text('{"Language":"zhs","Zoom":2,"Follow":4,"MusicMuted":true}', encoding="utf-8")
