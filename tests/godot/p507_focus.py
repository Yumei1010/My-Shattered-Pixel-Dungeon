"""Run P5-07 focus checks in isolated Godot processes and audit all intent requests."""
import argparse
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import tempfile

PROJECT = Path(__file__).resolve().parents[2]
P5 = PROJECT / "artifacts/p5"
EXPECTED = {"keys": ["StepOrAttack"], "hold": ["StepOrAttack"], "drag": [], "combo": ["RestStep"]}


def audit(raw, mode, case):
    marker = f"P507 FOCUS PASS {mode} {case}"
    if raw.splitlines().count(marker) != 1 or "ERROR:" in raw or "Unhandled exception" in raw:
        raise ValueError(f"{case}: missing unique success marker or engine error")
    if mode != "simulated":
        cycles = [line for line in raw.splitlines() if line.startswith("P507 focus cycle ")]
        count = 5 if case == "keys" else 1
        if cycles != [f"P507 focus cycle {i + 1} {mode}" for i in range(count)]:
            raise ValueError(f"{case}: missing window transitions: {cycles}")
    lines = [line for line in raw.splitlines() if "Completed SubmitHeroIntent:" in line]
    if len(lines) != len(EXPECTED[case]):
        raise ValueError(f"{case}: unexpected completed requests: {lines}")
    for line, intent in zip(lines, EXPECTED[case]):
        if f"Completed SubmitHeroIntent:{intent}." not in line or "Status=Accepted; ReasonCode=none;" not in line:
            raise ValueError(f"{case}: unexpected result: {line}")
    starts = [line for line in raw.splitlines() if "Dispatching SubmitHeroIntentCommand. RunId=" in line]
    dispatched = re.findall(r"RequestId=([^;]+);", "\n".join(starts))
    completed = re.findall(r"Completed SubmitHeroIntent:.*?RequestId=([^;]+);", raw)
    if len(starts) != len(lines) or dispatched != completed or len(dispatched) != len(lines):
        raise ValueError(f"{case}: unpaired requests {dispatched} vs {completed}")


def run(engine, mode, case, directory):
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
    args = parser.parse_args()
    base = P5 / "P5-07-focus"
    base.mkdir(parents=True, exist_ok=True)
    folder = Path(tempfile.mkdtemp(prefix=args.mode + "-", dir=base))
    for scenario in ([args.case] if args.case else EXPECTED):
        run(args.godot, args.mode, scenario, folder)
