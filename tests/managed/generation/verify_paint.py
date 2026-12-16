"""Derive P1-05 checkpoints from an isolated archive, preserving the P1-01 probes."""
from pathlib import Path
from tempfile import TemporaryDirectory
import os
import subprocess
import sys

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
sys.path.insert(0, str(ROOT / "tools/reference/generation"))
import replay

# Hash two bytes per cell in row-major order, including the outer border.
CHECK = """
    if (env) {
        probe.buildFlagMaps();
        probe.cleanWalls();
        var bytes = new byte[probe.length()*2];
        for (int i=0; i<probe.length(); i++){
            bytes[2*i] = (byte)((probe.passable[i]?1:0)|(probe.losBlocking[i]?2:0)
                |(probe.flamable[i]?4:0)|(probe.secret[i]?8:0)|(probe.solid[i]?16:0)
                |(probe.avoid[i]?32:0)|(probe.water[i]?64:0)|(probe.pit[i]?128:0));
            bytes[2*i+1] = (byte)((probe.openSpace[i]?1:0)|(probe.discoverable[i]?2:0));
        }
        try {
            var hash = java.security.MessageDigest.getInstance("SHA-256").digest(bytes);
            System.out.println("check " + label + " " + Random.Long() + " "
                + java.util.HexFormat.of().formatHex(hash) + Random.stages + Random.requests);
        } catch (Exception e) { throw new AssertionError(e); }
    }
"""
TRACE = """
    public static class Counting extends java.util.Random {
        int count;
        Counting(long seed) { super(seed); }
        protected int next(int bits) { count++; return super.next(bits); }
    }
    public static int count() { return ((Counting)generators.peek()).count; }
    public static String stages = "";
    public static void stage(int[] map) { stages += "," + java.util.Arrays.hashCode(map); }
    public static String requests = "";
    public static void request(String kind, int cell) { requests += " " + kind + "@" + cell + "@" + count(); }
"""


def main():
    cp, jars = replay.classpath(ROOT / "artifacts/map-probe")
    with TemporaryDirectory() as folder:
        work = Path(folder)
        replay.replay(ROOT.parent / "shattered-pixel-dungeon", work, cp, jars, [], [])
        cp = "classes" + os.pathsep + cp
        files = []

        def instrument(name, before, after):
            path, = work.rglob(name + ".java")
            src = path.read_text(encoding="utf8")
            if src.count(before) != 1:
                raise ValueError(name + ": ambiguous probe location " + before)
            path.write_text(src.replace(before, after), encoding="utf8")
            files.append(str(path))

        marker = "private static ArrayDeque<java.util.Random> generators;"
        instrument("Random", marker, marker + TRACE)
        instrument("Random", "new java.util.Random( scrambleSeed(seed) )", "new Counting( scrambleSeed(seed) )")
        for statement in ("r.paint( level );", "paintDoors( level, rooms );", "paintWater( level, rooms );",
                          "paintGrass( level, rooms );", "paintTraps( level, rooms );", "decorate( level, rooms );"):
            instrument("RegularPainter", statement, statement + " Random.stage(level.map);")
        instrument("RingRoom", "level.drop(level.findPrizeItem(), pos);",
                   'Random.request("RingPrize", pos); level.drop(level.findPrizeItem(), pos);')
        instrument("AquariumRoom", "level.mobs.add( piranha );",
                   'com.watabou.utils.Random.request("Piranha=" + piranha.getClass().getSimpleName(), piranha.pos); level.mobs.add( piranha );')
        instrument("GrassyGraveRoom", "level.drop(", 'int beforeRoll = Random.count(); level.drop(')
        instrument("GrassyGraveRoom", "Heap.Type.TOMB;", 'Heap.Type.TOMB; Random.request(i == index ? "TombPrize:" + (Random.count()-beforeRoll) : "TombGold=" + level.heaps.get(pos).peek().quantity(), pos);')
        instrument("SuspiciousChestRoom", "level.mobs.add(Mimic.spawnAt(center, i));",
                   'int beforeRoll = Random.count(); level.mobs.add(Mimic.spawnAt(center, i)); Random.request("Mimic:" + (Random.count()-beforeRoll), center);')
        instrument("StudyRoom", "level.drop(prize,", 'Random.request("StudyPrize", center.x + center.y * level.width()); level.drop(prize,')
        instrument("SuspiciousChestRoom", "level.drop(", 'Random.request("Chest", center); level.drop(')
        instrument("PlantsRoom", "private static Plant.Seed randomSeed()", """
            private static void request(Level level, Plant.Seed seed, int cell){
                Random.request("Plant=" + seed.getClass().getEnclosingClass().getSimpleName(), cell);
                level.plant(seed, cell);
            }
            private static Plant.Seed randomSeed()""")
        plants = Path(files[-1])
        plants.write_text(plants.read_text(encoding="utf8").replace(
            "level.plant( randomSeed()", "request(level, randomSeed()"), encoding="utf8")
        probe = work / "RegionalPaintChecks.java"
        src = (replay.HERE / probe.name).read_text(encoding="utf8")
        src = src.replace("Painter painter = probe.makePainter(env);", 'Random.requests = ""; Random.stages = ""; Painter painter = probe.makePainter(env);')
        probe.write_text(src.replace("emitLevel(probe, rooms, includeNext, includeContent);", CHECK), encoding="utf8")
        subprocess.run(["javac", "-encoding", "UTF-8", "-cp", cp, "-d", "classes", *dict.fromkeys(files), str(probe)],
                       cwd=work, check=True)
        fixture = HERE / "paint-checks.txt"
        baseline = None
        for run in (1, 2):
            out = subprocess.check_output(["java", "-cp", cp, "RegionalPaintChecks", "rooms"], cwd=work, encoding="ascii")
            checks = "".join(row[6:] + "\n" for row in out.splitlines() if row.startswith("check "))
            if not checks:
                raise ValueError("No JVM checkpoints")
            if baseline is None:
                baseline = checks if "--write" in sys.argv else fixture.read_text(encoding="ascii")
            if checks != baseline:
                for row, (want, got) in enumerate(zip(baseline.splitlines(), checks.splitlines()), 1):
                    if want != got:
                        raise SystemExit(f"Run {run}, row {row}: expected {want!r}, got {got!r}")
                raise SystemExit(f"Run {run}: painting checkpoint count differs")
            print(f"Run {run}: {len(checks.splitlines())} painting checkpoints")


        if "--write" in sys.argv:
            fixture.write_bytes(baseline.encode("ascii"))


if __name__ == "__main__":
    main()
