"""Build only committed sources. Keep both the exported game and replay evidence."""
import argparse
from hashlib import sha256
import os
from pathlib import Path
import shutil
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[3]
GODOT = Path("C:/Program Files/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64_console.exe")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path, help="New directory outside the export itself")
    parser.add_argument("--revision", default="HEAD")
    parser.add_argument("--godot", type=Path, default=GODOT)
    args = parser.parse_args()
    out = args.output.resolve()
    revision = subprocess.check_output(["git", "rev-parse", "--verify", "--end-of-options",
                                        args.revision + "^{commit}"], cwd=ROOT, text=True).strip()
    out.mkdir(parents=True)
    (out / ".gdignore").touch()
    (out / "revision.txt").write_text(revision + "\n", encoding="ascii")
    source, package = out / "source", out / "bin"
    source.mkdir()
    package.mkdir()
    archive = out / "source.tar"
    subprocess.run(["git", "archive", "-o", archive, revision], cwd=ROOT, check=True)
    subprocess.run(["tar", "-xf", archive, "-C", source], check=True)
    scripts = source / "tools/verify/fast_003"
    shutil.copyfile(scripts / "windows.cfg", source / "export_presets.cfg")

    def run(name, *cmd):
        print(name, *cmd, flush=True)
        with (out / f"{name}.log").open("xb") as log:
            result = subprocess.run(cmd, cwd=source, stdout=log, stderr=subprocess.STDOUT)
        data = (out / f"{name}.log").read_bytes()
        if result.returncode or b"ERROR:" in data or b"SCRIPT ERROR" in data:
            raise RuntimeError(f"{name} failed (exit={result.returncode}), see {out / (name + '.log')}")
        return data

    run("build", "dotnet", "build", "My-Shattered-Pixel-Dungeon.csproj")
    run("import", args.godot, "--headless", "--editor", "--import", "--quit")
    export = run("export", args.godot, "--headless", "--export-release", "FAST-003", package / "Sewer.exe")
    if b"savepack" not in export or any(p in export for p in
            (b"res://tests/", b"res://tools/", b"/dev/", b"SewerLab", b"SewerCase")):
        raise RuntimeError("Incomplete export or development content in export log")
    template = Path(os.environ["APPDATA"]) / "Godot/export_templates/4.7.2.stable.mono/windows_release_x86_64.exe"
    if sha256(template.read_bytes()).digest() != sha256((package / "Sewer.exe").read_bytes()).digest():
        raise RuntimeError("Executable differs from installed Release template")
    run("managed", "dotnet", "test", "tests/managed", "-c", "Release",
        "--filter", "P404_SameRunAtEveryInput|FAST003|B_DisabledProductionRun",
        "--logger", "trx;LogFileName=route.trx", "--results-directory", out)
    result = run("replay", sys.executable, "-u", scripts / "replay.py", package, out / "route.trx", out / "evidence")
    if b"FAST-003 ROUTES PASS" not in result:
        raise RuntimeError("Missing replay result")
    print(result.decode().strip())


if __name__ == "__main__":
    main()
