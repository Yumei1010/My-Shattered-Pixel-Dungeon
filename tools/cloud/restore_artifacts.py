"""Restore the three P5 handoff items from a ZIP or an extracted directory."""
import argparse
import hashlib
import shutil
import stat
import tempfile
import zipfile
from pathlib import Path, PurePosixPath


REPO = Path(__file__).resolve().parents[2]
STEAM, AUDIT, R9 = "Steam-Sewers-01", "Audit-01", "P5-07-R9.zip"
ITEMS = (STEAM, AUDIT, R9)
# docs/execution/submissions/P5-07.md 对应的原始归档，按原字节校验，不重新压缩。
R9_SHA256 = "5655a99fa27de67eb73376cd62775456d4e3a8b73df46e4860b8ec3c7b13b9ff"


def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def regular_files(path):
    if path.is_symlink():
        raise ValueError(f"Unexpected symlink: {path}")
    if path.is_file():
        yield path
    elif path.is_dir():
        for child in path.iterdir():
            yield from regular_files(child)
    else:
        raise ValueError(f"Missing or non-regular file: {path}")


def copy_directory(source, stage):
    for part in ("artifacts", "p5"):
        child = source / part
        if child.is_symlink():
            raise ValueError(f"Unexpected symlink: {child}")
        if child.is_dir():
            source = child
    for item in ITEMS:
        for path in regular_files(source / item):
            target = stage / path.relative_to(source)
            target.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(path, target)


def copy_zip(source, stage):
    # 允许顶层工程文件夹，但禁止从多个根目录拼出一套看似完整的资料。
    roots = set()
    with zipfile.ZipFile(source) as archive:
        for entry in archive.infolist():
            path = PurePosixPath(entry.filename)
            if path.is_absolute() or ".." in path.parts or "\\" in entry.filename or ":" in entry.filename:
                raise ValueError(f"Unsafe archive path: {path}")
            if not path.parts or entry.is_dir():
                continue
            parts = path.parts
            start = 0
            if parts[0] == "p5":
                start = 1
            elif "artifacts" in parts:
                start = parts.index("artifacts") + 2
                if parts[start - 1:start] != ("p5",):
                    continue
            if start >= len(parts) or parts[start] not in ITEMS:
                continue
            roots.add(parts[:start])
            if len(roots) > 1 or stat.S_IFMT(entry.external_attr >> 16) not in (0, stat.S_IFREG):
                raise ValueError(f"Ambiguous root or unsafe archive entry: {path}")
            target = stage.joinpath(*parts[start:])
            target.parent.mkdir(parents=True, exist_ok=True)
            if entry.file_size > shutil.disk_usage(stage).free:
                raise ValueError("Insufficient space to unpack evidence.")
            with archive.open(entry) as reader, target.open("xb") as writer:
                shutil.copyfileobj(reader, writer, 1024 * 1024)


def manifest(path):
    return {p.relative_to(path): digest(p) for p in regular_files(path)}


def restore(source, repo=REPO):
    dest = repo / "artifacts" / "p5"
    for path in (source, dest.parent, dest):
        if path.is_symlink():
            raise ValueError(f"Unexpected symlink: {path}")
    # 同一文件系统内暂存，检查入口、摘要和所有冲突后再移动到实际路径。
    with tempfile.TemporaryDirectory(dir=repo, prefix=".restore-") as temp:
        stage = Path(temp)
        (copy_directory if source.is_dir() else copy_zip)(source, stage)
        for entry in (stage / STEAM / "index.html", stage / AUDIT / "viewer/index.html"):
            if not entry.is_file() or not entry.stat().st_size:
                raise ValueError(f"Missing or empty entry: {entry.relative_to(stage)}")
        if not (stage / R9).is_file() or digest(stage / R9) != R9_SHA256:
            raise ValueError(f"Missing or incorrect SHA-256: {R9}")

        missing = []
        for name in ITEMS:
            target = dest / name
            if not target.exists() and not target.is_symlink():
                missing.append(name)
            elif manifest(target) != manifest(stage / name):
                raise ValueError(f"Existing evidence differs: {target}")
        dest.mkdir(parents=True, exist_ok=True)
        for name in missing:
            (stage / name).rename(dest / name)
        return missing


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    args = parser.parse_args()
    try:
        added = restore(args.source)
    except (OSError, ValueError, RuntimeError, zipfile.BadZipFile) as error:
        parser.error(str(error))
    print(f"P5 evidence OK: {len(added)} restored, {len(ITEMS) - len(added)} unchanged.")
