"""Run the level-only trinket methods from the pinned upstream JVM build."""
from pathlib import Path
import hashlib
import os
import subprocess
import sys
import tempfile

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT / "tools/reference/generation"))
import replay

PROBE = """
import com.shatteredpixel.shatteredpixeldungeon.items.trinkets.*;
import java.lang.reflect.*;
import java.util.*;
public class TrinketProbe {
    public static void main(String[] args) throws Exception {
        // ShardOfOblivion requires an equipped hero and live trackers.
        List<String> results = new ArrayList<>();
        for (Class<?> type : new Class<?>[] {
            ChaoticCenser.class, CrackedSpyglass.class, DimensionalSundial.class,
            ExoticCrystals.class, EyeOfNewt.class, FerretTuft.class, MimicTooth.class,
            MossyClump.class, ParchmentScrap.class, PetrifiedSeed.class, RatSkull.class,
            SaltCube.class, ThirteenLeafClover.class, TrapMechanism.class,
            VialOfBlood.class, WondrousResin.class
        }) {
            for (Method method : type.getDeclaredMethods()) {
                if (!Modifier.isPublic(method.getModifiers()) || !Modifier.isStatic(method.getModifiers())
                    || !Arrays.equals(method.getParameterTypes(), new Class<?>[] {int.class})
                    || !(method.getReturnType() == float.class || method.getReturnType() == int.class)) continue;
                String line = type.getSimpleName() + "." + method.getName();
                for (int level = -1; level <= 3; level++) line += " " + method.invoke(null, level);
                results.add(line);
            }
        }
        Collections.sort(results);
        for (String line : results) System.out.println(line);
    }
}
"""


def sample(source: Path) -> str:
    cp, jars = replay.classpath(ROOT / "artifacts/map-probe")
    with tempfile.TemporaryDirectory() as directory:
        work = Path(directory)
        replay.replay(source, work, cp, jars, [], [])
        (work / "TrinketProbe.java").write_text(PROBE, encoding="utf-8")
        cp = "classes" + os.pathsep + cp
        subprocess.run(["javac", "-encoding", "UTF-8", "-cp", cp, "-d", "classes",
                        "TrinketProbe.java"], cwd=work, check=True)
        return subprocess.check_output(["java", "-cp", cp, "TrinketProbe"], cwd=work, text=True)


if __name__ == "__main__":
    output = sample(Path(sys.argv[1]).resolve())
    print(output, end="")
    digest = hashlib.sha256(output.encode("utf-8")).hexdigest()
    print(digest)
    if digest != "13e70af54a256c4a316c6a50ae1a3dc98995dc776fdf72c89cb14a1677e0e3fc":
        raise SystemExit("Trinket reference output differs from the reviewed v4.0.3 sample.")
