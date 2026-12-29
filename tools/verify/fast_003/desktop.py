"""Run the source project's desktop routes in isolated Godot processes, or recheck evidence."""
import argparse
import os
from pathlib import Path
import subprocess

from desktop_audit import ROOT, ROUTES, audit, references, require


def run(godot, folder, route, window):
    folder.mkdir()
    (folder / ".fast003").touch()
    env = {k: v for k, v in os.environ.items() if not k.upper().startswith(("SPD_", "GODOT_"))}
    env.update(FAST003_DIR=str(folder), SPD_SAVE_DIR=str(folder / "saves"))
    cmd = [godot, "--windowed" if window else "--headless", "--path", ".", "--resolution", "960x600",
           "--audio-driver", "Dummy", "--max-fps", "120", "--quit-after", "62000",
           "--script", "res://tests/godot/fast003_desktop.gd", "--", route]
    start = 1
    slot = folder / "saves/slot_1.json"
    for stop in ROUTES[route][1]:
        if start > 1:
            require(slot.read_bytes() == (folder / f"saved-{start - 1}.json").read_bytes(),
                    f"{route}: checkpoint changed before restart")
        log = folder / f"{start}.log"
        with log.open("xb") as stream:
            result = subprocess.run([*cmd, str(start), str(stop)], cwd=ROOT, env=env, stdout=stream,
                                    stderr=subprocess.STDOUT, timeout=600)
        log.with_suffix(".exit").write_text(str(result.returncode) + "\n", encoding="ascii")
        require(result.returncode == 0, f"{log}: exited with {result.returncode}")
        target = folder / ("restart-1.json" if route == "death" else f"saved-{stop}.json")
        target.write_bytes(slot.read_bytes())
        start = stop + 1


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("trx", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--only", nargs="+", choices=ROUTES)
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--audit", action="store_true", help="Read existing logs and snapshots only")
    mode.add_argument("--window", action="store_true", help="Use a graphical display instead of headless")
    parser.add_argument("--godot", default=os.environ.get("GODOT", "godot"))
    args = parser.parse_args()
    refs, traces = references(args.trx)
    output = args.output.resolve()
    routes = args.only or list(ROUTES)
    require(len(routes) == len(set(routes)), "Duplicate route")
    if not args.audit:
        output.mkdir(parents=True)
        (output / ".gdignore").touch()
    runs, requests, commands = set(), set(), 0
    for route in routes:
        folder = output / route
        if not args.audit:
            run(args.godot, folder, route, args.window)
        commands += audit(folder, route, refs, traces, runs, requests)
        print(f"FAST003 VERIFIED {route}", flush=True)
    print(f"FAST003 DESKTOP AUDIT PASS {len(routes)} routes, {len(runs)} runs, {commands} commands")


if __name__ == "__main__":
    main()
