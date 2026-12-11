"""Derive GFramework JSON tables from the pinned, unmodified SPD asset bank."""

import argparse
import hashlib
import json
from pathlib import Path
import sys


ROOT = Path(__file__).resolve().parents[2]
SOURCE_COMMIT = "0fbf411d7e785c4cd99e2459d5361e2c534d65f6"
MODULES = ("actors", "items", "journal", "levels", "misc", "plants", "scenes", "ui", "windows")
LANGUAGES = {"eng": "", "zhs": "_zh", "zht": "_zh-hant"}
WHITESPACE = " \t\f"


def sha256(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def json_bytes(value: object) -> bytes:
    return (json.dumps(value, ensure_ascii=False, indent=2) + "\n").encode("utf-8")


def unescape(text: str) -> str:
    """Java properties escapes, rather than JSON or Python string escapes."""
    result = []
    index = 0
    while index < len(text):
        char = text[index]
        index += 1
        if char != "\\":
            result.append(char)
            continue
        if index == len(text):
            raise ValueError("Trailing backslash in a logical property line.")
        char = text[index]
        index += 1
        if char == "u":
            digits = text[index:index + 4]
            if len(digits) != 4 or any(c not in "0123456789abcdefABCDEF" for c in digits):
                raise ValueError("Invalid Unicode escape in properties.")
            result.append(chr(int(digits, 16)))
            index += 4
        else:
            result.append({"t": "\t", "n": "\n", "r": "\r", "f": "\f"}.get(char, char))
    # Java properties represents non-BMP characters as UTF-16 surrogate pairs.
    return "".join(result).encode("utf-16-le", "surrogatepass").decode("utf-16-le")


def parse_properties(data: bytes) -> dict[str, str]:
    result = {}
    pending = ""
    continuing = False
    # Only CR / LF delimit properties lines; str.splitlines also splits text controls.
    lines = data.decode("utf-8").replace("\r\n", "\n").replace("\r", "\n").split("\n")
    for line in lines:
        line = line.lstrip(WHITESPACE)
        if not continuing and (not line or line.startswith(("#", "!"))):
            continue
        line = pending + line
        backslashes = len(line) - len(line.rstrip("\\"))
        continuing = backslashes % 2 == 1
        if continuing:
            pending = line[:-1]
            continue
        pending = ""
        end = 0
        escaped = False
        while end < len(line):
            char = line[end]
            if not escaped and (char in "=:" or char in WHITESPACE):
                break
            escaped = not escaped if char == "\\" else False
            end += 1
        start = end
        while start < len(line) and line[start] in WHITESPACE:
            start += 1
        if start < len(line) and line[start] in "=:":
            start += 1
        while start < len(line) and line[start] in WHITESPACE:
            start += 1
        key, value = unescape(line[:end]), unescape(line[start:])
        if key in result:
            raise ValueError(f"Duplicate property key: {key}")
        result[key] = value
    if continuing:
        raise ValueError("Unterminated properties continuation.")
    return result


def build() -> tuple[dict[Path, bytes], dict]:
    asset_root = ROOT / "assets/shattered"
    asset_manifest = json.loads((asset_root / "manifest.json").read_text(encoding="utf-8"))
    if asset_manifest["source_commit"] != SOURCE_COMMIT:
        raise ValueError("Asset bank is not at the pinned localization source commit.")
    source_entries = {entry["path"]: entry for entry in asset_manifest["files"]}
    outputs = {}
    tables = {}
    entries = []
    for language, suffix in LANGUAGES.items():
        for module in MODULES:
            source_path = f"messages/{module}/{module}{suffix}.properties"
            source = (asset_root / source_path).read_bytes()
            entry = source_entries[source_path]
            git_blob = hashlib.sha1(b"blob " + str(len(source)).encode("ascii") + b"\0" + source).hexdigest()
            if sha256(source) != entry["sha256"] or git_blob != entry["git_blob"]:
                raise ValueError(f"Source asset hash mismatch: {source_path}")
            table = parse_properties(source)
            tables[language, module] = table
            path = Path(f"resource/localization/{language}/{module}.json")
            output = json_bytes(table)
            outputs[path] = output
            entries.append({
                "language": language,
                "module": module,
                "source_path": entry["source_path"],
                "source_git_blob": entry["git_blob"],
                "source_sha256": entry["sha256"],
                "path": path.as_posix(),
                "sha256": sha256(output),
                "keys": len(table),
                "missing_english_keys": sorted(tables["eng", module].keys() - table.keys()),
                "extra_translation_keys": sorted(table.keys() - tables["eng", module].keys()),
            })
    manifest = {
        "schema_version": 1,
        "source_repository": asset_manifest["source_repository"],
        "source_commit": SOURCE_COMMIT,
        "source_version": asset_manifest["source_version"],
        "generator": "tools/localization/convert_messages.py",
        "format": "UTF-8 JSON object of original message keys to decoded strings; LF; no BOM",
        "languages": {"eng": "en", "zhs": "zh_CN", "zht": "zh_TW"},
        "fallback_language": "eng",
        "fallback_materialized": False,
        "files": entries,
    }
    outputs[Path("resource/catalog/shattered_localization.json")] = json_bytes(manifest)
    return outputs, manifest


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="Check all derived files without writing them.")
    args = parser.parse_args()
    try:
        outputs, manifest = build()
        expected_tables = {path for path in outputs if path.parent.parent == Path("resource/localization")}
        actual_tables = {path.relative_to(ROOT) for path in (ROOT / "resource/localization").rglob("*.json")}
        unexpected = sorted(actual_tables - expected_tables)
        if unexpected:
            raise ValueError(f"Unexpected localization JSON files: {unexpected}")
        for path, data in outputs.items():
            target = ROOT / path
            if args.check:
                if not target.is_file() or target.read_bytes() != data:
                    raise ValueError(f"Derived file missing or different: {path}")
            else:
                target.parent.mkdir(parents=True, exist_ok=True)
                target.write_bytes(data)
        print(f"Localization {'CHECK' if args.check else 'GENERATE'} PASS: 27 tables; source {SOURCE_COMMIT}")
        for language in LANGUAGES:
            entries = [entry for entry in manifest["files"] if entry["language"] == language]
            print(f"{language}: {sum(entry['keys'] for entry in entries)} keys; "
                  f"{sum(len(entry['missing_english_keys']) for entry in entries)} missing English keys; "
                  f"{sum(len(entry['extra_translation_keys']) for entry in entries)} extra translation keys")
        return 0
    except (OSError, ValueError, KeyError) as error:
        print(f"Localization conversion failed: {error}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())
