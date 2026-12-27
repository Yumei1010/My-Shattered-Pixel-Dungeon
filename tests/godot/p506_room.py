"""Build isolated variants from the P5-02 room. Never mutate the source save."""
from pathlib import Path
import json
import sys

root = Path(__file__).resolve().parents[2] / "artifacts/p5"
source = root / "P5-02-A-01/test-saves/slot_1.json"
cases = ("keys", "self", "stairs", "cancel", "danger", "occupied", "menu", "hold", "frontier", "gold", "jump", "rest-full", "rest-recover",
         "plant", "space", "grass", "pickup", "enter", "modal", "damage", "replay")
for case in (("godot/saves",) if "--interactive" in sys.argv else cases):
    data = json.loads(source.read_text(encoding="utf-8-sig"))
    dungeon = data["dungeon"]
    level = dungeon["floors"][0]
    start = level["entranceCell"]
    assert (start, dungeon["turnCount"], level["width"]) == (1037, 0, 33)
    target = start + {"frontier": 9, "danger": 6, "godot/saves": 3, "replay": 3}.get(case, 2)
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
    if case == "frontier":
        # 隔开远处的老鼠，避免遭遇敌人先中断行走。
        for offset in (-level["width"], 0, level["width"]):
            level["terrain"][start + 11 + offset] = 4
        assert any(i["cell"] == target - 1 and i["definitionId"] == "ration" for i in level["items"])
        assert level["visited"][target - 1] and not any(level["visited"][target:target + 2])
    if case == "jump":
        level["terrain"][start + 1] = 0
    if case == "gold":
        coin = next(i for i in level["items"] if i["cell"] == start + 2)
        coin.update(cell=start + 1, definitionId="gold", quantity=28)
    if case == "hold":
        # 视野内的敌人让每次长休只结算一步，便于检查回声和松键。
        next(m for m in level["mobs"] if m["kindId"] == "rat")["cell"] = start + 7
    if case == "rest-full":
        dungeon["hero"]["hungerLevel"] = 446
    if case == "rest-recover":
        dungeon["hero"].update(hp=19, hungerPartialRegen=0.61)
    if case == "damage":
        dungeon["hero"]["buffs"].append({"kindId": "poison", "remaining": 4.0})
    if case != "occupied":
        level["items"] = [i for i in level["items"] if i["cell"] != start + 2]
    dest = root / "P5-06" / case
    dest.mkdir(parents=True, exist_ok=True)
    (dest / "slot_1.json").write_text(json.dumps(data), encoding="utf-8")
    (dest / "desktop.json").write_text('{"Language":"zhs","Zoom":2,"Follow":4,"MusicMuted":true}', encoding="utf-8")
