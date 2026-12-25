"""Audit production commands, including rejected requests that do not advance the turn."""
import argparse
import gzip
import json
from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[2] / "artifacts/p5/P5-07"
IDENTITY = re.compile(r"RunId=([^;]+); RequestId=([^;]+);")
STEP, WALK, USE = "StepOrAttack", "WalkToCell", "UseArtifact"
EXPECTED = {
    "roll": [STEP] * 4, "diagonal": [STEP] * 5, "arrows": [STEP] * 5, "chord": [STEP], "repeat": [STEP] * 3, "off": [STEP], "held": [STEP] * 5,
    "blocked": [STEP, STEP], "focus": [], "cancel": [WALK], "pointer": [WALK], "threshold": [WALK] * 2,
    "resume": [WALK] * 7, "mapped": [WALK] * 5, "stale": [WALK] * 5,
    "stack": [], "heap": [], "mimic": [], "ebony": [],
    "stairs": [WALK] * 3 + ["DescendStairs"], "transition": [WALK] * 7 + ["DescendStairs"],
    "tome": [USE, USE], "reload": [USE],
}


def check_log(case, expected, folder):
    raw = (folder / f"p507_movement--{case}.log").read_text(encoding="utf-8-sig")
    lines = raw.splitlines()
    markers = [line for line in lines if line.startswith("P507 PASS ")]
    if markers != [f"P507 PASS {case}"] or "ERROR:" in raw or "Unhandled exception" in raw:
        raise ValueError(f"{case}: missing unique success marker or engine error")
    starts = [(i, line) for i, line in enumerate(lines) if "Dispatching SubmitHeroIntentCommand." in line]
    commands = [(i, line) for i, line in enumerate(lines) if "Completed SubmitHeroIntent:" in line]
    if len(starts) != len(expected) or len(commands) != len(expected):
        raise ValueError(f"{case}: expected {expected}, got dispatches {starts} and completions {commands}")
    seen = set()
    for index, ((start_at, start), (end_at, command), name) in enumerate(zip(starts, commands, expected)):
        status = "Rejected; ReasonCode=invalid_target" if case == "blocked" and index == 1 else "Accepted; ReasonCode=none"
        dispatch, completion = IDENTITY.search(start), IDENTITY.search(command)
        if (start_at >= end_at or not dispatch or not completion or dispatch.groups() != completion.groups()
                or dispatch[2] in seen or f"Intent={name}." not in start
                or f"Completed SubmitHeroIntent:{name}." not in command or f"Status={status};" not in command):
            raise ValueError(f"{case} #{index + 1}: {start} -> {command}")
        seen.add(dispatch[2])
    print(case, len(commands), *expected)


def check_pair():
    slot = json.loads((ROOT / "godot/saves/slot_1.json").read_text(encoding="utf-8-sig"))
    run, dungeon = slot["run"], slot["dungeon"]
    hero = dungeon["hero"]
    godot = (run["currentFloor"]["depth"], run["simulationNow"], hero["cell"] - 1037, hero["hp"])
    with gzip.open(ROOT / "steam/profile/AppData/Roaming/.shatteredpixel/Shattered Pixel Dungeon/game1/game.dat") as f:
        save = json.load(f)
    steam = (save["depth"], save["duration"], save["hero"]["pos"] - 259, save["hero"]["HP"])
    if godot != steam or godot != (1, 7, 7, 20) or dungeon["turnCount"] != 7:
        raise ValueError(f"Unexpected depth, duration, relative cell or HP: {godot}, {steam}")
    print("Steam", steam, "Godot", godot)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--paired", action="store_true", help="Also check both interactive saves")
    parser.add_argument("--logs", type=Path, default=ROOT, help="Directory containing the command logs")
    args = parser.parse_args()
    for variant, sequence in EXPECTED.items():
        check_log(variant, sequence, args.logs)
    if args.paired:
        check_pair()
    print("P507 EVIDENCE PASS")
