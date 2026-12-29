"""Prepare P5-04's throw samples from a turn-zero P5-03 room."""
import json
from pathlib import Path


root = Path(__file__).resolve().parents[2] / "artifacts/p5"
slot = json.loads((root / "P5-03/test/slot_1.json").read_text(encoding="utf8"))
hero = slot["dungeon"]["hero"]
assert hero["cell"] == 1037 and slot["dungeon"]["turnCount"] == 0
rat = next(m for m in slot["dungeon"]["floors"][0]["mobs"] if m["cell"] == 1041 and m["kindId"] == "rat")
assert rat["aiStateId"] == "sleeping"
# Both actors start at time zero. Check the saved turn order before changing the room.
entries = slot["actors"]["entries"]
hero_entry, = (e for e in entries if e["actorId"] == hero["actorId"])
rat_entry, = (e for e in entries if e["actorId"] == rat["actorId"])
assert slot["run"]["currentActorId"] == hero["actorId"]
assert hero_entry["active"] and rat_entry["active"]
assert slot["run"]["simulationNow"] == hero_entry["time"] == rat_entry["time"] == 0
assert (hero_entry["priority"], rat_entry["priority"]) == (0, -20)
rat["hp"] = rat["maxHp"]
folder = root / "P5-04/aligned"
folder.mkdir(parents=True, exist_ok=True)
(folder / "slot_1.json").write_text(json.dumps(slot), encoding="utf8")
(folder / "desktop.json").write_text('{"Zoom":2,"Grid":1,"Follow":4,"MusicMuted":true}', encoding="utf8")
# A surviving rat moves into attack range on the same turn.
rat["cell"] = 1039
near = folder.parent / "near"
near.mkdir(parents=True, exist_ok=True)
(near / "slot_1.json").write_text(json.dumps(slot), encoding="utf8")
(near / "desktop.json").write_bytes((folder / "desktop.json").read_bytes())
