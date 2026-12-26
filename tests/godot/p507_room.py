"""Generate independent P5-07 slots from the turn-zero P5-02 room."""
import argparse
import json
from pathlib import Path

root = Path(__file__).resolve().parents[2] / "artifacts/p5"
base = (root / "P5-02-A-01/test-saves/slot_1.json").read_text(encoding="utf-8-sig")
parser = argparse.ArgumentParser()
parser.add_argument("--interactive", action="store_true", help="Reset the isolated Godot interactive slot")
args = parser.parse_args()
cases = ("chord", "repeat", "off", "focus", "blocked", "resume", "cancel", "pointer",
         "mapped", "stack", "tome", "stairs", "transition", "mimic", "ebony", "heap", "held", "stale", "threshold", "diagonal", "arrows", "roll")
for case in (("godot/saves",) if args.interactive else cases):
    data = json.loads(base)
    dungeon = data["dungeon"]
    floor = dungeon["floors"][0]
    origin = floor["entranceCell"]
    assert (origin, dungeon["turnCount"], floor["width"]) == (1037, 0, 33)
    floor["items"] = [i for i in floor["items"] if i["cell"] not in (origin + 2, origin + 8)]
    if case in ("diagonal", "arrows", "roll"):
        for y in range(4):
            for x in range(1, 7):
                floor["terrain"][origin - y * floor["width"] + x] = 1
    if case == "mapped":
        floor["mapped"][origin + 9:origin + 11] = [True, True]
    if case == "stack":
        floor["plants"].append({"kindId": "starflower", "cell": origin + 1})
        next(i for i in floor["items"] if i["definitionId"] == "potion_healing")["cell"] = origin + 1
    if case == "tome":
        hero = dungeon["hero"]
        template = next(i for i in hero["backpack"] if i["definitionId"] == "ration")
        hero["artifactIds"] = {"holy_tome": dungeon["nextItemId"]}
        hero["equippedArtifact1"] = dict(template, itemId=dungeon["nextItemId"], definitionId="holy_tome",
            quantity=1, identified=True, curCharges=3, maxCharges=3, cursedKnown=True, curChargeKnown=True, artifact={})
        dungeon["nextItemId"] += 1
    if case in ("mimic", "ebony"):
        floor["mobs"][0].update(kindId="mimic", cell=origin + 1, isHiddenMimic=True,
                                variant=6 if case == "ebony" else 0)
    if case == "mimic":
        floor["mobs"][1].update(kindId="golden_mimic", cell=origin + 2, isHiddenMimic=True)
        artifact = next(i for i in floor["items"] if i["definitionId"] == "sandals_of_nature")
        floor["items"].remove(artifact)
        for field in ("cell", "falling", "fellThroughPit"):
            artifact.pop(field)
        floor["mobs"][2].update(kindId="mimic", cell=origin + 3, isHiddenMimic=True, variant=5, lootItems=[artifact])
    if case == "heap":
        next(h for h in floor["heaps"] if h["kindId"] == "chest")["cell"] = origin + 1
    if case in ("stairs", "transition"):
        distance = 7 if case == "transition" else 3
        floor["terrain"][floor["exitCell"]] = 1
        floor["exitCell"] = origin + distance
        floor["terrain"][origin + distance] = 8
    dest = root / "P5-07" / case
    dest.mkdir(parents=True, exist_ok=True)
    (dest / "slot_1.json").write_text(json.dumps(data), encoding="utf-8")
    settings = dict(Language="zhs", Zoom=2, Follow=4, MusicMuted=True, MovementSensitivity=0 if case == "off" else 3)
    (dest / "desktop.json").write_text(json.dumps(settings), encoding="utf-8")
