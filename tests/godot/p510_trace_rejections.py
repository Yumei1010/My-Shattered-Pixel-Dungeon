"""Exercise P5-10 audit failures using only temporary copies of the captured traces."""
from argparse import ArgumentParser
import json
from pathlib import Path
from shutil import copytree, ignore_patterns
from tempfile import TemporaryDirectory

from p510_interactions import bees, flames, jump, pickup
from p510_rejections import reject, replace
from p510_route import continuous, load
from p510_search import altar, remains, tutorial
from p510_secondary import cold, laboratory, later_run, spear, trickster


def verify(live, temp):
    for case in ("wood", "water-green", "bee-turn", "jump-land", "floor-gold", "ration", "items-zhs"):
        path = Path("extras") / case
        copytree(live / path, temp / path, ignore=ignore_patterns("home", "after"))
    for case in ("full-fresh", "origin-five", "natural-route", "sewers11"):
        path = Path(case) / "godot"
        copytree(live / path, temp / path, ignore=ignore_patterns("home", "after"))

    for case in ("stairs32", "stairs-green", "search", "heap-green", "altar", "altar-clear"):
        path = Path("isolation") / case
        copytree(live / path, temp / path, ignore=ignore_patterns("home", "after", "*.raw"))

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
    room = temp / "isolation"
    file = room / "stairs-green" / "godot" / "below" / "slot_1.json"
    changed = load(file)
    floor, = [floor for floor in changed["dungeon"]["floors"] if floor["depth"] == 2]
    floor["terrain"][147] = 5
    with replace(file, json.dumps(changed).encode()), reject("map stairs-green/below"):
        tutorial(room)

    file = room / "search" / "godot" / "input.tsv"
    with replace(file, file.read_bytes().replace(b"512,247", b"352,311")), reject("search inputs"):
        tutorial(room)

    file = room / "search" / "godot" / "final" / "slot_1.json"
    changed = load(file)
    changed["dungeon"]["hero"]["milestones"]["readPages"] = 67
    with replace(file, json.dumps(changed).encode()), reject("guide not read"):
        tutorial(room)

    file = room / "heap-green" / "godot" / "opened" / "slot_1.json"
    changed = load(file)
    changed["dungeon"]["hero"]["cell"] = 890
    with replace(file, json.dumps(changed).encode()), reject("hero heap-green/opened"):
        remains(room, "heap-green")

    file = room / "heap-green" / "godot" / "final" / "slot_1.json"
    changed = load(file)
    pack = changed["dungeon"]["hero"]["backpack"]
    stone, = [obj for obj in pack if obj["definitionId"] == "stone_of_deep_sleep"]
    pack.remove(stone)
    with replace(file, json.dumps(changed).encode()), reject("pickup heap-green"):
        remains(room, "heap-green")

    file = room / "altar-clear" / "godot" / "final" / "slot_1.json"
    changed = load(file)
    changed["run"]["simulationNow"] -= 1
    with replace(file, json.dumps(changed).encode()), reject("cost altar-clear/final"):
        altar(room)
    for case in ("cold-clear", "lab4-zero", "lab4-one", "lab4-four", "lab4-read", "spear-green",
                 "trick3", "trick-green", "trick-hide", "trick-last"):
        path = Path("secondary") / case
        copytree(live / path, temp / path, ignore=ignore_patterns("home", "after", "before", "*.raw"))
    secondary = temp / "secondary"
    for case, tag, check, reason, alter in (
        ("cold-clear", "through", cold, "cold field", lambda f: f["freezing"].update({"1051": 7})),
        ("lab4-read", "final", laboratory, "journal", lambda f: f["generation"].pop("laboratoryPage")),
        ("spear-green", "through", spear, "pickup order",
         lambda f: next(i for i in f["items"] if i["cell"] == 560).update(definitionId="throwing_spear")),
        ("trick-green", "final", trickster, "trickster retreat",
         lambda f: next(m for m in f["mobs"] if m["kindId"] == "gnoll_trickster").update(cell=1541)),
    ):
        file = secondary / case / "godot" / tag / "slot_1.json"
        changed = load(file)
        depth = changed["run"]["currentFloor"]["depth"]
        alter(next(f for f in changed["dungeon"]["floors"] if f["depth"] == depth))
        with replace(file, json.dumps(changed).encode()), reject(reason):
            check(secondary)

    folder = temp / "sewers11/godot"
    file = folder / "app.log"
    changed = file.read_bytes().replace(b"jump_confirmation_required", b"invalid_target")
    with replace(file, changed), reject("rejections"):
        later_run(temp)
    file = folder / "gate5/slot_1.json"
    changed = load(file)
    changed["run"]["runId"] = "00000000-0000-0000-0000-000000000001"
    with replace(file, json.dumps(changed).encode()), reject("changed run"):
        later_run(temp)
    file = folder / "final/slot_1.json"
    changed = load(file)
    changed["run"]["simulationNow"] -= 1
    with replace(file, json.dumps(changed).encode()), reject("final"):
        later_run(temp)
    print("P510 TRACE REJECTIONS PASS")


if __name__ == "__main__":
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("live", type=Path)
    args = parser.parse_args()
    with TemporaryDirectory() as tmp:
        verify(args.live, Path(tmp))
