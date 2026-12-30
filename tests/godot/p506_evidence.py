"""Check the ordered production requests after running P5-06 in Debug."""
import argparse
import gzip
import json
from pathlib import Path

from p507_evidence import audit_output, paired_intents, summary_errors

ROOT = Path(__file__).resolve().parents[2] / "artifacts/p5/P5-06"
EXPECTED = {
    "frontier": ["WalkToCell"] * 10 + ["PickUp"],
    "jump": ["WalkToCell", "StepOrAttack", "StepOrAttack", "Jump"],
    "self": ["StepOrAttack", "RestStep"],
    "damage": ["WalkToCell"],
    "menu": ["StepOrAttack"],
    "resume": ["RestStep"],
    "stairs": ["WalkToCell", "WalkToCell", "DescendStairs", "AscendStairs"],
    "keys": ["SearchAround"],
    "cancel": ["WalkToCell", "WalkToCell", "DescendStairs"],
    "occupied": ["WalkToCell", "WalkToCell", "PickUp"],
    "danger": ["WalkToCell"] * 6,
    "hold": ["SearchAround", "RestStep", "RestStep"],
    "gold": ["WalkToCell", "PickUp", "RestStep"],
    "rest-full": ["RestStep"] * 4 + ["StepOrAttack"],
    "rest-recover": ["RestStep"] * 4 + ["StepOrAttack"],
    "modal": [],
    "plant": ["MoveToCell"],
    "space": ["MoveToCell"],
    "pickup": ["PickUp"],
    "enter": ["PickUp"],
    "grass": ["RestStep", "MoveToCell"],
    "replay": ["WalkToCell"] * 3 + ["DescendStairs"],
}


def check_log(case, text):
    marker = f"P506 PASS {case}"
    lines, passed_at = audit_output(text, marker)
    errors = summary_errors(text)
    if errors:
        raise ValueError(f"{case}: {errors[0]}")
    if any("SubmitHeroIntent" in line for line in lines[passed_at + 1:]):
        raise ValueError(f"{case}: intent after success")
    commands = paired_intents(text)
    actual = [kind for kind, *_ in commands]
    if actual != EXPECTED[case] or len({row[1] for row in commands}) > 1:
        raise ValueError(f"{case}: expected {EXPECTED[case]} in one run, got {commands}")
    for i, (_, _, _, status, reason, before, after) in enumerate(commands):
        prompt = case == "jump" and i < 3
        expected = ("Rejected", "jump_confirmation_required", 0) if prompt else ("Accepted", "none", 1)
        if (status, reason, int(after) - int(before)) != expected or (i and before != commands[i - 1][-1]):
            raise ValueError(f"{case}: unexpected result {commands[i]}")
    print(f"{case}: {len(commands)} verified", *actual)


def check_godot(path):
    slot = json.loads(path.read_text(encoding="utf-8-sig"))
    run, dungeon = slot["run"], slot["dungeon"]
    result = run["currentFloor"]["depth"], run["simulationNow"], dungeon["turnCount"], dungeon["hero"]["hp"]
    if result != (2, 3, 3, 20):
        raise ValueError(f"{path}: unexpected depth, time, turns or HP {result}")
    print(path, result)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--paired", action="store_true", help="Also require the two interactive saves")
    args = parser.parse_args()
    for case in EXPECTED:
        path = ROOT / f"check-p506_input--{case}.log"
        check_log(case, path.read_text(encoding="utf-8-sig"))
    check_godot(ROOT / "replay/slot_1.json")
    if args.paired:
        check_godot(ROOT / "godot/saves/slot_1.json")
        with gzip.open(ROOT / "steam/profile/AppData/Roaming/.shatteredpixel/Shattered Pixel Dungeon/game1/game.dat") as f:
            steam = json.load(f)
        observed = steam["depth"], steam["duration"], steam["hero"]["HP"]
        if observed != (2, 3, 20):
            raise ValueError(f"Steam: unexpected depth, duration or HP {observed}")
        print("Steam", observed)
    print("P506 EVIDENCE PASS")
