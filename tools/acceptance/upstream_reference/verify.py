"""Read-only acceptance of the frozen upstream fixture protocol; Python 3.11+."""
from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path
import re
import shutil
import struct
import subprocess
import sys
import traceback
import uuid

sys.dont_write_bytecode = True
from replay import replay

COMMIT = "0fbf411d7e785c4cd99e2459d5361e2c534d65f6"
SOURCES = {
    "SPD-classes/src/main/java/com/watabou/utils/Random.java": "38c1fe541f00b77376cf5492a84972a80b11338a",
    "SPD-classes/src/main/java/com/watabou/utils/PathFinder.java": "20a2045ad2f93206da709e2e72f08e902783440c",
    "SPD-classes/src/main/java/com/watabou/utils/BArray.java": "3ca2d4b70d7da354176884e305218836f871c268",
    "core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/mechanics/ShadowCaster.java": "ad82a88169f8e3da337cf505ab737e51baa6bad5",
}
RNG_API = "com.watabou.utils.Random."
PATH_API = "com.watabou.utils.PathFinder."
RNG_SIGNATURES = {
    "resetGenerators()", "pushGenerator()", "pushGenerator(long)", "popGenerator()",
    "Int()", "Int(boolean)", "Int(int)", "Int(int,boolean)", "Int(int,int)",
    "IntRange(int,int)", "NormalIntRange(int,int)", "Long()", "Long(boolean)",
    "Float()", "Float(boolean)", "Float(float)", "Float(float,float)", "NormalFloat(float,float)",
}
PATH_SIGNATURES = {"setMapSize(int,int)", "find(int,int,boolean[])", "getStep(int,int,boolean[])"}
IDENTIFIER = re.compile(r"[A-Za-z][A-Za-z0-9_]*\Z")


def require(condition: bool, message: str) -> None:
    if not condition:
        raise ValueError(message)


def unique_object(pairs: list) -> dict:
    result = {}
    for key, value in pairs:
        require(key not in result, f"Duplicate JSON key: {key}")
        result[key] = value
    return result


def read_json(path: Path) -> dict:
    return json.loads(path.read_text(encoding="utf-8"), object_pairs_hook=unique_object)


def digest(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def snapshot(root: Path) -> dict:
    return {p.relative_to(root).as_posix(): digest(p) for p in root.rglob("*") if p.is_file()}


def audit(fixtures: Path) -> dict:
    counts = {"cases": 0, "longValues": 0, "floatValues": 0, "rawCalls": 0}
    manifest = {}
    for line in (fixtures / "manifest.sha256").read_text(encoding="utf-8").splitlines():
        require(re.fullmatch(r"[0-9a-f]{64}  .+", line) is not None, "Malformed fixture manifest")
        sha, name = line.split("  ", 1)
        target = (fixtures / name).resolve()
        require(target.is_relative_to(fixtures), f"Manifest path escapes fixture root: {name}")
        require(name not in manifest, f"Duplicate manifest path: {name}")
        require(target.is_file() and digest(target) == sha, f"Manifest mismatch: {name}")
        manifest[name] = sha
    expected_files = {f"{group}/{name}" for group in ("rng", "path", "fov") for name in ("cases.json", "raw.txt")}
    require(set(manifest) == expected_files, "Manifest must cover exactly the six R-001 fixture files")
    require(set(snapshot(fixtures)) == expected_files | {"manifest.sha256"}, "Unexpected fixture files")

    def walk(value: object) -> None:
        if isinstance(value, dict):
            if "dec" in value and "hex64" in value:
                require(isinstance(value["dec"], str), "A 64-bit decimal must be a string")
                number = int(value["dec"])
                require(-(1 << 63) <= number < (1 << 63), "64-bit value is out of range")
                require(f"{number & ((1 << 64)-1):016X}" == value["hex64"], "Long decimal/hex mismatch")
                counts["longValues"] += 1
            if "bitsHex32" in value and "text" in value:
                require(struct.pack(">f", float(value["text"])).hex().upper() == value["bitsHex32"], "Float text/bit mismatch")
                counts["floatValues"] += 1
            for item in value.values():
                walk(item)
        elif isinstance(value, list):
            for item in value:
                walk(item)
        elif isinstance(value, float):
            raise ValueError("Floating JSON numbers are not supported; use raw bit strings")

    all_ids = set()
    for group in ("rng", "path", "fov"):
        doc = read_json(fixtures / group / "cases.json")
        raw = (fixtures / group / "raw.txt").read_text(encoding="utf-8")
        require(doc["schemaVersion"] == 1 and doc["group"] == group, f"Unsupported schema/group: {group}")
        require(doc["caseCount"] == len(doc["cases"]) > 0, f"Incorrect case count: {group}")
        for case in doc["cases"]:
            cid, inputs, expected = case["caseId"], case["input"], case["expected"]
            require(re.fullmatch(r"[a-z0-9][a-z0-9._-]*", cid) is not None and cid not in all_ids, f"Invalid/duplicate case ID: {cid}")
            all_ids.add(cid)
            provenance = case["upstream"]
            require(case["sourceKind"] == "jvm-executed", f"This verifier requires executed evidence: {cid}")
            require(provenance["commit"] == COMMIT and SOURCES.get(provenance["path"]) == provenance["gitBlob"], f"Source provenance mismatch: {cid}")
            if group in ("rng", "path"):
                programs = inputs["programs"] if group == "rng" else {"scenario": inputs["calls"]}
                require(all(IDENTIFIER.fullmatch(name) for name in programs), f"Invalid program name: {cid}")
                calls = [call for program in programs.values() for call in program]
                ids = [call["callId"] for call in calls]
                require(all(IDENTIFIER.fullmatch(i) for i in ids) and len(ids) == len(set(ids)), f"Invalid/duplicate call ID: {cid}")
                results = [row["callId"] for row in expected["results"]]
                require(len(ids) == len(results) and set(ids) == set(results), f"Call/result ownership mismatch: {cid}")
                prefix, signatures = (RNG_API, RNG_SIGNATURES) if group == "rng" else (PATH_API, PATH_SIGNATURES)
                for call in calls:
                    require(call["api"].startswith(prefix) and call["api"][len(prefix):] in signatures, f"Unsupported API in {cid}: {call['api']}")
                    require(cid + " | " + call["callId"] + " " in raw, f"Missing raw call: {cid}/{call['callId']}")
                    if group == "path":
                        require(call["mapId"] in inputs["maps"], f"Unknown map: {cid}")
                    counts["rawCalls"] += 1
                if group == "rng":
                    by_id = {row["callId"]: row for row in expected["results"]}
                    for program in programs.values():
                        seeded_stack = [False]
                        for call in program:
                            signature = call["api"][len(RNG_API):]
                            method, parameters = signature.split("(", 1)
                            types = parameters[:-1].split(",") if parameters[:-1] else []
                            args = call["args"]
                            require(len(types) == len(args), f"Incorrect argument count: {cid}/{call['callId']}")
                            for kind, arg in zip(types, args):
                                valid = {
                                    "int": type(arg) is int and -(1 << 31) <= arg < (1 << 31),
                                    "boolean": type(arg) is bool,
                                    "long": isinstance(arg, dict) and {"dec", "hex64"} <= arg.keys(),
                                    "float": isinstance(arg, dict) and {"bitsHex32", "text"} <= arg.keys(),
                                }
                                require(valid[kind], f"Incorrect {kind} argument: {cid}/{call['callId']}")
                            row = by_id[call["callId"]]
                            if method in {"pushGenerator", "popGenerator", "resetGenerators"}:
                                require(row.get("returns") == "void" and "value" not in row, f"Incorrect void result: {cid}")
                                if method == "resetGenerators": seeded_stack = [False]
                                elif method == "pushGenerator": seeded_stack.append(types == ["long"])
                                elif len(seeded_stack) > 1: seeded_stack.pop()
                                continue
                            use_base = "boolean" in types and args[-1] is False
                            seeded = seeded_stack[0] if use_base else seeded_stack[-1]
                            value = row["value"]
                            marked = isinstance(value, dict) and value.get("nondeterministic") is True
                            require(marked == (not seeded), f"Nondeterministic label disagrees with the input RNG scope: {cid}/{call['callId']}")
                            if marked:
                                require(value.get("recorded") is False and not ({"dec", "hex64", "bitsHex32", "text"} & value.keys()), f"Non-deterministic output must not freeze a value: {cid}")
                if group == "path":
                    for data in inputs["maps"].values():
                        require(len(data["rows"]) == data["height"] and all(len(row) == data["width"] and set(row) <= {"#", "."} for row in data["rows"]), f"Invalid map dimensions/glyphs: {cid}")
            else:
                require(inputs["api"] == "com.shatteredpixel.shatteredpixeldungeon.mechanics.ShadowCaster.castShadow(int,int,int,boolean[],boolean[],int)", f"Unsupported FOV API: {cid}")
                require(inputs["visibleArrayBeforeCall"] in {"fresh all-false array", "all cells true (stale output)"}, f"Unsupported FOV initial state: {cid}")
                field = doc["maps"][inputs["mapId"]]
                require(field["width"] == inputs["width"] and field["height"] == inputs["height"] and len(field["rows"]) == inputs["height"] and all(len(row) == inputs["width"] and set(row) <= {"#", "."} for row in field["rows"]), f"Invalid FOV map dimensions/glyphs: {cid}")
                bitmap = expected["visibleBitmap"]
                require(len(bitmap) == inputs["height"] and all(len(row) == inputs["width"] and set(row) <= {"o", "."} for row in bitmap), f"Invalid FOV bitmap: {cid}")
                require("".join(bitmap).count("o") == expected["visibleCount"], f"FOV count/bitmap mismatch: {cid}")
                require(all(cid + " | " + row in raw for row in bitmap), f"Missing raw FOV bitmap: {cid}")
            counts["cases"] += 1
        walk(doc)
    return counts


def invoke(args: list[str], log: Path) -> subprocess.CompletedProcess:
    result = subprocess.run(args, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
    log.write_bytes(result.stdout)
    return result


def export_source(source: Path, root: Path) -> list[Path]:
    head = subprocess.check_output(["git", "-C", str(source), "rev-parse", "HEAD"]).decode().strip()
    require(head == COMMIT, f"Source HEAD must be {COMMIT}, got {head}")
    exported = []
    for path, blob in SOURCES.items():
        data = subprocess.check_output(["git", "-C", str(source), "cat-file", "blob", COMMIT + ":" + path])
        actual = hashlib.sha1(b"blob " + str(len(data)).encode() + b"\0" + data).hexdigest()
        require(actual == blob, f"Source blob mismatch: {path}")
        target = root / Path(path).name
        target.write_bytes(data)
        exported.append(target)
    return exported


def tool_matrix(repo: Path, fixtures: Path, source: Path, jdk: Path, root: Path) -> list[dict]:
    tool = repo / "tools/reference/reference-tool.ps1"
    # The generator allocates a fresh short build path for each invocation. Nesting its
    # verbatim package tree under this report directory exceeds Windows Git path limits.
    base_args = ["pwsh", "-NoProfile", "-File", str(tool), "-JdkPath", str(jdk)]
    checks = []
    def check(name: str, target: Path, expected: int, action: str = "verify", extra: tuple = ()) -> None:
        before = snapshot(target) if target.exists() else None
        source_args = [] if "-SourceRoot" in extra else ["-SourceRoot", str(source)]
        result = invoke(base_args + source_args + ["-Action", action, "-FixtureRoot", str(target), *extra], root / (name + ".log"))
        unchanged = action == "generate" or before == snapshot(target)
        require(result.returncode == expected and unchanged, f"{name} failed: exit={result.returncode}, expected={expected}, inputUnchanged={unchanged}; see {root/name}.log")
        checks.append({"name": name, "exitCode": result.returncode, "inputUnchanged": unchanged})
    generated = []
    for n in (1, 2):
        dest = root / f"generation-{n}"
        check(f"generate-{n}", dest, 0, "generate")
        generated.append(snapshot(dest))
    require(generated[0] == generated[1] == snapshot(fixtures), "Two generated fixture sets must exactly match the frozen files")
    check("clean", fixtures, 0)
    for kind in ("expected", "input", "source-blob", "source-kind", "raw"):
        target = root / ("tampered-" + kind)
        shutil.copytree(fixtures, target)
        datafile = target / ("rng/raw.txt" if kind == "raw" else "rng/cases.json")
        text = datafile.read_text(encoding="utf-8")
        if kind == "raw":
            modified = text + "tampered output\n"
        else:
            start = text.index('"caseId"')
            needle, replacement = {
                "expected": ('"value": 0', '"value": 1'),
                "input": ('"dec": "0"', '"dec": "2"'),
                "source-blob": (next(iter(SOURCES.values())), "0" + next(iter(SOURCES.values()))[1:]),
                "source-kind": ('"sourceKind": "jvm-executed"', '"sourceKind": "project-contract"'),
            }[kind]
            if kind == "expected": start = text.index('"expected"', start)
            if kind == "input": start = text.index('"input"', start)
            require(needle in text[start:], f"Tamper target is missing: {kind}")
            modified = text[:start] + text[start:].replace(needle, replacement, 1)
        require(modified != text, f"Tamper operation made no change: {kind}")
        datafile.write_bytes(modified.encode())
        manifest = target / "manifest.sha256"
        rows = []
        for line in manifest.read_text(encoding="utf-8").splitlines():
            sha, name = line.split("  ", 1)
            if name == datafile.relative_to(target).as_posix(): sha = digest(datafile)
            rows.append(sha + "  " + name)
        manifest.write_bytes(("\n".join(rows) + "\n").encode())
        check(kind, target, 1)
        require("rng/" in (root / (kind + ".log")).read_text(encoding="utf-8"), f"Tamper diagnosis must identify the RNG file: {kind}")
    check("wrong-commit", fixtures, 2, extra=("-ExpectedCommit", "0" * 40))
    clone = root / "source-clone"
    result = invoke(["git", "clone", "--shared", "--no-checkout", "--quiet", str(source), str(clone)], root / "clone.log")
    require(result.returncode == 0, "Could not create isolated source clone")
    parent = subprocess.check_output(["git", "-C", str(source), "rev-parse", COMMIT + "^"]).decode().strip()
    subprocess.run(["git", "-C", str(clone), "update-ref", "HEAD", parent], check=True)
    check("wrong-head", fixtures, 2, extra=("-SourceRoot", str(clone)))
    check("override-pin", fixtures, 2, extra=("-SourceRoot", str(clone), "-ExpectedCommit", parent))
    return checks


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source-root", type=Path, required=True)
    parser.add_argument("--jdk-path", type=Path, required=True)
    parser.add_argument("--fixture-root", type=Path)
    parser.add_argument("--artifacts-root", type=Path)
    args = parser.parse_args()
    repo = Path(__file__).resolve().parents[3]
    fixture = (args.fixture_root or repo / "tests/fixtures/upstream/4.0.3").resolve()
    source, jdk = args.source_root.resolve(), args.jdk_path.resolve()
    artifacts = (args.artifacts_root or repo / "artifacts/acceptance/upstream_reference").resolve()
    require(not artifacts.is_relative_to(fixture) and not artifacts.is_relative_to(source), "Artifacts must stay outside the read-only fixture and source roots")
    root = artifacts / uuid.uuid4().hex
    root.mkdir(parents=True)
    before = snapshot(fixture)
    try:
        audit_result = audit(fixture)
        sources = export_source(source, root)
        replay_result = replay(fixture, jdk / "bin", root, sources)
        checks = tool_matrix(repo, fixture, source, jdk, root)
        require(before == snapshot(fixture), "Acceptance must never modify the original fixtures")
        result = {"status": "passed", "sourceCommit": COMMIT, "audit": audit_result, "replay": replay_result, "checks": checks}
        (root / "result.json").write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
        print(f"ACCEPTANCE PASS cases={audit_result['cases']} comparisons={replay_result['comparisonCount']} checks={len(checks)} report={root/'result.json'}")
        return 0
    except Exception as error:
        (root / "failure.log").write_text(traceback.format_exc(), encoding="utf-8")
        result = {"status": "failed", "errorType": type(error).__name__, "error": str(error), "fixturesUnchanged": before == snapshot(fixture)}
        (root / "result.json").write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
        print(f"ACCEPTANCE FAIL: {error}; report={root/'result.json'}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())
