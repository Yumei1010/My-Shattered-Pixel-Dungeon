"""Strictly read-only verifier for P1-02 item & recipe catalog against pinned SPD v4.0.3."""
from __future__ import annotations

import argparse
import hashlib
import io
import json
import os
from pathlib import Path
import re
import subprocess
import sys
import tempfile
import urllib.error
import urllib.request
import zipfile

HERE = Path(__file__).resolve().parent
if str(HERE) not in sys.path:
    sys.path.insert(0, str(HERE))

from catalog_metadata import action_conditions  # noqa: E402

ROOT = HERE.parents[2]

REV = "0fbf411d7e785c4cd99e2459d5361e2c534d65f6"
UPSTREAM_JAVA_COUNT = 1306
UPSTREAM_JAVA_TREE_SHA256 = "b608b04f86a04b8a0f9a247945faaff4c4fb9102ab491b27f72c41a4bfda31d4"
PROBE_SOURCE_SHA256 = "236288e7af76818d7f78568122477ff145c9ebe3791ffcfe96eaeb1a63f0d9b2"
PROBE_SNAPSHOT_SHA256 = "ac63ed1988808c5a85af5f9e7241b624ed7d28229801f1c41c01fb73bd8901aa"

PKG = "com.shatteredpixel.shatteredpixeldungeon."
JAVA_MODULES = ("core/src/main/java", "SPD-classes/src/main/java", "services/src/main/java")
CSHARP_CONST_RE = re.compile(r'public\s+const\s+string\s+(\w+)\s*=\s*"([^"]+)"\s*;')

JARS = {
    "com/badlogicgames/gdx/gdx/1.14.2": "a835710bb135c2c687723b9474d5620f8158af90a96e07ce492f6169d7eee8cc",
    "com/badlogicgames/gdx/gdx-freetype/1.14.2": "b046fa59cae2527c18f0b308b317d5f1e85563a91832dfb69462a112b0156d11",
    "com/badlogicgames/gdx/gdx-jnigen-loader/2.5.2": "df81f23cfd6785c52d35e108eeaa3930f559d4d2770a6102e75ca7bfa6f9f27a",
    "com/badlogicgames/gdx-controllers/gdx-controllers-core/2.2.4": "04da67627b1a3646ef8f214c91d296742a7c05597dbc2167aaab09cbdcc77470",
    "org/json/json/20170516": "813f37e4820f1854e8a4eb4f80df94bf1b1f2ec6c3b72692f23ab9a556256af6",
}

EXPECTED_COUNTS: dict[str, int] = {
    "total_item_classes": 372,
    "catalog_playable_classes": 287,
    "outside_catalog_playable_classes": 17,
    "playable_classes": 304,
    "excluded_classes": 68,
    "behavior_variants_added": 30,
    "playable_entries": 334,
    "recipe_classes": 41,
    "concrete_registered_recipes": 39,
    "abstract_recipes": 2,
    "non_alchemy_transformations": 23,
    "equipment_modifiers": 48,
    "weapon_enchantments_and_curses": 27,
    "armor_glyphs_and_curses": 21,
    "generator_categories": 23,
    "catalog_groups": 22,
    "static_maps": 6,
    "csharp_definition_ids": 90,
}

EXCLUSION_CATEGORY_COUNTS: dict[str, int] = {
    "abstract_class": 23,
    "non_abstract_base_class": 9,
    "placeholder_stub": 10,
    "anonymous_ui_or_recipe_stub": 12,
    "internal_transient_or_vfx_helper": 12,
    "legacy_unobtainable_artifact": 2,
}

OUTSIDE_CATALOG_CLASSES_17: frozenset[str] = frozenset({
    f"{PKG}actors.hero.Belongings$Backpack",
    f"{PKG}actors.mobs.npcs.VaultMirror$MirrorSword",
    f"{PKG}items.Honeypot$ShatteredPot",
    f"{PKG}items.LostBackpack",
    f"{PKG}items.artifacts.DriedRose$Petal",
    f"{PKG}items.artifacts.TimekeepersHourglass$sandBag",
    f"{PKG}items.bombs.Bomb$DoubleBomb",
    f"{PKG}items.food.Blandfruit$Chunks",
    f"{PKG}items.food.Pasty$FishLeftover",
    f"{PKG}items.journal.AlchemyPage",
    f"{PKG}items.journal.GuidePage",
    f"{PKG}items.journal.Guidebook",
    f"{PKG}items.journal.RegionLorePage$Sewers",
    f"{PKG}items.journal.RegionLorePage$Prison",
    f"{PKG}items.journal.RegionLorePage$Caves",
    f"{PKG}items.journal.RegionLorePage$City",
    f"{PKG}items.journal.RegionLorePage$Halls",
})

EXPECTED_EXCLUDED_CATEGORIES_68: dict[str, str] = {
    f"{PKG}items.EquipableItem": "abstract_class",
    f"{PKG}items.KindOfWeapon": "abstract_class",
    f"{PKG}items.KindofMisc": "abstract_class",
    f"{PKG}items.armor.ClassArmor": "abstract_class",
    f"{PKG}items.journal.DocumentPage": "abstract_class",
    f"{PKG}items.keys.Key": "abstract_class",
    f"{PKG}items.potions.brews.Brew": "abstract_class",
    f"{PKG}items.potions.elixirs.Elixir": "abstract_class",
    f"{PKG}items.remains.RemainsItem": "abstract_class",
    f"{PKG}items.scrolls.InventoryScroll": "abstract_class",
    f"{PKG}items.scrolls.Scroll": "abstract_class",
    f"{PKG}items.scrolls.exotic.ExoticScroll": "abstract_class",
    f"{PKG}items.spells.InventorySpell": "abstract_class",
    f"{PKG}items.spells.Spell": "abstract_class",
    f"{PKG}items.spells.TargetedSpell": "abstract_class",
    f"{PKG}items.stones.InventoryStone": "abstract_class",
    f"{PKG}items.stones.Runestone": "abstract_class",
    f"{PKG}items.trinkets.Trinket": "abstract_class",
    f"{PKG}items.wands.DamageWand": "abstract_class",
    f"{PKG}items.wands.Wand": "abstract_class",
    f"{PKG}items.weapon.Weapon": "abstract_class",
    f"{PKG}items.weapon.missiles.MissileWeapon": "abstract_class",
    f"{PKG}items.weapon.missiles.darts.TippedDart": "abstract_class",
    f"{PKG}items.Item": "non_abstract_base_class",
    f"{PKG}items.armor.Armor": "non_abstract_base_class",
    f"{PKG}items.artifacts.Artifact": "non_abstract_base_class",
    f"{PKG}items.bags.Bag": "non_abstract_base_class",
    f"{PKG}items.potions.Potion": "non_abstract_base_class",
    f"{PKG}items.potions.exotic.ExoticPotion": "non_abstract_base_class",
    f"{PKG}items.rings.Ring": "non_abstract_base_class",
    f"{PKG}items.weapon.melee.MeleeWeapon": "non_abstract_base_class",
    f"{PKG}plants.Plant$Seed": "non_abstract_base_class",
    f"{PKG}items.food.MysteryMeat$PlaceHolder": "placeholder_stub",
    f"{PKG}items.potions.Potion$PlaceHolder": "placeholder_stub",
    f"{PKG}items.scrolls.Scroll$PlaceHolder": "placeholder_stub",
    f"{PKG}items.stones.Runestone$PlaceHolder": "placeholder_stub",
    f"{PKG}items.trinkets.Trinket$PlaceHolder": "placeholder_stub",
    f"{PKG}items.trinkets.TrinketCatalyst$RandomTrinket": "placeholder_stub",
    f"{PKG}items.wands.Wand$PlaceHolder": "placeholder_stub",
    f"{PKG}items.weapon.missiles.MissileWeapon$PlaceHolder": "placeholder_stub",
    f"{PKG}plants.Plant$Seed$PlaceHolder": "placeholder_stub",
    f"{PKG}windows.WndBag$Placeholder": "placeholder_stub",
    f"{PKG}actors.hero.abilities.cleric.Trinity$WndItemtypeSelect$1": "anonymous_ui_or_recipe_stub",
    f"{PKG}actors.hero.abilities.cleric.Trinity$WndItemtypeSelect$2": "anonymous_ui_or_recipe_stub",
    f"{PKG}items.potions.Potion$SeedToPotion$1": "anonymous_ui_or_recipe_stub",
    f"{PKG}ui.ItemSlot$1": "anonymous_ui_or_recipe_stub",
    f"{PKG}ui.ItemSlot$2": "anonymous_ui_or_recipe_stub",
    f"{PKG}ui.ItemSlot$3": "anonymous_ui_or_recipe_stub",
    f"{PKG}ui.ItemSlot$4": "anonymous_ui_or_recipe_stub",
    f"{PKG}ui.ItemSlot$5": "anonymous_ui_or_recipe_stub",
    f"{PKG}ui.ItemSlot$6": "anonymous_ui_or_recipe_stub",
    f"{PKG}ui.QuickRecipe$3": "anonymous_ui_or_recipe_stub",
    f"{PKG}ui.QuickRecipe$4": "anonymous_ui_or_recipe_stub",
    f"{PKG}windows.WndCombo$1": "anonymous_ui_or_recipe_stub",
    f"{PKG}actors.hero.spells.HolyLance$HolyLanceVFX": "internal_transient_or_vfx_helper",
    f"{PKG}actors.mobs.GnollGeomancer$Boulder": "internal_transient_or_vfx_helper",
    f"{PKG}actors.mobs.Tengu$BombAbility$BombItem": "internal_transient_or_vfx_helper",
    f"{PKG}actors.mobs.Tengu$ShockerAbility$ShockerItem": "internal_transient_or_vfx_helper",
    f"{PKG}items.bombs.Bomb$ConjuredBomb": "internal_transient_or_vfx_helper",
    f"{PKG}items.wands.WandOfRegrowth$Dewcatcher$Seed": "internal_transient_or_vfx_helper",
    f"{PKG}items.wands.WandOfRegrowth$Seedpod$Seed": "internal_transient_or_vfx_helper",
    f"{PKG}items.weapon.SpiritBow$SpiritArrow": "internal_transient_or_vfx_helper",
    f"{PKG}items.weapon.curses.Explosive$ExplosiveCurseBomb": "internal_transient_or_vfx_helper",
    f"{PKG}plants.BlandfruitBush$Seed": "internal_transient_or_vfx_helper",
    f"{PKG}sprites.ScorpioSprite$ScorpioShot": "internal_transient_or_vfx_helper",
    f"{PKG}sprites.TenguSprite$TenguShuriken": "internal_transient_or_vfx_helper",
    f"{PKG}items.artifacts.CapeOfThorns": "legacy_unobtainable_artifact",
    f"{PKG}items.artifacts.LloydsBeacon": "legacy_unobtainable_artifact",
}

MULTI_VARIANT_COUNTS_8: dict[str, int] = {
    f"{PKG}items.Ankh": 2,
    f"{PKG}items.food.Blandfruit": 13,
    f"{PKG}items.food.Pasty": 10,
    f"{PKG}items.spells.ReclaimTrap": 2,
    f"{PKG}items.spells.BeaconOfReturning": 2,
    f"{PKG}items.BrokenSeal": 2,
    f"{PKG}items.weapon.melee.MagesStaff": 2,
    f"{PKG}items.spells.SummonElemental": 5,
}

P3_OWNERS: frozenset[str] = frozenset({
    "P3-01", "P3-02", "P3-03", "P3-04", "P3-05", "P3-06", "P3-07", "P3-08",
})

VALID_CATEGORIES: frozenset[str] = frozenset({
    "melee_weapon", "armor", "thrown_weapon", "tipped_dart", "wand", "ring",
    "artifact", "trinket", "misc_equipment", "potion", "exotic_potion", "seed",
    "scroll", "exotic_scroll", "stone", "food", "bomb", "brew_elixir", "spell",
    "bag", "currency", "key", "quest", "remains", "journal", "misc_consumable",
})

VALID_SOURCE_CATEGORIES: frozenset[str] = frozenset({
    "jvm-executed", "source-derived", "project-contract",
})

EXPECTED_PROVENANCE_SOURCE_CATEGORIES: dict[str, str] = {
    "probe_snapshot": "jvm-executed",
    "recipes_and_transformations": "source-derived",
    "ids_and_p3_ownership": "project-contract",
}

VALID_TX_MECHANISMS: frozenset[str] = frozenset({
    "ScrollOfTransmutation", "Recycle", "world_element", "combat_exhaustion",
    "pickup", "npc_or_quest", "resurrection", "class_upgrade",
    "holiday_consumption", "blessing", "dart_tipping",
})

VALID_MODIFIER_RARITIES: frozenset[str] = frozenset({"common", "uncommon", "rare", "curse"})


class PreflightError(RuntimeError):
    """Raised when preflight verification fails (maps to exit code 2)."""


def sha256_bytes(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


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
    left_parent, left_name = os.path.split(left_key)
    right_parent, right_name = os.path.split(right_key)
    if left_name and left_name == right_name and left_parent and right_parent:
        try:
            if os.path.samefile(left_parent, right_parent):
                return True
        except OSError:
            pass
    return False


def protected_catalog_paths(
    *,
    snapshot_path: Path = HERE / "probe-snapshot.json",
    catalog_path: Path = HERE / "item-catalog.json",
    csharp_ids_path: Path = HERE / "p1-02-ids.cs.txt",
    probe_source_path: Path = HERE / "ItemCatalogProbe.java",
) -> list[Path]:
    candidates = [
        HERE / "probe-snapshot.json",
        HERE / "ItemCatalogProbe.java",
        HERE / "item-catalog.json",
        ROOT / "scripts/world/items/ItemDefinitionId.cs",
        HERE / "p1-02-ids.cs.txt",
        snapshot_path,
        catalog_path,
        csharp_ids_path,
        probe_source_path,
    ]
    protected: list[Path] = []
    for candidate in candidates:
        if not any(paths_refer_to_same_file(candidate, existing) for existing in protected):
            protected.append(candidate)
    return protected


def validate_report_path(
    report_path: Path | None,
    *,
    snapshot_path: Path = HERE / "probe-snapshot.json",
    catalog_path: Path = HERE / "item-catalog.json",
    csharp_ids_path: Path = HERE / "p1-02-ids.cs.txt",
    probe_source_path: Path = HERE / "ItemCatalogProbe.java",
) -> Path | None:
    if report_path is None:
        return None
    if report_path.exists() and report_path.is_dir():
        raise ValueError(f"--report-json path {report_path} points to a directory; expected a file path")
    for protected in protected_catalog_paths(
        snapshot_path=snapshot_path,
        catalog_path=catalog_path,
        csharp_ids_path=csharp_ids_path,
        probe_source_path=probe_source_path,
    ):
        if paths_refer_to_same_file(report_path, protected):
            raise ValueError(
                f"--report-json path {report_path} conflicts with protected file {protected}"
            )
    return report_path


def _write_report(
    path: Path | None,
    payload: dict[str, object],
    *,
    snapshot_path: Path = HERE / "probe-snapshot.json",
    catalog_path: Path = HERE / "item-catalog.json",
    csharp_ids_path: Path = HERE / "p1-02-ids.cs.txt",
    probe_source_path: Path = HERE / "ItemCatalogProbe.java",
) -> None:
    if path is None:
        return
    validate_report_path(
        path,
        snapshot_path=snapshot_path,
        catalog_path=catalog_path,
        csharp_ids_path=csharp_ids_path,
        probe_source_path=probe_source_path,
    )
    path.parent.mkdir(parents=True, exist_ok=True)
    text = json.dumps(payload, indent=2, sort_keys=True, ensure_ascii=False) + "\n"
    path.write_bytes(text.replace("\r\n", "\n").encode("utf-8"))


def parse_csharp_definition_ids(csharp_path: Path) -> dict[str, str]:
    text = csharp_path.read_text(encoding="utf-8")
    parsed: dict[str, str] = {}
    for const_name, value in CSHARP_CONST_RE.findall(text):
        if const_name in parsed:
            raise ValueError(f"duplicate C# constant {const_name} in {csharp_path}")
        parsed[const_name] = value
    return parsed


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
            try:
                with urllib.request.urlopen(url, timeout=45) as response:
                    data = response.read()
            except (OSError, urllib.error.URLError) as exc:
                raise PreflightError(f"unable to download dependency JAR {jar.name}: {exc}") from exc
        actual = sha256_bytes(data)
        if actual != digest:
            raise PreflightError(f"SHA-256 mismatch for {jar.name}: expected {digest}, got {actual}")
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


def verify_upstream_head(source_repo: Path) -> str:
    try:
        actual_head = subprocess.check_output(
            ["git", "-C", str(source_repo), "rev-parse", "HEAD"],
            text=True,
            stderr=subprocess.PIPE,
        ).strip()
    except (OSError, subprocess.CalledProcessError) as exc:
        raise PreflightError(f"unable to read git HEAD from {source_repo}: {exc}") from exc
    if actual_head != REV:
        raise PreflightError(f"Expected upstream HEAD {REV}, got {actual_head}")
    return actual_head


def load_upstream_java_blobs(source_repo: Path) -> tuple[dict[str, str], str]:
    verify_upstream_head(source_repo)
    try:
        ls_out = subprocess.check_output(
            ["git", "-C", str(source_repo), "ls-tree", "-r", "-z", REV, "--", *JAVA_MODULES],
            stderr=subprocess.PIPE,
        )
    except (OSError, subprocess.CalledProcessError) as exc:
        raise PreflightError(f"unable to list upstream tree from {source_repo}: {exc}") from exc

    blobs: dict[str, str] = {}
    for entry in ls_out.split(b"\x00"):
        if not entry:
            continue
        meta, path_bytes = entry.split(b"\t", 1)
        rel = path_bytes.decode("utf-8")
        if rel.endswith(".java"):
            parts = meta.decode("ascii").split()
            blobs[rel] = parts[2]

    sorted_paths = sorted(blobs)
    if len(sorted_paths) != UPSTREAM_JAVA_COUNT:
        raise PreflightError(
            f"Expected {UPSTREAM_JAVA_COUNT} upstream Java files, got {len(sorted_paths)}"
        )

    # Compute exact upstream_java_tree_sha256 matching tools/reference/generation/replay.py (git archive + hash_source_tree)
    try:
        arc_res = subprocess.run(
            ["git", "-C", str(source_repo), "archive", "--format=zip", REV, *JAVA_MODULES],
            stdout=subprocess.PIPE,
            stderr=subprocess.PIPE,
            check=True,
        )
    except (OSError, subprocess.CalledProcessError) as exc:
        err = (
            exc.stderr.decode("utf-8", errors="replace")
            if isinstance(exc, subprocess.CalledProcessError) and exc.stderr
            else str(exc)
        )
        raise PreflightError(f"git archive failed: {err}") from exc

    tree_hasher = hashlib.sha256()
    with zipfile.ZipFile(io.BytesIO(arc_res.stdout)) as zf:
        archive_java = sorted(name for name in zf.namelist() if name.endswith(".java"))
        if archive_java != sorted_paths:
            raise PreflightError(
                f"git archive Java file list mismatch: expected {len(sorted_paths)}, got {len(archive_java)}"
            )
        for rel in sorted_paths:
            digest = sha256_bytes(zf.read(rel))
            tree_hasher.update(f"{rel}\n{digest}\n".encode("utf-8"))

    tree_sha256 = tree_hasher.hexdigest()
    if tree_sha256 != UPSTREAM_JAVA_TREE_SHA256:
        raise PreflightError(
            f"Expected upstream_java_tree_sha256 {UPSTREAM_JAVA_TREE_SHA256}, got {tree_sha256}"
        )
    return blobs, tree_sha256


def run_double_jvm_probe(
    source_repo: Path,
    cache_dir: Path,
    probe_source: Path,
) -> tuple[str, dict[str, str], bytes, bytes, str, str]:
    cp, jar_hashes = classpath(cache_dir.resolve())
    with tempfile.TemporaryDirectory() as tmp:
        work = Path(tmp)
        archive = work / "source.zip"
        try:
            subprocess.run(
                ["git", "-C", str(source_repo), "archive", "--format=zip", "-o", str(archive), REV, *JAVA_MODULES],
                check=True,
                stderr=subprocess.PIPE,
            )
        except (OSError, subprocess.CalledProcessError) as exc:
            raise PreflightError(f"unable to archive upstream Java sources: {exc}") from exc

        with zipfile.ZipFile(archive) as zf:
            zf.extractall(work)

        sources = sorted(p.relative_to(work).as_posix() for p in work.rglob("*.java"))
        if len(sources) != UPSTREAM_JAVA_COUNT:
            raise PreflightError(
                f"Expected {UPSTREAM_JAVA_COUNT} archived Java files, got {len(sources)}"
            )
        tree_sha256 = hash_source_tree(work, sources)
        if tree_sha256 != UPSTREAM_JAVA_TREE_SHA256:
            raise PreflightError(
                f"Expected upstream_java_tree_sha256 {UPSTREAM_JAVA_TREE_SHA256}, got {tree_sha256}"
            )

        (work / "sources.txt").write_text("\n".join(sources), encoding="utf-8")
        classes_dir = work / "classes"
        classes_dir.mkdir(parents=True, exist_ok=True)
        try:
            subprocess.run(
                [
                    "javac",
                    "-J-XX:TieredStopAtLevel=1",
                    "-J-Duser.language=en",
                    "-J-Duser.country=US",
                    "-encoding",
                    "UTF-8",
                    "-cp",
                    cp,
                    "-d",
                    str(classes_dir),
                    "@sources.txt",
                    str(probe_source),
                ],
                cwd=work,
                check=True,
                stderr=subprocess.PIPE,
            )
        except (OSError, subprocess.CalledProcessError) as exc:
            err_detail = exc.stderr.decode("utf-8", errors="replace") if isinstance(exc, subprocess.CalledProcessError) and exc.stderr else str(exc)
            raise PreflightError(f"javac failed: {err_detail}") from exc

        full_cp = str(classes_dir) + os.pathsep + cp
        cmd = [
            "java",
            "-Duser.language=en",
            "-Duser.country=US",
            "-Dfile.encoding=UTF-8",
            "-cp",
            full_cp,
            "ItemCatalogProbe",
            str(classes_dir),
        ]
        try:
            raw1 = subprocess.check_output(cmd, cwd=work, timeout=180)
            raw2 = subprocess.check_output(cmd, cwd=work, timeout=180)
        except (OSError, subprocess.CalledProcessError, subprocess.TimeoutExpired) as exc:
            raise PreflightError(f"java ItemCatalogProbe execution failed: {exc}") from exc

        out1 = raw1.replace(b"\r\n", b"\n")
        out2 = raw2.replace(b"\r\n", b"\n")
        return tree_sha256, jar_hashes, out1, out2, sha256_bytes(out1), sha256_bytes(out2)


def _err(
    section: str,
    item_id: str,
    field: str,
    expected: object,
    actual: object,
    message: str,
) -> dict[str, object]:
    return {
        "section": section,
        "id": item_id,
        "field": field,
        "expected": expected,
        "actual": actual,
        "message": message,
    }


def _is_non_empty_str(val: object) -> bool:
    return isinstance(val, str) and len(val.strip()) > 0


def _check_source_and_blob(
    errors: list[dict[str, object]],
    *,
    section: str,
    item_id: str,
    rec: dict[str, object],
    blobs: dict[str, str],
    expected_snapshot_source: str | None = None,
) -> None:
    s_file = rec.get("source_file")
    s_blob = rec.get("source_git_blob")
    if not _is_non_empty_str(s_file):
        errors.append(_err(section, item_id, "source_file", "non-empty SPD Java path", s_file, "missing or empty source_file"))
        return
    s_file_str = str(s_file)
    if s_file_str not in blobs:
        errors.append(_err(section, item_id, "source_file", "existing file in pinned SPD 1,306 Java files", s_file_str, f"source_file {s_file_str!r} not in pinned upstream Java tree"))
        return
    if expected_snapshot_source is not None and s_file_str != expected_snapshot_source:
        errors.append(_err(section, item_id, "source_file", expected_snapshot_source, s_file_str, f"source_file {s_file_str!r} != snapshot source_file {expected_snapshot_source!r}"))
    expected_blob = blobs[s_file_str]
    if s_blob != expected_blob:
        errors.append(_err(section, item_id, "source_git_blob", expected_blob, s_blob, f"source_git_blob mismatch for {s_file_str}"))


def verify_catalog_data(
    catalog: object,
    snapshot: object,
    blobs: dict[str, str],
    csharp_parsed: dict[str, str],
) -> list[dict[str, object]]:
    errors: list[dict[str, object]] = []
    if not isinstance(catalog, dict):
        errors.append(_err("schema", "<root>", "type", "object", type(catalog).__name__, "catalog root must be a JSON object"))
        return errors
    if not isinstance(snapshot, dict):
        errors.append(_err("probe", "<snapshot>", "type", "object", type(snapshot).__name__, "snapshot root must be a JSON object"))
        return errors

    if catalog.get("schema_version") != "1.0":
        errors.append(_err("schema", "<root>", "schema_version", "1.0", catalog.get("schema_version"), "unexpected catalog schema_version"))

    required_keys = (
        "schema_version", "provenance", "counts", "playable_entries", "excluded_classes",
        "recipes", "non_alchemy_transformations", "equipment_modifiers",
        "generator_categories", "catalog_groups", "static_maps", "csharp_definition_mappings",
    )
    for k in required_keys:
        if k not in catalog:
            errors.append(_err("schema", "<root>", k, "present", "missing", f"missing required top-level key {k!r}"))
    if errors:
        return errors

    # 1. Provenance & REF-03 check
    prov = catalog.get("provenance")
    if not isinstance(prov, dict):
        errors.append(_err("provenance", "<provenance>", "type", "object", type(prov).__name__, "provenance must be an object"))
    else:
        expected_prov = {
            "upstream_commit": REV,
            "upstream_java_count": UPSTREAM_JAVA_COUNT,
            "upstream_java_tree_sha256": UPSTREAM_JAVA_TREE_SHA256,
            "probe_source": "tools/reference/items/ItemCatalogProbe.java",
            "probe_source_sha256": PROBE_SOURCE_SHA256,
            "probe_snapshot": "tools/reference/items/probe-snapshot.json",
            "probe_snapshot_sha256": PROBE_SNAPSHOT_SHA256,
            "csharp_definition_source": "scripts/world/items/ItemDefinitionId.cs",
        }
        for k, exp_v in expected_prov.items():
            if prov.get(k) != exp_v:
                errors.append(_err("provenance", "<provenance>", k, exp_v, prov.get(k), f"provenance.{k} mismatch"))
        sc = prov.get("source_categories")
        if sc != EXPECTED_PROVENANCE_SOURCE_CATEGORIES:
            errors.append(_err("provenance", "<provenance>", "source_categories", EXPECTED_PROVENANCE_SOURCE_CATEGORIES, sc, "REF-03 source_categories must distinguish jvm-executed, source-derived, and project-contract"))

    # 2. Counts check
    counts = catalog.get("counts")
    if not isinstance(counts, dict):
        errors.append(_err("counts", "<counts>", "type", "object", type(counts).__name__, "counts must be an object"))
    else:
        for k, exp_v in EXPECTED_COUNTS.items():
            if counts.get(k) != exp_v:
                errors.append(_err("counts", "<counts>", k, exp_v, counts.get(k), f"counts.{k} mismatch: expected {exp_v}, got {counts.get(k)}"))

    playable_entries = catalog.get("playable_entries")
    excluded_classes = catalog.get("excluded_classes")
    recipes = catalog.get("recipes")
    transformations = catalog.get("non_alchemy_transformations")
    equipment_modifiers = catalog.get("equipment_modifiers")
    cat_gen_cats = catalog.get("generator_categories")
    cat_groups = catalog.get("catalog_groups")
    cat_static_maps = catalog.get("static_maps")
    csharp_mappings = catalog.get("csharp_definition_mappings")

    for name, val in (
        ("playable_entries", playable_entries),
        ("excluded_classes", excluded_classes),
        ("recipes", recipes),
        ("non_alchemy_transformations", transformations),
        ("equipment_modifiers", equipment_modifiers),
        ("generator_categories", cat_gen_cats),
        ("catalog_groups", cat_groups),
        ("csharp_definition_mappings", csharp_mappings),
    ):
        if not isinstance(val, list):
            errors.append(_err("schema", "<root>", name, "list", type(val).__name__, f"{name} must be a list"))
    if not isinstance(cat_static_maps, dict):
        errors.append(_err("schema", "<root>", "static_maps", "object", type(cat_static_maps).__name__, "static_maps must be an object"))
    if any(not isinstance(x, list) for x in (playable_entries, excluded_classes, recipes, transformations, equipment_modifiers, cat_gen_cats, cat_groups, csharp_mappings)) or not isinstance(cat_static_maps, dict):
        return errors

    # Snapshot indexes
    snap_items = snapshot.get("item_classes", [])
    snap_by_class = {str(item["class"]): item for item in snap_items if isinstance(item, dict) and "class" in item}
    snap_recipes = snapshot.get("recipe_classes", [])
    snap_recipe_by_class = {str(r["class"]): r for r in snap_recipes if isinstance(r, dict) and "class" in r}
    snap_groups = snapshot.get("catalog_groups", [])
    snap_gen_cats = snapshot.get("generator_categories", [])
    snap_static_maps = snapshot.get("static_maps", {})

    if cat_groups != snap_groups:
        errors.append(_err("catalog_groups", "<catalog_groups>", "items", f"{len(snap_groups)} groups matching snapshot", f"{len(cat_groups)} groups", "catalog_groups does not match probe-snapshot.json"))
    if cat_gen_cats != snap_gen_cats:
        errors.append(_err("generator_categories", "<generator_categories>", "tables", f"{len(snap_gen_cats)} tables matching snapshot", f"{len(cat_gen_cats)} tables", "generator_categories does not match probe-snapshot.json"))
    if cat_static_maps != snap_static_maps:
        errors.append(_err("static_maps", "<static_maps>", "maps", "matching snapshot static_maps", "mismatch", "static_maps does not match probe-snapshot.json"))

    catalog_group_of_class: dict[str, str] = {}
    modifier_group_of_class: dict[str, str] = {}
    for cg in snap_groups:
        gname = str(cg["name"])
        for cls_name in cg["items"]:
            if gname in ("ENCHANTMENTS", "GLYPHS"):
                modifier_group_of_class[str(cls_name)] = gname
            else:
                catalog_group_of_class[str(cls_name)] = gname

    gen_cats_of_class: dict[str, list[str]] = {}
    positive_gen_by_cat: dict[str, list[str]] = {}
    zero_prob_gen_cats_of_class: dict[str, set[str]] = {}
    for gc in snap_gen_cats:
        gname = str(gc["name"])
        classes = [str(c) for c in (gc.get("classes") or [])]
        dprobs = gc.get("default_probs") or []
        for cls_name in classes:
            gen_cats_of_class.setdefault(cls_name, []).append(gname)
        if dprobs and len(dprobs) == len(classes):
            positive_gen_by_cat[gname] = [cls for cls, prob in zip(classes, dprobs) if float(prob) > 0.0]
            for cls, prob in zip(classes, dprobs):
                if float(prob) <= 0.0:
                    zero_prob_gen_cats_of_class.setdefault(cls, set()).add(gname)
        else:
            positive_gen_by_cat[gname] = list(classes)

    # 3. Length & global duplicate ID checks
    expected_lengths = {
        "playable_entries": EXPECTED_COUNTS["playable_entries"],
        "excluded_classes": EXPECTED_COUNTS["excluded_classes"],
        "recipes": EXPECTED_COUNTS["recipe_classes"],
        "non_alchemy_transformations": EXPECTED_COUNTS["non_alchemy_transformations"],
        "equipment_modifiers": EXPECTED_COUNTS["equipment_modifiers"],
        "generator_categories": EXPECTED_COUNTS["generator_categories"],
        "catalog_groups": EXPECTED_COUNTS["catalog_groups"],
        "csharp_definition_mappings": EXPECTED_COUNTS["csharp_definition_ids"],
    }
    for sec, exp_len in expected_lengths.items():
        actual_len = len(catalog[sec])
        if actual_len != exp_len:
            errors.append(_err(sec, f"<{sec}>", "length", exp_len, actual_len, f"{sec} length mismatch: expected {exp_len}, got {actual_len}"))
    if len(cat_static_maps) != EXPECTED_COUNTS["static_maps"]:
        errors.append(_err("static_maps", "<static_maps>", "length", EXPECTED_COUNTS["static_maps"], len(cat_static_maps), "static_maps count mismatch"))

    global_ids: dict[str, str] = {}
    for sec in ("playable_entries", "excluded_classes", "recipes", "non_alchemy_transformations", "equipment_modifiers"):
        local_ids: set[str] = set()
        for idx, rec in enumerate(catalog[sec]):
            if not isinstance(rec, dict):
                errors.append(_err(sec, f"index[{idx}]", "type", "object", type(rec).__name__, f"non-object entry in {sec}"))
                continue
            eid = rec.get("id")
            if not _is_non_empty_str(eid):
                errors.append(_err(sec, f"index[{idx}]", "id", "non-empty string", eid, f"missing or empty id in {sec}"))
                continue
            eid_str = str(eid)
            if eid_str in local_ids:
                errors.append(_err(sec, eid_str, "id", "unique id", eid_str, f"duplicate id {eid_str!r} in {sec}"))
            elif eid_str in global_ids:
                errors.append(_err(sec, eid_str, "id", "globally unique id", eid_str, f"duplicate id {eid_str!r} across {global_ids[eid_str]} and {sec}"))
            else:
                local_ids.add(eid_str)
                global_ids[eid_str] = sec

    # 4. Playable entries & 372-class partition checks
    playable_classes: set[str] = set()
    entries_by_class: dict[str, list[dict[str, object]]] = {}
    seen_class_variant: set[tuple[str, str | None]] = set()
    csharp_entries_by_id: dict[str, dict[str, object]] = {}
    variants_added = 0

    for idx, entry in enumerate(playable_entries):
        if not isinstance(entry, dict):
            continue
        eid = str(entry.get("id") or f"index[{idx}]")
        cls_name = entry.get("class_name")
        if not _is_non_empty_str(cls_name) or str(cls_name) not in snap_by_class:
            errors.append(_err("playable_entries", eid, "class_name", "valid SPD Item class in probe-snapshot.json", cls_name, f"unknown class_name {cls_name!r}"))
            continue
        cls_str = str(cls_name)
        playable_classes.add(cls_str)
        entries_by_class.setdefault(cls_str, []).append(entry)
        snap_item = snap_by_class[cls_str]

        vkey = entry.get("variant_key")
        vkey_norm = None if vkey is None else str(vkey)
        pair = (cls_str, vkey_norm)
        if pair in seen_class_variant:
            errors.append(_err("playable_entries", eid, "variant_key", "unique (class_name, variant_key)", list(pair), f"duplicate (class_name, variant_key) {pair}"))
        seen_class_variant.add(pair)

        is_var = entry.get("is_variant")
        if not isinstance(is_var, bool):
            errors.append(_err("playable_entries", eid, "is_variant", "boolean", is_var, "is_variant must be boolean"))
        elif is_var:
            variants_added += 1
            if not _is_non_empty_str(vkey) or not _is_non_empty_str(entry.get("variant_condition")):
                errors.append(_err("playable_entries", eid, "variant_condition", "non-empty variant_key and variant_condition", vkey, "variant entry missing variant_key or variant_condition"))
            base_id = entry.get("base_entry_id")
            if not _is_non_empty_str(base_id) or eid != f"{base_id}__{vkey_norm}":
                errors.append(_err("playable_entries", eid, "id", f"{base_id}__{vkey_norm}", eid, "variant entry id must equal <base_entry_id>__<variant_key>"))
        else:
            if entry.get("base_entry_id") != eid:
                errors.append(_err("playable_entries", eid, "base_entry_id", eid, entry.get("base_entry_id"), "primary entry base_entry_id must equal id"))

        in_cat = entry.get("in_catalog")
        expected_in_cat = cls_str in catalog_group_of_class
        if in_cat != expected_in_cat:
            errors.append(_err("playable_entries", eid, "in_catalog", expected_in_cat, in_cat, f"in_catalog mismatch for {cls_str}"))
        if entry.get("catalog_group") != catalog_group_of_class.get(cls_str):
            errors.append(_err("playable_entries", eid, "catalog_group", catalog_group_of_class.get(cls_str), entry.get("catalog_group"), f"catalog_group mismatch for {cls_str}"))

        if entry.get("category") not in VALID_CATEGORIES:
            errors.append(_err("playable_entries", eid, "category", sorted(VALID_CATEGORIES), entry.get("category"), "invalid category"))

        p3 = entry.get("p3_owner")
        if p3 not in P3_OWNERS:
            errors.append(_err("playable_entries", eid, "p3_owner", sorted(P3_OWNERS), p3, "missing or invalid p3_owner"))
        sec_p3 = entry.get("secondary_p3_owners")
        if not isinstance(sec_p3, list) or any(s not in P3_OWNERS or s == p3 for s in sec_p3):
            errors.append(_err("playable_entries", eid, "secondary_p3_owners", "list of valid P3_OWNERS != p3_owner", sec_p3, "invalid secondary_p3_owners"))

        _check_source_and_blob(
            errors,
            section="playable_entries",
            item_id=eid,
            rec=entry,
            blobs=blobs,
            expected_snapshot_source=str(snap_item["source_file"]),
        )

        # Acquisition checks
        acq = entry.get("acquisition")
        if not isinstance(acq, dict):
            errors.append(_err("playable_entries", eid, "acquisition", "object", type(acq).__name__, "missing acquisition object"))
        else:
            for req_f in ("sources", "generator_categories", "recipes_producing", "transformations_producing", "hero_classes", "preconditions", "availability"):
                if req_f not in acq:
                    errors.append(_err("playable_entries", eid, f"acquisition.{req_f}", "present", "missing", f"missing acquisition.{req_f}"))
            if not isinstance(acq.get("sources"), list) or not acq.get("sources"):
                errors.append(_err("playable_entries", eid, "acquisition.sources", "non-empty list", acq.get("sources"), "acquisition.sources must be non-empty"))
            if not _is_non_empty_str(acq.get("preconditions")) or not _is_non_empty_str(acq.get("availability")):
                errors.append(_err("playable_entries", eid, "acquisition.preconditions", "non-empty strings", acq.get("preconditions"), "acquisition preconditions/availability must be non-empty"))
            expected_gc = sorted(set(gen_cats_of_class.get(cls_str, [])))
            actual_gc = sorted(set(acq.get("generator_categories") or [])) if isinstance(acq.get("generator_categories"), list) else None
            if actual_gc != expected_gc:
                errors.append(_err("playable_entries", eid, "acquisition.generator_categories", expected_gc, acq.get("generator_categories"), f"generator_categories mismatch for {cls_str}"))

        # Behavior checks
        beh = entry.get("behavior")
        if not isinstance(beh, dict):
            errors.append(_err("playable_entries", eid, "behavior", "object", type(beh).__name__, "missing behavior object"))
        else:
            if not isinstance(beh.get("actions"), list) or not beh.get("actions"):
                errors.append(_err("playable_entries", eid, "behavior.actions", "non-empty list", beh.get("actions"), "behavior.actions must be non-empty"))
            default_act = beh.get("default_action")
            actions_list = beh.get("actions")
            conditions = action_conditions(cls_str, snap_by_class)
            if beh.get("action_conditions", {}) != conditions:
                errors.append(_err("playable_entries", eid, "behavior.action_conditions",
                                   conditions, beh.get("action_conditions"), "action conditions differ from source rules"))
            if isinstance(actions_list, list):
                missing = sorted(conditions.keys() - {a for a in actions_list if isinstance(a, str)})
                if missing:
                    errors.append(_err("playable_entries", eid, "behavior.actions", sorted(conditions),
                                       actions_list, f"missing declared or inherited actions: {missing}"))
                for action in ("EQUIP", "UNEQUIP"):
                    if action in actions_list and action not in conditions:
                        errors.append(_err("playable_entries", eid, "behavior.actions", "not equippable",
                                           actions_list, f"unreachable equipment action: {action}"))
            if default_act is not None and isinstance(actions_list, list) and default_act not in actions_list:
                errors.append(
                    _err(
                        "playable_entries",
                        eid,
                        "behavior.default_action",
                        f"in behavior.actions ({actions_list})",
                        default_act,
                        f"behavior.default_action {default_act!r} must be in behavior.actions",
                    )
                )
            for bf in ("turn_cost", "failure_or_cancel", "summary"):
                if not _is_non_empty_str(beh.get(bf)):
                    errors.append(_err("playable_entries", eid, f"behavior.{bf}", "non-empty string", beh.get(bf), f"behavior.{bf} must be non-empty"))

        # Lifecycle checks (cross-checked against probe-snapshot.json JVM fields)
        lc = entry.get("lifecycle")
        if not isinstance(lc, dict):
            errors.append(_err("playable_entries", eid, "lifecycle", "object", type(lc).__name__, "missing lifecycle object"))
        else:
            for lf in ("stackable", "unique", "bones", "upgradable", "identified_by_default", "value", "energy_val", "tier", "artifact_level_cap", "food_energy"):
                if lc.get(lf) != snap_item.get(lf):
                    errors.append(_err("playable_entries", eid, f"lifecycle.{lf}", snap_item.get(lf), lc.get(lf), f"lifecycle.{lf} mismatch with probe-snapshot.json"))
            if not _is_non_empty_str(lc.get("persistence_notes")):
                errors.append(_err("playable_entries", eid, "lifecycle.persistence_notes", "non-empty string", lc.get("persistence_notes"), "lifecycle.persistence_notes must be non-empty"))

        # Evidence checks
        ev = entry.get("evidence")
        if not isinstance(ev, dict):
            errors.append(_err("playable_entries", eid, "evidence", "object", type(ev).__name__, "missing evidence object"))
        else:
            if ev.get("source_category") not in VALID_SOURCE_CATEGORIES:
                errors.append(_err("playable_entries", eid, "evidence.source_category", sorted(VALID_SOURCE_CATEGORIES), ev.get("source_category"), "invalid evidence.source_category"))
            if not _is_non_empty_str(ev.get("notes")):
                errors.append(_err("playable_entries", eid, "evidence.notes", "non-empty string", ev.get("notes"), "evidence.notes must be non-empty"))
            cs_id = ev.get("csharp_definition_id")
            if ev.get("csharp_implemented") != (cs_id is not None):
                errors.append(_err("playable_entries", eid, "evidence.csharp_implemented", cs_id is not None, ev.get("csharp_implemented"), "evidence.csharp_implemented inconsistent with csharp_definition_id"))
            if cs_id is not None:
                cs_str = str(cs_id)
                if cs_str in csharp_entries_by_id:
                    errors.append(_err("playable_entries", eid, "evidence.csharp_definition_id", "unique non-null csharp_definition_id", cs_str, f"duplicate csharp_definition_id {cs_str!r}"))
                else:
                    csharp_entries_by_id[cs_str] = entry
                if cs_str != eid or is_var:
                    errors.append(_err("playable_entries", eid, "evidence.csharp_definition_id", eid, cs_str, "csharp_definition_id must match primary entry id and not be set on variants"))

    if variants_added != EXPECTED_COUNTS["behavior_variants_added"]:
        errors.append(_err("playable_entries", "<variants>", "behavior_variants_added", EXPECTED_COUNTS["behavior_variants_added"], variants_added, "unexpected number of added behavior variants"))

    for cls_str, exp_count in MULTI_VARIANT_COUNTS_8.items():
        grp = entries_by_class.get(cls_str, [])
        if len(grp) != exp_count:
            errors.append(_err("playable_entries", cls_str, "variant_count", exp_count, len(grp), f"expected {exp_count} variant entries for {cls_str}, got {len(grp)}"))
        prim_count = sum(1 for e in grp if e.get("is_variant") is False)
        if grp and prim_count != 1:
            errors.append(_err("playable_entries", cls_str, "primary_count", 1, prim_count, f"expected 1 primary entry for {cls_str}, got {prim_count}"))

    for cls_str, grp in entries_by_class.items():
        if cls_str not in MULTI_VARIANT_COUNTS_8 and len(grp) != 1:
            errors.append(_err("playable_entries", cls_str, "entry_count", 1, len(grp), f"non-variant class {cls_str} has {len(grp)} entries"))

    expected_playable_classes = set(catalog_group_of_class.keys()) | set(OUTSIDE_CATALOG_CLASSES_17)
    missing_playable = sorted(expected_playable_classes - playable_classes)
    extra_playable = sorted(playable_classes - expected_playable_classes)
    if missing_playable:
        errors.append(_err("playable_entries", missing_playable[0], "class_name", "present in playable_entries", "missing", f"missing {len(missing_playable)} expected playable class(es), first: {missing_playable[0]}"))
    if extra_playable:
        errors.append(_err("playable_entries", extra_playable[0], "class_name", "in 304 playable classes", extra_playable[0], f"unexpected class(es) in playable_entries, first: {extra_playable[0]}"))

    # 5. 68 Exclusions audit
    excluded_by_class: dict[str, dict[str, object]] = {}
    ex_cat_counts: dict[str, int] = {k: 0 for k in EXCLUSION_CATEGORY_COUNTS}
    for idx, ex in enumerate(excluded_classes):
        if not isinstance(ex, dict):
            continue
        eid = str(ex.get("id") or f"index[{idx}]")
        cls_name = ex.get("class_name")
        if not _is_non_empty_str(cls_name) or str(cls_name) not in snap_by_class:
            errors.append(_err("excluded_classes", eid, "class_name", "valid SPD Item class in probe-snapshot.json", cls_name, f"unknown excluded class_name {cls_name!r}"))
            continue
        cls_str = str(cls_name)
        if cls_str in excluded_by_class:
            errors.append(_err("excluded_classes", eid, "class_name", "unique excluded class_name", cls_str, f"duplicate excluded class_name {cls_str!r}"))
        excluded_by_class[cls_str] = ex
        snap_item = snap_by_class[cls_str]

        ex_cat = ex.get("exclusion_category")
        if ex_cat not in EXCLUSION_CATEGORY_COUNTS:
            errors.append(_err("excluded_classes", eid, "exclusion_category", sorted(EXCLUSION_CATEGORY_COUNTS), ex_cat, f"invalid exclusion_category {ex_cat!r}"))
        else:
            ex_cat_counts[str(ex_cat)] += 1
            exp_cat = EXPECTED_EXCLUDED_CATEGORIES_68.get(cls_str)
            if exp_cat is not None and ex_cat != exp_cat:
                errors.append(_err("excluded_classes", eid, "exclusion_category", exp_cat, ex_cat, f"exclusion_category mismatch for {cls_str}"))

        if not _is_non_empty_str(ex.get("rationale")):
            errors.append(_err("excluded_classes", eid, "rationale", "non-empty string", ex.get("rationale"), "excluded class missing rationale"))
        if not _is_non_empty_str(ex.get("evidence_ref")):
            errors.append(_err("excluded_classes", eid, "evidence_ref", "non-empty string", ex.get("evidence_ref"), "excluded class missing evidence_ref"))

        _check_source_and_blob(
            errors,
            section="excluded_classes",
            item_id=eid,
            rec=ex,
            blobs=blobs,
            expected_snapshot_source=str(snap_item["source_file"]),
        )
        for sf, snap_key in (("super_class", "super"), ("abstract", "abstract"), ("anonymous", "anonymous"), ("outside_items_dir", "outside_items_dir")):
            if ex.get(sf) != snap_item.get(snap_key):
                errors.append(_err("excluded_classes", eid, sf, snap_item.get(snap_key), ex.get(sf), f"excluded {sf} mismatch with snapshot"))

    excluded_set = set(excluded_by_class.keys())
    overlap = sorted(playable_classes & excluded_set)
    if overlap:
        errors.append(_err("excluded_classes", overlap[0], "class_name", "disjoint from playable_entries", overlap[0], f"class {overlap[0]} appears in both playable_entries and excluded_classes"))
    missing_excluded = sorted(set(EXPECTED_EXCLUDED_CATEGORIES_68.keys()) - excluded_set)
    extra_excluded = sorted(excluded_set - set(EXPECTED_EXCLUDED_CATEGORIES_68.keys()))
    if missing_excluded:
        errors.append(_err("excluded_classes", missing_excluded[0], "class_name", "present in excluded_classes", "missing", f"missing {len(missing_excluded)} excluded class(es), first: {missing_excluded[0]}"))
    if extra_excluded:
        errors.append(_err("excluded_classes", extra_excluded[0], "class_name", "in 68 excluded classes", extra_excluded[0], f"unexpected excluded class(es), first: {extra_excluded[0]}"))
    if ex_cat_counts != EXCLUSION_CATEGORY_COUNTS:
        errors.append(_err("excluded_classes", "<categories>", "category_counts", EXCLUSION_CATEGORY_COUNTS, ex_cat_counts, "exclusion category breakdown mismatch"))
    if (playable_classes | excluded_set) != set(snap_by_class.keys()):
        missing_all = sorted(set(snap_by_class.keys()) - (playable_classes | excluded_set))
        if missing_all:
            errors.append(_err("partition", missing_all[0], "class_name", "covered by playable + excluded", "missing", f"372-class partition missing {missing_all[0]}"))

    # 6. Recipes & bidirectional recipes_producing check
    seen_recipe_classes: set[str] = set()
    expected_recipes_producing: dict[str, set[str]] = {c: set() for c in playable_classes}
    concrete_recipes = 0
    abstract_recipes = 0
    recipe_by_class: dict[str, dict[str, object]] = {}

    for idx, rec in enumerate(recipes):
        if not isinstance(rec, dict):
            continue
        rid = str(rec.get("id") or f"index[{idx}]")
        rcls = rec.get("class_name")
        if not _is_non_empty_str(rcls) or str(rcls) not in snap_recipe_by_class:
            errors.append(_err("recipes", rid, "class_name", "valid Recipe class in probe-snapshot.json", rcls, f"unknown recipe class_name {rcls!r}"))
            continue
        rcls_str = str(rcls)
        if rcls_str in seen_recipe_classes:
            errors.append(_err("recipes", rid, "class_name", "unique recipe class_name", rcls_str, f"duplicate recipe class_name {rcls_str!r}"))
        seen_recipe_classes.add(rcls_str)
        recipe_by_class[rcls_str] = rec
        snap_r = snap_recipe_by_class[rcls_str]

        _check_source_and_blob(errors, section="recipes", item_id=rid, rec=rec, blobs=blobs)
        if rec.get("p3_owner") != "P3-07":
            errors.append(_err("recipes", rid, "p3_owner", "P3-07", rec.get("p3_owner"), "recipe p3_owner must be P3-07"))
        if rec.get("source_category") != "source-derived":
            errors.append(_err("recipes", rid, "source_category", "source-derived", rec.get("source_category"), "recipe source_category must be source-derived"))
        if rec.get("super_class") != snap_r.get("super"):
            errors.append(_err("recipes", rid, "super_class", snap_r.get("super"), rec.get("super_class"), "recipe super_class mismatch"))
        if rec.get("registered_buckets") != snap_r.get("registered_buckets"):
            errors.append(_err("recipes", rid, "registered_buckets", snap_r.get("registered_buckets"), rec.get("registered_buckets"), "recipe registered_buckets mismatch"))

        is_abs = bool(rec.get("abstract"))
        if is_abs != bool(snap_r.get("abstract")):
            errors.append(_err("recipes", rid, "abstract", snap_r.get("abstract"), is_abs, "recipe abstract flag mismatch"))
        if bool(rec.get("is_simple_recipe")) != bool(snap_r.get("is_simple_recipe")):
            errors.append(_err("recipes", rid, "is_simple_recipe", snap_r.get("is_simple_recipe"), rec.get("is_simple_recipe"), "recipe is_simple_recipe mismatch"))

        in_refs = rec.get("input_class_refs")
        out_refs = rec.get("output_class_refs")
        if not isinstance(in_refs, list) or not isinstance(out_refs, list):
            errors.append(_err("recipes", rid, "input_class_refs", "lists", type(in_refs).__name__, "recipe input/output_class_refs must be lists"))
            continue

        if is_abs:
            abstract_recipes += 1
            if rec.get("registered_buckets") or in_refs or out_refs:
                errors.append(_err("recipes", rid, "abstract", "empty refs and buckets", out_refs, "abstract recipe must have empty buckets and refs"))
        else:
            concrete_recipes += 1
            if not rec.get("registered_buckets"):
                errors.append(_err("recipes", rid, "registered_buckets", "non-empty list", rec.get("registered_buckets"), "concrete recipe missing registered_buckets"))
            if not in_refs or not out_refs:
                errors.append(_err("recipes", rid, "output_class_refs", "non-empty input/output_class_refs", out_refs, "concrete recipe missing input or output refs"))
            for ref in in_refs:
                if str(ref) not in playable_classes:
                    errors.append(_err("recipes", rid, "input_class_refs", "subset of playable_classes", ref, f"dangling recipe input_class_ref {ref!r}"))
            for ref in out_refs:
                ref_str = str(ref)
                if ref_str not in playable_classes:
                    errors.append(_err("recipes", rid, "output_class_refs", "subset of playable_classes", ref_str, f"dangling recipe output_class_ref {ref_str!r}"))
                else:
                    expected_recipes_producing[ref_str].add(rid)

            if snap_r.get("is_simple_recipe"):
                for rf, sk in (("inputs", "inputs"), ("in_quantity", "in_quantity"), ("cost", "cost"), ("output", "output"), ("out_quantity", "out_quantity")):
                    if rec.get(rf) != snap_r.get(sk):
                        errors.append(_err("recipes", rid, rf, snap_r.get(sk), rec.get(rf), f"SimpleRecipe {rf} mismatch with snapshot"))
                exp_in_set = sorted(set(str(x) for x in (snap_r.get("inputs") or [])))
                if sorted(set(str(x) for x in in_refs)) != exp_in_set:
                    errors.append(_err("recipes", rid, "input_class_refs", exp_in_set, in_refs, "SimpleRecipe input_class_refs mismatch"))
                if out_refs != [snap_r.get("output")]:
                    errors.append(_err("recipes", rid, "output_class_refs", [snap_r.get("output")], out_refs, "SimpleRecipe output_class_refs mismatch"))

    if concrete_recipes != EXPECTED_COUNTS["concrete_registered_recipes"] or abstract_recipes != EXPECTED_COUNTS["abstract_recipes"]:
        errors.append(_err("recipes", "<counts>", "concrete_registered_recipes", [EXPECTED_COUNTS["concrete_registered_recipes"], EXPECTED_COUNTS["abstract_recipes"]], [concrete_recipes, abstract_recipes], "recipe concrete/abstract count mismatch"))
    missing_recipes = sorted(set(snap_recipe_by_class.keys()) - seen_recipe_classes)
    if missing_recipes:
        errors.append(_err("recipes", missing_recipes[0], "class_name", "present in recipes", "missing", f"missing recipe {missing_recipes[0]}"))

    # Static maps cross-check against playable_classes and dynamic recipes
    expected_map_keys = ("exotic_potions", "exotic_scrolls", "scroll_to_stone", "seed_to_potion", "seed_to_tipped_dart", "enhance_bomb")
    for mk in expected_map_keys:
        if mk not in cat_static_maps:
            errors.append(_err("static_maps", mk, "key", "present", "missing", f"missing static_maps.{mk}"))
    for mk in ("exotic_potions", "exotic_scrolls", "scroll_to_stone", "seed_to_potion", "seed_to_tipped_dart"):
        mval = cat_static_maps.get(mk)
        if not isinstance(mval, dict) or len(mval) != 12:
            errors.append(_err("static_maps", mk, "length", 12, len(mval) if isinstance(mval, dict) else None, f"static_maps.{mk} must have 12 entries"))
        else:
            for k_cls, v_cls in mval.items():
                if str(k_cls) not in playable_classes or str(v_cls) not in playable_classes:
                    errors.append(_err("static_maps", mk, "class_ref", "playable_classes", [k_cls, v_cls], f"static_maps.{mk} references non-playable class"))
    eb_list = cat_static_maps.get("enhance_bomb")
    if not isinstance(eb_list, list) or len(eb_list) != 10:
        errors.append(_err("static_maps", "enhance_bomb", "length", 10, len(eb_list) if isinstance(eb_list, list) else None, "static_maps.enhance_bomb must have 10 entries"))
    else:
        for row in eb_list:
            if not isinstance(row, dict) or str(row.get("catalyst")) not in playable_classes or str(row.get("output")) not in playable_classes:
                errors.append(_err("static_maps", "enhance_bomb", "entry", "playable catalyst/output", row, "static_maps.enhance_bomb references non-playable class"))

    # Verify dynamic recipes cover their static_map outputs
    dynamic_map_recipe_links = (
        (f"{PKG}items.potions.exotic.ExoticPotion$PotionToExotic", "exotic_potions"),
        (f"{PKG}items.scrolls.exotic.ExoticScroll$ScrollToExotic", "exotic_scrolls"),
        (f"{PKG}items.scrolls.Scroll$ScrollToStone", "scroll_to_stone"),
        (f"{PKG}items.potions.Potion$SeedToPotion", "seed_to_potion"),
    )
    for rcls_str, map_key in dynamic_map_recipe_links:
        rec = recipe_by_class.get(rcls_str)
        mval = cat_static_maps.get(map_key)
        if isinstance(rec, dict) and isinstance(mval, dict):
            in_set = set(str(x) for x in (rec.get("input_class_refs") or []))
            out_set = set(str(x) for x in (rec.get("output_class_refs") or []))
            if not set(mval.keys()).issubset(in_set):
                errors.append(_err("recipes", str(rec.get("id")), "input_class_refs", sorted(mval.keys()), sorted(in_set), f"{rcls_str} missing inputs from static_maps.{map_key}"))
            if not set(mval.values()).issubset(out_set):
                errors.append(_err("recipes", str(rec.get("id")), "output_class_refs", sorted(mval.values()), sorted(out_set), f"{rcls_str} missing outputs from static_maps.{map_key}"))

    enhance_rec = recipe_by_class.get(f"{PKG}items.bombs.Bomb$EnhanceBomb")
    if isinstance(enhance_rec, dict) and isinstance(eb_list, list):
        eb_cats = {str(r.get("catalyst")) for r in eb_list if isinstance(r, dict)}
        eb_outs = {str(r.get("output")) for r in eb_list if isinstance(r, dict)}
        in_set = set(str(x) for x in (enhance_rec.get("input_class_refs") or []))
        out_set = set(str(x) for x in (enhance_rec.get("output_class_refs") or []))
        if not eb_cats.issubset(in_set) or f"{PKG}items.bombs.Bomb" not in in_set:
            errors.append(_err("recipes", str(enhance_rec.get("id")), "input_class_refs", sorted(eb_cats), sorted(in_set), "EnhanceBomb missing Bomb or catalysts from static_maps.enhance_bomb"))
        if not eb_outs.issubset(out_set):
            errors.append(_err("recipes", str(enhance_rec.get("id")), "output_class_refs", sorted(eb_outs), sorted(out_set), "EnhanceBomb missing outputs from static_maps.enhance_bomb"))

    # 7. Non-alchemy transformations & symmetric acquisition cross-checks
    expected_tx_producing: dict[str, set[str]] = {c: set() for c in playable_classes}
    tx_by_id: dict[str, dict[str, object]] = {}
    for idx, tx in enumerate(transformations):
        if not isinstance(tx, dict):
            continue
        tid = str(tx.get("id") or f"index[{idx}]")
        tx_by_id[tid] = tx
        if tx.get("mechanism") not in VALID_TX_MECHANISMS:
            errors.append(_err("non_alchemy_transformations", tid, "mechanism", sorted(VALID_TX_MECHANISMS), tx.get("mechanism"), "invalid transformation mechanism"))
        if tx.get("p3_owner") not in P3_OWNERS:
            errors.append(_err("non_alchemy_transformations", tid, "p3_owner", sorted(P3_OWNERS), tx.get("p3_owner"), "invalid transformation p3_owner"))
        if tx.get("source_category") != "source-derived":
            errors.append(_err("non_alchemy_transformations", tid, "source_category", "source-derived", tx.get("source_category"), "transformation source_category must be source-derived"))
        for tf in ("name", "preconditions", "effect_summary"):
            if not _is_non_empty_str(tx.get(tf)):
                errors.append(_err("non_alchemy_transformations", tid, tf, "non-empty string", tx.get(tf), f"transformation {tf} must be non-empty"))
        _check_source_and_blob(errors, section="non_alchemy_transformations", item_id=tid, rec=tx, blobs=blobs)

        in_refs = tx.get("input_class_refs")
        out_refs = tx.get("output_class_refs")
        if tid == "tx__transmute_melee_weapon":
            # ScrollOfTransmutation handles staffs separately. VaultMirror's sword is outside the journal.
            expected_inputs = {cls for cls, group in catalog_group_of_class.items() if group == "MELEE_WEAPONS"}
            expected_inputs.discard(f"{PKG}items.weapon.melee.MagesStaff")
            expected_inputs.add(f"{PKG}actors.mobs.npcs.VaultMirror$MirrorSword")
            if not isinstance(in_refs, list) or sorted(map(str, in_refs)) != sorted(expected_inputs):
                errors.append(_err(
                    "non_alchemy_transformations", tid, "input_class_refs", sorted(expected_inputs), in_refs,
                    "expected each melee weapon except MagesStaff exactly once, including MirrorSword",
                ))
            # The separate positive-weight output check below compares sets, so check multiplicity here.
            if isinstance(out_refs, list) and len(out_refs) != len(set(map(str, out_refs))):
                errors.append(_err(
                    "non_alchemy_transformations", tid, "output_class_refs", "unique outputs", out_refs,
                    "duplicate melee weapon transmutation output",
                ))
        if not isinstance(in_refs, list) or not in_refs or not isinstance(out_refs, list) or not out_refs:
            errors.append(_err("non_alchemy_transformations", tid, "output_class_refs", "non-empty input/output_class_refs", out_refs, "transformation missing input/output refs"))
            continue
        for ref in in_refs:
            if str(ref) not in playable_classes:
                errors.append(_err("non_alchemy_transformations", tid, "input_class_refs", "subset of playable_classes", ref, f"dangling transformation input_class_ref {ref!r}"))
        for ref in out_refs:
            ref_str = str(ref)
            if ref_str not in playable_classes:
                errors.append(_err("non_alchemy_transformations", tid, "output_class_refs", "subset of playable_classes", ref_str, f"dangling transformation output_class_ref {ref_str!r}"))
            else:
                expected_tx_producing[ref_str].add(tid)

    # Weight-grounded random output pool verification (prevents prob-0 leaks into random outputs/shop)
    snap_seed_to_dart = snap_static_maps.get("seed_to_tipped_dart", {})
    snap_ep = snap_static_maps.get("exotic_potions", {})
    snap_es = snap_static_maps.get("exotic_scrolls", {})
    pos_seeds = sorted(set(positive_gen_by_cat.get("SEED", [])))
    pos_potions = sorted(set(positive_gen_by_cat.get("POTION", [])))
    pos_scrolls = sorted(set(positive_gen_by_cat.get("SCROLL", [])))
    pos_stones = sorted(set(positive_gen_by_cat.get("STONE", [])))
    pos_melee = sorted(
        {c for tc in ("WEP_T1", "WEP_T2", "WEP_T3", "WEP_T4", "WEP_T5") for c in positive_gen_by_cat.get(tc, [])}
    )
    pos_missiles = sorted(
        {c for tc in ("MIS_T1", "MIS_T2", "MIS_T3", "MIS_T4", "MIS_T5") for c in positive_gen_by_cat.get(tc, [])}
    )
    pos_artifacts = sorted(set(positive_gen_by_cat.get("ARTIFACT", [])))
    all_rings = sorted(set(positive_gen_by_cat.get("RING", [])))
    exp_random_tipped_darts = sorted(
        {str(snap_seed_to_dart[s]) for s in pos_seeds if isinstance(snap_seed_to_dart, dict) and s in snap_seed_to_dart}
    )
    exp_recycle_outputs = sorted(
        set(pos_potions)
        | {str(snap_ep[p]) for p in pos_potions if isinstance(snap_ep, dict) and p in snap_ep}
        | set(pos_scrolls)
        | {str(snap_es[s]) for s in pos_scrolls if isinstance(snap_es, dict) and s in snap_es}
        | set(pos_seeds)
        | set(pos_stones)
        | set(exp_random_tipped_darts)
    )
    expected_tx_outputs_exact: dict[str, list[str]] = {
        "tx__transmute_seed": pos_seeds,
        "tx__transmute_tipped_dart": exp_random_tipped_darts,
        "tx__transmute_runestone": pos_stones,
        "tx__recycle_consumable": exp_recycle_outputs,
        "tx__transmute_melee_weapon": pos_melee,
        "tx__transmute_missile_weapon": pos_missiles,
        "tx__transmute_artifact": sorted(set(pos_artifacts) | set(all_rings)),
        "tx__tip_dart": sorted(str(v) for v in snap_seed_to_dart.values()) if isinstance(snap_seed_to_dart, dict) else [],
    }
    for tid, exp_outs in expected_tx_outputs_exact.items():
        tx_obj = tx_by_id.get(tid)
        if tx_obj is None:
            errors.append(_err("non_alchemy_transformations", tid, "id", "present", "missing", f"missing required transformation {tid!r}"))
            continue
        actual_outs = sorted(set(str(x) for x in (tx_obj.get("output_class_refs") or [])))
        if actual_outs != exp_outs:
            extra = sorted(set(actual_outs) - set(exp_outs))
            missing = sorted(set(exp_outs) - set(actual_outs))
            errors.append(
                _err(
                    "non_alchemy_transformations",
                    tid,
                    "output_class_refs",
                    exp_outs,
                    actual_outs,
                    f"{tid} output_class_refs violates Generator default_probs / TippedDart.types (extra={extra}, missing={missing})",
                )
            )

    tip_dart_tx = tx_by_id.get("tx__tip_dart")
    if tip_dart_tx is not None and isinstance(snap_seed_to_dart, dict):
        exp_tip_inputs = sorted({f"{PKG}items.weapon.missiles.darts.Dart"} | {str(k) for k in snap_seed_to_dart.keys()})
        actual_tip_inputs = sorted(set(str(x) for x in (tip_dart_tx.get("input_class_refs") or [])))
        if actual_tip_inputs != exp_tip_inputs:
            errors.append(
                _err(
                    "non_alchemy_transformations",
                    "tx__tip_dart",
                    "input_class_refs",
                    exp_tip_inputs,
                    actual_tip_inputs,
                    "tx__tip_dart input_class_refs must equal Dart + all 12 TippedDart.types seed keys",
                )
            )

    # Symmetric bidirectional check: recipes_producing, transformations_producing & weight-grounded acquisition sources
    exp_random_tipped_set = set(exp_random_tipped_darts)
    for entry in playable_entries:
        if not isinstance(entry, dict):
            continue
        cls_str = str(entry.get("class_name") or "")
        if cls_str not in playable_classes:
            continue
        eid = str(entry.get("id") or "")
        acq = entry.get("acquisition")
        if not isinstance(acq, dict):
            continue
        actual_rec_prod = set(str(x) for x in (acq.get("recipes_producing") or [])) if isinstance(acq.get("recipes_producing"), list) else set()
        exp_rec_prod = expected_recipes_producing.get(cls_str, set())
        if actual_rec_prod != exp_rec_prod:
            errors.append(_err("playable_entries", eid, "acquisition.recipes_producing", sorted(exp_rec_prod), sorted(actual_rec_prod), f"recipes_producing mismatch for {cls_str} (bidirectionality with recipes.output_class_refs)"))
        actual_tx_prod = set(str(x) for x in (acq.get("transformations_producing") or [])) if isinstance(acq.get("transformations_producing"), list) else set()
        exp_tx_prod = expected_tx_producing.get(cls_str, set())
        if actual_tx_prod != exp_tx_prod:
            errors.append(_err("playable_entries", eid, "acquisition.transformations_producing", sorted(exp_tx_prod), sorted(actual_tx_prod), f"transformations_producing mismatch for {cls_str} (bidirectionality with non_alchemy_transformations.output_class_refs)"))

        sources_list = acq.get("sources") if isinstance(acq.get("sources"), list) else []
        sources_set = {str(s) for s in sources_list}
        for zero_cat in sorted(zero_prob_gen_cats_of_class.get(cls_str, set())):
            bad_gen_src = f"generator:{zero_cat}"
            if bad_gen_src in sources_set:
                errors.append(
                    _err(
                        "playable_entries",
                        eid,
                        "acquisition.sources",
                        f"must not contain {bad_gen_src!r} (default_probs == 0)",
                        sorted(sources_set),
                        f"{eid} ({cls_str}) lists {bad_gen_src!r} despite default_probs == 0 in {zero_cat}",
                    )
                )
        if entry.get("category") == "tipped_dart":
            has_shop = "shop:2_random_tipped_darts" in sources_set
            if cls_str in exp_random_tipped_set and not has_shop:
                errors.append(
                    _err(
                        "playable_entries",
                        eid,
                        "acquisition.sources",
                        "contains 'shop:2_random_tipped_darts'",
                        sorted(sources_set),
                        f"random-rollable TippedDart {eid} missing shop:2_random_tipped_darts source",
                    )
                )
            elif cls_str not in exp_random_tipped_set and has_shop:
                errors.append(
                    _err(
                        "playable_entries",
                        eid,
                        "acquisition.sources",
                        "excludes 'shop:2_random_tipped_darts'",
                        sorted(sources_set),
                        f"non-random TippedDart {eid} ({cls_str}) must not list shop:2_random_tipped_darts (mapped seed has default_probs == 0)",
                    )
                )

    # 8. Equipment modifiers (48: 27 ENCHANTMENTS + 21 GLYPHS)
    seen_mod_classes: set[str] = set()
    weapon_mods = 0
    armor_mods = 0
    for idx, mod in enumerate(equipment_modifiers):
        if not isinstance(mod, dict):
            continue
        mid = str(mod.get("id") or f"index[{idx}]")
        mcls = mod.get("class_name")
        if not _is_non_empty_str(mcls) or str(mcls) not in modifier_group_of_class:
            errors.append(_err("equipment_modifiers", mid, "class_name", "valid Catalog ENCHANTMENTS/GLYPHS class", mcls, f"unknown modifier class_name {mcls!r}"))
            continue
        mcls_str = str(mcls)
        if mcls_str in seen_mod_classes:
            errors.append(_err("equipment_modifiers", mid, "class_name", "unique modifier class_name", mcls_str, f"duplicate modifier class_name {mcls_str!r}"))
        seen_mod_classes.add(mcls_str)
        exp_group = modifier_group_of_class[mcls_str]
        if mod.get("catalog_group") != exp_group:
            errors.append(_err("equipment_modifiers", mid, "catalog_group", exp_group, mod.get("catalog_group"), "modifier catalog_group mismatch"))
        is_curse = mod.get("is_curse")
        if not isinstance(is_curse, bool):
            errors.append(_err("equipment_modifiers", mid, "is_curse", "boolean", is_curse, "modifier is_curse must be boolean"))
        else:
            if exp_group == "ENCHANTMENTS":
                weapon_mods += 1
                exp_kind = "weapon_curse" if is_curse else "weapon_enchantment"
            else:
                armor_mods += 1
                exp_kind = "armor_curse" if is_curse else "armor_glyph"
            if mod.get("kind") != exp_kind:
                errors.append(_err("equipment_modifiers", mid, "kind", exp_kind, mod.get("kind"), "modifier kind mismatch"))
        if mod.get("rarity_tier") not in VALID_MODIFIER_RARITIES:
            errors.append(_err("equipment_modifiers", mid, "rarity_tier", sorted(VALID_MODIFIER_RARITIES), mod.get("rarity_tier"), "invalid modifier rarity_tier"))
        if mod.get("p3_owner") != "P3-02":
            errors.append(_err("equipment_modifiers", mid, "p3_owner", "P3-02", mod.get("p3_owner"), "modifier p3_owner must be P3-02"))
        if not _is_non_empty_str(mod.get("summary")):
            errors.append(_err("equipment_modifiers", mid, "summary", "non-empty string", mod.get("summary"), "modifier summary must be non-empty"))
        _check_source_and_blob(errors, section="equipment_modifiers", item_id=mid, rec=mod, blobs=blobs)

    missing_mods = sorted(set(modifier_group_of_class.keys()) - seen_mod_classes)
    if missing_mods:
        errors.append(_err("equipment_modifiers", missing_mods[0], "class_name", "present in equipment_modifiers", "missing", f"missing equipment modifier {missing_mods[0]}"))
    if weapon_mods != EXPECTED_COUNTS["weapon_enchantments_and_curses"] or armor_mods != EXPECTED_COUNTS["armor_glyphs_and_curses"]:
        errors.append(_err("equipment_modifiers", "<counts>", "weapon_armor_split", [EXPECTED_COUNTS["weapon_enchantments_and_curses"], EXPECTED_COUNTS["armor_glyphs_and_curses"]], [weapon_mods, armor_mods], "equipment_modifiers weapon/armor count mismatch"))

    # 9. C# baseline 1-to-1 bidirectional check
    if len(csharp_parsed) != EXPECTED_COUNTS["csharp_definition_ids"]:
        errors.append(_err("csharp_definition_mappings", "<csharp_ids>", "count", EXPECTED_COUNTS["csharp_definition_ids"], len(csharp_parsed), f"expected {EXPECTED_COUNTS['csharp_definition_ids']} constants in ItemDefinitionId.cs, got {len(csharp_parsed)}"))

    mapped_consts: dict[str, tuple[str, str]] = {}
    for idx, row in enumerate(csharp_mappings):
        if not isinstance(row, dict):
            errors.append(_err("csharp_definition_mappings", f"index[{idx}]", "type", "object", type(row).__name__, "csharp_definition_mappings entry must be object"))
            continue
        cname = str(row.get("csharp_constant") or "")
        cid = str(row.get("id") or "")
        ccls = str(row.get("class_name") or "")
        if cname not in csharp_parsed:
            errors.append(_err("csharp_definition_mappings", cname or f"index[{idx}]", "csharp_constant", "defined in ItemDefinitionId.cs", cname, f"unknown csharp_constant {cname!r}"))
            continue
        if cname in mapped_consts:
            errors.append(_err("csharp_definition_mappings", cname, "csharp_constant", "unique constant", cname, f"duplicate csharp_constant {cname!r}"))
            continue
        if csharp_parsed[cname] != cid:
            errors.append(_err("csharp_definition_mappings", cname, "id", csharp_parsed[cname], cid, f"C# constant {cname} value mismatch"))
        if ccls not in playable_classes:
            errors.append(_err("csharp_definition_mappings", cname, "class_name", "playable_classes", ccls, f"C# mapping references non-playable class {ccls!r}"))
        mapped_consts[cname] = (cid, ccls)

    missing_cs = sorted(set(csharp_parsed.keys()) - set(mapped_consts.keys()))
    if missing_cs:
        errors.append(_err("csharp_definition_mappings", missing_cs[0], "csharp_constant", "present in csharp_definition_mappings", "missing", f"unmapped ItemDefinitionId.cs constant {missing_cs[0]}"))

    expected_cs_ids = set(csharp_parsed.values())
    actual_cs_ids = set(csharp_entries_by_id.keys())
    if actual_cs_ids != expected_cs_ids:
        missing_in_entries = sorted(expected_cs_ids - actual_cs_ids)
        extra_in_entries = sorted(actual_cs_ids - expected_cs_ids)
        errors.append(_err(
            "csharp_definition_mappings",
            (missing_in_entries or extra_in_entries)[0],
            "evidence.csharp_definition_id",
            sorted(expected_cs_ids)[:3],
            {"missing": missing_in_entries, "extra": extra_in_entries},
            "playable_entries evidence.csharp_definition_id does not match ItemDefinitionId.cs 1-to-1",
        ))
    else:
        for cname, (cid, ccls) in mapped_consts.items():
            entry = csharp_entries_by_id.get(cid)
            if entry is not None and entry.get("class_name") != ccls:
                errors.append(_err("csharp_definition_mappings", cname, "class_name", entry.get("class_name"), ccls, f"C# mapping class mismatch for {cname}"))

    return errors


def _format_failure_line(err: dict[str, object], total: int) -> str:
    sec = err.get("section")
    eid = err.get("id")
    field = err.get("field")
    msg = err.get("message")
    prefix = "TAMPER:" if sec == "probe" and eid == "probe-snapshot.json" and field == "sha256" else "MISMATCH:"
    suffix = f" ({total} total error(s))" if total > 1 else ""
    return f"{prefix} [{sec}] id={eid} field={field}: {msg}{suffix}"


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", type=Path, default=ROOT.parent / "shattered-pixel-dungeon")
    parser.add_argument("--cache", type=Path, default=ROOT / "artifacts/map-probe")
    parser.add_argument("--snapshot", type=Path, default=HERE / "probe-snapshot.json")
    parser.add_argument("--catalog", type=Path, default=HERE / "item-catalog.json")
    parser.add_argument("--csharp-ids", type=Path, default=HERE / "p1-02-ids.cs.txt")
    parser.add_argument("--skip-jvm", action="store_true", help="Skip javac/java double-JVM probe execution")
    parser.add_argument("--print-hashes", action="store_true", help="Print input, probe, and catalog SHA-256 digests")
    parser.add_argument("--report-json", type=Path, help="Write deterministic verification report as JSON")
    args = parser.parse_args(argv)

    probe_source = HERE / "ItemCatalogProbe.java"

    try:
        validate_report_path(
            args.report_json,
            snapshot_path=args.snapshot,
            catalog_path=args.catalog,
            csharp_ids_path=args.csharp_ids,
            probe_source_path=probe_source,
        )
    except ValueError as exc:
        print(f"PREFLIGHT ERROR: {exc}", file=sys.stderr)
        return 2

    for label, path in (
        ("ItemCatalogProbe.java", probe_source),
        ("snapshot", args.snapshot),
        ("catalog", args.catalog),
        ("csharp-ids", args.csharp_ids),
    ):
        if not path.is_file():
            print(f"PREFLIGHT ERROR: missing {label} file: {path}", file=sys.stderr)
            return 2

    probe_source_sha256 = sha256_bytes(probe_source.read_bytes())
    if probe_source_sha256 != PROBE_SOURCE_SHA256:
        print(
            f"PREFLIGHT ERROR: ItemCatalogProbe.java SHA-256 mismatch: expected {PROBE_SOURCE_SHA256}, got {probe_source_sha256}",
            file=sys.stderr,
        )
        return 2

    try:
        blobs, upstream_tree_sha256 = load_upstream_java_blobs(args.source)
        csharp_parsed = parse_csharp_definition_ids(args.csharp_ids)
    except (PreflightError, ValueError) as exc:
        print(f"PREFLIGHT ERROR: {exc}", file=sys.stderr)
        return 2

    jar_hashes: dict[str, str] = {}
    run1_sha256: str | None = None
    run2_sha256: str | None = None
    if not args.skip_jvm:
        try:
            upstream_tree_sha256, jar_hashes, _out1, _out2, run1_sha256, run2_sha256 = run_double_jvm_probe(
                args.source,
                args.cache,
                probe_source,
            )
        except PreflightError as exc:
            print(f"PREFLIGHT ERROR: {exc}", file=sys.stderr)
            return 2

    snapshot_bytes = args.snapshot.read_bytes()
    snapshot_sha256 = sha256_bytes(snapshot_bytes)
    catalog_bytes = args.catalog.read_bytes()
    catalog_sha256 = sha256_bytes(catalog_bytes)

    errors: list[dict[str, object]] = []
    if snapshot_sha256 != PROBE_SNAPSHOT_SHA256:
        errors.append(
            _err(
                "probe",
                "probe-snapshot.json",
                "sha256",
                PROBE_SNAPSHOT_SHA256,
                snapshot_sha256,
                f"probe-snapshot.json SHA-256 mismatch: expected {PROBE_SNAPSHOT_SHA256}, got {snapshot_sha256}",
            )
        )
    if not args.skip_jvm:
        if run1_sha256 != run2_sha256:
            errors.append(
                _err(
                    "probe",
                    "ItemCatalogProbe",
                    "run2_sha256",
                    run1_sha256,
                    run2_sha256,
                    f"non-deterministic double-JVM ItemCatalogProbe output ({run1_sha256} != {run2_sha256})",
                )
            )
        if run1_sha256 != snapshot_sha256:
            errors.append(
                _err(
                    "probe",
                    "ItemCatalogProbe",
                    "run1_sha256",
                    snapshot_sha256,
                    run1_sha256,
                    f"double-JVM ItemCatalogProbe output ({run1_sha256}) != snapshot ({snapshot_sha256})",
                )
            )

    snapshot_obj: object = None
    catalog_obj: object = None
    try:
        snapshot_obj = json.loads(snapshot_bytes.decode("utf-8"))
    except (UnicodeDecodeError, json.JSONDecodeError) as exc:
        errors.append(_err("probe", "probe-snapshot.json", "json", "valid UTF-8 JSON", str(exc), f"invalid snapshot JSON: {exc}"))
    try:
        catalog_obj = json.loads(catalog_bytes.decode("utf-8"))
    except (UnicodeDecodeError, json.JSONDecodeError) as exc:
        errors.append(_err("schema", "<root>", "json", "valid UTF-8 JSON", str(exc), f"invalid catalog JSON: {exc}"))

    if snapshot_obj is not None and catalog_obj is not None:
        errors.extend(verify_catalog_data(catalog_obj, snapshot_obj, blobs, csharp_parsed))

    report: dict[str, object] = {
        "schema_version": "1.0",
        "matched": len(errors) == 0,
        "jvm_verified": not args.skip_jvm,
        "mode": "skip-jvm" if args.skip_jvm else "full-jvm",
        "inputs": {
            "upstream_commit": REV,
            "upstream_java_count": UPSTREAM_JAVA_COUNT,
            "upstream_java_tree_sha256": upstream_tree_sha256,
            "probe_source_sha256": probe_source_sha256,
            "dependency_jars_sha256": jar_hashes,
        },
        "probe": {
            "snapshot_sha256": snapshot_sha256,
            "run1_sha256": run1_sha256,
            "run2_sha256": run2_sha256,
        },
        "catalog_sha256": catalog_sha256,
        "counts": catalog_obj.get("counts") if isinstance(catalog_obj, dict) else None,
        "errors": errors,
        "first_error": errors[0] if errors else None,
    }

    try:
        _write_report(
            args.report_json,
            report,
            snapshot_path=args.snapshot,
            catalog_path=args.catalog,
            csharp_ids_path=args.csharp_ids,
            probe_source_path=probe_source,
        )
    except ValueError as exc:
        print(f"PREFLIGHT ERROR: {exc}", file=sys.stderr)
        return 2

    if args.print_hashes:
        print(f"INPUT  upstream={REV} java_files={UPSTREAM_JAVA_COUNT} tree_sha256={upstream_tree_sha256}")
        print(f"INPUT  probe_source_sha256={probe_source_sha256}")
        if args.skip_jvm:
            print(f"PROBE  snapshot_sha256={snapshot_sha256} jvm=skipped")
        else:
            print(f"PROBE  snapshot_sha256={snapshot_sha256} run1={run1_sha256} run2={run2_sha256}")
        print(f"CATALOG sha256={catalog_sha256} matched={len(errors) == 0}")

    if errors:
        print(_format_failure_line(errors[0], len(errors)), file=sys.stderr)
        return 1

    mode_label = "skip-jvm" if args.skip_jvm else "double-JVM"
    print(
        f"Item & recipe catalog verification passed ({mode_label}: "
        f"{EXPECTED_COUNTS['total_item_classes']} classes = {EXPECTED_COUNTS['catalog_playable_classes']} Catalog "
        f"+ {EXPECTED_COUNTS['outside_catalog_playable_classes']} outside + {EXPECTED_COUNTS['excluded_classes']} excluded, "
        f"{EXPECTED_COUNTS['playable_entries']} playable entries, {EXPECTED_COUNTS['recipe_classes']} recipes, "
        f"{EXPECTED_COUNTS['non_alchemy_transformations']} transformations, {EXPECTED_COUNTS['equipment_modifiers']} modifiers, "
        f"{EXPECTED_COUNTS['csharp_definition_ids']} C# IDs)"
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
