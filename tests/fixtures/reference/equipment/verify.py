"""Rebuild the P3-02 equipment samples directly from the pinned Java sources."""
import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import zipfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[3]
sys.path.insert(0, str(ROOT / "tools/reference/items"))
import verify_catalog as reference

SAMPLES = {
    "EquipmentStatsProbe": "7968518ae568bef2861ce4e6b8d3f357d22bdd59181f1658d3e681986a6c4a33",
    "SecondaryWeaponProbe": "04d53ebb50298c63cbc69ebfe6cfc617f6b4f20ada8bcc4d07bf3812664be44c",
    "EquipmentBonusProbe": "00717d1bf7aaa332420dc35473d0f0cf17929a33fdabc18c0df1844ac645363b",
    "SpiritBowProbe": "5da540520bb364c60fa852cdaedd0d6d9a8b3412f83b41d284a7d36cfb11ee88",
    "EquipmentProbe": "11c2f10571f4a880ed5647ebd30ed85dcbace0407de00284273aaaaff7b7128a",
    "ClassArmorProbe": "56ff3c4bc5cc239a6eb43108e2219657362245087a9a69520c6f4ed0a512b0ec",
}


def check(work: Path) -> None:
    repo = ROOT.parent / "shattered-pixel-dungeon"
    rev = reference.verify_upstream_head(repo)
    cp, _ = reference.classpath(ROOT / "artifacts/map-probe")
    archive = work / "source.zip"
    subprocess.run(["git", "-C", repo, "archive", "--format=zip", "-o", archive,
                    rev, *reference.JAVA_MODULES], check=True)
    with zipfile.ZipFile(archive) as snapshot:
        snapshot.extractall(work)
    sources = sorted(p.relative_to(work).as_posix() for p in work.rglob("*.java"))
    if reference.hash_source_tree(work, sources) != reference.UPSTREAM_JAVA_TREE_SHA256:
        raise ValueError("Unexpected upstream Java sources.")
    (work / "sources.txt").write_text("\n".join(sources), encoding="utf-8")
    subprocess.run(["javac", "-J-XX:TieredStopAtLevel=1", "-encoding", "UTF-8", "-cp", cp,
                    "-d", "classes", "@sources.txt", *(HERE / f"{name}.java" for name in SAMPLES)], cwd=work, check=True)
    for name, expected in SAMPLES.items():
        command = ["java", "-cp", "classes" + os.pathsep + cp, name]
        if name == "EquipmentStatsProbe":
            catalog = json.loads((ROOT / "tools/reference/items/item-catalog.json").read_text(encoding="utf-8"))
            command.extend(f"{row['id']}={row['class_name']}" for row in catalog["playable_entries"]
                           if row["p3_owner"] == "P3-02" and row["category"] != "misc_equipment")
        first, second = (subprocess.check_output(command, cwd=work, timeout=120) for _ in range(2))
        if first != second:
            raise ValueError("Equipment results differ between JVM runs.")
        if name == "EquipmentStatsProbe" and first.decode() != (HERE / "stats.tsv").read_text(encoding="utf-8"):
            raise ValueError("The managed equipment fixture differs from the original JVM output.")
        digest = hashlib.sha256(first).hexdigest()
        print(f"{rev} | {name} | {len(first.splitlines())} items | {digest}")
        if digest != expected:
            raise ValueError(f"Unexpected digest for {name}.")


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as directory:
        check(Path(directory))
