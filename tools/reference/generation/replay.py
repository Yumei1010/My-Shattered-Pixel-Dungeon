"""Replay the FAST-004 research cases against the pinned upstream Java tree."""
import argparse
import hashlib
import os
from pathlib import Path
import subprocess
import tempfile
import urllib.request
import zipfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
REV = "0fbf411d7e785c4cd99e2459d5361e2c534d65f6"
CASES = ("0", "1", "4", "11", "86")
SAMPLE = HERE / "sewer-depth3.txt"
ROLLS = HERE / "room-rolls.txt"
LAYOUTS = HERE / "layouts.txt"
REGIONAL = HERE / "regional-layouts.txt"
BASE_PAINT = HERE / "base-paint.txt"
REGIONAL_PAINT = HERE / "regional-paint.txt"
REGIONAL_ROOMS = HERE / "regional-rooms.txt"
TILE_SHEET = HERE / "tile-sheet.txt"
SEWER_BOSS = HERE / "sewer-boss.txt"
SIDE_ROOMS = HERE / "side-rooms.txt"
JARS = {
    "com/badlogicgames/gdx/gdx/1.14.2": "a835710bb135c2c687723b9474d5620f8158af90a96e07ce492f6169d7eee8cc",
    "com/badlogicgames/gdx/gdx-freetype/1.14.2": "b046fa59cae2527c18f0b308b317d5f1e85563a91832dfb69462a112b0156d11",
    "com/badlogicgames/gdx/gdx-jnigen-loader/2.5.2": "df81f23cfd6785c52d35e108eeaa3930f559d4d2770a6102e75ca7bfa6f9f27a",
    "com/badlogicgames/gdx-controllers/gdx-controllers-core/2.2.4": "04da67627b1a3646ef8f214c91d296742a7c05597dbc2167aaab09cbdcc77470",
    "org/json/json/20170516": "813f37e4820f1854e8a4eb4f80df94bf1b1f2ec6c3b72692f23ab9a556256af6",
}


def classpath(cache):
    cache.mkdir(parents=True, exist_ok=True)
    paths = []
    for coordinate, digest in JARS.items():
        _, name, version = coordinate.rsplit("/", 2)
        jar = cache / f"{name}-{version}.jar"
        if jar.exists():
            data = jar.read_bytes()
        else:
            url = f"https://repo.maven.apache.org/maven2/{coordinate}/{jar.name}"
            with urllib.request.urlopen(url, timeout=45) as response:
                data = response.read()
        if hashlib.sha256(data).hexdigest() != digest:
            raise SystemExit(f"SHA-256 mismatch: {jar}")
        if not jar.exists():
            jar.write_bytes(data)
        paths.append(str(jar))
    return os.pathsep.join(paths)


def compare(expected, actual, label):
    if expected == actual:
        return
    seed = "?"
    for line, (a, b) in enumerate(zip(expected.splitlines(), actual.splitlines()), 1):
        if a.startswith("seed "):
            seed = a[5:]
        if a != b:
            raise SystemExit(f"{label}: seed {seed}, line {line}: {a!r} != {b!r}")
    raise SystemExit(f"{label}: length or final newline mismatch")


def replay(source, work, cp, seeds):
    archive = work / "source.zip"
    modules = ["core", "SPD-classes", "services"]
    subprocess.run(["git", "-C", source, "archive", "--format=zip", "-o", archive, REV,
                    *(m + "/src/main/java" for m in modules)], check=True)
    with zipfile.ZipFile(archive) as snapshot:
        snapshot.extractall(work)
    sources = sorted(p.relative_to(work).as_posix() for p in work.rglob("*.java"))
    (work / "sources.txt").write_text("\n".join(sources), encoding="utf-8")
    subprocess.run(["javac", "-J-XX:TieredStopAtLevel=1", "-encoding", "UTF-8", "-cp", cp,
                    "-d", "classes", "@sources.txt", HERE / "SewerProbe.java",
                    HERE / "RoomChecks.java", HERE / "RegionalPaintChecks.java",
                    HERE / "TileSheetChecks.java", HERE / "SewerBossChecks.java", HERE / "SideRoomChecks.java"], cwd=work, check=True)
    side_cmd = ["java", "-cp", "classes" + os.pathsep + cp, "SideRoomChecks"]
    sides = subprocess.check_output(side_cmd, cwd=work, text=True, timeout=120)
    compare(sides, subprocess.check_output(side_cmd, cwd=work, text=True, timeout=120), "Side rooms replay")
    rolls = subprocess.check_output(["java", "-cp", "classes" + os.pathsep + cp, "RoomChecks"],
                                    cwd=work, text=True, timeout=30)
    cmd = ["java", "-cp", "classes" + os.pathsep + cp, "ProbeMain", *seeds]
    first = subprocess.check_output(cmd, cwd=work, text=True, timeout=120)
    compare(first, subprocess.check_output(cmd, cwd=work, text=True, timeout=120), "JVM replay")
    layout_cmd = ["java", "-DlayoutOnly=true", "-cp", "classes" + os.pathsep + cp,
                  "ProbeMain", *map(str, range(101))]
    layouts = subprocess.check_output(layout_cmd, cwd=work, text=True, timeout=120)
    compare(layouts, subprocess.check_output(layout_cmd, cwd=work, text=True, timeout=120), "Layout replay")
    cases = [f"{seed},{depth},{mode}" for depth in range(1, 5)
             for mode in ("normal", "large") for seed in (*range(16), 17, 22)]
    regional_cmd = ["java", "-DlayoutOnly=true", "-Dregional=true", "-cp",
                    "classes" + os.pathsep + cp, "ProbeMain", *cases]
    regional = subprocess.check_output(regional_cmd, cwd=work, text=True, timeout=120)
    compare(regional, subprocess.check_output(regional_cmd, cwd=work, text=True, timeout=120), "Regional replay")
    paint_cmd = ["java", "-DbasePaint=true", "-cp", "classes" + os.pathsep + cp,
                 "ProbeMain", *map(str, range(101))]
    painted = subprocess.check_output(paint_cmd, cwd=work, text=True, timeout=120)
    compare(painted, subprocess.check_output(paint_cmd, cwd=work, text=True, timeout=120), "Base paint replay")
    fields = ("seed ", "trapBudget ", "paintOrder ", "environmentFirst ", "map ", "edge ", "row ", "next ")
    base = "".join(line for line in painted.splitlines(keepends=True) if line.startswith(fields))
    reg_floor_cmd = ["java", "-cp", "classes" + os.pathsep + cp, "RegionalPaintChecks", "floors"]
    reg_floors = subprocess.check_output(reg_floor_cmd, cwd=work, text=True, timeout=180)
    compare(reg_floors, subprocess.check_output(reg_floor_cmd, cwd=work, text=True, timeout=180), "Regional paint replay")
    reg_room_cmd = ["java", "-cp", "classes" + os.pathsep + cp, "RegionalPaintChecks", "rooms"]
    reg_rooms = subprocess.check_output(reg_room_cmd, cwd=work, text=True, timeout=120)
    compare(reg_rooms, subprocess.check_output(reg_room_cmd, cwd=work, text=True, timeout=120), "Regional rooms replay")
    tile_cmd = ["java", "-cp", "classes" + os.pathsep + cp,
                "com.shatteredpixel.shatteredpixeldungeon.tiles.TileSheetChecks"]
    tile_sheet = subprocess.check_output(tile_cmd, cwd=work, text=True, timeout=120)
    compare(tile_sheet, subprocess.check_output(tile_cmd, cwd=work, text=True, timeout=120), "Tile sheet replay")
    boss_cmd = ["java", "-cp", "classes" + os.pathsep + cp, "SewerBossChecks"]
    sewer_boss = subprocess.check_output(boss_cmd, cwd=work, text=True, timeout=120)
    compare(sewer_boss, subprocess.check_output(boss_cmd, cwd=work, text=True, timeout=120), "Sewer boss replay")
    return rolls, first, layouts, regional, base, reg_floors, reg_rooms, tile_sheet, sewer_boss, sides


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", type=Path, default=ROOT.parent / "shattered-pixel-dungeon")
    parser.add_argument("--cache", type=Path, default=ROOT / "artifacts/map-probe")
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--generate", action="store_true")
    mode.add_argument("--survey", action="store_true")
    args = parser.parse_args()
    git = ["git", "-C", args.source, "rev-parse", "HEAD"]
    if subprocess.check_output(git, text=True).strip() != REV:
        raise SystemExit(f"Expected upstream HEAD {REV}")
    seeds = list(map(str, range(101))) if args.survey else CASES
    with tempfile.TemporaryDirectory() as tmp:
        rolls, result, layouts, regional, base, reg_floors, reg_rooms, tile_sheet, sewer_boss, sides = replay(
            args.source, Path(tmp), classpath(args.cache.resolve()), seeds)
    if args.generate:
        SIDE_ROOMS.write_bytes(sides.encode("ascii"))
        ROLLS.write_bytes(rolls.encode("ascii"))
        LAYOUTS.write_bytes(layouts.encode("ascii"))
        REGIONAL.write_bytes(regional.encode("ascii"))
        BASE_PAINT.write_bytes(base.encode("ascii"))
        REGIONAL_PAINT.write_bytes(reg_floors.encode("ascii"))
        REGIONAL_ROOMS.write_bytes(reg_rooms.encode("ascii"))
        TILE_SHEET.write_bytes(tile_sheet.encode("ascii"))
        SEWER_BOSS.write_bytes(sewer_boss.encode("ascii"))
    else:
        compare(SIDE_ROOMS.read_text(encoding="ascii"), sides, "Side rooms")
        compare(ROLLS.read_text(encoding="ascii"), rolls, "Room rolls")
        compare(LAYOUTS.read_text(encoding="ascii"), layouts, "Builder layouts")
        compare(REGIONAL.read_text(encoding="ascii"), regional, "Regional layouts")
        compare(BASE_PAINT.read_text(encoding="ascii"), base, "Base paint")
        compare(REGIONAL_PAINT.read_text(encoding="ascii"), reg_floors, "Regional paint")
        compare(REGIONAL_ROOMS.read_text(encoding="ascii"), reg_rooms, "Regional rooms")
        compare(TILE_SHEET.read_text(encoding="ascii"), tile_sheet, "Tile sheet")
        compare(SEWER_BOSS.read_text(encoding="ascii"), sewer_boss, "Sewer boss")
    print("Room, layout, base paint, regional paint, tile sheet and sewer boss checks passed (101 base + 76 regional + 41 rooms + 7 tiles + 32 boss + 128 decks + 33 room sizes + 132 side rooms + 32 mazes)")
    if args.survey:
        attempts = [int(s.split()[1]) for s in result.splitlines() if s.startswith("attempts ")]
        print(f"Retried {sum(n > 1 for n in attempts)}/{len(attempts)}, max {max(attempts)}")
    elif args.generate:
        SAMPLE.write_bytes(result.encode("ascii"))
    else:
        compare(SAMPLE.read_text(encoding="ascii"), result, "Research sample")
    print(f"JVM replay passed for {len(seeds)} seeds")


if __name__ == "__main__":
    main()
