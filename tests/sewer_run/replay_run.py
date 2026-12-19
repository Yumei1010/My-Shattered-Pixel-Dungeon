"""P3-10. Run pinned, unmodified game logic with non-consuming observations."""
from pathlib import Path
import hashlib
import os
import subprocess
import sys
import tempfile
import zipfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path.insert(0, str(ROOT / "tools/reference/generation"))
import replay

SEEDS = (0, 1, 4, 11, 86, 301004, 431, 137, 2)
MAIN = "com.shatteredpixel.shatteredpixeldungeon.levels.RunProbe"


def instrument(path, marks):
    source = path.read_text(encoding="utf-8")
    for anchor, stage in marks.items():
        if source.count(anchor) != 1:
            raise ValueError(f"Expected one {anchor} in {path}")
        source = source.replace(anchor, anchor + f' RunProbe.mark("{stage}");')
    path.write_text(source, encoding="utf-8")


def run(work):
    cp, _ = replay.classpath(ROOT / "artifacts/map-probe")
    source = ROOT.parent / "shattered-pixel-dungeon"
    archive = work / "source.zip"
    subprocess.run(["git", "-C", source, "archive", "--format=zip", "-o", archive, replay.REV,
                    *(m + "/src/main/java" for m in ("core", "SPD-classes", "services"))], check=True)
    with zipfile.ZipFile(archive) as snapshot:
        snapshot.extractall(work)
    levels = work / "core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/levels"
    instrument(levels / "RegularLevel.java", {"ArrayList<Room> initRooms = initRooms();": "selection",
                                             "rooms = builder.build((ArrayList<Room>)initRooms.clone());": "attempts",
                                             "} while (rooms == null);": "layout"})
    instrument(levels / "Level.java", {"} while (!build());": "paint", "cleanWalls();\n\t\t\n\t\tcreateMobs();": "mobs",
                                       "\t\tcreateItems();": "next"})
    painter = levels / "painters/RegularPainter.java"
    anchor = "r.paint( level );"
    text = painter.read_text(encoding="utf-8")
    if text.count(anchor) != 1:
        raise ValueError("Missing room boundary")
    painter.write_text(text.replace(anchor, anchor + " " + MAIN + ".room(r);"), encoding="utf-8")
    sources = sorted(p.relative_to(work).as_posix() for p in work.rglob("*.java"))
    (work / "sources.txt").write_text("\n".join(sources), encoding="utf-8")
    subprocess.run(["javac", "-J-XX:TieredStopAtLevel=1", "-encoding", "UTF-8", "-cp", cp, "-d",
                    "classes", "@sources.txt", replay.HERE / "TileSheetChecks.java", HERE / "RunProbe.java"],
                   cwd=work, check=True)
    def probe(seeds, *args):
        data = subprocess.check_output(["java", *args, "-cp", "classes" + os.pathsep + cp, MAIN,
                                        *map(str, seeds)], cwd=work, timeout=120)
        return data.decode("ascii").replace("\r\n", "\n")
    full = probe(SEEDS)
    if full != probe(SEEDS):
        raise ValueError("Two JVM runs diverged")
    if "--scan" in sys.argv:
        found, selected = set(), set()
        for line in probe(range(512), "-Dscan=true").splitlines():
            seed, depth, feeling, rooms = line.split()
            found.update([feeling, *rooms.split(",")])
            if int(seed) in SEEDS:
                selected.update([feeling, *rooms.split(",")])
        if found != selected or len(found) != 77:
            raise ValueError(f"Coverage drift: {found - selected}, {len(found)}")
        print("512 seeds, 8 feelings and 69 room classes covered")
    return full


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as temp:
        output = run(Path(temp)).encode("ascii")
    target = ROOT / "artifacts/p310/jvm.txt"
    target.parent.mkdir(exist_ok=True, parents=True)
    target.write_bytes(output)
    print(target, hashlib.sha256(output).hexdigest())
