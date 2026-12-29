"""Deterministic builder for tools/reference/items/item-catalog.json."""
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
import zipfile

HERE = Path(__file__).resolve().parent
if str(HERE) not in sys.path:
    sys.path.insert(0, str(HERE))

from catalog_metadata import (  # noqa: E402
    ABSTRACT_RECIPE_SPECS_2,
    BEHAVIOR_VARIANTS_8,
    CSHARP_ID_MAP,
    CUSTOM_RECIPE_SPECS_14,
    EXCLUDED_CLASSES_68,
    MODIFIER_SPECS_48,
    NON_ALCHEMY_TRANSFORMATIONS_23,
    OUTSIDE_CATALOG_PLAYABLE_17,
    PKG,
    PROBE_SNAPSHOT_SHA256,
    PROBE_SOURCE_SHA256,
    UPSTREAM_JAVA_COUNT,
    UPSTREAM_JAVA_TREE_SHA256,
    UPSTREAM_REPO,
    UPSTREAM_REV,
    UPSTREAM_VERSION,
    base_id_for_class,
    build_entry_acquisition,
    build_entry_behavior,
    build_entry_lifecycle,
    camel_to_snake,
    category_and_p3_for_class,
)

ROOT = HERE.parents[2]
JAVA_MODULES = ("core/src/main/java", "SPD-classes/src/main/java", "services/src/main/java")
CSHARP_CONST_RE = re.compile(r'public\s+const\s+string\s+(\w+)\s*=\s*"([^"]+)"\s*;')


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


def validate_out_path(out_path: Path, snapshot_path: Path, csharp_ids_path: Path) -> None:
    if out_path.exists() and out_path.is_dir():
        raise ValueError(f"--out path {out_path} points to a directory; expected a file path")
    protected = [
        HERE / "probe-snapshot.json",
        HERE / "ItemCatalogProbe.java",
        HERE / "catalog_metadata.py",
        HERE / "catalog_builder.py",
        HERE / "verify_catalog.py",
        HERE / "test_catalog.py",
        ROOT / "scripts/world/items/ItemDefinitionId.cs",
        HERE / "p1-02-ids.cs.txt",
        snapshot_path,
        csharp_ids_path,
    ]
    for p in protected:
        if paths_refer_to_same_file(out_path, p):
            raise ValueError(f"--out path {out_path} conflicts with protected file {p}")


def parse_csharp_definition_ids(csharp_path: Path) -> dict[str, str]:
    if not csharp_path.is_file():
        raise ValueError(f"missing C# definition file: {csharp_path}")
    text = csharp_path.read_text(encoding="utf-8")
    parsed: dict[str, str] = {}
    for const_name, value in CSHAPE_MATCHES(text):
        if const_name in parsed:
            raise ValueError(f"duplicate C# constant {const_name} in {csharp_path}")
        parsed[const_name] = value
    return parsed


def CSHAPE_MATCHES(text: str) -> list[tuple[str, str]]:
    return CSHARP_CONST_RE.findall(text)


def load_upstream_java_blobs(source_repo: Path) -> tuple[dict[str, str], str]:
    try:
        head = subprocess.check_output(
            ["git", "-C", str(source_repo), "rev-parse", "HEAD"],
            text=True,
            stderr=subprocess.PIPE,
        ).strip()
    except (OSError, subprocess.CalledProcessError) as exc:
        raise ValueError(f"unable to read git HEAD from {source_repo}: {exc}") from exc

    if head != UPSTREAM_REV:
        raise ValueError(f"Expected upstream HEAD {UPSTREAM_REV}, got {head}")

    try:
        ls_out = subprocess.check_output(
            ["git", "-C", str(source_repo), "ls-tree", "-r", "-z", UPSTREAM_REV, "--", *JAVA_MODULES],
            stderr=subprocess.PIPE,
        )
    except (OSError, subprocess.CalledProcessError) as exc:
        raise ValueError(f"unable to read git tree from {source_repo}: {exc}") from exc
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
        raise ValueError(
            f"Expected {UPSTREAM_JAVA_COUNT} upstream Java files, got {len(sorted_paths)}"
        )

    # Compute exact upstream_java_tree_sha256 matching tools/reference/generation/replay.py (git archive + hash_source_tree)
    try:
        arc_res = subprocess.run(
            ["git", "-C", str(source_repo), "archive", "--format=zip", UPSTREAM_REV, *JAVA_MODULES],
            stdout=subprocess.PIPE,
            stderr=subprocess.PIPE,
        )
    except OSError as exc:
        raise ValueError(f"unable to run git archive on {source_repo}: {exc}") from exc

    if arc_res.returncode != 0:
        err = arc_res.stderr.decode("utf-8", errors="replace")
        raise ValueError(f"git archive failed (exit {arc_res.returncode}): {err}")

    tree_hasher = hashlib.sha256()
    with zipfile.ZipFile(io.BytesIO(arc_res.stdout)) as zf:
        archive_java = sorted(name for name in zf.namelist() if name.endswith(".java"))
        if archive_java != sorted_paths:
            raise ValueError(
                f"git archive Java file list mismatch: expected {len(sorted_paths)}, got {len(archive_java)}"
            )
        for rel in sorted_paths:
            digest = sha256_bytes(zf.read(rel))
            tree_hasher.update(f"{rel}\n{digest}\n".encode("utf-8"))

    tree_sha256 = tree_hasher.hexdigest()
    if tree_sha256 != UPSTREAM_JAVA_TREE_SHA256:
        raise ValueError(
            f"Expected upstream_java_tree_sha256 {UPSTREAM_JAVA_TREE_SHA256}, got {tree_sha256}"
        )
    return blobs, tree_sha256


def source_file_for_class(class_name: str) -> str:
    top_level = class_name.split("$", 1)[0]
    return "core/src/main/java/" + top_level.replace(".", "/") + ".java"


def _positive_default_classes_by_category(gen_cats: list[dict[str, object]]) -> dict[str, list[str]]:
    result: dict[str, list[str]] = {}
    for gc in gen_cats:
        gname = str(gc["name"])
        classes = [str(c) for c in (gc.get("classes") or [])]  # type: ignore[union-attr]
        dprobs = gc.get("default_probs") or []
        if dprobs and len(dprobs) == len(classes):  # type: ignore[arg-type]
            result[gname] = [cls for cls, prob in zip(classes, dprobs) if float(prob) > 0.0]  # type: ignore[arg-type]
        else:
            result[gname] = classes
    return result


def _expand_refs(
    spec: object,
    static_maps: dict[str, object],
    class_groups: dict[str, list[str]],
    positive_gen_by_cat: dict[str, list[str]],
    playable_set: set[str],
) -> list[str]:
    seed_to_dart: dict[str, str] = static_maps["seed_to_tipped_dart"]  # type: ignore[assignment]
    ep: dict[str, str] = static_maps["exotic_potions"]  # type: ignore[assignment]
    es: dict[str, str] = static_maps["exotic_scrolls"]  # type: ignore[assignment]
    pos_seeds = positive_gen_by_cat["SEED"]
    pos_potions = positive_gen_by_cat["POTION"]
    pos_scrolls = positive_gen_by_cat["SCROLL"]
    pos_stones = positive_gen_by_cat["STONE"]
    random_tipped_darts = [seed_to_dart[s] for s in pos_seeds if s in seed_to_dart]

    if isinstance(spec, list):
        refs = list(spec)
    elif spec == "all_wands":
        refs = list(class_groups["WANDS"])
    elif spec == "all_missiles_and_darts":
        refs = list(class_groups["THROWN_WEAPONS"]) + list(class_groups["TIPPED_DARTS"])
    elif spec == "all_tipped_darts":
        refs = list(class_groups["TIPPED_DARTS"])
    elif spec == "random_tipped_darts":
        refs = list(random_tipped_darts)
    elif spec == "tip_dart_inputs":
        refs = [f"{PKG}items.weapon.missiles.darts.Dart"] + list(seed_to_dart.keys())
    elif spec == "all_non_dart_missiles":
        refs = [c for c in class_groups["THROWN_WEAPONS"] if c != f"{PKG}items.weapon.missiles.darts.Dart"]
    elif spec == "positive_default_missiles":
        refs = [
            c
            for tier_cat in ("MIS_T1", "MIS_T2", "MIS_T3", "MIS_T4", "MIS_T5")
            for c in positive_gen_by_cat[tier_cat]
        ]
    elif spec == "transmute_melee_inputs":
        refs = [c for c in class_groups["MELEE_WEAPONS"] if c != f"{PKG}items.weapon.melee.MagesStaff"]
        # VaultMirror grants a Greatsword subclass outside the journal and generator pools.
        refs.append(f"{PKG}actors.mobs.npcs.VaultMirror$MirrorSword")
    elif spec == "positive_default_melee_weapons":
        refs = [
            c
            for tier_cat in ("WEP_T1", "WEP_T2", "WEP_T3", "WEP_T4", "WEP_T5")
            for c in positive_gen_by_cat[tier_cat]
        ]
    elif spec == "all_potions":
        refs = list(ep.keys())
    elif spec == "all_exotic_potions":
        refs = list(ep.values())
    elif spec == "all_potions_and_exotics":
        refs = list(ep.keys()) + list(ep.values())
    elif spec == "all_scrolls":
        refs = list(es.keys())
    elif spec == "all_exotic_scrolls":
        refs = list(es.values())
    elif spec == "all_scrolls_and_exotics":
        refs = list(es.keys()) + list(es.values())
    elif spec == "all_stones":
        refs = list(static_maps["scroll_to_stone"].values())  # type: ignore[union-attr]
    elif spec == "positive_default_stones":
        refs = list(pos_stones)
    elif spec == "all_seeds_in_map":
        refs = list(static_maps["seed_to_potion"].keys())  # type: ignore[union-attr]
    elif spec == "positive_default_seeds":
        refs = list(pos_seeds)
    elif spec == "all_rings":
        refs = list(class_groups["RINGS"])
    elif spec == "positive_default_artifacts":
        refs = list(positive_gen_by_cat["ARTIFACT"])
    elif spec == "positive_default_artifacts_plus_rings":
        refs = list(positive_gen_by_cat["ARTIFACT"]) + list(class_groups["RINGS"])
    elif spec == "all_trinkets":
        refs = list(class_groups["TRINKETS"])
    elif spec == "enhance_bomb_inputs":
        refs = [f"{PKG}items.bombs.Bomb"] + [str(e["catalyst"]) for e in static_maps["enhance_bomb"]]  # type: ignore[index]
    elif spec == "enhance_bomb_outputs":
        refs = [str(e["output"]) for e in static_maps["enhance_bomb"]]  # type: ignore[index]
    elif spec == "cook_fruit_inputs":
        refs = [f"{PKG}items.food.Blandfruit"] + list(static_maps["seed_to_potion"].keys())  # type: ignore[union-attr]
    elif spec == "unstable_brew_inputs":
        refs = list(ep.keys()) + list(ep.values()) + list(class_groups["SEEDS"])
    elif spec == "alchemize_inputs":
        refs = list(class_groups["SEEDS"]) + list(class_groups["STONES"])
    elif spec == "unstable_spell_inputs":
        refs = list(es.keys()) + list(es.values()) + list(class_groups["STONES"])
    elif spec == "recycle_input_pool":
        refs = (
            list(ep.keys())
            + list(ep.values())
            + list(es.keys())
            + list(es.values())
            + list(class_groups["SEEDS"])
            + list(class_groups["STONES"])
            + list(class_groups["TIPPED_DARTS"])
        )
    elif spec == "recycle_output_pool":
        # Recycle.java:68-84 draws via Generator.randomUsingDefaults / TippedDart.randomTipped,
        # so prob-0 entries (and their exotic/dart counterparts) can never be rolled as outputs.
        refs = (
            list(pos_potions)
            + [ep[p] for p in pos_potions if p in ep]
            + list(pos_scrolls)
            + [es[s] for s in pos_scrolls if s in es]
            + list(pos_seeds)
            + list(pos_stones)
            + list(random_tipped_darts)
        )
    else:
        raise ValueError(f"Unknown expansion spec: {spec!r}")

    deduped = sorted(set(refs))
    missing = [r for r in deduped if r not in playable_set]
    if missing:
        raise ValueError(f"Expanded refs not in playable_classes: {missing}")
    return deduped


def build_catalog(snapshot: dict[str, object], blobs: dict[str, str], csharp_parsed: dict[str, str]) -> dict[str, object]:
    # 1. Validate C# mappings 1-to-1 against ItemDefinitionId.cs
    if set(csharp_parsed.keys()) != set(CSHARP_ID_MAP.keys()):
        missing = sorted(set(csharp_parsed) - set(CSHARP_ID_MAP))
        extra = sorted(set(CSHARP_ID_MAP) - set(csharp_parsed))
        raise ValueError(f"ItemDefinitionId.cs mismatch: missing={missing}, extra={extra}")
    for const_name, const_val in csharp_parsed.items():
        mapped_id, _ = CSHARP_ID_MAP[const_name]
        if const_val != mapped_id:
            raise ValueError(f"C# constant {const_name} value {const_val!r} != {mapped_id!r}")
    csharp_by_class: dict[str, tuple[str, str]] = {}
    for const_name, (entry_id, cls_name) in CSHARP_ID_MAP.items():
        if cls_name in csharp_by_class:
            raise ValueError(f"Duplicate class {cls_name} in CSHARP_ID_MAP")
        csharp_by_class[cls_name] = (const_name, entry_id)

    # 2. Partition all 372 item classes
    item_classes_list: list[dict[str, object]] = snapshot["item_classes"]  # type: ignore[assignment]
    snap_by_class = {str(item["class"]): item for item in item_classes_list}
    if len(snap_by_class) != 372:
        raise ValueError(f"Expected 372 item_classes, got {len(snap_by_class)}")

    catalog_groups: list[dict[str, object]] = snapshot["catalog_groups"]  # type: ignore[assignment]
    class_groups: dict[str, list[str]] = {}
    catalog_group_of_class: dict[str, str] = {}
    for cg in catalog_groups:
        gname = str(cg["name"])
        items = [str(x) for x in cg["items"]]  # type: ignore[index]
        class_groups[gname] = items
        if gname not in ("ENCHANTMENTS", "GLYPHS"):
            for cls_name in items:
                catalog_group_of_class[cls_name] = gname

    if len(catalog_group_of_class) != 287:
        raise ValueError(f"Expected 287 Catalog item classes, got {len(catalog_group_of_class)}")

    outside_set = set(OUTSIDE_CATALOG_PLAYABLE_17.keys())
    excluded_set = set(EXCLUDED_CLASSES_68.keys())
    catalog_set = set(catalog_group_of_class.keys())

    if catalog_set & outside_set or catalog_set & excluded_set or outside_set & excluded_set:
        raise ValueError("Item class partition is not pairwise disjoint")
    playable_set = catalog_set | outside_set
    if len(playable_set) != 304 or len(excluded_set) != 68:
        raise ValueError(f"Unexpected partition sizes: playable={len(playable_set)}, excluded={len(excluded_set)}")
    if (playable_set | excluded_set) != set(snap_by_class.keys()):
        raise ValueError("Item class partition does not cover all 372 classes")

    # 3. Generator category reverse index (all listed vs positive default_probs)
    gen_cats: list[dict[str, object]] = snapshot["generator_categories"]  # type: ignore[assignment]
    positive_gen_by_cat = _positive_default_classes_by_category(gen_cats)
    gen_cats_of_class: dict[str, list[str]] = {c: [] for c in playable_set}
    positive_gen_cats_of_class: dict[str, list[str]] = {c: [] for c in playable_set}
    for gc in gen_cats:
        gname = str(gc["name"])
        for cls_name in gc["classes"]:  # type: ignore[index]
            cname = str(cls_name)
            if cname in gen_cats_of_class and gname not in gen_cats_of_class[cname]:
                gen_cats_of_class[cname].append(gname)
        for cls_name in positive_gen_by_cat[gname]:
            if cls_name in positive_gen_cats_of_class and gname not in positive_gen_cats_of_class[cls_name]:
                positive_gen_cats_of_class[cls_name].append(gname)

    static_maps: dict[str, object] = snapshot["static_maps"]  # type: ignore[assignment]
    seed_to_tipped_dart: dict[str, str] = static_maps["seed_to_tipped_dart"]  # type: ignore[assignment]
    random_tipped_dart_set = {seed_to_tipped_dart[s] for s in positive_gen_by_cat["SEED"] if s in seed_to_tipped_dart}

    # 4. Build recipes (41 total: 39 concrete + 2 abstract)
    recipes: list[dict[str, object]] = []
    recipes_by_output_class: dict[str, list[str]] = {c: [] for c in playable_set}
    for r in snapshot["recipe_classes"]:  # type: ignore[assignment]
        r_cls = str(r["class"])
        s_file = source_file_for_class(r_cls)
        if s_file not in blobs:
            raise ValueError(f"Missing source blob for recipe {r_cls}: {s_file}")

        if r_cls in ABSTRACT_RECIPE_SPECS_2:
            spec = ABSTRACT_RECIPE_SPECS_2[r_cls]
            rec_obj = {
                "id": spec["id"],
                "class_name": r_cls,
                "super_class": r["super"],
                "source_file": s_file,
                "source_git_blob": blobs[s_file],
                "abstract": True,
                "is_simple_recipe": False,
                "registered_buckets": list(r["registered_buckets"]),  # type: ignore[arg-type]
                "inputs": [],
                "in_quantity": [],
                "cost": None,
                "output": None,
                "out_quantity": None,
                "input_class_refs": [],
                "output_class_refs": [],
                "p3_owner": "P3-07",
                "source_category": "source-derived",
            }
        elif bool(r["is_simple_recipe"]):
            simple_short = r_cls.split(".")[-1].replace("$", "_")
            r_id = "recipe__" + camel_to_snake(simple_short)
            in_refs = sorted(set(str(x) for x in (r["inputs"] or [])))  # type: ignore[union-attr]
            out_cls = str(r["output"])
            out_refs = [out_cls]
            for ref in (*in_refs, *out_refs):
                if ref not in playable_set:
                    raise ValueError(f"Recipe {r_cls} references non-playable class {ref}")
            rec_obj = {
                "id": r_id,
                "class_name": r_cls,
                "super_class": r["super"],
                "source_file": s_file,
                "source_git_blob": blobs[s_file],
                "abstract": False,
                "is_simple_recipe": True,
                "registered_buckets": list(r["registered_buckets"]),  # type: ignore[arg-type]
                "inputs": list(r["inputs"]),  # type: ignore[arg-type]
                "in_quantity": list(r["in_quantity"]),  # type: ignore[arg-type]
                "cost": r["cost"],
                "output": out_cls,
                "out_quantity": r["out_quantity"],
                "input_class_refs": in_refs,
                "output_class_refs": out_refs,
                "p3_owner": "P3-07",
                "source_category": "source-derived",
            }
        else:
            if r_cls not in CUSTOM_RECIPE_SPECS_14:
                raise ValueError(f"Missing custom recipe spec for {r_cls}")
            spec = CUSTOM_RECIPE_SPECS_14[r_cls]
            in_refs = _expand_refs(spec["input_expand"], static_maps, class_groups, positive_gen_by_cat, playable_set)
            out_refs = _expand_refs(spec["output_expand"], static_maps, class_groups, positive_gen_by_cat, playable_set)
            rec_obj = {
                "id": spec["id"],
                "class_name": r_cls,
                "super_class": r["super"],
                "source_file": s_file,
                "source_git_blob": blobs[s_file],
                "abstract": False,
                "is_simple_recipe": False,
                "registered_buckets": list(r["registered_buckets"]),  # type: ignore[arg-type]
                "inputs": list(spec["inputs"]),  # type: ignore[arg-type]
                "in_quantity": list(spec["in_quantity"]),  # type: ignore[arg-type]
                "cost": spec["cost"],
                "output": spec["output"],
                "out_quantity": spec["out_quantity"],
                "input_class_refs": in_refs,
                "output_class_refs": out_refs,
                "p3_owner": "P3-07",
                "source_category": "source-derived",
            }
        recipes.append(rec_obj)
        for out_c in rec_obj["output_class_refs"]:  # type: ignore[attr-defined]
            if rec_obj["id"] not in recipes_by_output_class[out_c]:
                recipes_by_output_class[out_c].append(str(rec_obj["id"]))

    recipes.sort(key=lambda x: str(x["id"]))
    for c in recipes_by_output_class:
        recipes_by_output_class[c].sort()

    # 5. Build non-alchemy transformations (23)
    transformations: list[dict[str, object]] = []
    tx_by_output_class: dict[str, list[str]] = {c: [] for c in playable_set}
    for tx in NON_ALCHEMY_TRANSFORMATIONS_23:
        s_file = str(tx["source_file"])
        if s_file not in blobs:
            raise ValueError(f"Missing source blob for transformation {tx['id']}: {s_file}")
        in_refs = _expand_refs(tx["input_expand"], static_maps, class_groups, positive_gen_by_cat, playable_set)
        out_refs = _expand_refs(tx["output_expand"], static_maps, class_groups, positive_gen_by_cat, playable_set)
        tx_obj = {
            "id": tx["id"],
            "name": tx["name"],
            "mechanism": tx["mechanism"],
            "source_file": s_file,
            "source_git_blob": blobs[s_file],
            "input_class_refs": in_refs,
            "output_class_refs": out_refs,
            "preconditions": tx["preconditions"],
            "effect_summary": tx["effect_summary"],
            "p3_owner": tx["p3_owner"],
            "source_category": "source-derived",
        }
        transformations.append(tx_obj)
        for out_c in out_refs:
            if tx_obj["id"] not in tx_by_output_class[out_c]:
                tx_by_output_class[out_c].append(str(tx_obj["id"]))

    transformations.sort(key=lambda x: str(x["id"]))
    for c in tx_by_output_class:
        tx_by_output_class[c].sort()

    # 6. Build playable_entries (334)
    csharp_id_by_class = {cls_name: entry_id for cls_name, (_, entry_id) in csharp_by_class.items()}
    playable_entries: list[dict[str, object]] = []
    for cls_name in sorted(playable_set):
        snap_item = snap_by_class[cls_name]
        s_file = str(snap_item["source_file"])
        if s_file not in blobs:
            raise ValueError(f"Missing source blob for item {cls_name}: {s_file}")
        in_catalog = cls_name in catalog_set
        cat_group = catalog_group_of_class.get(cls_name)
        category, p3_owner, sec_owners = category_and_p3_for_class(cls_name, cat_group)
        b_id = base_id_for_class(cls_name, csharp_id_by_class)
        csharp_const_pair = csharp_by_class.get(cls_name)
        acq = build_entry_acquisition(
            cls_name,
            category,
            sorted(gen_cats_of_class[cls_name]),
            sorted(positive_gen_cats_of_class[cls_name]),
            recipes_by_output_class[cls_name],
            tx_by_output_class[cls_name],
            random_tipped_dart_set,
        )

        if cls_name in BEHAVIOR_VARIANTS_8:
            for vspec in BEHAVIOR_VARIANTS_8[cls_name]:
                vkey = str(vspec["variant_key"])
                is_var = bool(vspec["is_variant"])
                entry_id = f"{b_id}__{vkey}" if is_var else b_id
                cs_id = csharp_const_pair[1] if (not is_var and csharp_const_pair is not None) else None
                cs_notes = (
                    f"Mapped to ItemDefinitionId.{csharp_const_pair[0]} ({cs_id})."
                    if cs_id is not None
                    else (
                        f"Behavior variant of {b_id}; not separately enumerated in ItemDefinitionId.cs."
                        if is_var
                        else "Not yet defined in ItemDefinitionId.cs."
                    )
                )
                playable_entries.append(
                    {
                        "id": entry_id,
                        "class_name": cls_name,
                        "base_entry_id": b_id,
                        "variant_key": vkey,
                        "is_variant": is_var,
                        "variant_condition": str(vspec["variant_condition"]),
                        "in_catalog": in_catalog,
                        "catalog_group": cat_group,
                        "category": category,
                        "source_file": s_file,
                        "source_git_blob": blobs[s_file],
                        "p3_owner": p3_owner,
                        "secondary_p3_owners": sec_owners,
                        "acquisition": acq,
                        "behavior": build_entry_behavior(snap_by_class, cls_name, category, snap_item, vspec),
                        "lifecycle": build_entry_lifecycle(cls_name, snap_item, vspec),
                        "evidence": {
                            "source_category": "source-derived" if is_var else "jvm-executed",
                            "csharp_definition_id": cs_id,
                            "csharp_implemented": cs_id is not None,
                            "notes": cs_notes,
                        },
                    }
                )
        else:
            cs_id = csharp_const_pair[1] if csharp_const_pair is not None else None
            cs_notes = (
                f"Mapped to ItemDefinitionId.{csharp_const_pair[0]} ({cs_id})."
                if cs_id is not None
                else "Not yet defined in ItemDefinitionId.cs."
            )
            playable_entries.append(
                {
                    "id": b_id,
                    "class_name": cls_name,
                    "base_entry_id": b_id,
                    "variant_key": None,
                    "is_variant": False,
                    "variant_condition": None,
                    "in_catalog": in_catalog,
                    "catalog_group": cat_group,
                    "category": category,
                    "source_file": s_file,
                    "source_git_blob": blobs[s_file],
                    "p3_owner": p3_owner,
                    "secondary_p3_owners": sec_owners,
                    "acquisition": acq,
                    "behavior": build_entry_behavior(snap_by_class, cls_name, category, snap_item, None),
                    "lifecycle": build_entry_lifecycle(cls_name, snap_item, None),
                    "evidence": {
                        "source_category": "jvm-executed",
                        "csharp_definition_id": cs_id,
                        "csharp_implemented": cs_id is not None,
                        "notes": cs_notes,
                    },
                }
            )

    playable_entries.sort(key=lambda x: str(x["id"]))

    # 7. Build excluded_classes (68)
    excluded_classes: list[dict[str, object]] = []
    for cls_name in sorted(excluded_set):
        snap_item = snap_by_class[cls_name]
        s_file = str(snap_item["source_file"])
        if s_file not in blobs:
            raise ValueError(f"Missing source blob for excluded class {cls_name}: {s_file}")
        ex_cat, rationale, ev_ref = EXCLUDED_CLASSES_68[cls_name]
        ex_short = camel_to_snake(cls_name.replace(PKG, "").replace(".", "_").replace("$", "_"))
        excluded_classes.append(
            {
                "id": f"excluded__{ex_short}",
                "class_name": cls_name,
                "exclusion_category": ex_cat,
                "source_file": s_file,
                "source_git_blob": blobs[s_file],
                "super_class": snap_item["super"],
                "abstract": snap_item["abstract"],
                "anonymous": snap_item["anonymous"],
                "outside_items_dir": snap_item["outside_items_dir"],
                "rationale": rationale,
                "evidence_ref": ev_ref,
            }
        )
    excluded_classes.sort(key=lambda x: str(x["id"]))

    # 8. Build equipment_modifiers (48)
    equipment_modifiers: list[dict[str, object]] = []
    for gname, items in (("ENCHANTMENTS", class_groups["ENCHANTMENTS"]), ("GLYPHS", class_groups["GLYPHS"])):
        for cls_name in items:
            if cls_name not in MODIFIER_SPECS_48:
                raise ValueError(f"Missing modifier spec for {cls_name}")
            mspec = MODIFIER_SPECS_48[cls_name]
            s_file = source_file_for_class(cls_name)
            if s_file not in blobs:
                raise ValueError(f"Missing source blob for modifier {cls_name}: {s_file}")
            is_curse = bool(mspec["is_curse"])
            if gname == "ENCHANTMENTS":
                kind = "weapon_curse" if is_curse else "weapon_enchantment"
            else:
                kind = "armor_curse" if is_curse else "armor_glyph"
            equipment_modifiers.append(
                {
                    "id": mspec["id"],
                    "class_name": cls_name,
                    "catalog_group": gname,
                    "kind": kind,
                    "rarity_tier": mspec["rarity_tier"],
                    "is_curse": is_curse,
                    "source_file": s_file,
                    "source_git_blob": blobs[s_file],
                    "p3_owner": "P3-02",
                    "summary": mspec["summary"],
                }
            )
    equipment_modifiers.sort(key=lambda x: str(x["id"]))

    # 9. Build csharp_definition_mappings
    csharp_mappings = [
        {
            "csharp_constant": const_name,
            "id": entry_id,
            "class_name": cls_name,
        }
        for const_name, (entry_id, cls_name) in sorted(CSHARP_ID_MAP.items())
    ]

    weapon_mods = sum(1 for m in equipment_modifiers if m["catalog_group"] == "ENCHANTMENTS")
    armor_mods = sum(1 for m in equipment_modifiers if m["catalog_group"] == "GLYPHS")
    concrete_recipes = sum(1 for r in recipes if not r["abstract"])
    abstract_recipes = sum(1 for r in recipes if r["abstract"])
    variants_added = sum(1 for e in playable_entries if e["is_variant"])

    catalog: dict[str, object] = {
        "schema_version": "1.0",
        "provenance": {
            "upstream_repo": UPSTREAM_REPO,
            "upstream_version": UPSTREAM_VERSION,
            "upstream_commit": UPSTREAM_REV,
            "upstream_java_count": UPSTREAM_JAVA_COUNT,
            "upstream_java_tree_sha256": UPSTREAM_JAVA_TREE_SHA256,
            "probe_source": "tools/reference/items/ItemCatalogProbe.java",
            "probe_source_sha256": PROBE_SOURCE_SHA256,
            "probe_snapshot": "tools/reference/items/probe-snapshot.json",
            "probe_snapshot_sha256": PROBE_SNAPSHOT_SHA256,
            "csharp_definition_source": "scripts/world/items/ItemDefinitionId.cs",
            "source_categories": {
                "probe_snapshot": "jvm-executed",
                "recipes_and_transformations": "source-derived",
                "ids_and_p3_ownership": "project-contract",
            },
        },
        "counts": {
            "total_item_classes": len(snap_by_class),
            "catalog_playable_classes": len(catalog_set),
            "outside_catalog_playable_classes": len(outside_set),
            "playable_classes": len(playable_set),
            "excluded_classes": len(excluded_classes),
            "behavior_variants_added": variants_added,
            "playable_entries": len(playable_entries),
            "recipe_classes": len(recipes),
            "concrete_registered_recipes": concrete_recipes,
            "abstract_recipes": abstract_recipes,
            "non_alchemy_transformations": len(transformations),
            "equipment_modifiers": len(equipment_modifiers),
            "weapon_enchantments_and_curses": weapon_mods,
            "armor_glyphs_and_curses": armor_mods,
            "generator_categories": len(gen_cats),
            "catalog_groups": len(catalog_groups),
            "static_maps": len(static_maps),
            "csharp_definition_ids": len(csharp_mappings),
        },
        "playable_entries": playable_entries,
        "excluded_classes": excluded_classes,
        "recipes": recipes,
        "non_alchemy_transformations": transformations,
        "equipment_modifiers": equipment_modifiers,
        "generator_categories": gen_cats,
        "catalog_groups": catalog_groups,
        "static_maps": static_maps,
        "csharp_definition_mappings": csharp_mappings,
    }
    return catalog


def serialize_catalog(catalog: dict[str, object]) -> bytes:
    text = json.dumps(catalog, indent=2, sort_keys=True, ensure_ascii=False) + "\n"
    return text.replace("\r\n", "\n").encode("utf-8")


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--snapshot", type=Path, default=HERE / "probe-snapshot.json")
    parser.add_argument("--source", type=Path, default=ROOT.parent / "shattered-pixel-dungeon")
    parser.add_argument("--csharp-ids", type=Path, default=HERE / "p1-02-ids.cs.txt")
    parser.add_argument("--out", type=Path, default=HERE / "item-catalog.json")
    parser.add_argument("--check", action="store_true", help="Verify existing --out matches newly built bytes")
    args = parser.parse_args(argv)

    if not args.check:
        try:
            validate_out_path(args.out, args.snapshot, args.csharp_ids)
        except ValueError as exc:
            print(f"PREFLIGHT ERROR: {exc}", file=sys.stderr)
            return 2

    if not args.snapshot.is_file():
        print(f"PREFLIGHT ERROR: missing snapshot {args.snapshot}", file=sys.stderr)
        return 2
    snap_bytes = args.snapshot.read_bytes()
    snap_sha = sha256_bytes(snap_bytes)
    if snap_sha != PROBE_SNAPSHOT_SHA256:
        print(
            f"PREFLIGHT ERROR: snapshot SHA-256 mismatch: expected {PROBE_SNAPSHOT_SHA256}, got {snap_sha}",
            file=sys.stderr,
        )
        return 2

    try:
        blobs, _ = load_upstream_java_blobs(args.source)
        csharp_parsed = parse_csharp_definition_ids(args.csharp_ids)
        snapshot = json.loads(snap_bytes.decode("utf-8"))
        catalog = build_catalog(snapshot, blobs, csharp_parsed)
    except ValueError as exc:
        print(f"PREFLIGHT ERROR: {exc}", file=sys.stderr)
        return 2

    out_bytes = serialize_catalog(catalog)

    if args.check:
        if not args.out.is_file():
            print(f"MISMATCH: missing output file {args.out}", file=sys.stderr)
            return 1
        existing = args.out.read_bytes()
        if existing != out_bytes:
            print(
                f"MISMATCH: {args.out} differs from deterministic build "
                f"(existing={sha256_bytes(existing)}, built={sha256_bytes(out_bytes)})",
                file=sys.stderr,
            )
            return 1
        print(f"OK: {args.out} matches deterministic build (sha256={sha256_bytes(out_bytes)})")
        return 0

    args.out.parent.mkdir(parents=True, exist_ok=True)
    with open(args.out, "wb") as f:
        f.write(out_bytes)
    print(f"Wrote {args.out} ({len(out_bytes)} bytes, sha256={sha256_bytes(out_bytes)})")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
