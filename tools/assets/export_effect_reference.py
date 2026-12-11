"""Execute original particle reset/update methods in a minimal fixed-input JVM host."""
import argparse
import hashlib
import json
from pathlib import Path
import subprocess

ROOT = Path(__file__).resolve().parents[2]
COMMIT = "0fbf411d7e785c4cd99e2459d5361e2c534d65f6"
BASE = "core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/"
SPD = "SPD-classes/src/main/java/com/watabou/"
STUBS = {
"com/watabou/noosa/Game.java": "package com.watabou.noosa; public class Game {public static float elapsed=1f/60;}",
"com/watabou/utils/Random.java": "package com.watabou.utils; public class Random {public static float Float(){return .5f;} public static float Float(float a){return a*.5f;} public static float Float(float a,float b){return a+(b-a)*.5f;} public static int Int(int n){return n/2;}}",
"com/watabou/utils/PointF.java": """package com.watabou.utils; public class PointF {
 public static final float PI=(float)Math.PI, PI2=PI*2; public float x,y;
 public PointF set(float a){return set(a,a);} public PointF set(float a,float b){x=a;y=b;return this;}
 public PointF polar(float a,float l){return set((float)Math.cos(a)*l,(float)Math.sin(a)*l);}
 public PointF normalize(){float n=(float)Math.sqrt(x*x+y*y);if(n>0){x/=n;y/=n;}return this;}
 public PointF scale(float s){x*=s;y*=s;return this;}}
""",
"com/watabou/noosa/Visual.java": """package com.watabou.noosa; import com.watabou.utils.PointF;
 public class Visual {public float x,y,width=1,height=1,am=1; public int rgb=0xffffff;public boolean alive=true;
 public PointF speed=new PointF(),acc=new PointF(),origin=new PointF(),scale=new PointF().set(1);
 public void revive(){alive=true;} public void kill(){alive=false;}
 public void color(int c){rgb=c;} public void size(float s){scale.set(s);}
 public void update(){float d=Game.elapsed;speed.x+=acc.x*d;x+=speed.x*d;speed.y+=acc.y*d;y+=speed.y*d;}}
""",
"com/watabou/noosa/PseudoPixel.java": "package com.watabou.noosa; public class PseudoPixel extends Visual {}",
"com/watabou/noosa/particles/Emitter.java": """package com.watabou.noosa.particles;
 public class Emitter {public <T> T recycle(Class<T> c){throw new UnsupportedOperationException();}
 public static abstract class Factory {public abstract void emit(Emitter e,int i,float x,float y);public boolean lightMode(){return false;}}}
""",
"com/shatteredpixel/shatteredpixeldungeon/tiles/DungeonTilemap.java": "package com.shatteredpixel.shatteredpixeldungeon.tiles; public class DungeonTilemap {public static final int SIZE=16;}",
"com/shatteredpixel/shatteredpixeldungeon/Dungeon.java": "package com.shatteredpixel.shatteredpixeldungeon; public class Dungeon {public static Level level=new Level();public static class Level {public int color1=0x004400,color2=0x88CC44;}}",
}
HOST = r'''import java.lang.reflect.*;
import com.watabou.noosa.Visual;
public class ExportEffects {
 static float field(Object o,String name) throws Exception {Class<?> c=o.getClass();while(c!=null){try{Field f=c.getDeclaredField(name);f.setAccessible(true);return f.getFloat(o);}catch(NoSuchFieldException e){c=c.getSuperclass();}}throw new NoSuchFieldException(name);}
 public static void main(String[] args) throws Exception {
 String[][] cases={{"flame","FlameParticle","reset"},{"elmo","ElmoParticle","reset"},{"smoke","SmokeParticle","reset"},{"smoke_spew","SmokeParticle","resetSpew"},{"poison","PoisonParticle","resetMissile"},{"poison_splash","PoisonParticle","resetSplash"},{"corrosion","CorrosionParticle","resetMissile"},{"corrosion_splash","CorrosionParticle","resetSplash"},{"spark","SparkParticle","reset"},{"spark_static","SparkParticle","resetStatic"},{"blast","BlastParticle","reset"},{"blood","BloodParticle","reset"},{"blood_burst","BloodParticle","resetBurst"},{"leaf","LeafParticle","reset"}};
 for(String[] c:cases){
 Class<?> cls=Class.forName("com.shatteredpixel.shatteredpixeldungeon.effects.particles."+c[1]);
 Visual p=(Visual)cls.getConstructor().newInstance();
 if(c[0].equals("leaf"))p.color(0x448822);
 cls.getMethod(c[2],float.class,float.class).invoke(p,0f,0f);
 for(int step=1;step<=18;step++){p.update();if(step==1||step==6||step==18){
 System.out.printf(java.util.Locale.ROOT,"%s|%d|%.9g|%.9g|%.9g|%.9g|%.9g|%.9g|%.9g|%d%n",c[0],step,p.x,p.y,p.speed.x,p.speed.y,field(p,"left"),p.scale.x,p.am,p.rgb);
 }}}
 }
}'''


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source-root", type=Path, required=True)
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    build = ROOT / "artifacts/effect_reference"
    build.mkdir(parents=True, exist_ok=True)
    for path, text in STUBS.items():
        target = build / path
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_text(text, encoding="utf-8")
    paths = [SPD+"noosa/particles/PixelParticle.java", SPD+"utils/ColorMath.java"]
    paths += [BASE+"effects/particles/"+n+".java" for n in ["FlameParticle", "ElmoParticle", "SmokeParticle", "PoisonParticle", "CorrosionParticle", "SparkParticle", "BlastParticle", "BloodParticle", "LeafParticle"]]
    records = {}
    for path in paths:
        data = subprocess.check_output(["git", "-C", str(args.source_root), "show", COMMIT+":"+path])
        records[path] = {"git_blob": hashlib.sha1(b"blob "+str(len(data)).encode()+b"\0"+data).hexdigest(), "sha256": hashlib.sha256(data).hexdigest()}
        rel = path.split("src/main/java/")[1]
        target = build / rel
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_bytes(data)
    (build / "ExportEffects.java").write_text(HOST, encoding="utf-8")
    subprocess.run(["javac", "-encoding", "UTF-8", "-d", str(build), *map(str, build.rglob("*.java"))], check=True)
    raw = subprocess.check_output(["java", "-cp", str(build), "ExportEffects"], text=True)
    cases = []
    for line in raw.splitlines():
        fields = line.split("|")
        cases.append({"profile": fields[0], "steps": int(fields[1]), "position": list(map(float, fields[2:4])),
                      "velocity": list(map(float, fields[4:6])), "left": float(fields[6]), "size": float(fields[7]),
                      "alpha": float(fields[8]), "rgb": int(fields[9])})
    output = {"schema_version": 1, "source_commit": COMMIT, "sources": records, "dt": 1/60,
              "limits": "Original particle classes and PixelParticle execute unchanged. Visual motion and textureless host are stubs; Random.Float returns midpoint; no original renderer or Emitter is executed. Leaf color fixed to midpoint before reset.", "cases": cases}
    path = ROOT / "tests/fixtures/presentation/effect_reference.json"
    data = (json.dumps(output, indent=2) + '\n').encode("utf-8")
    if args.check:
        if path.read_bytes() != data:
            raise ValueError("Effect reference differs from pinned Java execution")
    else:
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(data)
    print(f"EFFECT REFERENCE {'CHECK PASS' if args.check else 'EXPORTED'}: {len(cases)} samples")


if __name__ == "__main__":
    main()
