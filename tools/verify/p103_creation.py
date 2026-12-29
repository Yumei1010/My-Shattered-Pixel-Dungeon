"""Rebuild the P1-03 creation or P1-04 layout 64..191 holdout in a fresh archive and retain logs, inputs and TRX."""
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
LAYOUT_SHA256 = "80f03428694d7fbb243e2592e15088aad48a77743b5e27f9e1972be5f0b60f00"
SEEDS = range(64, 192)
CASES = [(seed, index * 5) for index, seed in enumerate(SEEDS)]
METHOD = "MyShatteredPixelDungeon.Tests.generation.FloorCreationTests.CreationMatchesJvmBeforeLayout"
LAYOUT_METHOD = "MyShatteredPixelDungeon.Tests.generation.PlannedLayoutTests.RegularLayoutsMatchJvmWithSideRooms"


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


def check_layout(data, previous=None):
    """Index the four consecutive layouts per root by their ASCII byte ranges."""
    headers = list(re.finditer(rb"^(\d+) (\d+) [A-Z_]+ [1-9]\d*\n", data, re.M))
    if len(headers) != len(SEEDS) * 4:
        raise SystemExit(f"Expected {len(SEEDS) * 4} layouts, got {len(headers)}")
    bounds = [h.start() for h in headers] + [len(data)]
    cases = []
    for i, header in enumerate(headers):
        seed, depth = SEEDS[i // 4], i % 4 + 1
        start, end = bounds[i:i + 2]
        block = data[start:end]
        if tuple(map(int, header.groups())) != (seed, depth) or not re.search(rb"\nnext -?\d+\n\Z", block):
            raise SystemExit(f"Invalid layout seed={seed} depth={depth}, byte={start}")
        if previous is not None and block != previous[start:end]:
            raise SystemExit(f"JVM layout mismatch seed={seed} depth={depth}")
        if depth == 1:
            cases.append((seed, start, bounds[i + 4] - start))
    digest = sha256(data).hexdigest()
    if digest != LAYOUT_SHA256:
        raise SystemExit(f"Unexpected JVM layout SHA-256: {digest}")
    return cases


def prepare_layout(here, cases):
    # Give each root its own bounded reader. Keep all original assertions, including EOF.
    test = here / "PlannedLayoutTests.cs"
    attributes = "\n    ".join(f"[InlineData({s}, {p}, {n})]" for s, p, n in cases)
    replace_once(test, """[Fact]
    public void RegularLayoutsMatchJvmWithSideRooms()
    {
        using var rows = File.OpenText(Path.Combine(AppContext.BaseDirectory, "generation", "planned-layouts.txt"));
        for (int root = 0; root < 64; root++)""", """[Theory]
    """ + attributes + """
    public void RegularLayoutsMatchJvmWithSideRooms(int root, int offset, int length)
    {
        var input = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "generation", "planned-layouts.txt"));
        using var rows = new StringReader(input.Substring(offset, length));""")
    loop = "for (int depth = 1; depth <= 4; depth++)"
    replace_once(test, loop, loop + " try")
    end = "}, 1);\n            }"
    replace_once(test, end, end + """
            catch (Exception cause)
            {
                throw new InvalidOperationException($"seed={root} depth={depth}: {cause.Message}", cause);
            }""")


def check_trx(path, status, layout_cases=None):
    method = LAYOUT_METHOD if layout_cases else METHOD
    expected = layout_cases or CASES
    suffix = r", length: (\d+)" if layout_cases else ""
    pattern = re.escape(method) + r"\(root: (\d+), offset: (\d+)" + suffix + r"\)"
    actual = []
    for result in ET.parse(path).iterfind(".//{*}UnitTestResult"):
        name = result.get("testName", "")
        match = re.fullmatch(pattern, name)
        if not match:
            raise SystemExit(f"Unexpected case: {name}")
        key = tuple(map(int, match.groups()))
        actual.append((key, result))
    for key, result in sorted(actual, key=lambda row: row[0]):
        if result.get("outcome") != "Passed":
            message = result.findtext(".//{*}Message")
            raise SystemExit(f"C# failure seed={key[0]} offset={key[1]}: {message} ({path})")
    found = sorted(key for key, _ in actual)
    if found != expected or status:
        raise SystemExit(f"dotnet exit={status}, got {len(found)} cases, missing={set(expected) - set(found)}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path, help="Upstream SPD repository")
    parser.add_argument("--revision", default="HEAD")
    parser.add_argument("--cache", type=Path, help="Optional verified Maven cache")
    parser.add_argument("--layout", action="store_true", help="Run P1-04 layouts instead of P1-03 creation")
    args = parser.parse_args()
    mode = "layout" if args.layout else "creation"
    rev = subprocess.check_output(["git", "rev-parse", "--verify", "--end-of-options",
                                   args.revision + "^{commit}"], text=True).strip()
    out = Path(mkdtemp(prefix="p104-" if args.layout else "p103-")).resolve()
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
    seeds = "java.util.stream.LongStream.range(0,64).toArray()" if args.layout else "new long[]{0,20260401}"
    replace_once(probe, seeds, "java.util.stream.LongStream.range(64,192).toArray()")
    subprocess.run(["javac", "-cp", cp, "-d", "classes", probe, here / "LayoutProbe.java"], cwd=work, check=True)
    command = ["java", "-cp", cp, "CreationProbe"] + (["layout"] if args.layout else [])
    rows = previous = layout_cases = None
    for run in (1, 2):
        log = out / f"jvm-{run}.txt"
        with log.open("wb") as stream:
            subprocess.run(command, cwd=work, stdout=stream, check=True)
        data = replay.normalize_ascii_lf(log.read_bytes().decode("ascii"))
        if args.layout:
            layout_cases = check_layout(data, previous)
            previous = data
            rows = data.splitlines()
        else:
            rows = check_jvm(data, rows)
        print(f"JVM {run} {replay.REV} rows={len(rows)} LF-sha256={sha256(data).hexdigest()}", flush=True)

    if args.layout:
        (here / "planned-layouts.txt").write_bytes(data)
        prepare_layout(here, layout_cases)
    else:
        (here / "creation.txt").write_bytes(data)
        replace_once(here / "FloorCreationTests.cs", "[InlineData(0L, 0)]\n    [InlineData(20260401L, 5)]",
                     "\n    ".join(f"[InlineData({s}L, {offset})]" for s, offset in CASES))
    method = LAYOUT_METHOD if args.layout else METHOD
    report = out / f"{mode}.trx"
    with (out / "dotnet.log").open("wb") as log:
        result = subprocess.run(["dotnet", "test", "tests/managed", "-m:1", "-c", "Release",
                                 "--filter", f"FullyQualifiedName={method}",
                                 "--logger", f"trx;LogFileName={report.name}",
                                 "--results-directory", out], cwd=tree, stdout=log, stderr=subprocess.STDOUT)
    print(f"dotnet exit={result.returncode}, see {out / 'dotnet.log'}")
    if not report.is_file():
        raise SystemExit(f"Missing {report.name}, check dotnet.log")
    check_trx(report, result.returncode, layout_cases)
    print("P1-04 holdout PASS: 128 seeds x 4 depths" if args.layout else "P1-03 holdout PASS: 128 seeds x 5 depths")


if __name__ == "__main__":
    main()
