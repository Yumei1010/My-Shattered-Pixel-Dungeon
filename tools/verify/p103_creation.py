"""Rebuild P1-03's 64..191 holdout in a fresh archive and retain logs, inputs and TRX."""
import argparse
from hashlib import sha256
import os
from pathlib import Path
import re
import subprocess
import sys
from tempfile import mkdtemp
import xml.etree.ElementTree as ET
from zipfile import ZipFile

# CreationProbe at 4.0.3, ASCII with LF. Keep the oracle independent of the candidate.
CREATION_SHA256 = "6891611432a75ac5c1634eae51c850594b3c1a45713d39e8f1ce307b5df38839"
SEEDS = range(64, 192)
CASES = [(seed, index * 5) for index, seed in enumerate(SEEDS)]
METHOD = "MyShatteredPixelDungeon.Tests.generation.FloorCreationTests.CreationMatchesJvmBeforeLayout"


def replace_once(path, old, new):
    text = path.read_text(encoding="utf-8")
    if text.count(old) != 1:
        raise SystemExit(f"Unexpected input in {path}")
    path.write_text(text.replace(old, new), encoding="utf-8")


def check_jvm(data, previous=None):
    rows = data.decode("ascii").splitlines(keepends=True)
    if len(rows) != len(SEEDS) * 5:
        raise SystemExit(f"Expected {len(SEEDS) * 5} rows, got {len(rows)}")
    for index, row in enumerate(rows):
        seed, depth = SEEDS[index // 5], index % 5 + 1
        if row.split()[-10:-8] != [str(seed), str(depth)] or not row.endswith("\n"):
            raise SystemExit(f"Invalid row {index + 1}, expected seed={seed} depth={depth}: {row!r}")
        if previous is not None and row != previous[index]:
            raise SystemExit(f"JVM mismatch seed={seed} depth={depth}: {previous[index]!r} vs {row!r}")
    digest = sha256(data).hexdigest()
    if digest != CREATION_SHA256:
        raise SystemExit(f"Unexpected JVM creation SHA-256: {digest}")
    return rows


def check_trx(path, status):
    actual = []
    for result in ET.parse(path).iterfind(".//{*}UnitTestResult"):
        name = result.get("testName", "")
        match = re.fullmatch(re.escape(METHOD) + r"\(root: (\d+), offset: (\d+)\)", name)
        if not match:
            raise SystemExit(f"Unexpected case: {name}")
        key = tuple(map(int, match.groups()))
        actual.append((key, result))
    for key, result in sorted(actual, key=lambda row: row[0]):
        if result.get("outcome") != "Passed":
            message = result.findtext(".//{*}Message")
            raise SystemExit(f"C# failure seed={key[0]} offset={key[1]}: {message} ({path})")
    found = sorted(key for key, _ in actual)
    if found != CASES or status:
        raise SystemExit(f"dotnet exit={status}, got {len(found)} cases, missing={set(CASES) - set(found)}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path, help="Upstream SPD repository")
    parser.add_argument("--revision", default="HEAD")
    parser.add_argument("--cache", type=Path, help="Optional verified Maven cache")
    args = parser.parse_args()
    rev = subprocess.check_output(["git", "rev-parse", "--verify", "--end-of-options",
                                   args.revision + "^{commit}"], text=True).strip()
    out = Path(mkdtemp(prefix="p103-")).resolve()
    tree, work = out / "tree", out / "jvm"
    print(f"Candidate {rev}, retained work directory {out}", flush=True)
    subprocess.run(["git", "archive", "--format=zip", "-o", out / "candidate.zip", rev], check=True)
    with ZipFile(out / "candidate.zip") as archive:
        archive.extractall(tree)
    sys.path.insert(0, str(tree / "tools/reference/generation"))
    import replay

    work.mkdir()
    cp, jars = replay.classpath(args.cache.resolve() if args.cache else out / "cache")
    replay.replay(args.source.resolve(), work, cp, jars, [], [])
    cp = "classes" + os.pathsep + cp
    here = tree / "tests/managed/generation"
    probe = here / "CreationProbe.java"
    replace_once(probe, "new long[]{0,20260401}", "java.util.stream.LongStream.range(64,192).toArray()")
    subprocess.run(["javac", "-cp", cp, "-d", "classes", probe, here / "LayoutProbe.java"], cwd=work, check=True)
    rows = None
    for run in (1, 2):
        log = out / f"jvm-{run}.txt"
        with log.open("wb") as stream:
            subprocess.run(["java", "-cp", cp, "CreationProbe"], cwd=work, stdout=stream, check=True)
        data = replay.normalize_ascii_lf(log.read_bytes().decode("ascii"))
        rows = check_jvm(data, rows)
        print(f"JVM {run} {replay.REV} rows={len(rows)} LF-sha256={sha256(data).hexdigest()}", flush=True)

    (here / "creation.txt").write_bytes(data)
    replace_once(here / "FloorCreationTests.cs", "[InlineData(0L, 0)]\n    [InlineData(20260401L, 5)]",
                 "\n    ".join(f"[InlineData({s}L, {offset})]" for s, offset in CASES))
    with (out / "dotnet.log").open("wb") as log:
        result = subprocess.run(["dotnet", "test", "tests/managed", "-m:1", "-c", "Release",
                                 "--filter", f"FullyQualifiedName={METHOD}", "--logger", "trx;LogFileName=creation.trx",
                                 "--results-directory", out], cwd=tree, stdout=log, stderr=subprocess.STDOUT)
    print(f"dotnet exit={result.returncode}, see {out / 'dotnet.log'}")
    if not (out / "creation.trx").is_file():
        raise SystemExit("Missing creation.trx, check dotnet.log")
    check_trx(out / "creation.trx", result.returncode)
    print("P1-03 holdout PASS: 128 seeds x 5 depths")


if __name__ == "__main__":
    main()
