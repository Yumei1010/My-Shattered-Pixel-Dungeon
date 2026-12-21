"""Align P5-02's disposable room with the awake-time boundary of the P5-04 Steam recording."""
import json
from pathlib import Path


root = Path(__file__).resolve().parents[2] / "artifacts/p5"
slot = json.loads((root / "P5-03/test/slot_1.json").read_text(encoding="utf8"))
hero = slot["dungeon"]["hero"]
assert hero["cell"] == 1037 and slot["dungeon"]["turnCount"] == 0
rat = next(m for m in slot["dungeon"]["floors"][0]["mobs"] if m["cell"] == 1041 and m["kindId"] == "rat")
rat["hp"] = rat["maxHp"]
# Steam's sleeping rat and hero both start at time 0. Hero priority wins the tie.
entry = next(e for e in slot["actors"]["entries"] if e["actorId"] == rat["actorId"])
assert entry["time"] == 1 and rat["aiStateId"] == "sleeping"
entry["time"] = 0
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
