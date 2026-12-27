"""Exercise P5-10 audit failures using only temporary copies of the captured traces."""
from argparse import ArgumentParser
import json
from pathlib import Path
from shutil import copytree, ignore_patterns
from tempfile import TemporaryDirectory

from p510_interactions import bees, flames, jump, pickup
from p510_rejections import reject, replace
from p510_route import continuous, load


def verify(live, temp):
    for case in ("wood", "water-green", "bee-turn", "jump-land", "floor-gold", "ration", "items-zhs"):
        path = Path("extras") / case
        copytree(live / path, temp / path, ignore=ignore_patterns("home", "after"))
    for case in ("full-fresh", "origin-five", "natural-route"):
        path = Path(case) / "godot"
        copytree(live / path, temp / path, ignore=ignore_patterns("home", "after"))

    def slot(path):
        return temp / "extras" / path / "slot_1.json"

    file = slot("wood/godot/step4")
    changed = load(file)
    changed["dungeon"]["floors"][0]["liquidFire"]["1038"] += 1
    with replace(file, json.dumps(changed).encode()), reject("fire wood/step4"):
        flames(temp)

    file = slot("water-green/godot/final")
    changed = load(file)
    meat, = [i for i in changed["dungeon"]["floors"][0]["items"] if i["cell"] == 1039]
    meat["definitionId"] = "mystery_meat"
    with replace(file, json.dumps(changed).encode()), reject("burnt loot final"):
        flames(temp)

    file = slot("bee-turn/godot/final")
    changed = load(file)
    rat, = [m for m in changed["dungeon"]["floors"][0]["mobs"] if m["cell"] == 1041]
    rat["targetCell"] = 1037
    with replace(file, json.dumps(changed).encode()), reject("aggro final rat"):
        bees(temp)

    file = slot("items-zhs/godot/after-eat")
    changed = load(file)
    changed["run"]["simulationNow"] = changed["dungeon"]["turnCount"]
    with replace(file, json.dumps(changed).encode()), reject("state items-zhs/after-eat"):
        pickup(temp)

    file = temp / "extras/jump-land/godot/app.log"
    log = file.read_bytes()
    for old, new in ((b"jump_confirmation_required;", b"invalid_target;"),
                     (b"jump_confirmation_required; BeforeRevision=3; AfterRevision=3.",
                      b"jump_confirmation_required; BeforeRevision=3; AfterRevision=4.")):
        with replace(file, log.replace(old, new, 1)), reject("mutation"):
            jump(temp)

    name = "natural-route"
    game = temp / name / "godot"
    file = game / "before/desktop.json"
    with replace(file, file.read_bytes() + b" "), reject("modified birth save"):
        continuous(temp, name)
    file = game / "input.tsv"
    with replace(file, file.read_bytes().replace(b"$prize", b"$craft")), reject("checkpoint order"):
        continuous(temp, name)
    file = game / "v-postfight/slot_1.json"
    for key in ("random", "actors", "hero"):
        changed = load(file)
        if key == "hero":
            changed["dungeon"]["hero"]["gold"] += 1
        else:
            changed[key] = {}
        with replace(file, json.dumps(changed).encode()), reject("changed world"):
            continuous(temp, name)
    print("P510 TRACE REJECTIONS PASS")


if __name__ == "__main__":
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("live", type=Path)
    args = parser.parse_args()
    with TemporaryDirectory() as tmp:
        verify(args.live, Path(tmp))
