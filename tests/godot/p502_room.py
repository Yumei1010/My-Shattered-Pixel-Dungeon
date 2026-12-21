"""Prepare an isolated P5-02 pointer route from p502_canvas_smoke's turn-zero slot."""
import json
from pathlib import Path


def prepare(source: Path, output: Path) -> None:
    if source.resolve().parent == output.resolve():
        raise ValueError("Use the original turn-zero slot as input, not an already prepared room.")
    data = json.loads(source.read_text(encoding="utf-8-sig"))
    dungeon = data["dungeon"]
    floor = dungeon["floors"][0]
    start, width = floor["entranceCell"], floor["width"]
    assert (dungeon["turnCount"], dungeon["hero"]["cell"], start, width) == (0, 1037, 1037, 33)
    assert not any(i["cell"] in (start + 2, start + 8) for i in floor["items"]), "Occupied test cell"
    # A straight sightline, matching the Steam test room relative to the entrance.
    for dy in range(-2, 3):
        for dx in range(-2, 17):
            cell = start + dy * width + dx
            floor["terrain"][cell] = 4 if abs(dy) == 2 or dx in (-2, 16) else 1
            floor["visible"][cell] = floor["visited"][cell] = dx <= 8
    floor["terrain"][start] = 7
    floor["terrain"][start - 1] = 5
    food = next(i for i in floor["items"] if i["definitionId"] == "ration")
    food["cell"] = start + 2
    floor["items"].append(dict(food, itemId=dungeon["nextItemId"], cell=start + 8))
    dungeon["nextItemId"] += 1
    next(i for i in floor["items"] if i["definitionId"] == "guidebook")["cell"] = start + 15
    rat = next(m for m in floor["mobs"] if m["kindId"] == "rat")
    rat["cell"] = start + 13
    output.mkdir(parents=True, exist_ok=True)
    (output / "slot_1.json").write_text(json.dumps(data), encoding="utf-8")
    potion = next(i for i in floor["items"] if i["definitionId"] == "potion_healing")
    original = potion["cell"]
    potion["cell"] = start + 2
    (output / "auto.json").write_text(json.dumps(data), encoding="utf-8")
    potion["cell"] = start + 8
    (output / "stack.json").write_text(json.dumps(data), encoding="utf-8")
    potion["cell"] = original
    dungeon["hero"]["hp"] -= 4
    (output / "wounded.json").write_text(json.dumps(data), encoding="utf-8")
    (output / "desktop.json").write_text('{"Zoom":2,"Grid":1,"Follow":4}', encoding="utf-8")


if __name__ == "__main__":
    root = Path(__file__).resolve().parents[2] / "artifacts"
    prepare(root / "smoke-saves/slot_1.json", root / "p5/P5-02-A-01/test-saves")
