"""Check the ordered production requests after running P5-06 in Debug."""
import argparse
import gzip
import json
from pathlib import Path
import re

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
    if f"P506 PASS {case}" not in text or "ERROR:" in text:
        raise ValueError(f"{case}: missing success or engine error")
    commands = [line for line in text.splitlines() if "Completed SubmitHeroIntent:" in line]
    actual = [line.split("Completed SubmitHeroIntent:")[1].split(".")[0] for line in commands]
    requests = re.findall(r"RequestId=([^;]+); Status=", "\n".join(commands))
    if actual != EXPECTED[case] or len(set(requests)) != len(commands):
        raise ValueError(f"{case}: expected {EXPECTED[case]}, got {commands}")
    for i, line in enumerate(commands):
        prompt = case == "jump" and i < 3
        status = "Rejected; ReasonCode=jump_confirmation_required" if prompt else "Accepted; ReasonCode=none"
        match = re.search(r"BeforeRevision=(\d+); AfterRevision=(\d+)", line)
        if f"Status={status};" not in line or not match or int(match[2]) - int(match[1]) != int(not prompt):
            raise ValueError(f"{case}: unexpected result {line}")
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
