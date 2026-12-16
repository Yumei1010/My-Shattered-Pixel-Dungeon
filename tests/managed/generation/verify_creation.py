"""Compare two independent SPD JVM runs with the P1-03 creation and P1-04 layout fixtures."""
from hashlib import sha256
import os
from pathlib import Path
import subprocess
import sys
from tempfile import TemporaryDirectory

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
sys.path.insert(0, str(ROOT / "tools/reference/generation"))
import replay


def main(source: Path) -> None:
    cp, jars = replay.classpath(ROOT / "artifacts/map-probe")
    expected = (HERE / "creation.txt").read_text(encoding="ascii")
    with TemporaryDirectory() as folder:
        work = Path(folder)
        replay.replay(source.resolve(), work, cp, jars, [], [])
        cp = "classes" + os.pathsep + cp
        subprocess.run(["javac", "-cp", cp, "-d", "classes", str(HERE / "CreationProbe.java"), str(HERE / "LayoutProbe.java")],
                       cwd=work, check=True)
        for run in (1, 2):
            layout = subprocess.check_output(["java", "-cp", cp, "CreationProbe", "layout"], cwd=work, encoding="ascii")
            fixture = HERE / "planned-layouts.txt"
            if layout != fixture.read_text(encoding="ascii"):
                raise SystemExit(f"Run {run}: layout mismatch, got {sha256(layout.encode()).hexdigest()}")
            print(f"Layout {run}: {sha256(layout.encode()).hexdigest()}")
            actual = subprocess.check_output(["java", "-cp", cp, "CreationProbe"], cwd=work, encoding="ascii")
            if actual != expected:
                for row, (want, got) in enumerate(zip(expected.splitlines(), actual.splitlines()), 1):
                    if want != got:
                        raise SystemExit(f"Checkpoint {row}: expected {want!r}, got {got!r}")
                raise SystemExit("Unexpected creation checkpoint count or line ending.")
            print(f"Run {run}: {replay.REV} {sha256(actual.encode('ascii')).hexdigest()}")


if __name__ == "__main__":
    main(Path(sys.argv[1]) if len(sys.argv) > 1 else ROOT.parent / "shattered-pixel-dungeon")
