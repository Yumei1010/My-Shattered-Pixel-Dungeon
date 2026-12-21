"""Prepare isolated visual variants after exporting the two production fire-room saves."""
import json
from pathlib import Path

root = Path(__file__).resolve().parents[2] / "artifacts/p5"
dest = root / "P5-07-R2"
for case in ("burning", "extinguished", "fields", "corridor"):
    folder = dest / case
    folder.mkdir(parents=True, exist_ok=True)
    settings = dict(Language="zhs", SystemFont=True, MusicMuted=True, Zoom=2, Follow=4)
    (folder / "desktop.json").write_text(json.dumps(settings), encoding="utf-8")
    if case in ("burning", "extinguished"):
        assert (folder / "slot_1.json").exists(), "Run the managed fire wall fixture first"
        continue
    if case == "corridor":
        doc = json.loads((root / "P5-02-A-01/test-saves/slot_1.json").read_text(encoding="utf-8-sig"))
        floor = doc["dungeon"]["floors"][0]
        floor["items"] = [v for v in floor["items"] if v["cell"] not in (1039, 1045)]
    else:
        doc = json.loads((dest / "burning/slot_1.json").read_text(encoding="utf-8-sig"))
        floor = doc["dungeon"]["floors"][-1]
        assert floor["width"] == 35 and doc["dungeon"]["hero"]["cell"] == 1425
        for index, field in enumerate(("toxicGas", "paralyticGas", "corrosiveGas", "stenchGas", "confusionGas",
                                       "stormCloud", "smokeScreen", "blizzard", "inferno", "freezing",
                                       "electricity", "liquidFire")):
            cell = 1355 + index % 6 + (index // 6) * 35
            assert floor["visible"][cell]
            floor.setdefault(field, {})
            floor[field] = {**(floor[field] or {}), str(cell): 3}
    (folder / "slot_1.json").write_text(json.dumps(doc), encoding="utf-8")
