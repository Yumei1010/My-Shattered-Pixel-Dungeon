"""RNG activation evidence: source-derived compositions, never a full Dungeon JVM oracle.

The MX3 derivation follows Shattered Pixel Dungeon Random.java at the pinned commit.
Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya;
Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham; GPL-3.0-or-later.
MX3 seed mixer by Jon Maiga is CC0 as attributed in that source.
The 48-bit recurrence is the java.util.Random public algorithm specification.
"""
from pathlib import Path
import argparse
import hashlib
import json
import subprocess
import tempfile

COMMIT = "0fbf411d7e785c4cd99e2459d5361e2c534d65f6"
RANDOM = "SPD-classes/src/main/java/com/watabou/utils/Random.java"
DUNGEON = "core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/Dungeon.java"
BLOBS = {RANDOM: "38c1fe541f00b77376cf5492a84972a80b11338a", DUNGEON: "1c025059ec848fbd0ea2e6da344c870b7045afca"}
MASK64, MASK48 = (1 << 64)-1, (1 << 48)-1
A, B = 0x5DEECE66D, 0xB


def long_value(n):
    n &= MASK64
    return {"dec": str(n if n < 1 << 63 else n-(1 << 64)), "hex64": f"{n:016X}"}


def mixed(seed):
    value = seed & MASK64
    for shift in (32, 29, 32):
        value ^= value >> shift
        value = (value * 0xBEA225F9EB34556D) & MASK64
    return value ^ (value >> 29)


def jump(state, steps):
    multiplier, addend, accumulated_m, accumulated_b = A, B, 1, 0
    while steps:
        if steps & 1:
            accumulated_m = accumulated_m * multiplier & MASK48
            accumulated_b = (accumulated_b * multiplier + addend) & MASK48
        addend = (multiplier + 1) * addend & MASK48
        multiplier = multiplier * multiplier & MASK48
        steps >>= 1
    return (accumulated_m * state + accumulated_b) & MASK48


def derive(seed, ahead):
    state = jump((mixed(seed) ^ A) & MASK48, 2*ahead)
    state = (state*A+B) & MASK48
    high = state >> 16
    state = (state*A+B) & MASK48
    low = state >> 16
    high = high if high < 1 << 31 else high-(1 << 32)
    low = low if low < 1 << 31 else low-(1 << 32)
    return long_value((high << 32)+low)


def build(source, jdk, run):
    actual = subprocess.check_output(["git", "-C", str(source), "rev-parse", "HEAD"]).decode().strip()
    if actual != COMMIT:
        raise ValueError("Reference source HEAD does not match the fixed commit")
    for name, expected in BLOBS.items():
        data = subprocess.check_output(["git", "-C", str(source), "cat-file", "blob", COMMIT+":"+name])
        blob = hashlib.sha1(b"blob "+str(len(data)).encode()+b"\0"+data).hexdigest()
        if blob != expected: raise ValueError("Reference source blob mismatch: "+name)
        (run/Path(name).name).write_bytes(data)
    seeds = [0, 1, -1, -(1 << 63), (1 << 63)-1]
    floors = [(1, 0), (2, 0), (6, 0), (25, 0), (30, 0), (1, 1), (25, 2), (30, 10)]
    rows = [(seed, depth, branch) for seed in seeds for depth, branch in floors]
    literals = ",\n".join('{"'+str(seed)+'","'+str(depth)+'","'+str(branch)+'"}' for seed, depth, branch in rows)
    host = '''import com.watabou.utils.Random;
import java.util.Locale;
public class ActivationReference {
 public static void main(String[] args) {
  String[][] inputs={INPUTS};
  for(int n=0;n<inputs.length;n++) {
   long seed=Long.parseLong(inputs[n][0]); int d=Integer.parseInt(inputs[n][1]), b=Integer.parseInt(inputs[n][2]);
   Random.resetGenerators(); Random.pushGenerator(777L);
   long before=Random.Long();
   Random.pushGenerator(seed);
   for(int k=0;k<d+30*b;k++) Random.Long();
   long floor=Random.Long(); Random.popGenerator();
   long after=Random.Long(); Random.popGenerator();
   Random.pushGenerator(777L);
   if(before!=Random.Long() || after!=Random.Long()) throw new AssertionError("Parent stream was advanced");
   Random.popGenerator();
   System.out.printf(Locale.ROOT,"floor|%d|%d|%016X|%d|%d%n",n,floor,floor,before,after);
  }
  for(int n=0;n<4;n++) {
   Random.resetGenerators(); Random.pushGenerator(0L);
   float value=switch(n) {
    case 0 -> Random.Float(1f,Float.intBitsToFloat(0x3F800001));
    case 1 -> Random.NormalFloat(0f,Float.MAX_VALUE);
    case 2 -> Random.Float(0f);
    default -> Random.NormalFloat(5f,5f);
   };
   long continuation=Random.Long(); Random.popGenerator();
   System.out.printf(Locale.ROOT,"edge|%d|%08X|%s|%d|%016X%n",n,Float.floatToRawIntBits(value),Float.toString(value),continuation,continuation);
  }
 }
}'''.replace("INPUTS", literals)
    (run/"ActivationReference.java").write_text(host, encoding="utf-8")
    (run/"Game.java").write_text('package com.watabou.noosa; public final class Game { public static void reportException(Throwable e) { throw new AssertionError("Unexpected upstream diagnostic",e); } }', encoding="utf-8")
    classes = run/"classes"
    classes.mkdir()
    compilation = subprocess.run([str(jdk/"bin/javac.exe"), "-encoding", "UTF-8", "-d", str(classes), str(run/"Random.java"), str(run/"Game.java"), str(run/"ActivationReference.java")], capture_output=True)
    (run/"javac.log").write_bytes(compilation.stdout+compilation.stderr)
    compilation.check_returncode()
    raw = subprocess.check_output([str(jdk/"bin/java.exe"), "-cp", str(classes), "ActivationReference"]).decode().replace("\r\n", "\n")
    cases = []
    for line in raw.splitlines():
        values = line.split("|")
        if values[0] == "floor":
            _, index, dec, hex64, before, after = values
            seed, depth, branch = rows[int(index)]
            calculated = derive(seed, depth+30*branch)
            if calculated != {"dec": dec, "hex64": hex64}:
                raise ValueError("Affine derivation differs from original JVM primitive composition")
            cases.append({"caseId": f"floor.{int(index):02d}", "sourceKind": "source-derived", "evidence": "JVM public Random composition following Dungeon source; full Dungeon not compiled", "input": {"runSeed": long_value(seed), "depth": depth, "branch": branch, "lookAhead": depth+30*branch, "parentSeed": long_value(777)}, "expected": {"floorSeed": calculated, "parentBefore": long_value(int(before)), "parentAfter": long_value(int(after)), "parentUnaffected": True}})
    for index, seed in enumerate((0, -(1 << 63), (1 << 63)-1)):
        cases.append({"caseId": f"floor.large.{index}", "sourceKind": "source-derived", "evidence": "48-bit affine jump derivation; cross-checked against all 40 JVM composition vectors, not a multi-billion-iteration JVM run", "input": {"runSeed": long_value(seed), "depth": 7, "branch": 71582788, "lookAhead": 2147483647}, "expected": {"floorSeed": derive(seed, 2147483647)}})
    edge_inputs = [("Float(float,float)", ["3F800000", "3F800001"]), ("NormalFloat(float,float)", ["00000000", "7F7FFFFF"]), ("Float(float)", ["00000000"]), ("NormalFloat(float,float)", ["40A00000", "40A00000"])]
    edges = []
    for line in raw.splitlines():
        if not line.startswith("edge|"): continue
        _, index, bits, text, dec, hex64 = line.split("|")
        api, arguments = edge_inputs[int(index)]
        edges.append({"caseId": "float.edge."+index, "sourceKind": "source-derived", "evidence": "Actual public upstream Random call; extra host scenario, outside frozen R-001", "input": {"seed": long_value(0), "api": api, "argumentBitsHex32": arguments, "continuation": "Long()"}, "expected": {"floatBitsHex32": bits, "floatText": text, "continuation": {"dec": dec, "hex64": hex64}}})
    doc = {"schemaVersion": 1, "sourceKind": "source-derived", "commit": COMMIT, "sources": [{"path": path, "gitBlob": blob} for path, blob in BLOBS.items()], "recipe": "pushGenerator(runSeed); repeat lookAhead times Long(); result=Long(); popGenerator(); lookAhead=depth+30*branch", "derivation": {"multiplierHex": "5DEECE66D", "addendHex": "B", "stateBits": 48, "jumpSteps": "2*lookAhead", "longAssembly": "(signed64(signed32(high)) << 32) + signed32(low), wrap modulo 2^64"}, "floorCases": cases, "floatEdges": edges}
    document = (json.dumps(doc, ensure_ascii=False, indent=2)+"\n").encode()
    raw += "# Large floor cases are mathematical source-derived vectors, not JVM Dungeon results.\n"
    for case in cases[-3:]: raw += case["caseId"]+"|math-jump|"+case["expected"]["floorSeed"]["dec"]+"\n"
    outputs = {"cases.json": document, "raw.txt": raw.encode()}
    outputs["manifest.sha256"] = "".join(hashlib.sha256(data).hexdigest()+"  "+name+"\n" for name, data in sorted(outputs.items())).encode()
    return outputs


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--action", choices=("generate", "verify"), default="verify")
    parser.add_argument("--source-root", type=Path, required=True)
    parser.add_argument("--jdk-path", type=Path, required=True)
    parser.add_argument("--fixture-root", type=Path)
    args = parser.parse_args()
    repo = Path(__file__).resolve().parents[3]
    fixture = (args.fixture_root or repo/"tests/fixtures/reference/random_activation_v1").resolve()
    if fixture.is_relative_to(args.source_root.resolve()):
        raise ValueError("Fixture output must stay outside the read-only upstream repository")
    artifacts = repo/"artifacts/random_activation"
    artifacts.mkdir(parents=True, exist_ok=True)
    run = Path(tempfile.mkdtemp(dir=artifacts))
    outputs = build(args.source_root.resolve(), args.jdk_path.resolve(), run)
    if args.action == "generate":
        fixture.mkdir(parents=True, exist_ok=True)
        for name, data in outputs.items(): (fixture/name).write_bytes(data)
    else:
        for name, data in outputs.items():
            if not (fixture/name).is_file() or (fixture/name).read_bytes() != data:
                raise ValueError("Reference mismatch; expected files were not modified: "+name)
    print(f"REFERENCE {args.action.upper()} PASS floors=43 floatEdges=4 artifacts={run}")


if __name__ == "__main__":
    main()
