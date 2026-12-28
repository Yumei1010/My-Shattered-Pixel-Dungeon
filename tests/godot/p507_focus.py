"""Run P5-07 focus checks in isolated Godot processes and audit all intent requests."""
import argparse
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import tempfile

from p507_evidence import audit_requests

PROJECT = Path(__file__).resolve().parents[2]
P5 = PROJECT / "artifacts/p5"
EXPECTED = {"keys": ["StepOrAttack"], "hold": ["StepOrAttack"], "drag": [], "combo": ["RestStep"]}


def audit(raw, mode, case, *, code=0):
    marker = f"P507 FOCUS PASS {mode} {case}"
    passed_at = audit_requests(raw, marker, EXPECTED[case], code=code)
    cycles = []
    for i, line in enumerate(raw.splitlines()):
        if line.startswith("P507 focus cycle "):
            if i >= passed_at:
                raise ValueError(f"{case}: window transition after success: {line}")
            cycles.append(line)
    count = 0 if mode == "simulated" else (5 if case == "keys" else 1)
    if cycles != [f"P507 focus cycle {i + 1} {mode}" for i in range(count)]:
        raise ValueError(f"{case}: unexpected window transitions: {cycles}")


def audit_xev(raw):
    """X11 autorepeat emits a release/press pair with the same keycode, window and timestamp."""
    target = None
    pending = None
    repeats = 0
    for event in re.findall(r"^Key(?:Release|Press) event,.*(?:\n[ \t].*)*", raw, re.MULTILINE):
        window = re.search(r"synthetic NO, window (0x[0-9a-f]+),", event)
        stamp = re.search(r"\btime (\d+),", event)
        code = re.search(r"keycode (\d+) \(keysym 0x64, d\)", event)
        if not window or not stamp or not code:
            raise ValueError(f"Unexpected keyboard event: {event}")
        identity = (window[1], code[1])
        if target is not None and identity != target:
            raise ValueError("Key or receiving window changed")
        target = identity
        if event.startswith("KeyRelease"):
            if pending is not None:
                raise ValueError("Duplicate D release")
            pending = stamp[1]
        else:
            if pending != stamp[1]:
                raise ValueError("Unexpected D press outside a repeat pair")
            pending = None
            repeats += 1
    if pending is None:
        raise ValueError("No final D release in the other window")
    return repeats


def prepare(engine, mode, case, directory):
    output = directory / case
    output.mkdir()
    sample = "multi" if case == "combo" else "walk"
    source = P5 / "P5-07-R9/samples" / sample / "slot_1.json"
    if not source.is_file():
        raise FileNotFoundError(f"Export R9 samples first: {source}")
    shutil.copyfile(source, output / "slot_1.json")
    prefs = dict(Language="zhs", Zoom=2, Follow=4, MusicMuted=True, MovementSensitivity=0 if case == "keys" else 3)
    (output / "desktop.json").write_text(json.dumps(prefs), encoding="utf-8")
    command = [engine, "--path", str(PROJECT), "--resolution", "960x600", "--max-fps", "120",
               "--rendering-method", "gl_compatibility", "--audio-driver", "Dummy"]
    if mode == "simulated":
        command.append("--headless")
    command += ["--script", "res://tests/godot/p507_focus_smoke.gd", "--", mode, case]
    return command, output


def run(engine, mode, case, directory):
    command, output = prepare(engine, mode, case, directory)
    log = output / "godot.log"
    print(f"{mode} {case}: {log}", flush=True)
    # Set before launching the CLR so managed storage and Godot preferences see the same folder.
    with log.open("wb") as stream:
        subprocess.run(command, env=dict(os.environ, SPD_SAVE_DIR=str(output)), check=True,
                       stdout=stream, stderr=subprocess.STDOUT, timeout=240 if mode == "manual" else 90)
    audit(log.read_text(encoding="utf-8", errors="replace"), mode, case)
    print(f"P507 FOCUS VERIFIED {mode} {case}", flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--godot", required=True, help="Path to Godot .NET (console executable on Windows)")
    parser.add_argument("--mode", required=True, choices=["native", "manual", "simulated"])
    parser.add_argument("--case", choices=EXPECTED)
    parser.add_argument("--xev", type=Path, help="Keyboard events from the other X11 window during manual hold")
    args = parser.parse_args()
    if args.xev and (args.mode != "manual" or args.case not in (None, "hold")):
        parser.error("--xev requires manual hold")
    base = P5 / "P5-07-focus"
    base.mkdir(parents=True, exist_ok=True)
    folder = Path(tempfile.mkdtemp(prefix=args.mode + "-", dir=base))
    for scenario in ([args.case] if args.case else EXPECTED):
        run(args.godot, args.mode, scenario, folder)
    if args.xev:
        pairs = audit_xev(args.xev.read_text(encoding="utf-8"))
        print(f"P507 X11 verified {pairs} repeat pairs and one final D release")
