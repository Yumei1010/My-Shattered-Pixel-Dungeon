"""Serial Godot 4.8 lifetime checks after exporting R9 fixtures (docs/development.md).

Run in a disposable checkout with a window manager for combo:
bash tools/cloud/dev.sh run python3 -B tests/godot/p507_lifetime.py --rounds 3
Use --case save --rounds 30 for headless reloads. Leave R9/check-save unused.
For shutdown diagnostics add --verbose and inspect the combined log between
"Disposing tracked instances" and "Finished disposing tracked instances".
"""
import argparse
import os
from pathlib import Path
import re
import subprocess
import tempfile

from p507_focus import P5, PROJECT, audit, prepare

R9 = P5 / "P5-07-R9"
MARKERS = {
    "save": "P507 INTERRUPT PASS save",
    "combo": "P507 FOCUS PASS native combo",
    "android_touch": "PASS android touch:",
    "dungeon_view_session": "DUNGEON VIEW SESSION SMOKE PASS:",
}
FAILURE = re.compile(
    r"\b(?:ERROR|FATAL|CRITICAL)\b|Unhandled exception|\w+Exception:|Handle is not initialized"
    r"|!rc_owner|\bleak(?:ed|s|ing)?\b|still in use at exit|crash_handler|signal \d+",
    re.IGNORECASE,
)


def check(raw, case, code):
    lines = raw.splitlines()
    first = next((f"{i}: {line}" for i, line in enumerate(lines, 1) if FAILURE.search(line)), None)
    if code != 0 or first:
        raise ValueError(f"exit={code}, first error={first}")
    markers = [line for line in lines if re.search(r"\bPASS\b", line)]
    expected = MARKERS[case]
    pattern = re.escape(expected) + (r" .+" if expected.endswith(":") else "")
    if len(markers) != 1 or not re.fullmatch(pattern, markers[0]):
        raise ValueError(f"exit={code}, expected one {expected}, got {markers}")
    if case == "combo":
        audit(raw, "native", case)


def run(engine, case, folder, *, verbose=False):
    command = [engine, "--headless", "--path", str(PROJECT), "--audio-driver", "Dummy"]
    if case == "combo":
        base = P5 / "P5-07-focus"
        base.mkdir(exist_ok=True)
        native = Path(tempfile.mkdtemp(prefix="native-", dir=base))
        command, slot = prepare(engine, "native", case, native)
    elif case == "save":
        slot = R9 / "check-save"
        # The GDScript fixture writes to a fixed directory. Never consume a previous run.
        slot.mkdir()
        command += ["--resolution", "960x600", "--max-fps", "120", "--rendering-method",
                    "gl_compatibility", "--quit-after", "2600", "--script",
                    "res://tests/godot/p507_interrupt_smoke.gd", "--", "--save"]
    else:
        slot = PROJECT / "artifacts" / ("android-touch" if case == "android_touch" else "smoke-saves-view-session")
        command += ["--script", f"res://tests/godot/{case}_smoke.gd"]
    if verbose:
        command.insert(1, "--verbose")
    log = folder / "godot.log"
    try:
        with log.open("wb") as stream:
            result = subprocess.run(command, cwd=PROJECT, env=dict(os.environ, SPD_SAVE_DIR=str(slot)),
                                    stdout=stream, stderr=subprocess.STDOUT, timeout=120)
    except subprocess.TimeoutExpired:
        (folder / "exit.txt").write_text("timeout\n", encoding="ascii")
        raise
    finally:
        if case == "save":
            slot.rename(folder / "save")
        elif case == "combo":
            native.rename(folder / "native")
    (folder / "exit.txt").write_text(f"{result.returncode}\n", encoding="ascii")
    check(log.read_text(encoding="utf-8", errors="replace"), case, result.returncode)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--godot", default=os.environ.get("GODOT"))
    parser.add_argument("--case", choices=MARKERS)
    parser.add_argument("--rounds", type=int, default=1)
    parser.add_argument("--verbose", action="store_true", help="Include Godot shutdown diagnostics")
    args = parser.parse_args()
    if not args.godot or args.rounds < 1:
        parser.error("Supply Godot and a positive round count")
    cases = [args.case] if args.case else MARKERS
    if {"save", "combo"}.intersection(cases) and not (R9 / "samples/multi/slot_1.json").is_file():
        parser.error("Export R9 samples first")
    if "save" in cases and (R9 / "check-save").exists():
        parser.error(f"Preserve or move the existing test directory before running: {R9 / 'check-save'}")
    P5.mkdir(parents=True, exist_ok=True)
    root = Path(tempfile.mkdtemp(prefix="lifetime-", dir=P5))
    failed = 0
    for index in range(1, args.rounds + 1):
        for case in cases:
            folder = root / f"{index:02}-{case}"
            folder.mkdir()
            try:
                run(args.godot, case, folder, verbose=args.verbose)
            except (ValueError, subprocess.TimeoutExpired) as exc:
                print(f"FAIL {folder}: {exc}", flush=True)
                failed += 1
            else:
                print(f"OK {folder} exit=0", flush=True)
    print(f"{failed} failed out of {len(cases) * args.rounds}")
    return int(failed != 0)


if __name__ == "__main__":
    raise SystemExit(main())
