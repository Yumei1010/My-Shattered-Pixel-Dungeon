"""Exercise the desktop inventory against isolated P5-03 slots, auditing even zero-turn commands."""
import argparse
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
from uuid import UUID

from p507_evidence import audit_sequence

PROJECT = Path(__file__).resolve().parents[2]
P5 = PROJECT / "artifacts/p5"
THROW = ["ThrowItem"]
AIM = {
    "plain": THROW, "tab": THROW, "tab-bag": THROW, "quick": THROW, "same": THROW,
    "angle": THROW, "angle-bag": THROW, "blocked": THROW, "death": THROW,
    "middle": THROW, "right": [], "alt": [], "escape": [], "empty": [], "primary": THROW,
}


def fixture(case):
    name = "multiple" if case in ("plain", "tab", "tab-bag", "angle", "angle-bag", "blocked", "death") else "test"
    source = P5 / "P5-03" / name / "slot_1.json"
    if not source.is_file():
        raise FileNotFoundError(f"Run p502_room.py and p503_items.py first: {source}")
    data = json.loads(source.read_text(encoding="utf-8-sig"))
    mobs = data["dungeon"]["floors"][0]["mobs"]
    if case in ("angle", "angle-bag"):
        next(m for m in mobs if m["actorId"] == 1)["cell"] = 1039
    if case == "blocked":
        next(m for m in mobs if m["actorId"] == 3)["cell"] = 1042
    return data


def run(engine, output, case, script, expected):
    folder = output / case
    slot = folder / "saves"
    slot.mkdir(parents=True)
    before = fixture(case)
    (folder / "before.json").write_text(json.dumps(before), encoding="utf-8")
    shutil.copyfile(folder / "before.json", slot / "slot_1.json")
    prefs = dict(Language="zhs", Zoom=2, Grid=1, Follow=4, MusicMuted=True)
    (slot / "desktop.json").write_text(json.dumps(prefs), encoding="utf-8")
    command = [engine, "--path", str(PROJECT), "--resolution", "960x600", "--max-fps", "120",
               "--rendering-method", "gl_compatibility", "--audio-driver", "Dummy", "--quit-after", "6000",
               "--script", f"res://tests/godot/p508_{script}_smoke.gd", "--", case]
    log = folder / "godot.log"
    print(f"{case} {log}", flush=True)
    with log.open("wb") as stream:
        subprocess.run(command, env=dict(os.environ, SPD_SAVE_DIR=str(slot)), check=True,
                       stdout=stream, stderr=subprocess.STDOUT, timeout=110)
    raw = log.read_text(encoding="utf-8", errors="replace")
    marker = "P508 PASS " + case
    marks = [i for i, line in enumerate(raw.splitlines()) if line == marker]
    if len(marks) != 1:
        raise ValueError(f"{case} missing or duplicate success marker")
    audit_sequence(raw, marker, expected, marks[0], run_id=UUID(before["run"]["runId"]).hex)
    print(f"P508 VERIFIED {case}", flush=True)


if __name__ == "__main__":
    scenarios = {case: ("aim", actions) for case, actions in AIM.items()}
    parser = argparse.ArgumentParser()
    parser.add_argument("--godot", required=True, help="Path to the Godot .NET console executable")
    parser.add_argument("--case", choices=scenarios, action="append")
    args = parser.parse_args()
    base = P5 / "P5-08"
    base.mkdir(parents=True, exist_ok=True)
    out = Path(tempfile.mkdtemp(prefix="desktop-", dir=base))
    for scenario in args.case or scenarios:
        run(args.godot, out, scenario, *scenarios[scenario])
