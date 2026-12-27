"""Replay the P1-01 / FAST-004 generation reference probes against pinned SPD 4.0.3."""
from __future__ import annotations

import argparse
from dataclasses import dataclass
import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import urllib.request
import zipfile

HERE = Path(__file__).resolve().parent
if str(HERE) not in sys.path:
    sys.path.insert(0, str(HERE))

from diff_locator import DiffLocation, locate_first_diff

ROOT = HERE.parents[2]
REV = "0fbf411d7e785c4cd99e2459d5361e2c534d65f6"
CASES = ("0", "1", "4", "11", "86")
BASE_PAINT_FIELDS = ("seed ", "trapBudget ", "paintOrder ", "environmentFirst ", "map ", "edge ", "row ", "next ")

PROBE_FILES = (
    "SewerProbe.java",
    "RoomChecks.java",
    "RegionalPaintChecks.java",
    "TileSheetChecks.java",
    "SewerBossChecks.java",
    "SideRoomChecks.java",
)

JARS = {
    "com/badlogicgames/gdx/gdx/1.14.2": "a835710bb135c2c687723b9474d5620f8158af90a96e07ce492f6169d7eee8cc",
    "com/badlogicgames/gdx/gdx-freetype/1.14.2": "b046fa59cae2527c18f0b308b317d5f1e85563a91832dfb69462a112b0156d11",
    "com/badlogicgames/gdx/gdx-jnigen-loader/2.5.2": "df81f23cfd6785c52d35e108eeaa3930f559d4d2770a6102e75ca7bfa6f9f27a",
    "com/badlogicgames/gdx-controllers/gdx-controllers-core/2.2.4": "04da67627b1a3646ef8f214c91d296742a7c05597dbc2167aaab09cbdcc77470",
    "org/json/json/20170516": "813f37e4820f1854e8a4eb4f80df94bf1b1f2ec6c3b72692f23ab9a556256af6",
}


@dataclass(frozen=True)
class SampleSpec:
    key: str
    filename: str
    probe_file: str
    timeout: int


SAMPLES: tuple[SampleSpec, ...] = (
    SampleSpec("side-rooms", "side-rooms.txt", "SideRoomChecks.java", 120),
    SampleSpec("room-rolls", "room-rolls.txt", "RoomChecks.java", 30),
    SampleSpec("sewer-depth3", "sewer-depth3.txt", "SewerProbe.java", 120),
    SampleSpec("layouts", "layouts.txt", "SewerProbe.java", 120),
    SampleSpec("regional-layouts", "regional-layouts.txt", "SewerProbe.java", 120),
    SampleSpec("base-paint", "base-paint.txt", "SewerProbe.java", 120),
    SampleSpec("regional-paint", "regional-paint.txt", "RegionalPaintChecks.java", 180),
    SampleSpec("regional-rooms", "regional-rooms.txt", "RegionalPaintChecks.java", 120),
    SampleSpec("tile-sheet", "tile-sheet.txt", "TileSheetChecks.java", 120),
    SampleSpec("sewer-boss", "sewer-boss.txt", "SewerBossChecks.java", 120),
)
SAMPLE_BY_KEY = {spec.key: spec for spec in SAMPLES}


def sha256_bytes(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def normalize_ascii_lf(text: str) -> bytes:
    return text.replace("\r\n", "\n").encode("ascii")


def classpath(cache: Path) -> tuple[str, dict[str, str]]:
    cache.mkdir(parents=True, exist_ok=True)
    paths: list[str] = []
    jar_hashes: dict[str, str] = {}
    for coordinate, digest in JARS.items():
        _, name, version = coordinate.rsplit("/", 2)
        jar = cache / f"{name}-{version}.jar"
        if jar.exists():
            data = jar.read_bytes()
        else:
            url = f"https://repo.maven.apache.org/maven2/{coordinate}/{jar.name}"
            with urllib.request.urlopen(url, timeout=45) as response:
                data = response.read()
        actual = sha256_bytes(data)
        if actual != digest:
            print(f"PREFLIGHT ERROR: SHA-256 mismatch for {jar.name}: expected {digest}, got {actual}", file=sys.stderr)
            raise SystemExit(2)
        if not jar.exists():
            jar.write_bytes(data)
        paths.append(str(jar))
        jar_hashes[jar.name] = actual
    return os.pathsep.join(paths), jar_hashes


def hash_source_tree(work: Path, relative_files: list[str]) -> str:
    hasher = hashlib.sha256()
    for rel in relative_files:
        digest = sha256_bytes((work / rel).read_bytes())
        hasher.update(f"{rel}\n{digest}\n".encode("utf-8"))
    return hasher.hexdigest()


def compare_sample(sample_key: str, expected_text: str, actual_text: str) -> DiffLocation | None:
    return locate_first_diff(sample_key, expected_text, actual_text)


def _sample_command(sample_key: str, cp: str, seeds: list[str] | tuple[str, ...]) -> list[str]:
    full_cp = "classes" + os.pathsep + cp
    if sample_key == "side-rooms":
        return ["java", "-cp", full_cp, "SideRoomChecks"]
    if sample_key == "room-rolls":
        return ["java", "-cp", full_cp, "RoomChecks"]
    if sample_key == "sewer-depth3":
        return ["java", "-cp", full_cp, "ProbeMain", *seeds]
    if sample_key == "layouts":
        return ["java", "-DlayoutOnly=true", "-cp", full_cp, "ProbeMain", *map(str, range(101))]
    if sample_key == "regional-layouts":
        cases = [
            f"{seed},{depth},{mode}"
            for depth in range(1, 5)
            for mode in ("normal", "large")
            for seed in (*range(16), 17, 22)
        ]
        return ["java", "-DlayoutOnly=true", "-Dregional=true", "-cp", full_cp, "ProbeMain", *cases]
    if sample_key == "base-paint":
        return ["java", "-DbasePaint=true", "-cp", full_cp, "ProbeMain", *map(str, range(101))]
    if sample_key == "regional-paint":
        return ["java", "-cp", full_cp, "RegionalPaintChecks", "floors"]
    if sample_key == "regional-rooms":
        return ["java", "-cp", full_cp, "RegionalPaintChecks", "rooms"]
    if sample_key == "tile-sheet":
        return ["java", "-cp", full_cp, "com.shatteredpixel.shatteredpixeldungeon.tiles.TileSheetChecks"]
    if sample_key == "sewer-boss":
        return ["java", "-cp", full_cp, "SewerBossChecks"]
    raise ValueError(f"Unknown sample key: {sample_key}")


def _postprocess(sample_key: str, raw_text: str) -> str:
    if sample_key == "base-paint":
        return "".join(line for line in raw_text.splitlines(keepends=True) if line.startswith(BASE_PAINT_FIELDS))
    return raw_text


def _run_probe_twice(spec: SampleSpec, work: Path, cp: str, seeds: list[str] | tuple[str, ...]) -> tuple[bytes, str, str]:
    cmd = _sample_command(spec.key, cp, seeds)
    raw1 = subprocess.check_output(cmd, cwd=work, text=True, timeout=spec.timeout)
    raw2 = subprocess.check_output(cmd, cwd=work, text=True, timeout=spec.timeout)
    out1 = normalize_ascii_lf(_postprocess(spec.key, raw1))
    out2 = normalize_ascii_lf(_postprocess(spec.key, raw2))
    h1, h2 = sha256_bytes(out1), sha256_bytes(out2)
    if out1 != out2:
        diff = compare_sample(spec.key, out1.decode("ascii"), out2.decode("ascii"))
        msg = diff.format_message() if diff else f"[{spec.key}] non-deterministic replay ({h1} != {h2})"
        print(f"NON-DETERMINISTIC REPLAY: {msg}", file=sys.stderr)
        raise SystemExit(1)
    return out1, h1, h2


def replay(
    source: Path,
    work: Path,
    cp: str,
    jar_hashes: dict[str, str],
    seeds: list[str] | tuple[str, ...],
    selected: list[SampleSpec],
) -> tuple[dict[str, object], dict[str, tuple[bytes, str, str]]]:
    archive = work / "source.zip"
    modules = ["core", "SPD-classes", "services"]
    subprocess.run(
        ["git", "-C", str(source), "archive", "--format=zip", "-o", str(archive), REV, *(m + "/src/main/java" for m in modules)],
        check=True,
    )
    with zipfile.ZipFile(archive) as snapshot:
        snapshot.extractall(work)
    sources = sorted(p.relative_to(work).as_posix() for p in work.rglob("*.java"))
    upstream_tree_hash = hash_source_tree(work, sources)
    (work / "sources.txt").write_text("\n".join(sources), encoding="utf-8")
    probe_paths = [HERE / name for name in PROBE_FILES]
    probe_hashes = {p.name: sha256_bytes(p.read_bytes()) for p in probe_paths}
    subprocess.run(
        [
            "javac", "-J-XX:TieredStopAtLevel=1", "-J-Duser.language=en", "-J-Duser.country=US",
            "-encoding", "UTF-8", "-cp", cp, "-d", "classes", "@sources.txt", *map(str, probe_paths),
        ],
        cwd=work,
        check=True,
    )
    results: dict[str, tuple[bytes, str, str]] = {}
    for spec in selected:
        results[spec.key] = _run_probe_twice(spec, work, cp, seeds)

    input_manifest = {
        "upstream_commit": REV,
        "upstream_java_count": len(sources),
        "upstream_java_tree_sha256": upstream_tree_hash,
        "probe_sources_sha256": probe_hashes,
        "dependency_jars_sha256": jar_hashes,
        "selected_samples": [spec.key for spec in selected],
        "sewer_depth3_seeds": list(seeds),
    }
    input_manifest["combined_input_sha256"] = sha256_bytes(
        json.dumps(input_manifest, sort_keys=True, separators=(",", ":")).encode("utf-8")
    )
    return input_manifest, results


def _parse_only(values: list[str] | None) -> list[SampleSpec]:
    if not values:
        return list(SAMPLES)
    keys: list[str] = []
    for raw in values:
        for item in raw.split(","):
            key = item.strip()
            if not key:
                continue
            if key not in SAMPLE_BY_KEY:
                valid = ", ".join(SAMPLE_BY_KEY)
                print(f"PREFLIGHT ERROR: unknown sample key {key!r}; valid keys: {valid}", file=sys.stderr)
                raise SystemExit(2)
            if key not in keys:
                keys.append(key)
    return [SAMPLE_BY_KEY[k] for k in keys]


def _strip_windows_extended_prefix(path_str: str) -> tuple[str, bool]:
    if os.name != "nt":
        return path_str, False
    normalized = path_str.replace("/", "\\")
    upper = normalized.upper()
    if upper.startswith("\\\\?\\UNC\\"):
        return "\\\\" + normalized[8:], True
    if upper.startswith("\\\\?\\"):
        return normalized[4:], True
    return normalized, False


def _canonical_path_key(path: Path) -> str:
    raw = os.fspath(path)
    _, had_extended = _strip_windows_extended_prefix(raw)
    resolved = os.path.realpath(os.path.abspath(raw))
    stripped, _ = _strip_windows_extended_prefix(resolved)
    if os.name == "nt" and not had_extended:
        # Standard Win32 file open strips trailing dots/spaces from path segments.
        drive, tail = os.path.splitdrive(stripped)
        parts = tail.split("\\")
        cleaned = [part if part in ("", ".", "..") else part.rstrip(" .") for part in parts]
        stripped = drive + "\\".join(cleaned)
    return os.path.normcase(os.path.normpath(stripped))


def paths_refer_to_same_file(left: Path, right: Path) -> bool:
    try:
        if os.path.samefile(left, right):
            return True
    except OSError:
        pass
    left_key = _canonical_path_key(left)
    right_key = _canonical_path_key(right)
    if left_key == right_key:
        return True
    # Catch non-existent files in the same physical directory accessed via distinct mount/subst prefixes.
    left_parent, left_name = os.path.split(left_key)
    right_parent, right_name = os.path.split(right_key)
    if left_name and left_name == right_name and left_parent and right_parent:
        try:
            if os.path.samefile(left_parent, right_parent):
                return True
        except OSError:
            pass
    return False


def protected_sample_paths(expected_dir: Path, default_dir: Path = HERE) -> list[Path]:
    # Protect every sample file (selected or unselected) in both the default and custom expected directories.
    protected: list[Path] = []
    for directory in (default_dir, expected_dir):
        for spec in SAMPLES:
            candidate = directory / spec.filename
            if not any(paths_refer_to_same_file(candidate, existing) for existing in protected):
                protected.append(candidate)
    return protected


def validate_report_path(
    report_path: Path | None,
    expected_dir: Path,
    default_dir: Path = HERE,
) -> Path | None:
    if report_path is None:
        return None
    if report_path.exists() and report_path.is_dir():
        raise ValueError(f"--report-json path {report_path} points to a directory; expected a file path")
    for protected in protected_sample_paths(expected_dir, default_dir=default_dir):
        if paths_refer_to_same_file(report_path, protected):
            raise ValueError(
                f"--report-json path {report_path} conflicts with protected sample fixture {protected}"
            )
    return report_path


def _write_report(
    path: Path | None,
    payload: dict[str, object],
    *,
    expected_dir: Path = HERE,
    default_dir: Path = HERE,
) -> None:
    if path is None:
        return
    validate_report_path(path, expected_dir=expected_dir, default_dir=default_dir)
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(payload, indent=2, sort_keys=True) + "\n", encoding="utf-8")


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", type=Path, default=ROOT.parent / "shattered-pixel-dungeon")
    parser.add_argument("--cache", type=Path, default=ROOT / "artifacts/map-probe")
    parser.add_argument("--expected-dir", type=Path, default=HERE)
    parser.add_argument("--only", action="append", help="Comma-separated sample keys to replay")
    parser.add_argument("--print-hashes", action="store_true", help="Print input and per-sample SHA-256 digests")
    parser.add_argument("--report-json", type=Path, help="Write structured replay/hash/diff report as JSON")
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--generate", action="store_true")
    mode.add_argument("--survey", action="store_true")
    args = parser.parse_args(argv)

    selected = _parse_only(args.only)
    if args.generate and not paths_refer_to_same_file(args.expected_dir, HERE):
        print("PREFLIGHT ERROR: --generate cannot be combined with a custom --expected-dir", file=sys.stderr)
        raise SystemExit(2)
    try:
        validate_report_path(args.report_json, expected_dir=args.expected_dir, default_dir=HERE)
    except ValueError as exc:
        print(f"PREFLIGHT ERROR: {exc}", file=sys.stderr)
        raise SystemExit(2)

    try:
        actual_head = subprocess.check_output(["git", "-C", str(args.source), "rev-parse", "HEAD"], text=True).strip()
    except subprocess.CalledProcessError as exc:
        print(f"PREFLIGHT ERROR: unable to read git HEAD from {args.source}: {exc}", file=sys.stderr)
        raise SystemExit(2)
    if actual_head != REV:
        print(f"PREFLIGHT ERROR: Expected upstream HEAD {REV}, got {actual_head}", file=sys.stderr)
        raise SystemExit(2)

    seeds: list[str] | tuple[str, ...] = list(map(str, range(101))) if args.survey else CASES
    cp, jar_hashes = classpath(args.cache.resolve())
    with tempfile.TemporaryDirectory() as tmp:
        input_manifest, results = replay(args.source, Path(tmp), cp, jar_hashes, seeds, selected)

    expected_dir = args.expected_dir.resolve()
    sample_reports: dict[str, dict[str, object]] = {}
    first_mismatch: DiffLocation | None = None

    for spec in selected:
        actual_bytes, h1, h2 = results[spec.key]
        expected_path = expected_dir / spec.filename
        if args.survey and spec.key == "sewer-depth3":
            sample_reports[spec.key] = {
                "file": spec.filename,
                "bytes": len(actual_bytes),
                "run1_sha256": h1,
                "run2_sha256": h2,
                "matched": True,
                "survey_only": True,
            }
            continue
        if args.generate:
            expected_path.write_bytes(actual_bytes)
            exp_hash = sha256_bytes(expected_path.read_bytes())
            sample_reports[spec.key] = {
                "file": spec.filename,
                "bytes": len(actual_bytes),
                "run1_sha256": h1,
                "run2_sha256": h2,
                "expected_sha256": exp_hash,
                "matched": True,
            }
            continue

        if not expected_path.exists():
            print(f"PREFLIGHT ERROR: missing expected fixture {expected_path}", file=sys.stderr)
            raise SystemExit(2)
        expected_bytes = expected_path.read_bytes()
        expected_hash = sha256_bytes(expected_bytes)
        diff = compare_sample(spec.key, expected_bytes.decode("ascii"), actual_bytes.decode("ascii"))
        matched = diff is None and expected_bytes == actual_bytes
        entry: dict[str, object] = {
            "file": spec.filename,
            "bytes": len(actual_bytes),
            "run1_sha256": h1,
            "run2_sha256": h2,
            "expected_sha256": expected_hash,
            "matched": matched,
        }
        if diff is not None:
            entry["diff"] = diff.to_dict()
            if first_mismatch is None:
                first_mismatch = diff
        sample_reports[spec.key] = entry

    combined_output_sha256 = sha256_bytes(
        "".join(f"{spec.filename}\n{results[spec.key][1]}\n" for spec in sorted(selected, key=lambda s: s.filename)).encode("utf-8")
    )
    report: dict[str, object] = {
        "inputs": input_manifest,
        "outputs_combined_sha256": combined_output_sha256,
        "samples": sample_reports,
        "matched": first_mismatch is None,
        "first_mismatch": first_mismatch.to_dict() if first_mismatch else None,
    }
    try:
        _write_report(args.report_json, report, expected_dir=expected_dir, default_dir=HERE)
    except ValueError as exc:
        print(f"PREFLIGHT ERROR: {exc}", file=sys.stderr)
        raise SystemExit(2)

    if args.print_hashes:
        print(f"INPUT  upstream={REV} java_files={input_manifest['upstream_java_count']} tree_sha256={input_manifest['upstream_java_tree_sha256']}")
        print(f"INPUT  combined_sha256={input_manifest['combined_input_sha256']}")
        for spec in selected:
            r = sample_reports[spec.key]
            print(
                f"SAMPLE {spec.filename:22s} run1={r['run1_sha256']} run2={r['run2_sha256']} "
                f"exp={r.get('expected_sha256', '-')!s} match={r['matched']}"
            )
        print(f"OUTPUT combined_sha256={combined_output_sha256}")

    if first_mismatch is not None:
        print(f"MISMATCH: {first_mismatch.format_message()}", file=sys.stderr)
        raise SystemExit(1)

    if not args.only:
        print(
            "Room, layout, base paint, regional paint, tile sheet and sewer boss checks passed "
            "(101 base + 76 regional + 41 rooms + 7 tiles + 32 boss + 128 decks + 33 room sizes + 132 side rooms + 32 mazes)"
        )
    if args.survey and "sewer-depth3" in results:
        text = results["sewer-depth3"][0].decode("ascii")
        attempts = [int(s.split()[1]) for s in text.splitlines() if s.startswith("attempts ")]
        print(f"Retried {sum(n > 1 for n in attempts)}/{len(attempts)}, max {max(attempts)}")
    if "sewer-depth3" in results:
        print(f"JVM replay passed for {len(seeds)} seeds")
    elif args.only:
        print(f"JVM replay passed for {len(selected)} selected sample(s): {', '.join(s.key for s in selected)}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
