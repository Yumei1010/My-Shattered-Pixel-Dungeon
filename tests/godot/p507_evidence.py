"""Audit production commands, including rejected requests that do not advance the turn."""
import argparse
import gzip
import json
from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[2] / "artifacts/p5/P5-07"
IDENTITY = r"RunId=([^;]+); RequestId=([^;]+); "
DISPATCH = re.compile(r"Dispatching SubmitHeroIntentCommand\. " + IDENTITY + r"Intent=(\w+)\.")
COMPLETE = re.compile(r"Completed SubmitHeroIntent:(\w+)\. " + IDENTITY + r"Status=(\w+); ReasonCode=(\w+);")
PASS = re.compile(r"^P507 (?:\w+ )*PASS\b")
STEP, WALK, USE = "StepOrAttack", "WalkToCell", "UseArtifact"
EXPECTED = {
    "roll": [STEP] * 4, "diagonal": [STEP] * 5, "arrows": [STEP] * 5, "chord": [STEP], "repeat": [STEP] * 3, "off": [STEP], "held": [STEP] * 5,
    "blocked": [STEP, STEP], "focus": [], "cancel": [WALK], "pointer": [WALK], "threshold": [WALK] * 2,
    "resume": [WALK] * 7, "mapped": [WALK] * 5, "stale": [WALK] * 5,
    "stack": [], "heap": [], "mimic": [], "ebony": [],
    "stairs": [WALK] * 3 + ["DescendStairs"], "transition": [WALK] * 7 + ["DescendStairs"],
    "tome": [USE, USE], "reload": [USE],
}


def audit_requests(raw, marker, expected, *, rejected_index=None):
    """Check one run; another dispatch may occur while the previous result is being published."""
    lines = raw.splitlines()
    markers = [(i, line) for i, line in enumerate(lines) if PASS.match(line)]
    if len(markers) != 1 or markers[0][1] != marker:
        raise ValueError(f"{marker}: expected one success marker, got {markers}")
    audit_sequence(raw, marker, expected, markers[0][0], rejected_index=rejected_index)


def audit_sequence(raw, marker, expected, finish_at, *, rejected_index=None, run_id=None):
    """Validate intents before a smoke marker or the interactive save commit."""
    lines = raw.splitlines()
    for error in ("ERROR:", "Unhandled exception", "Faulted SubmitHeroIntent:",
                  "Notification subscriber failed after result dispatch began for SubmitHeroIntent:"):
        if error in raw:
            raise ValueError(f"{marker}: {error}")
    starts = [(i, line) for i, line in enumerate(lines) if "Dispatching SubmitHeroIntentCommand" in line]
    ends = [(i, line) for i, line in enumerate(lines) if "Completed SubmitHeroIntent:" in line]
    if len(starts) != len(expected) or len(ends) != len(expected):
        raise ValueError(f"{marker}: expected {expected}, got dispatches {starts} and completions {ends}")
    seen = set()
    for index, ((start_at, start), (end_at, end), intent) in enumerate(zip(starts, ends, expected)):
        dispatch, result = DISPATCH.search(start), COMPLETE.search(end)
        status = ("Rejected", "invalid_target") if index == rejected_index else ("Accepted", "none")
        if (not dispatch or not result or not start_at < end_at < finish_at
                or not dispatch[1].strip() or not dispatch[2].strip()
                or run_id not in (None, dispatch[1]) or dispatch[2] in seen or dispatch[3] != intent
                or result.groups() != (intent, dispatch[1], dispatch[2], *status)):
            raise ValueError(f"{marker} #{index + 1}: {start} -> {end}")
        run_id = dispatch[1]
        seen.add(dispatch[2])


def check_log(case, expected, folder):
    raw = (folder / f"p507_movement--{case}.log").read_text(encoding="utf-8-sig")
    audit_requests(raw, f"P507 PASS {case}", expected, rejected_index=1 if case == "blocked" else None)
    print(case, len(expected), *expected)


def check_interrupts(folder):
    expected = {"walk": [WALK] * 3, "hold": [STEP], "magic": ["ZapWand"]}
    for case in ("focus", "drag", "menu", "skip", "save", "overlap"):
        expected[case] = ["RestStep"]
    for case, intents in expected.items():
        raw = (folder / f"interrupt-{case}.log").read_text(encoding="utf-8-sig")
        audit_requests(raw, f"P507 INTERRUPT PASS {case}", intents)
        print(case, len(intents), *intents)


def check_pair(folder):
    slot = json.loads((folder / "godot/saves/slot_1.json").read_text(encoding="utf-8-sig"))
    run, dungeon = slot["run"], slot["dungeon"]
    hero = dungeon["hero"]
    godot = (run["currentFloor"]["depth"], run["simulationNow"], hero["cell"] - 1037, hero["hp"])
    with gzip.open(folder / "steam/profile/AppData/Roaming/.shatteredpixel/Shattered Pixel Dungeon/game1/game.dat") as f:
        save = json.load(f)
    steam = (save["depth"], save["duration"], save["hero"]["pos"] - 259, save["hero"]["HP"])
    if godot != steam or godot != (1, 7, 7, 20) or dungeon["turnCount"] != 7:
        raise ValueError(f"Unexpected depth, duration, relative cell or HP: {godot}, {steam}")
    print("Steam", steam, "Godot", godot)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--paired", action="store_true", help="Also check both interactive saves")
    parser.add_argument("--logs", type=Path, default=ROOT, help="Evidence root containing logs and, with --paired, both saves")
    parser.add_argument("--interrupt-logs", type=Path, help="Also audit all nine graphical interrupt logs")
    args = parser.parse_args()
    for variant, sequence in EXPECTED.items():
        check_log(variant, sequence, args.logs)
    if args.interrupt_logs:
        check_interrupts(args.interrupt_logs)
    if args.paired:
        check_pair(args.logs)
    print("P507 EVIDENCE PASS")


if __name__ == "__main__":
    main()
