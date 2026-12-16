"""Cross-check SPD 4.0.3 action declarations against the catalog without using its metadata."""
import argparse
import io
import json
from pathlib import Path
import re
import subprocess
import zipfile

from verify_catalog import HERE, ROOT, REV, PROBE_SNAPSHOT_SHA256, sha256_bytes


def declarations(text: str, owner: str) -> tuple[set[str], set[str]]:
    """Read literal adds/removes from the pinned actions(Hero) method, not sibling classes."""
    match = re.search(r"\bclass\s+" + re.escape(owner) + r"\b[^{]*\{", text)
    if not match:
        return set(), set()
    # The fixed source uses matching indentation at class and method closing braces.
    indent = re.search(r"(?m)^[ \t]*", text[text.rfind("\n", 0, match.start()) + 1:])[0]
    body = text[match.end():].split("\n" + indent + "}", 1)[0]
    method = re.search(r"(?m)^([ \t]*)public ArrayList<String> actions\(\s*Hero hero\s*\)\s*\{", body)
    if not method or len(method[1]) != len(indent) + 1:
        return set(), set()
    code = body[method.end():].split("\n" + method[1] + "}", 1)[0]

    def tokens(op: str) -> set[str]:
        calls = re.findall(r"actions\." + op + r"\s*\(([^;]+)\);", code)
        return set(re.findall(r"\bAC_(\w+)", " ".join(calls)))

    return tokens("add"), tokens("remove")


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", type=Path, default=ROOT.parent / "shattered-pixel-dungeon")
    parser.add_argument("--catalog", type=Path, default=HERE / "item-catalog.json")
    args = parser.parse_args()
    probe = (HERE / "probe-snapshot.json").read_bytes()
    if sha256_bytes(probe) != PROBE_SNAPSHOT_SHA256:
        raise ValueError("Untrusted item hierarchy")
    classes = {row["class"]: row for row in json.loads(probe)["item_classes"]}
    archive = subprocess.check_output(["git", "-C", str(args.source), "archive", "--format=zip",
                                       REV, "core/src/main/java"])
    methods = {}
    with zipfile.ZipFile(io.BytesIO(archive)) as source:
        for name, row in classes.items():
            owner = name.split(".")[-1].split("$")[-1]
            if not owner.isdigit():
                methods[name] = declarations(source.read(row["source_file"]).decode(), owner)

    count = sum(bool(added or removed) for added, removed in methods.values())
    if count != 51:
        raise ValueError(f"Expected 51 action methods with literal mutations, found {count}")
    errors = []
    entries = json.loads(args.catalog.read_bytes())["playable_entries"]
    if len(entries) != 334 or len({e["id"] for e in entries}) != 334:
        raise ValueError("Expected 334 distinct catalog entries")
    for entry in entries:
        name = entry["class_name"]
        lineage = []
        while name in classes:
            lineage.append(name)
            name = classes[name]["super"]
        expected = set()
        for name in reversed(lineage):
            added, removed = methods.get(name, (set(), set()))
            expected.update(added)
            # Pickaxe suppresses these only while mining.
            if not name.endswith(".Pickaxe"):
                expected.difference_update(removed)
        if "EQUIP" not in expected:
            expected.discard("UNEQUIP")
        # DROP/THROW are replaced by some pickup-only or special inventory paths.
        expected -= {"DROP", "THROW"}
        if entry["id"] == "ankh__blessed":
            expected.discard("BLESS")
        actual = set(entry["behavior"]["actions"])
        for action in sorted(expected - actual):
            errors.append(f"{entry['id']}: missing {action}")
        for action in sorted((actual - expected) & {"EQUIP", "UNEQUIP"}):
            errors.append(f"{entry['id']}: unexpected {action}")
    print(f"{len(entries)} entries, {count} action declarations, {len(errors)} differences")
    for error in errors:
        print(error)
    return int(bool(errors))


if __name__ == "__main__":
    raise SystemExit(main())
