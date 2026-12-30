"""Offline regression and acceptance unit tests for P1-02 item & recipe catalog."""
from __future__ import annotations

import copy
import hashlib
import io
import json
import os
from pathlib import Path
import re
import subprocess
import sys
import tempfile
import unittest
from unittest import mock
import zipfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
if str(HERE) not in sys.path:
    sys.path.insert(0, str(HERE))

import catalog_builder  # noqa: E402
import verify_catalog  # noqa: E402
from verify_catalog import (  # noqa: E402
    EXPECTED_COUNTS,
    PROBE_SNAPSHOT_SHA256,
    PROBE_SOURCE_SHA256,
    REV,
    UPSTREAM_JAVA_COUNT,
    UPSTREAM_JAVA_TREE_SHA256,
    _write_report,
    parse_csharp_definition_ids,
    paths_refer_to_same_file,
    validate_report_path,
    verify_catalog_data,
)

PROTECTED_BASELINE_FILES: tuple[Path, ...] = (
    HERE / "ItemCatalogProbe.java",
    HERE / "probe-snapshot.json",
    HERE / "item-catalog.json",
    ROOT / "scripts/world/items/ItemDefinitionId.cs",
    HERE / "p1-02-ids.cs.txt",
)

TIMESTAMP_RE = re.compile(r"\b20\d{2}-\d{2}-\d{2}[T ]\d{2}:\d{2}")
ABS_PATH_PATTERNS: tuple[re.Pattern[str], ...] = (
    re.compile(r"(?i)\b[A-Z]:[/\\]"),
    re.compile(r"(?i)/Users/|/home/|\\\\\?\\"),
)


def _sha256_file(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def _extract_blobs_from_catalog(catalog: dict[str, object]) -> dict[str, str]:
    blobs: dict[str, str] = {}
    for sec in (
        "playable_entries",
        "excluded_classes",
        "recipes",
        "non_alchemy_transformations",
        "equipment_modifiers",
    ):
        for rec in catalog[sec]:  # type: ignore[index]
            s_file = rec.get("source_file")
            s_blob = rec.get("source_git_blob")
            if isinstance(s_file, str) and isinstance(s_blob, str):
                blobs[s_file] = s_blob
    return blobs


def _load_committed() -> tuple[dict[str, object], dict[str, object], dict[str, str], dict[str, str]]:
    catalog = json.loads((HERE / "item-catalog.json").read_text(encoding="utf-8"))
    snapshot = json.loads((HERE / "probe-snapshot.json").read_text(encoding="utf-8"))
    csharp_parsed = parse_csharp_definition_ids(HERE / "p1-02-ids.cs.txt")
    blobs = _extract_blobs_from_catalog(catalog)
    return catalog, snapshot, blobs, csharp_parsed


def _assert_no_timestamps_or_abs_paths(
    case: unittest.TestCase,
    text: str,
    *,
    require_lf: bool = False,
) -> None:
    if require_lf:
        case.assertNotIn("\r\n", text, "Expected LF line endings only")
    case.assertTrue(text.endswith("\n"), "Expected trailing newline")
    case.assertIsNone(TIMESTAMP_RE.search(text), "Unexpected wall-clock timestamp in deterministic JSON")
    for pat in ABS_PATH_PATTERNS:
        case.assertIsNone(pat.search(text), f"Unexpected local absolute path matching {pat.pattern!r}")


def _make_fake_git_archive_payload(count: int = UPSTREAM_JAVA_COUNT, tamper_first: bool = False) -> tuple[bytes, bytes]:
    ls_entries: list[bytes] = []
    zip_buf = io.BytesIO()
    with zipfile.ZipFile(zip_buf, "w", compression=zipfile.ZIP_DEFLATED) as zf:
        for i in range(count):
            rel = f"core/src/main/java/com/example/Fake{i:04d}.java"
            content = f"class Fake{i:04d} {{}}\n".encode("utf-8")
            if tamper_first and i == 0:
                content = b"class Fake0000 { int tampered = 1; }\n"
            blob_sha = hashlib.sha1(f"blob {len(content)}\x00".encode("ascii") + content).hexdigest()
            ls_entries.append(f"100644 blob {blob_sha}\t{rel}".encode("utf-8"))
            zf.writestr(rel, content)
    return b"\x00".join(ls_entries) + b"\x00", zip_buf.getvalue()


def _try_make_dir_alias(link_path: Path, target_dir: Path) -> bool:
    if os.name == "nt":
        proc = subprocess.run(
            ["cmd", "/c", "mklink", "/J", str(link_path), str(target_dir)],
            capture_output=True,
            text=True,
        )
        return proc.returncode == 0
    try:
        os.symlink(target_dir, link_path, target_is_directory=True)
        return True
    except OSError:
        return False


def _remove_dir_alias(link_path: Path) -> None:
    if not link_path.exists() and not link_path.is_symlink():
        return
    if os.name == "nt":
        subprocess.run(["cmd", "/c", "rmdir", str(link_path)], capture_output=True)
    else:
        link_path.unlink()


class _BaselineIntegrityMixin:
    def setUp(self) -> None:
        super().setUp()  # type: ignore[misc]
        self._before_hashes = {path: _sha256_file(path) for path in PROTECTED_BASELINE_FILES}
        self.assertEqual(  # type: ignore[attr-defined]
            self._before_hashes[HERE / "ItemCatalogProbe.java"],
            PROBE_SOURCE_SHA256,
            "ItemCatalogProbe.java must match frozen baseline SHA-256",
        )
        self.assertEqual(  # type: ignore[attr-defined]
            self._before_hashes[HERE / "probe-snapshot.json"],
            PROBE_SNAPSHOT_SHA256,
            "probe-snapshot.json must match frozen baseline SHA-256",
        )

    def tearDown(self) -> None:
        for path, before in self._before_hashes.items():
            after = _sha256_file(path)
            self.assertEqual(before, after, f"Committed baseline file mutated: {path}")  # type: ignore[attr-defined]
        super().tearDown()  # type: ignore[misc]


class CatalogBaselineAndDeterminismTests(_BaselineIntegrityMixin, unittest.TestCase):
    def test_p1_02_a_committed_catalog_passes_offline_verification(self) -> None:
        catalog, snapshot, blobs, csharp_parsed = _load_committed()
        errors = verify_catalog_data(catalog, snapshot, blobs, csharp_parsed)
        self.assertEqual(errors, [])
        self.assertEqual(catalog["schema_version"], "1.0")
        self.assertEqual(catalog["counts"], EXPECTED_COUNTS)
        self.assertEqual(len(csharp_parsed), 90)

        raw_text = (HERE / "item-catalog.json").read_text(encoding="utf-8")
        _assert_no_timestamps_or_abs_paths(self, raw_text, require_lf=True)

    def test_snack_eating_time_overrides_regular_food(self) -> None:
        catalog, *_ = _load_committed()
        costs = {e["id"]: e["behavior"]["turn_cost"] for e in catalog["playable_entries"]}
        for item in ("berry", "supply_ration", "ration", "small_ration"):
            with self.subTest(item=item):
                expected = ("1.0 turn (0.0 with meal talent)" if item in ("berry", "supply_ration")
                            else "3.0 turns (1.0 with meal talent)")
                self.assertEqual(costs[item], expected)

    def test_behavior_default_action_and_source_truth_invariants(self) -> None:
        catalog, _snapshot, _blobs, _csharp = _load_committed()
        by_id = {e["id"]: e for e in catalog["playable_entries"]}  # type: ignore[index]

        for eid, entry in by_id.items():
            beh = entry["behavior"]
            default_act = beh["default_action"]
            actions = beh["actions"]
            self.assertTrue(
                default_act is None or default_act in actions,
                f"{eid}: default_action {default_act!r} not in actions {actions!r}",
            )

        self.assertEqual(by_id["aqua_brew"]["behavior"]["default_action"], "THROW")
        self.assertEqual(by_id["unstable_brew"]["behavior"]["default_action"], "CHOOSE")
        self.assertIn("LIGHTTHROW", by_id["bomb"]["behavior"]["actions"])
        self.assertIn("LIGHTTHROW", by_id["double_bomb"]["behavior"]["actions"])
        self.assertIn("ABILITY", by_id["warrior_armor"]["behavior"]["actions"])
        self.assertIn("TRANSFER", by_id["warrior_armor"]["behavior"]["actions"])

        recipes_by_id = {r["id"]: r for r in catalog["recipes"]}  # type: ignore[index]
        lm_inputs = recipes_by_id["recipe__liquid_metal"]["input_class_refs"]
        self.assertEqual(len(lm_inputs), 15)
        self.assertNotIn(
            "com.shatteredpixel.shatteredpixeldungeon.items.weapon.missiles.darts.Dart",
            lm_inputs,
        )
        self.assertFalse(
            any(".darts." in cls_name for cls_name in lm_inputs),
            f"LiquidMetal$Recipe must exclude Dart and TippedDart classes, got {lm_inputs}",
        )

        tx_by_id = {t["id"]: t for t in catalog["non_alchemy_transformations"]}  # type: ignore[index]
        scroll_summary = tx_by_id["tx__transmute_scroll"]["effect_summary"]
        self.assertIn("ExoticScroll", scroll_summary)
        self.assertIn("regToExo", scroll_summary)
        self.assertIn("exoToReg", scroll_summary)
        potion_summary = tx_by_id["tx__transmute_potion"]["effect_summary"]
        self.assertIn("ExoticPotion", potion_summary)
        self.assertIn("regToExo", potion_summary)
        self.assertIn("exoToReg", potion_summary)

    def test_verify_catalog_jars_sha256_format_guard(self) -> None:
        sha256_hex_re = re.compile(r"^[0-9a-f]{64}$")
        for coord, digest in verify_catalog.JARS.items():
            with self.subTest(coordinate=coord):
                self.assertRegex(
                    digest,
                    sha256_hex_re,
                    f"JARS[{coord!r}] must be a 64-character lowercase hex SHA-256 (got len={len(digest)}: {digest!r})",
                )

    def test_cli_skip_jvm_and_full_jvm_mocked_pass_with_deterministic_report(self) -> None:
        _catalog, _snapshot, blobs, _csharp = _load_committed()
        snap_bytes = (HERE / "probe-snapshot.json").read_bytes()

        with tempfile.TemporaryDirectory() as tmp:
            tmp_dir = Path(tmp)
            skip_report = tmp_dir / "skip-report.json"
            stdout = io.StringIO()
            stderr = io.StringIO()
            with (
                mock.patch("sys.stdout", stdout),
                mock.patch("sys.stderr", stderr),
                mock.patch.object(
                    verify_catalog,
                    "load_upstream_java_blobs",
                    return_value=(blobs, UPSTREAM_JAVA_TREE_SHA256),
                ),
            ):
                rc = verify_catalog.main([
                    "--skip-jvm",
                    "--print-hashes",
                    "--report-json",
                    str(skip_report),
                ])

            self.assertEqual(rc, 0, stderr.getvalue())
            self.assertEqual(stderr.getvalue(), "")
            skip_text = skip_report.read_text(encoding="utf-8")
            _assert_no_timestamps_or_abs_paths(self, skip_text)
            skip_payload = json.loads(skip_text)
            self.assertTrue(skip_payload["matched"])
            self.assertFalse(skip_payload["jvm_verified"])
            self.assertEqual(skip_payload["mode"], "skip-jvm")
            self.assertEqual(skip_payload["errors"], [])
            self.assertIsNone(skip_payload["first_error"])
            self.assertEqual(skip_payload["probe"]["snapshot_sha256"], PROBE_SNAPSHOT_SHA256)
            self.assertIsNone(skip_payload["probe"]["run1_sha256"])

            # Full-JVM mode (mocked double-JVM probe) must be deterministic across runs.
            run1_report = tmp_dir / "jvm-run1.json"
            run2_report = tmp_dir / "jvm-run2.json"
            fake_jars = {"gdx-1.14.2.jar": "a835710bb135c2c687723b9474d5620f8158af90a96e07ce492f6169d7eee8cc"}
            for report_path in (run1_report, run2_report):
                stdout_j = io.StringIO()
                stderr_j = io.StringIO()
                with (
                    mock.patch("sys.stdout", stdout_j),
                    mock.patch("sys.stderr", stderr_j),
                    mock.patch.object(
                        verify_catalog,
                        "load_upstream_java_blobs",
                        return_value=(blobs, UPSTREAM_JAVA_TREE_SHA256),
                    ),
                    mock.patch.object(
                        verify_catalog,
                        "run_double_jvm_probe",
                        return_value=(
                            UPSTREAM_JAVA_TREE_SHA256,
                            fake_jars,
                            snap_bytes,
                            snap_bytes,
                            PROBE_SNAPSHOT_SHA256,
                            PROBE_SNAPSHOT_SHA256,
                        ),
                    ),
                ):
                    rc_j = verify_catalog.main([
                        "--print-hashes",
                        "--report-json",
                        str(report_path),
                    ])
                self.assertEqual(rc_j, 0, stderr_j.getvalue())

            bytes1 = run1_report.read_bytes()
            bytes2 = run2_report.read_bytes()
            self.assertEqual(bytes1, bytes2)
            _assert_no_timestamps_or_abs_paths(self, bytes1.decode("utf-8"))
            jvm_payload = json.loads(bytes1.decode("utf-8"))
            self.assertTrue(jvm_payload["matched"])
            self.assertTrue(jvm_payload["jvm_verified"])
            self.assertEqual(jvm_payload["mode"], "full-jvm")
            self.assertEqual(jvm_payload["probe"]["run1_sha256"], PROBE_SNAPSHOT_SHA256)
            self.assertEqual(jvm_payload["probe"]["run2_sha256"], PROBE_SNAPSHOT_SHA256)

    def test_catalog_builder_determinism_and_check_mode(self) -> None:
        _catalog, snapshot, blobs, csharp_parsed = _load_committed()
        built1 = catalog_builder.serialize_catalog(catalog_builder.build_catalog(snapshot, blobs, csharp_parsed))
        built2 = catalog_builder.serialize_catalog(catalog_builder.build_catalog(snapshot, blobs, csharp_parsed))
        self.assertEqual(built1, built2)
        committed_bytes = (HERE / "item-catalog.json").read_bytes()
        self.assertEqual(built1, committed_bytes)
        _assert_no_timestamps_or_abs_paths(self, built1.decode("utf-8"), require_lf=True)

        with tempfile.TemporaryDirectory() as tmp:
            out_copy = Path(tmp) / "item-catalog-copy.json"
            out_copy.write_bytes(built1)
            stdout = io.StringIO()
            stderr = io.StringIO()
            with (
                mock.patch("sys.stdout", stdout),
                mock.patch("sys.stderr", stderr),
                mock.patch.object(
                    catalog_builder,
                    "load_upstream_java_blobs",
                    return_value=(blobs, UPSTREAM_JAVA_TREE_SHA256),
                ),
            ):
                rc_ok = catalog_builder.main(["--check", "--out", str(out_copy)])
            self.assertEqual(rc_ok, 0, stderr.getvalue())
            self.assertIn("OK:", stdout.getvalue())

            # Tamper copy -> --check returns 1 without modifying out_copy.
            tampered_bytes = built1.replace(b'"schema_version": "1.0"', b'"schema_version": "9.9"', 1)
            out_copy.write_bytes(tampered_bytes)
            stdout_m = io.StringIO()
            stderr_m = io.StringIO()
            with (
                mock.patch("sys.stdout", stdout_m),
                mock.patch("sys.stderr", stderr_m),
                mock.patch.object(
                    catalog_builder,
                    "load_upstream_java_blobs",
                    return_value=(blobs, UPSTREAM_JAVA_TREE_SHA256),
                ),
            ):
                rc_mismatch = catalog_builder.main(["--check", "--out", str(out_copy)])
            self.assertEqual(rc_mismatch, 1)
            self.assertIn("MISMATCH:", stderr_m.getvalue())
            self.assertEqual(out_copy.read_bytes(), tampered_bytes)

    def test_catalog_builder_out_refuses_protected_paths(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            custom_snap = root / "custom-snapshot.json"
            custom_cs = root / "CustomIds.cs"
            custom_snap.write_bytes((HERE / "probe-snapshot.json").read_bytes())
            custom_cs.write_bytes((ROOT / "scripts/world/items/ItemDefinitionId.cs").read_bytes())
            hardlink_snap = root / "hardlink-snap.json"
            os.link(custom_snap, hardlink_snap)

            protected_targets: list[tuple[str, Path]] = [
                ("probe-snapshot.json", HERE / "probe-snapshot.json"),
                ("ItemCatalogProbe.java", HERE / "ItemCatalogProbe.java"),
                ("ItemDefinitionId.cs", ROOT / "scripts/world/items/ItemDefinitionId.cs"),
                ("p1-02-ids.cs.txt", HERE / "p1-02-ids.cs.txt"),
                ("catalog_metadata.py", HERE / "catalog_metadata.py"),
                ("catalog_builder.py", HERE / "catalog_builder.py"),
                ("verify_catalog.py", HERE / "verify_catalog.py"),
                ("test_catalog.py", HERE / "test_catalog.py"),
                ("custom_snapshot", custom_snap),
                ("custom_csharp_ids", custom_cs),
                ("dotdot_custom_snapshot", root / "sub" / ".." / "custom-snapshot.json"),
                ("hardlink_custom_snapshot", hardlink_snap),
                ("directory", root),
            ]
            if os.name == "nt":
                protected_targets.append(("win_upper_snapshot", root / "CUSTOM-SNAPSHOT.JSON"))

            for label, target in protected_targets:
                stderr = io.StringIO()
                with self.subTest(label=label, target=str(target)):
                    with (
                        mock.patch("sys.stderr", stderr),
                        mock.patch.object(catalog_builder, "load_upstream_java_blobs") as mock_blobs,
                    ):
                        rc = catalog_builder.main([
                            "--snapshot",
                            str(custom_snap),
                            "--csharp-ids",
                            str(custom_cs),
                            "--out",
                            str(target),
                        ])
                    self.assertEqual(rc, 2)
                    self.assertIn("PREFLIGHT ERROR:", stderr.getvalue())
                    mock_blobs.assert_not_called()


class TamperAndAuditTests(_BaselineIntegrityMixin, unittest.TestCase):
    def _run_cli_expect_mismatch(
        self,
        tampered_catalog: dict[str, object],
        blobs: dict[str, str],
    ) -> tuple[int, str, dict[str, object]]:
        with tempfile.TemporaryDirectory() as tmp:
            tmp_dir = Path(tmp)
            cat_path = tmp_dir / "tampered-catalog.json"
            report_path = tmp_dir / "tamper-report.json"
            cat_path.write_bytes(catalog_builder.serialize_catalog(tampered_catalog))
            stderr = io.StringIO()
            stdout = io.StringIO()
            with (
                mock.patch("sys.stdout", stdout),
                mock.patch("sys.stderr", stderr),
                mock.patch.object(
                    verify_catalog,
                    "load_upstream_java_blobs",
                    return_value=(blobs, UPSTREAM_JAVA_TREE_SHA256),
                ),
            ):
                rc = verify_catalog.main([
                    "--skip-jvm",
                    "--catalog",
                    str(cat_path),
                    "--report-json",
                    str(report_path),
                ])
            report = json.loads(report_path.read_text(encoding="utf-8"))
            return rc, stderr.getvalue(), report

    def test_melee_transmutation_rejects_wrong_or_duplicate_inputs(self) -> None:
        catalog, _, blobs, _ = _load_committed()
        tx_id = "tx__transmute_melee_weapon"
        tx = next(row for row in catalog["non_alchemy_transformations"] if row["id"] == tx_id)
        classes = {entry["id"]: entry["class_name"] for entry in catalog["playable_entries"]}
        mirror, staff = classes["mirror_sword"], classes["mages_staff"]
        inputs = tx["input_class_refs"]
        for case, changed in (
            ("missing mirror", [c for c in inputs if c != mirror]),
            ("added staff", inputs + [staff]),
            ("replaced mirror", [staff if c == mirror else c for c in inputs]),
            ("duplicate mirror", inputs + [mirror]),
            ("missing pickaxe", [c for c in inputs if c != classes["pickaxe"]]),
            ("missing sword", [c for c in inputs if c != classes["sword"]]),
        ):
            with self.subTest(case=case):
                tx["input_class_refs"] = changed
                rc, stderr, report = self._run_cli_expect_mismatch(catalog, blobs)
                self.assertEqual(rc, 1)
                self.assertIn("MISMATCH:", stderr)
                self.assertEqual(report["first_error"]["id"], tx_id)
                self.assertEqual(report["first_error"]["field"], "input_class_refs")

    def test_melee_transmutation_allows_reordering_but_not_duplicate_outputs(self) -> None:
        catalog, snapshot, blobs, csharp = _load_committed()
        tx_id = "tx__transmute_melee_weapon"
        tx = next(row for row in catalog["non_alchemy_transformations"] if row["id"] == tx_id)
        for field in ("input_class_refs", "output_class_refs"):
            with self.subTest(field=field):
                tx[field].reverse()
                self.assertEqual(verify_catalog_data(catalog, snapshot, blobs, csharp), [])
                tx[field].reverse()
        outputs = tx["output_class_refs"]
        outputs.append(outputs[0])
        rc, _, report = self._run_cli_expect_mismatch(catalog, blobs)
        self.assertEqual(rc, 1)
        self.assertEqual(report["first_error"]["id"], tx_id)
        self.assertEqual(report["first_error"]["field"], "output_class_refs")

    def test_p1_02_b_removed_product_faults(self) -> None:
        base_catalog, snapshot, blobs, csharp_parsed = _load_committed()

        def drop_playable_item(cat: dict[str, object]) -> None:
            entries = cat["playable_entries"]  # type: ignore[assignment]
            cat["playable_entries"] = [e for e in entries if e["id"] != "torch"]  # type: ignore[index]

        def drop_recipe_output(cat: dict[str, object]) -> None:
            for rec in cat["recipes"]:  # type: ignore[attr-defined]
                if not rec["abstract"] and rec["output_class_refs"]:
                    rec["output_class_refs"] = rec["output_class_refs"][:-1]
                    break

        def drop_recipes_producing_backlink(cat: dict[str, object]) -> None:
            for entry in cat["playable_entries"]:  # type: ignore[attr-defined]
                if entry["acquisition"]["recipes_producing"]:
                    entry["acquisition"]["recipes_producing"] = []
                    break

        def drop_generator_item(cat: dict[str, object]) -> None:
            for gc in cat["generator_categories"]:  # type: ignore[attr-defined]
                if gc["classes"]:
                    gc["classes"] = gc["classes"][:-1]
                    break

        def drop_entry_generator_category(cat: dict[str, object]) -> None:
            for entry in cat["playable_entries"]:  # type: ignore[attr-defined]
                if entry["acquisition"]["generator_categories"]:
                    entry["acquisition"]["generator_categories"] = []
                    break

        def drop_variant_entry(cat: dict[str, object]) -> None:
            entries = cat["playable_entries"]  # type: ignore[assignment]
            cat["playable_entries"] = [e for e in entries if e["id"] != "ankh__blessed"]  # type: ignore[index]

        cases = (
            ("removed_playable_item", drop_playable_item, "playable_entries", None),
            ("removed_recipe_output", drop_recipe_output, "recipes", None),
            ("removed_recipes_producing", drop_recipes_producing_backlink, "playable_entries", "acquisition.recipes_producing"),
            ("removed_generator_item", drop_generator_item, "generator_categories", None),
            ("removed_entry_generator_category", drop_entry_generator_category, "playable_entries", "acquisition.generator_categories"),
            ("removed_variant_entry", drop_variant_entry, "playable_entries", None),
        )
        for label, mutator, expected_section, expected_field in cases:
            with self.subTest(case=label):
                cat = copy.deepcopy(base_catalog)
                mutator(cat)
                errors = verify_catalog_data(cat, snapshot, blobs, csharp_parsed)
                self.assertTrue(errors, f"{label} should produce verification errors")
                self.assertTrue(
                    any(e["section"] == expected_section for e in errors),
                    f"Expected section {expected_section} in {errors}",
                )
                if expected_field is not None:
                    self.assertTrue(
                        any(e["field"] == expected_field for e in errors),
                        f"Expected field {expected_field} in {errors}",
                    )
                rc, err_out, report = self._run_cli_expect_mismatch(cat, blobs)
                self.assertEqual(rc, 1)
                self.assertIn("MISMATCH:", err_out)
                self.assertFalse(report["matched"])
                self.assertIsNotNone(report["first_error"])

    def test_p1_02_b_duplicate_id_and_uniqueness_faults(self) -> None:
        base_catalog, snapshot, blobs, csharp_parsed = _load_committed()

        def dup_playable_id(cat: dict[str, object]) -> None:
            entries = cat["playable_entries"]  # type: ignore[assignment]
            entries[1]["id"] = entries[0]["id"]  # type: ignore[index]

        def dup_recipe_id(cat: dict[str, object]) -> None:
            recs = cat["recipes"]  # type: ignore[assignment]
            recs[1]["id"] = recs[0]["id"]  # type: ignore[index]

        def dup_modifier_id(cat: dict[str, object]) -> None:
            mods = cat["equipment_modifiers"]  # type: ignore[assignment]
            mods[1]["id"] = mods[0]["id"]  # type: ignore[index]

        def dup_cross_section_id(cat: dict[str, object]) -> None:
            cat["recipes"][0]["id"] = cat["playable_entries"][0]["id"]  # type: ignore[index]

        def dup_class_variant_pair(cat: dict[str, object]) -> None:
            ankh_entries = [e for e in cat["playable_entries"] if e["class_name"].endswith(".Ankh")]  # type: ignore[attr-defined]
            ankh_entries[1]["variant_key"] = ankh_entries[0]["variant_key"]

        def dup_csharp_definition_id(cat: dict[str, object]) -> None:
            cs_entries = [
                e for e in cat["playable_entries"]  # type: ignore[attr-defined]
                if e["evidence"]["csharp_definition_id"] is not None
            ]
            cs_entries[1]["evidence"]["csharp_definition_id"] = cs_entries[0]["evidence"]["csharp_definition_id"]

        cases = (
            ("duplicate_playable_id", dup_playable_id, "playable_entries", "id"),
            ("duplicate_recipe_id", dup_recipe_id, "recipes", "id"),
            ("duplicate_modifier_id", dup_modifier_id, "equipment_modifiers", "id"),
            ("duplicate_cross_section_id", dup_cross_section_id, "recipes", "id"),
            ("duplicate_class_variant", dup_class_variant_pair, "playable_entries", "variant_key"),
            ("duplicate_csharp_id", dup_csharp_definition_id, "playable_entries", "evidence.csharp_definition_id"),
        )
        for label, mutator, expected_section, expected_field in cases:
            with self.subTest(case=label):
                cat = copy.deepcopy(base_catalog)
                mutator(cat)
                errors = verify_catalog_data(cat, snapshot, blobs, csharp_parsed)
                self.assertTrue(
                    any(e["section"] == expected_section and e["field"] == expected_field for e in errors),
                    f"Missing localized error ({expected_section}, {expected_field}) in {errors}",
                )
                rc, err_out, report = self._run_cli_expect_mismatch(cat, blobs)
                self.assertEqual(rc, 1)
                self.assertIn("MISMATCH:", err_out)
                self.assertFalse(report["matched"])

    def test_p1_02_b_missing_and_mismatched_source_faults(self) -> None:
        base_catalog, snapshot, blobs, csharp_parsed = _load_committed()
        other_java_file = "core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/Gold.java"

        def clear_playable_source(cat: dict[str, object]) -> None:
            cat["playable_entries"][0]["source_file"] = ""  # type: ignore[index]

        def nonexistent_playable_source(cat: dict[str, object]) -> None:
            cat["playable_entries"][0]["source_file"] = "core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/GhostItem.java"  # type: ignore[index]

        def mismatched_playable_source(cat: dict[str, object]) -> None:
            for e in cat["playable_entries"]:  # type: ignore[attr-defined]
                if e["source_file"] != other_java_file:
                    e["source_file"] = other_java_file
                    break

        def tampered_playable_blob(cat: dict[str, object]) -> None:
            cat["playable_entries"][0]["source_git_blob"] = "0" * 40  # type: ignore[index]

        def missing_recipe_source(cat: dict[str, object]) -> None:
            cat["recipes"][0]["source_file"] = ""  # type: ignore[index]

        def tampered_modifier_blob(cat: dict[str, object]) -> None:
            cat["equipment_modifiers"][0]["source_git_blob"] = "f" * 40  # type: ignore[index]

        cases = (
            ("empty_playable_source_file", clear_playable_source, "playable_entries", "source_file"),
            ("nonexistent_playable_source_file", nonexistent_playable_source, "playable_entries", "source_file"),
            ("mismatched_playable_source_file", mismatched_playable_source, "playable_entries", "source_file"),
            ("tampered_playable_source_blob", tampered_playable_blob, "playable_entries", "source_git_blob"),
            ("empty_recipe_source_file", missing_recipe_source, "recipes", "source_file"),
            ("tampered_modifier_source_blob", tampered_modifier_blob, "equipment_modifiers", "source_git_blob"),
        )
        for label, mutator, expected_section, expected_field in cases:
            with self.subTest(case=label):
                cat = copy.deepcopy(base_catalog)
                mutator(cat)
                errors = verify_catalog_data(cat, snapshot, blobs, csharp_parsed)
                self.assertTrue(
                    any(e["section"] == expected_section and e["field"] == expected_field for e in errors),
                    f"Missing localized error ({expected_section}, {expected_field}) in {errors}",
                )
                rc, err_out, report = self._run_cli_expect_mismatch(cat, blobs)
                self.assertEqual(rc, 1)
                self.assertIn("MISMATCH:", err_out)
                self.assertIn(f"[{expected_section}]", err_out)
                self.assertFalse(report["matched"])

    def test_68_exclusions_audit_faults(self) -> None:
        base_catalog, snapshot, blobs, csharp_parsed = _load_committed()

        def drop_excluded(cat: dict[str, object]) -> None:
            cat["excluded_classes"] = cat["excluded_classes"][:-1]  # type: ignore[index]

        def move_playable_into_excluded(cat: dict[str, object]) -> None:
            playable_cls = str(cat["playable_entries"][0]["class_name"])  # type: ignore[index]
            playable_src = str(cat["playable_entries"][0]["source_file"])  # type: ignore[index]
            playable_blob = str(cat["playable_entries"][0]["source_git_blob"])  # type: ignore[index]
            cat["excluded_classes"][0]["class_name"] = playable_cls  # type: ignore[index]
            cat["excluded_classes"][0]["source_file"] = playable_src  # type: ignore[index]
            cat["excluded_classes"][0]["source_git_blob"] = playable_blob  # type: ignore[index]

        def blank_rationale(cat: dict[str, object]) -> None:
            cat["excluded_classes"][0]["rationale"] = "   "  # type: ignore[index]

        def invalid_exclusion_category(cat: dict[str, object]) -> None:
            cat["excluded_classes"][0]["exclusion_category"] = "invalid_category"  # type: ignore[index]

        def wrong_valid_exclusion_category(cat: dict[str, object]) -> None:
            for ex in cat["excluded_classes"]:  # type: ignore[attr-defined]
                if ex["exclusion_category"] == "legacy_unobtainable_artifact":
                    ex["exclusion_category"] = "abstract_class"
                    break

        cases = (
            ("drop_excluded_class", drop_excluded, "excluded_classes", None),
            ("move_playable_into_excluded", move_playable_into_excluded, "excluded_classes", "class_name"),
            ("blank_rationale", blank_rationale, "excluded_classes", "rationale"),
            ("invalid_exclusion_category", invalid_exclusion_category, "excluded_classes", "exclusion_category"),
            ("wrong_valid_exclusion_category", wrong_valid_exclusion_category, "excluded_classes", "exclusion_category"),
        )
        for label, mutator, expected_section, expected_field in cases:
            with self.subTest(case=label):
                cat = copy.deepcopy(base_catalog)
                mutator(cat)
                errors = verify_catalog_data(cat, snapshot, blobs, csharp_parsed)
                self.assertTrue(
                    any(
                        e["section"] == expected_section and (expected_field is None or e["field"] == expected_field)
                        for e in errors
                    ),
                    f"Missing localized exclusion error in {errors}",
                )
                rc, err_out, report = self._run_cli_expect_mismatch(cat, blobs)
                self.assertEqual(rc, 1)
                self.assertIn("MISMATCH:", err_out)
                self.assertFalse(report["matched"])

    def test_ref_03_provenance_source_categories_and_commit_faults(self) -> None:
        base_catalog, snapshot, blobs, csharp_parsed = _load_committed()

        cat1 = copy.deepcopy(base_catalog)
        cat1["provenance"]["source_categories"]["probe_snapshot"] = "source-derived"  # type: ignore[index]
        errors1 = verify_catalog_data(cat1, snapshot, blobs, csharp_parsed)
        self.assertTrue(any(e["section"] == "provenance" and e["field"] == "source_categories" for e in errors1))
        rc1, err1, _ = self._run_cli_expect_mismatch(cat1, blobs)
        self.assertEqual(rc1, 1)
        self.assertIn("MISMATCH: [provenance] id=<provenance> field=source_categories:", err1)

        cat2 = copy.deepcopy(base_catalog)
        cat2["provenance"]["upstream_commit"] = "0" * 40  # type: ignore[index]
        rc2, err2, _ = self._run_cli_expect_mismatch(cat2, blobs)
        self.assertEqual(rc2, 1)
        self.assertIn("MISMATCH: [provenance] id=<provenance> field=upstream_commit:", err2)

    def test_behavior_default_action_not_in_actions_rejected(self) -> None:
        base_catalog, snapshot, blobs, csharp_parsed = _load_committed()
        cat = copy.deepcopy(base_catalog)
        target = cat["playable_entries"][0]  # type: ignore[index]
        target["behavior"]["default_action"] = "DRINK"
        target["behavior"]["actions"] = ["DROP", "THROW"]

        errors = verify_catalog_data(cat, snapshot, blobs, csharp_parsed)
        self.assertTrue(
            any(
                e["section"] == "playable_entries"
                and e["id"] == target["id"]
                and e["field"] == "behavior.default_action"
                for e in errors
            ),
            f"Expected localized behavior.default_action error in {errors}",
        )
        rc, err_out, report = self._run_cli_expect_mismatch(cat, blobs)
        self.assertEqual(rc, 1)
        self.assertIn(
            f"MISMATCH: [playable_entries] id={target['id']} field=behavior.default_action:",
            err_out,
        )
        self.assertFalse(report["matched"])


class PreflightAndProbeIntegrityTests(_BaselineIntegrityMixin, unittest.TestCase):
    def test_ref_01_wrong_head_aborts_with_exit_2(self) -> None:
        stderr = io.StringIO()
        with (
            mock.patch("sys.stderr", stderr),
            mock.patch.object(
                verify_catalog.subprocess,
                "check_output",
                return_value="1111111111111111111111111111111111111111\n",
            ),
        ):
            rc = verify_catalog.main(["--skip-jvm"])
        self.assertEqual(rc, 2)
        self.assertIn("PREFLIGHT ERROR:", stderr.getvalue())
        self.assertIn("Expected upstream HEAD", stderr.getvalue())

    def test_ref_01_upstream_java_tree_sha256_mismatch_aborts_with_exit_2(self) -> None:
        ls_bytes, zip_bytes = _make_fake_git_archive_payload(count=UPSTREAM_JAVA_COUNT, tamper_first=True)

        def fake_check_output(cmd: list[str], **_kwargs: object) -> object:
            if "rev-parse" in cmd:
                return REV + "\n"
            if "ls-tree" in cmd:
                return ls_bytes
            raise AssertionError(f"Unexpected check_output call: {cmd}")

        fake_proc = subprocess.CompletedProcess(
            args=["git", "archive"],
            returncode=0,
            stdout=zip_bytes,
            stderr=b"",
        )
        stderr = io.StringIO()
        with (
            mock.patch("sys.stderr", stderr),
            mock.patch.object(verify_catalog.subprocess, "check_output", side_effect=fake_check_output),
            mock.patch.object(verify_catalog.subprocess, "run", return_value=fake_proc),
        ):
            rc = verify_catalog.main(["--skip-jvm"])
        self.assertEqual(rc, 2)
        self.assertIn("PREFLIGHT ERROR:", stderr.getvalue())
        self.assertIn("Expected upstream_java_tree_sha256", stderr.getvalue())

    def test_ref_01_upstream_java_count_mismatch_aborts_with_exit_2(self) -> None:
        ls_bytes, _ = _make_fake_git_archive_payload(count=UPSTREAM_JAVA_COUNT - 1, tamper_first=False)

        def fake_check_output(cmd: list[str], **_kwargs: object) -> object:
            if "rev-parse" in cmd:
                return REV + "\n"
            if "ls-tree" in cmd:
                return ls_bytes
            raise AssertionError(f"Unexpected check_output call: {cmd}")

        stderr = io.StringIO()
        with (
            mock.patch("sys.stderr", stderr),
            mock.patch.object(verify_catalog.subprocess, "check_output", side_effect=fake_check_output),
        ):
            rc = verify_catalog.main(["--skip-jvm"])
        self.assertEqual(rc, 2)
        self.assertIn("PREFLIGHT ERROR:", stderr.getvalue())
        self.assertIn(f"Expected {UPSTREAM_JAVA_COUNT} upstream Java files", stderr.getvalue())

    def test_ref_01_tampered_probe_source_aborts_with_exit_2(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            tmp_here = Path(tmp)
            tampered_probe = tmp_here / "ItemCatalogProbe.java"
            tampered_probe.write_bytes((HERE / "ItemCatalogProbe.java").read_bytes() + b"// tampered\n")
            stderr = io.StringIO()
            with (
                mock.patch("sys.stderr", stderr),
                mock.patch.object(verify_catalog, "HERE", tmp_here),
                mock.patch.object(verify_catalog, "load_upstream_java_blobs") as mock_blobs,
            ):
                rc = verify_catalog.main([
                    "--skip-jvm",
                    "--snapshot",
                    str(HERE / "probe-snapshot.json"),
                    "--catalog",
                    str(HERE / "item-catalog.json"),
                    "--csharp-ids",
                    str(ROOT / "scripts/world/items/ItemDefinitionId.cs"),
                ])
            self.assertEqual(rc, 2)
            self.assertIn("PREFLIGHT ERROR:", stderr.getvalue())
            self.assertIn("ItemCatalogProbe.java SHA-256 mismatch", stderr.getvalue())
            mock_blobs.assert_not_called()

    def test_ref_04_tampered_snapshot_under_skip_jvm_exits_1(self) -> None:
        _catalog, _snapshot, blobs, _csharp = _load_committed()
        with tempfile.TemporaryDirectory() as tmp:
            tmp_dir = Path(tmp)
            tampered_snap = tmp_dir / "tampered-snapshot.json"
            report_path = tmp_dir / "snap-tamper-report.json"
            raw_snap = (HERE / "probe-snapshot.json").read_bytes()
            tampered_bytes = raw_snap.replace(
                b'"com.shatteredpixel.shatteredpixeldungeon.items.Item"',
                b'"com.shatteredpixel.shatteredpixeldungeon.items.Xtem"',
                1,
            )
            self.assertNotEqual(tampered_bytes, raw_snap)
            tampered_snap.write_bytes(tampered_bytes)
            stdout = io.StringIO()
            stderr = io.StringIO()
            with (
                mock.patch("sys.stdout", stdout),
                mock.patch("sys.stderr", stderr),
                mock.patch.object(
                    verify_catalog,
                    "load_upstream_java_blobs",
                    return_value=(blobs, UPSTREAM_JAVA_TREE_SHA256),
                ),
            ):
                rc = verify_catalog.main([
                    "--skip-jvm",
                    "--snapshot",
                    str(tampered_snap),
                    "--report-json",
                    str(report_path),
                ])
            self.assertEqual(rc, 1)
            self.assertIn("TAMPER: [probe] id=probe-snapshot.json field=sha256:", stderr.getvalue())
            report = json.loads(report_path.read_text(encoding="utf-8"))
            self.assertFalse(report["matched"])
            self.assertEqual(report["first_error"]["section"], "probe")
            self.assertEqual(report["first_error"]["field"], "sha256")

    def test_ref_02_double_jvm_mismatch_exits_1(self) -> None:
        _catalog, _snapshot, blobs, _csharp = _load_committed()
        snap_bytes = (HERE / "probe-snapshot.json").read_bytes()
        bad_bytes = b"{}\n"
        bad_sha = hashlib.sha256(bad_bytes).hexdigest()

        cases = (
            (
                "run1_ne_run2",
                (UPSTREAM_JAVA_TREE_SHA256, {}, snap_bytes, bad_bytes, PROBE_SNAPSHOT_SHA256, bad_sha),
                "MISMATCH: [probe] id=ItemCatalogProbe field=run2_sha256:",
            ),
            (
                "run1_ne_snapshot",
                (UPSTREAM_JAVA_TREE_SHA256, {}, bad_bytes, bad_bytes, bad_sha, bad_sha),
                "MISMATCH: [probe] id=ItemCatalogProbe field=run1_sha256:",
            ),
        )
        for label, probe_ret, expected_msg in cases:
            with self.subTest(case=label):
                with tempfile.TemporaryDirectory() as tmp:
                    report_path = Path(tmp) / f"{label}.json"
                    stderr = io.StringIO()
                    stdout = io.StringIO()
                    with (
                        mock.patch("sys.stdout", stdout),
                        mock.patch("sys.stderr", stderr),
                        mock.patch.object(
                            verify_catalog,
                            "load_upstream_java_blobs",
                            return_value=(blobs, UPSTREAM_JAVA_TREE_SHA256),
                        ),
                        mock.patch.object(
                            verify_catalog,
                            "run_double_jvm_probe",
                            return_value=probe_ret,
                        ),
                    ):
                        rc = verify_catalog.main(["--report-json", str(report_path)])
                    self.assertEqual(rc, 1)
                    self.assertIn(expected_msg, stderr.getvalue())
                    report = json.loads(report_path.read_text(encoding="utf-8"))
                    self.assertFalse(report["matched"])
                    self.assertTrue(report["jvm_verified"])


class ReportPathProtectionTests(_BaselineIntegrityMixin, unittest.TestCase):
    def test_cli_rejects_report_overwriting_protected_defaults_and_custom_inputs(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            custom_snap = root / "custom-snapshot.json"
            custom_cat = root / "custom-catalog.json"
            custom_cs = root / "CustomIds.cs"
            custom_snap_bytes = b'{"sentinel":"snap"}\n'
            custom_cat_bytes = b'{"sentinel":"cat"}\n'
            custom_cs_bytes = b'public const string X = "x";\n'
            custom_snap.write_bytes(custom_snap_bytes)
            custom_cat.write_bytes(custom_cat_bytes)
            custom_cs.write_bytes(custom_cs_bytes)

            conflict_targets = [
                HERE / "probe-snapshot.json",
                HERE / "ItemCatalogProbe.java",
                HERE / "item-catalog.json",
                ROOT / "scripts/world/items/ItemDefinitionId.cs",
                HERE / "p1-02-ids.cs.txt",
                custom_snap,
                custom_cat,
                custom_cs,
                root,
            ]
            for target in conflict_targets:
                stderr = io.StringIO()
                with self.subTest(report_target=str(target)):
                    with (
                        mock.patch("sys.stderr", stderr),
                        mock.patch.object(verify_catalog, "load_upstream_java_blobs") as mock_blobs,
                    ):
                        rc = verify_catalog.main([
                            "--skip-jvm",
                            "--snapshot",
                            str(custom_snap),
                            "--catalog",
                            str(custom_cat),
                            "--csharp-ids",
                            str(custom_cs),
                            "--report-json",
                            str(target),
                        ])
                    self.assertEqual(rc, 2)
                    self.assertIn("PREFLIGHT ERROR:", stderr.getvalue())
                    mock_blobs.assert_not_called()

            self.assertEqual(custom_snap.read_bytes(), custom_snap_bytes)
            self.assertEqual(custom_cat.read_bytes(), custom_cat_bytes)
            self.assertEqual(custom_cs.read_bytes(), custom_cs_bytes)

    def test_rejects_path_aliases_dotdot_hardlink_junction_symlink_and_windows_forms(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            custom_dir = root / "custom_inputs"
            sub_dir = custom_dir / "sub"
            sub_dir.mkdir(parents=True)

            custom_cat = custom_dir / "custom-catalog.json"
            custom_snap = custom_dir / "custom-snapshot.json"
            custom_cs = custom_dir / "CustomIds.cs"
            missing_cat = custom_dir / "missing-catalog.json"
            custom_cat.write_text('{"cat":1}\n', encoding="utf-8")
            custom_snap.write_text('{"snap":1}\n', encoding="utf-8")
            custom_cs.write_text('public const string A = "a";\n', encoding="utf-8")

            aliases: list[tuple[str, Path]] = [
                ("dotdot_existing_catalog", sub_dir / ".." / "custom-catalog.json"),
                ("dotdot_existing_snapshot", sub_dir / ".." / "custom-snapshot.json"),
                ("dot_segment_existing_cs", custom_dir / "." / "CustomIds.cs"),
                ("nonexistent_parent_dotdot_default", HERE / "ghost_sub" / ".." / "item-catalog.json"),
                ("dotdot_default_probe", HERE / "ghost_sub" / ".." / "ItemCatalogProbe.java"),
            ]

            hardlink_cat = root / "report-hardlink-cat.json"
            os.link(custom_cat, hardlink_cat)
            aliases.append(("hardlink_custom_catalog", hardlink_cat))

            hardlink_snap = root / "report-hardlink-snap.json"
            os.link(custom_snap, hardlink_snap)
            aliases.append(("hardlink_custom_snapshot", hardlink_snap))

            dir_alias = root / "alias_custom_dir"
            created_aliases: list[Path] = []
            try:
                if _try_make_dir_alias(dir_alias, custom_dir):
                    created_aliases.append(dir_alias)
                    aliases.append(("dir_alias_existing_catalog", dir_alias / "custom-catalog.json"))
                    aliases.append(("dir_alias_existing_snapshot", dir_alias / "custom-snapshot.json"))
                    # Inverse direction: custom --catalog uses the junction while --report-json uses real dir.
                    with self.assertRaises(ValueError):
                        validate_report_path(
                            custom_cat,
                            snapshot_path=custom_snap,
                            catalog_path=dir_alias / "custom-catalog.json",
                            csharp_ids_path=custom_cs,
                        )
                    with self.assertRaises(ValueError):
                        validate_report_path(
                            missing_cat,
                            snapshot_path=custom_snap,
                            catalog_path=dir_alias / "missing-catalog.json",
                            csharp_ids_path=custom_cs,
                        )

                missing_aliases = [sub_dir / ".." / "missing-catalog.json"]
                sym_existing = root / "sym-existing.json"
                sym_dangling = root / "sym-dangling.json"
                try:
                    os.symlink(custom_cat, sym_existing)
                    os.symlink(missing_cat, sym_dangling)
                    aliases.append(("symlink_existing_catalog", sym_existing))
                    missing_aliases.append(sym_dangling)
                except OSError:
                    pass

                if os.name == "nt":
                    aliases.extend([
                        ("win_upper_catalog", custom_dir / "CUSTOM-CATALOG.JSON"),
                        ("win_upper_default_probe", HERE / "ITEMCATALOGPROBE.JAVA"),
                        ("win_extended_existing", Path("\\\\?\\" + str(custom_cat.resolve()))),
                        ("win_device_existing", Path("\\\\.\\" + str(custom_cat.resolve()))),
                        ("win_trailing_dot_existing", Path(str(custom_cat) + ".")),
                        ("win_trailing_space_existing", Path(str(custom_snap) + "  ")),
                    ])

                for label, alias_path in aliases:
                    with self.subTest(alias=label, path=str(alias_path)):
                        with self.assertRaises(ValueError):
                            validate_report_path(
                                alias_path,
                                snapshot_path=custom_snap,
                                catalog_path=custom_cat,
                                csharp_ids_path=custom_cs,
                            )
                        with self.assertRaises(ValueError):
                            _write_report(
                                alias_path,
                                {"matched": False},
                                snapshot_path=custom_snap,
                                catalog_path=custom_cat,
                                csharp_ids_path=custom_cs,
                            )

                # Check dangling links against the input they actually target.
                if os.name == "nt":
                    missing_aliases.extend([
                        Path("\\\\?\\" + str(missing_cat.resolve())),
                        Path("\\\\.\\" + str(missing_cat.resolve())),
                        Path(str(missing_cat) + "."),
                        Path(str(missing_cat) + "  "),
                    ])
                for malias in missing_aliases:
                    with self.subTest(missing_alias=str(malias)):
                        with self.assertRaises(ValueError):
                            validate_report_path(
                                malias,
                                snapshot_path=custom_snap,
                                catalog_path=missing_cat,
                                csharp_ids_path=custom_cs,
                            )
                        with self.assertRaises(ValueError):
                            _write_report(
                                malias,
                                {"matched": False},
                                snapshot_path=custom_snap,
                                catalog_path=missing_cat,
                                csharp_ids_path=custom_cs,
                            )

                self.assertEqual(custom_cat.read_text(encoding="utf-8"), '{"cat":1}\n')
                self.assertEqual(custom_snap.read_text(encoding="utf-8"), '{"snap":1}\n')
                self.assertFalse(missing_cat.exists())
                self.assertTrue(paths_refer_to_same_file(hardlink_cat, custom_cat))

                # Independent report path inside custom_dir is allowed and deterministic.
                independent = custom_dir / "independent-report.json"
                _write_report(
                    independent,
                    {"matched": True, "errors": []},
                    snapshot_path=custom_snap,
                    catalog_path=custom_cat,
                    csharp_ids_path=custom_cs,
                )
                rep_text = independent.read_text(encoding="utf-8")
                _assert_no_timestamps_or_abs_paths(self, rep_text)
                self.assertEqual(json.loads(rep_text), {"errors": [], "matched": True})
            finally:
                for alias_dir in created_aliases:
                    _remove_dir_alias(alias_dir)

    def test_write_time_guard_rejects_late_alias_before_writing_report(self) -> None:
        _catalog, _snapshot, blobs, _csharp = _load_committed()
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            custom_cat = root / "custom-catalog.json"
            original_cat_bytes = (HERE / "item-catalog.json").read_bytes()
            custom_cat.write_bytes(original_cat_bytes)
            before_sha = _sha256_file(custom_cat)
            report_file = root / "late-alias.json"

            def fake_load_blobs(_source_repo: Path) -> tuple[dict[str, str], str]:
                # Simulate a hardlink alias appearing after preflight validation, before _write_report.
                os.link(custom_cat, report_file)
                return blobs, UPSTREAM_JAVA_TREE_SHA256

            stderr = io.StringIO()
            with (
                mock.patch("sys.stderr", stderr),
                mock.patch.object(verify_catalog, "load_upstream_java_blobs", side_effect=fake_load_blobs),
            ):
                rc = verify_catalog.main([
                    "--skip-jvm",
                    "--catalog",
                    str(custom_cat),
                    "--report-json",
                    str(report_file),
                ])

            self.assertEqual(rc, 2)
            self.assertIn("PREFLIGHT ERROR:", stderr.getvalue())
            self.assertEqual(_sha256_file(custom_cat), before_sha)
            self.assertEqual(custom_cat.read_bytes(), original_cat_bytes)


class QuestSourceTests(_BaselineIntegrityMixin, unittest.TestCase):
    def test_remains_use_the_fallen_hero_class(self) -> None:
        catalog, *_ = _load_committed()
        remains = {e["id"]: e for e in catalog["playable_entries"] if e["category"] == "remains"}
        effects = {
            "bow_fragment": ("five", "no plant", "high grass"),
            "broken_hilt": ("PhysicalEmpower", "max(2, lvl/3)", "two hits"),
            "broken_staff": ("Wand.Charger", "1 charge"),
            "cloak_scrap": ("uncursed", "4 turns"),
            "seal_shard": ("Barrier", "round(HT/5)"),
            "torn_page": ("round(HT/10)", "HP"),
        }
        self.assertEqual(set(remains), set(effects))
        for key, tokens in effects.items():
            with self.subTest(item=key):
                e = remains[key]
                self.assertIn("fallen hero", e["acquisition"]["preconditions"])
                self.assertIn("daily", e["acquisition"]["preconditions"])
                self.assertEqual(e["behavior"]["actions"], ["DROP", "THROW", "USE"])
                for word in tokens:
                    self.assertIn(word, e["behavior"]["summary"])

    def test_notes_and_pickups(self) -> None:
        catalog, *_ = _load_committed()
        entries = {e["id"]: e for e in catalog["playable_entries"]}
        for key, lock in (("iron_key", "LOCKED_DOOR"), ("golden_key", "LOCKED_CHEST"),
                          ("crystal_key", "CRYSTAL_DOOR"), ("worn_key", "LOCKED_EXIT")):
            with self.subTest(item=key):
                e = entries[key]
                self.assertIn(lock, e["behavior"]["summary"])
                self.assertIn("main branch", e["behavior"]["failure_or_cancel"])
                self.assertIn("Notes", e["lifecycle"]["persistence_notes"])
        self.assertIn("Goo", entries["worn_key"]["acquisition"]["preconditions"])
        self.assertNotIn("door", entries["golden_key"]["behavior"]["summary"].lower())
        self.assertIn("Dungeon.gold", entries["gold"]["lifecycle"]["persistence_notes"])
        dust = entries["corpse_dust"]["behavior"]
        self.assertEqual(dust["actions"], ["PICKUP"])
        self.assertIn("DustGhostSpawner", dust["summary"])
        self.assertIn("AscensionChallenge", entries["amulet"]["behavior"]["failure_or_cancel"])
        self.assertIn("END 0", entries["amulet"]["behavior"]["turn_cost"])
        tx = {r["id"]: r for r in catalog["non_alchemy_transformations"]}
        for text in (entries["lost_backpack"]["acquisition"]["preconditions"],
                     tx["tx__unblessed_ankh_lost_backpack"]["effect_summary"]):
            for word in ("locked", "death cell", "entrance"):
                self.assertIn(word, text)

    def test_vault_and_quest_conditions(self) -> None:
        catalog, *_ = _load_committed()
        entries = {e["id"]: e for e in catalog["playable_entries"]}
        for key, tokens in {
            "dwarf_token": ("mirrorUsed", "at least 10", "whole stack", "treasure"),
            "escape_crystal": ("50 points", "250 points", "USE 0", "quickslots"),
            "vault_beacon": ("current floor", "MagicImmune", "success"),
            "dark_gold": ("GNOLL", "4-5", "GnollGeomancer"),
            "goo_blob": ("CausticSlime", "maxLvl + 2", "6:3:1"),
            "metal_shard": ("DM201", "maxLvl + 2", "6:3:1"),
            "tengus_mask": ("NONE", "confirmation"),
        }.items():
            with self.subTest(item=key):
                e = entries[key]
                text = " ".join((e["acquisition"]["preconditions"], e["behavior"]["summary"],
                                 e["behavior"]["turn_cost"], e["behavior"]["failure_or_cancel"],
                                 e["lifecycle"]["persistence_notes"]))
                for word in tokens:
                    self.assertIn(word, text)

    def test_journal_page_gates(self) -> None:
        catalog, *_ = _load_committed()
        conditions = {e["id"]: e["acquisition"]["preconditions"] for e in catalog["playable_entries"]}
        self.assertIn("SPDSettings.intro()", conditions["guidebook"])
        self.assertIn("GUIDE_SEARCHING", conditions["guide_page"])
        self.assertIn("0.25 * (depth - 1)", conditions["guide_page"])
        self.assertIn("chapter - target + 1", conditions["alchemy_page"])
        for region in ("sewers", "prison", "caves", "city", "halls"):
            with self.subTest(region=region):
                gate = conditions["region_lore_page_" + region]
                for word in ("all guide pages", "once per region per run", "round(3 * found / total)"):
                    self.assertIn(word, gate)


class FoodSourceTests(_BaselineIntegrityMixin, unittest.TestCase):
    def test_blandfruit_uses_potion_shortcuts_not_automatic_targeting(self) -> None:
        catalog, *_ = _load_committed()
        entries = {e["id"]: e for e in catalog["playable_entries"]}
        raw = entries["blandfruit"]
        self.assertIn("BlandfruitBush", raw["acquisition"]["preconditions"])
        self.assertIsNone(raw["behavior"]["default_action"])
        fruits = [e for e in entries.values() if e["id"].startswith("blandfruit__")]
        self.assertEqual(len(fruits), 12)
        for e in fruits:
            key, behavior = e["variant_key"], e["behavior"]
            with self.subTest(fruit=key):
                if key in ("dreamfruit", "stormfruit"):
                    action = "CHOOSE"
                elif key in ("earthfruit", "firefruit", "icefruit", "sorrowfruit"):
                    action = "THROW"
                else:
                    action = "EAT"
                self.assertEqual(behavior["default_action"], action)
                self.assertIn(action, behavior["actions"])
                self.assertFalse(behavior["uses_targeting"])
                self.assertIn("THROW 1 turn", behavior["turn_cost"])
                if action != "EAT":
                    self.assertIn("chunks", behavior["failure_or_cancel"])
                    self.assertIn("wells", behavior["failure_or_cancel"])
        self.assertIn("pits", entries["blandfruit_chunks"]["acquisition"]["preconditions"])

    def test_meals_and_holiday_bonuses(self) -> None:
        catalog, *_ = _load_committed()
        entries = {e["id"]: e for e in catalog["playable_entries"]}
        for key, tokens in {
            "ration": ("weight 4", "NO_FOOD", "0.67"),
            "small_ration": ("ShopRoom", "two"),
            "pasty": ("weight 1", "SecretLarderRoom"),
            "pasty__lunar_new_year": ("300", "FishLeftover", "150"),
            "pasty__pride": ("MINIBOSS", "focus"),
            "pasty__winter_holidays": ("0.5", "Wand.Charger"),
            "pasty__april_fools": ("2 turns", "uncursed artifacts"),
            "pasty__easter": ("2 turns", "uncursed artifacts"),
            "frozen_carpaccio": ("five", "no effect"),
            "chargrilled_meat": ("SecretLarderRoom", "FrozenCarpaccio"),
            "meat_pie": ("WellFed", "450", "150", "18"),
        }.items():
            with self.subTest(item=key):
                e = entries[key]
                for word in tokens:
                    self.assertIn(word, str(e["behavior"]) + e["acquisition"]["preconditions"])
        self.assertNotIn("Fetid", entries["mystery_meat"]["acquisition"]["preconditions"])
        self.assertNotIn("vault", entries["phantom_meat"]["acquisition"]["preconditions"])
        self.assertNotIn("artifact", entries["pasty__winter_holidays"]["behavior"]["summary"])


class PotionSourceTests(_BaselineIntegrityMixin, unittest.TestCase):
    def setUp(self) -> None:
        super().setUp()
        catalog, snapshot, *_ = _load_committed()
        self.entries = {e["id"]: e for e in catalog["playable_entries"]
                        if e["category"] in ("potion", "exotic_potion")}
        self.probe = {i["class"]: i for i in snapshot["item_classes"]}
        self.bases = {v: k.split(".")[-1] for k, v in snapshot["static_maps"]["exotic_potions"].items()}

    def test_known_and_unknown_shortcuts(self) -> None:
        must_throw = {
            "potion_frost", "potion_liquid_flame", "potion_toxic_gas", "potion_paralytic_gas",
            "potion_of_corrosive_gas", "potion_of_snap_freeze", "potion_of_shrouding_fog", "potion_of_storm_clouds",
        }
        either = {"potion_levitation", "potion_purity", "potion_of_cleansing"}
        for key, e in self.entries.items():
            with self.subTest(item=key):
                b = e["behavior"]
                self.assertEqual(self.probe[e["class_name"]]["default_action"], "DRINK")
                self.assertFalse(b["uses_targeting"])
                known = "THROW" if key in must_throw else "CHOOSE" if key in either else "DRINK"
                self.assertEqual(known, b["default_action"])
                self.assertEqual(b["actions"], ["DROP", "THROW", "DRINK"] + (["CHOOSE"] if key in either else []))
                self.assertIn("Unknown defaults to DRINK", b["failure_or_cancel"])
                prompt = {"THROW": "confirm DRINK", "DRINK": "confirm THROW", "CHOOSE": "no confirmation"}
                self.assertIn(f"Known defaults to {known}", b["failure_or_cancel"])
                self.assertIn(prompt[known], b["failure_or_cancel"])
                self.assertIn("THROW 1 turn", b["turn_cost"])
                if key in either:
                    self.assertIn("menu", b["turn_cost"])
                    self.assertIn("0 turns", b["turn_cost"])
                impact = b["environment_effects"][0]
                self.assertIn("wells and pits", impact)
                self.assertEqual("without pressing" in impact, key == "potion_of_storm_clouds")

    def test_drink_selection_and_cancellation(self) -> None:
        for key, success in (("mastery", "0 turns"), ("dragons_breath", "1 turn"), ("divine_inspiration", "1 turn")):
            with self.subTest(potion=key):
                b = self.entries["potion_of_" + key]["behavior"]
                self.assertIn("DRINK " + success, b["turn_cost"])
                self.assertIn("known cancellation is free", b["failure_or_cancel"])
                self.assertIn("Unknown consumes first", b["failure_or_cancel"])
                if key == "divine_inspiration":
                    self.assertIn("Back disabled", b["failure_or_cancel"])
                    self.assertIn("all tiers boosted", b["failure_or_cancel"])
                else:
                    self.assertIn("reselect or confirm abandonment for 1 turn", b["failure_or_cancel"])

    def test_potion_effects_and_sources(self) -> None:
        effects = {
            "potion_strength": ("STR", "+1"),
            "potion_healing": ("0.8*HT + 14", "NO_HEALING", "Poison", "Vertigo"),
            "potion_mind_vision": ("MindVision", "20"),
            "potion_frost": ("10 Freezing", "3x3"),
            "potion_liquid_flame": ("2 Fire", "3x3"),
            "potion_toxic_gas": ("1000 ToxicGas", "1 + scalingDepth()/5"),
            "potion_haste": ("speed x3", "20"),
            "potion_invisibility": ("Invisibility", "20"),
            "potion_levitation": ("Levitation", "20", "1000 ConfusionGas"),
            "potion_paralytic_gas": ("1000 ParalyticGas", "Paralysis"),
            "potion_purity": ("BlobImmunity", "20", "distance 3"),
            "potion_experience": ("maxExp()", "Bless"),
            "potion_of_mastery": ("SpiritBow", "by 2", "masteryPotionBonus"),
            "potion_of_shielding": ("Barrier", "0.6*HT + 10", "NO_HEALING"),
            "potion_of_magical_sight": ("MagicalSight", "50", "12"),
            "potion_of_snap_freeze": ("Freezing.affect", "Roots", "water"),
            "potion_of_dragons_breath": ("60 degrees", "6 cells", "Burning", "Cripple"),
            "potion_of_corrosive_gas": ("25 CorrosiveGas", "2 + scalingDepth()/5", "center"),
            "potion_of_stamina": ("speed x1.5", "100"),
            "potion_of_shrouding_fog": ("180 SmokeScreen", "center"),
            "potion_of_storm_clouds": ("120 StormCloud", "center"),
            "potion_of_earthen_armor": ("Barkskin", "2 + lvl/3", "50"),
            "potion_of_cleansing": ("AllyBuff", "LostInventory", "STARVING", "Cleanse 5"),
            "potion_of_divine_inspiration": ("+2", "subclass", "armor ability"),
        }
        self.assertEqual(set(effects), set(self.entries))
        for key, e in self.entries.items():
            with self.subTest(item=key):
                for term in effects[key]:
                    self.assertIn(term, e["behavior"]["summary"])
                source = e["acquisition"]["preconditions"]
                if e["category"] == "potion":
                    for term in ("3 seeds", "0 energy", "LimitedDrops" if key == "potion_strength" else "ShopRoom"):
                        self.assertIn(term, source)
                else:
                    self.assertIn(self.bases[e["class_name"]], source)
                    self.assertIn("4 energy", source)
                    self.assertNotIn("6 energy", source)
                if key in ("potion_strength", "potion_of_mastery"):
                    self.assertIn("zero weight", source)
                else:
                    self.assertIn("RingOfWealth", source)
        self.assertIn("COOKING_HP", self.entries["potion_healing"]["acquisition"]["preconditions"])


class SeedSourceTests(_BaselineIntegrityMixin, unittest.TestCase):
    def setUp(self) -> None:
        super().setUp()
        catalog, snapshot, *_ = _load_committed()
        self.entries = {e["id"]: e for e in catalog["playable_entries"] if e["category"] == "seed"}
        self.potions = snapshot["static_maps"]["seed_to_potion"]
        pool = next(g for g in snapshot["generator_categories"] if g["name"] == "SEED")
        self.weights = dict(zip(pool["classes"], pool["default_probs"]))

    def test_seed_sources_match_weights_and_exclude_shops(self) -> None:
        self.assertEqual(len(self.entries), 12)
        self.assertEqual({e["class_name"] for e in self.entries.values()}, set(self.weights))
        for key, e in self.entries.items():
            with self.subTest(item=key):
                a = e["acquisition"]
                source = a["preconditions"]
                self.assertNotIn("shop", source.lower())
                self.assertIn(f"SEED default weight {self.weights[e['class_name']]}", source)
                for term in ("Recycle", "ScrollOfTransmutation"):
                    self.assertIn(term, source)
                if key == "seed_rotberry":
                    self.assertEqual(a["sources"], ["quest_item:Wandmaker_Rotberry"])
                    self.assertEqual(a["transformations_producing"], [])
                    for term in ("RotHeart", "Wandmaker", "RotGardenRoom", "7-9", "input only"):
                        self.assertIn(term, source)
                else:
                    self.assertEqual(a["sources"], ["generator:SEED", "item_transformation"])
                    self.assertEqual(a["transformations_producing"], ["tx__recycle_consumable", "tx__transmute_seed"])
                    for term in ("high grass", "Snake", "RotLasher", "Seedpod", "different seed"):
                        self.assertIn(term, source)

    def test_seed_actions_and_planting_guards(self) -> None:
        for key, e in self.entries.items():
            with self.subTest(item=key):
                b = e["behavior"]
                self.assertEqual(b["default_action"], "THROW")
                self.assertEqual(b["actions"], ["DROP", "THROW", "PLANT"])
                self.assertFalse(b["uses_targeting"])
                self.assertIn("detach one seed", b["action_conditions"]["PLANT"])
                for term in ("DROP or PLANT 1 turn", "THROW 1 turn", "LethalMomentumTracker"):
                    self.assertIn(term, b["turn_cost"])
                for term in ("no seed or time", "alchemy", "pits", "any trap", "NO_HERBALISM",
                             "PLANT and THROW", "ordinary item throw", "without planting or furrowing"):
                    self.assertIn(term, b["failure_or_cancel"])
                effects = " ".join(b["environment_effects"])
                for term in ("hero cell", "landing cell", "wither any existing plant", "FURROWED_GRASS",
                             "Warden furrows EMPTY, EMPTY_DECO, EMBERS and GRASS", "eight neighboring",
                             "Lotus", "occupied cell", "wither before activation", "preserve a seed"):
                    self.assertIn(term, effects)

    def test_seed_triggers_warden_branches_and_potion_mapping(self) -> None:
        checks = {
            "seed_blindweed": ("Blindness and Cripple", "Invisibility for 10 turns instead"),
            "seed_earthroot": ("stationary armor", "(scalingDepth + 5) / 2", "Barkskin instead", "hero level + 5"),
            "seed_fadeleaf": ("movable mob", "interfloor teleport", "branch 0", "max(1, depth - 1)"),
            "seed_firebloom": ("2 units of Fire", "first gains FireImbue for 15 turns"),
            "seed_icecap": ("non-solid", "3x3", "three times", "first gains FrostImbue for 15 turns"),
            "seed_mageroyal": ("PotionOfHealing.cure", "also gains BlobImmunity for 10 turns"),
            "seed_rotberry": ("always drops one seed", "100 ToxicGas", "AdrenalineSurge", "+1 strength for 200 turns"),
            "seed_sorrowmoss": ("6 + round(2 * scalingDepth / 3)", "ToxicImbue for 15 turns", "Poison immunity"),
            "seed_starflower": ("Bless for 30 turns", "also gains Recharging for 30 turns"),
            "seed_stormvine": ("Vertigo for 10 turns", "Levitation for 10 turns instead"),
            "seed_sungrass": ("stationary healing", "mobile Healing instead", "1 HP per tick", "COOKING_HP"),
            "seed_swiftthistle": ("TimeBubble to 6 turns", "also gains Haste for 1 turn"),
        }
        self.assertEqual(set(self.entries), set(checks))
        for key, terms in checks.items():
            with self.subTest(item=key):
                e = self.entries[key]
                potion = self.potions[e["class_name"]].split(".")[-1]
                for term in ("Warden", f"SeedToPotion maps to {potion}", *terms):
                    self.assertIn(term, e["behavior"]["summary"])

    def test_rotberry_distinguishes_alchemy_from_manual_tipping(self) -> None:
        summary = self.entries["seed_rotberry"]["behavior"]["summary"]
        for term in ("PotionOfStrength", "3 seeds", "0 energy", "mixed results can vary",
                     "Blandfruit for Rotfruit (2 energy)", "Dart.AC_TIP", "1-2 plain darts into RotDart in 1 turn"):
            self.assertIn(term, summary)
        self.assertNotIn("brew", summary.lower())


class ScrollSourceTests(_BaselineIntegrityMixin, unittest.TestCase):
    def setUp(self) -> None:
        super().setUp()
        catalog, snapshot, *_ = _load_committed()
        self.entries = {e["id"]: e for e in catalog["playable_entries"]
                        if e["category"] in ("scroll", "exotic_scroll")}
        self.bases = {v: k.split(".")[-1] for k, v in snapshot["static_maps"]["exotic_scrolls"].items()}

    def test_scroll_read_checks_and_fire(self) -> None:
        for key, e in self.entries.items():
            with self.subTest(item=key):
                b = e["behavior"]
                self.assertEqual(b["default_action"], "READ")
                self.assertEqual(b["actions"], ["DROP", "THROW", "READ"])
                self.assertIn("READ 1 turn", b["turn_cost"])
                self.assertIn("dispel invisibility", b["turn_cost"])
                failure = b["failure_or_cancel"]
                self.assertIn("MagicImmune or Blindness", failure)
                self.assertIn("no scroll or time", failure)
                self.assertIn("cursed UnstableSpellbook", failure)
                exempt = key in ("scroll_remove_curse", "scroll_of_anti_magic")
                self.assertIn("does not block" if exempt else "also blocks", failure)
                unique = key in ("scroll_upgrade", "scroll_of_enchantment")
                self.assertIn("unique" if unique else "ScrollHolder", b["environment_effects"][0])

    def test_inventory_and_multi_step_cancellation(self) -> None:
        for key in ("scroll_identify", "scroll_remove_curse", "scroll_transmutation", "scroll_upgrade",
                    "scroll_of_enchantment", "scroll_of_metamorphosis"):
            with self.subTest(item=key):
                failure = self.entries[key]["behavior"]["failure_or_cancel"]
                self.assertIn("known cancellation is free", failure)
                self.assertIn("Unknown identifies and consumes first", failure)
                self.assertIn("confirm abandonment for 1 turn", failure)
        checks = {
            "scroll_upgrade": ("WndUpgrade", "returns to selection"),
            "scroll_of_enchantment": ("already consumed", "0 turns"),
            "scroll_of_metamorphosis": ("already consumed", "second window", "costs 1 turn"),
            "scroll_of_sirens_song": ("null", "0 turns", "invalid", "Unknown", "consumes first"),
            "scroll_mirror_image": ("no space", "1 turn"),
            "scroll_of_passage": ("locked", "Amulet", "1 turn"),
            "scroll_teleportation": ("consumes", "0 turns", "readAnimation"),
            "scroll_of_psionic_blast": ("fatal", "readAnimation"),
            "scroll_transmutation": ("MiningLevel", "plain Dart", "Elixir", "Brew", "unique", "single"),
        }
        for key, terms in checks.items():
            with self.subTest(item=key):
                for term in terms:
                    self.assertIn(term, self.entries[key]["behavior"]["failure_or_cancel"])

    def test_scroll_effects_and_sources(self) -> None:
        effects = {
            "scroll_upgrade": ("upgradable", "WndUpgrade", "Degrade"),
            "scroll_identify": ("unidentified", "ShardOfOblivion", "setIDReady"),
            "scroll_remove_curse": ("adjacent TormentedSpirit", "Degrade", "one"),
            "scroll_mirror_image": ("up to 2", "passable"),
            "scroll_recharging": ("Recharging", "30", "wand"),
            "scroll_teleportation": ("unvisited", "random"),
            "scroll_lullaby": ("Drowsy", "5", "visible mobs", "hero"),
            "scroll_magic_mapping": ("discoverable", "secrets"),
            "scroll_rage": ("all mobs", "Amok", "5", "non-allies"),
            "scroll_retribution": ("missing", "4.45", "Blindness", "Weakness"),
            "scroll_terror": ("Terror", "20", "non-allies"),
            "scroll_transmutation": ("exotic", "ring"),
            "scroll_of_enchantment": ("3", "SpiritBow", "glyph"),
            "scroll_of_divination": ("up to 4", "setKnown"),
            "scroll_of_anti_magic": ("MagicImmune", "20"),
            "scroll_of_prismatic_image": ("Stasis", "PrismaticGuard"),
            "scroll_of_mystical_energy": ("ArtifactRecharge", "30", "HornOfPlenty"),
            "scroll_of_passage": ("branch 0", "max(1, depth - 1 - (depth - 2)%5)"),
            "scroll_of_sirens_song": ("Enthralled", "Charm", "non-allies"),
            "scroll_of_foresight": ("Foresight", "400", "8"),
            "scroll_of_challenge": ("all mobs", "100", "0.67", "leaving"),
            "scroll_of_psionic_blast": ("(HT + HP)/2", "0.9", "Weakness", "Blindness"),
            "scroll_of_dread": ("non-allies", "Dread", "Terror", "immune"),
            "scroll_of_metamorphosis": ("same tier", "eligible class", "points"),
        }
        self.assertEqual(set(effects), set(self.entries))
        for key, e in self.entries.items():
            with self.subTest(item=key):
                for term in effects[key]:
                    self.assertIn(term, e["behavior"]["summary"])
                source = e["acquisition"]["preconditions"]
                if e["category"] == "scroll":
                    if key == "scroll_upgrade":
                        self.assertIn("NO_SCROLLS", source)
                    else:
                        self.assertIn("ShopRoom", source)
                        guaranteed = key in ("scroll_identify", "scroll_remove_curse", "scroll_magic_mapping")
                        self.assertEqual("fixed copy" in source, guaranteed)
                else:
                    self.assertIn(self.bases[e["class_name"]], source)
                    self.assertIn("6 energy", source)
                    self.assertNotIn("4 energy", source)
                if key in ("scroll_upgrade", "scroll_of_enchantment"):
                    self.assertIn("zero weight", source)
                else:
                    self.assertIn("RingOfWealth", source)


class StoneSourceTests(_BaselineIntegrityMixin, unittest.TestCase):
    def test_inventory_use_and_throw_activation(self) -> None:
        catalog, *_ = _load_committed()
        stones = [e for e in catalog["playable_entries"] if e["category"] == "stone"]
        self.assertEqual(len(stones), 12)
        for stone in stones:
            behavior = stone["behavior"]
            with self.subTest(stone=stone["id"]):
                self.assertIn("MagicImmune", behavior["failure_or_cancel"])
                if behavior["default_action"] == "USE":
                    self.assertIn("USE", behavior["actions"])
                    self.assertIn("selection", behavior["failure_or_cancel"])
                    self.assertIn("ordinary", str(behavior["environment_effects"]))
                else:
                    self.assertEqual(behavior["actions"], ["DROP", "THROW"])
                    self.assertIn("empty pit", behavior["failure_or_cancel"])
                    self.assertIn("press", str(behavior["environment_effects"]))

    def test_stone_targets_and_consumption(self) -> None:
        catalog, *_ = _load_committed()
        notes = {e["id"]: e["behavior"]["summary"] for e in catalog["playable_entries"]}
        for stone, words in {
            "intuition": ("IntuitionUseTracker", "second", "Ring", "setKnown"),
            "enchantment": ("upgradable", "SpiritBow"),
            "augmentation": ("SpiritBow", "NONE"),
            "detect_magic": ("cursedKnown", "trueLevel", "both"),
            "aggression": ("20", "MINIBOSS"),
            "blast": ("ConjuredBomb",),
            "blink": ("reachable", "one cell"),
            "clairvoyance": ("20", "secrets"),
            "deep_sleep": ("Mob", "impact cell"),
            "fear": ("non-ally", "impact cell"),
            "flock": ("distance 2", "Sheep", "8"),
            "shock": ("distance 2", "Paralysis", "1 + hits"),
        }.items():
            with self.subTest(stone=stone):
                for word in words:
                    self.assertIn(word, notes["stone_of_" + stone])


class BagSourceTests(_BaselineIntegrityMixin, unittest.TestCase):
    def test_backpack_capacity_and_overflow(self) -> None:
        catalog, *_ = _load_committed()
        bag = next(e for e in catalog["playable_entries"] if e["id"] == "backpack")["behavior"]
        self.assertEqual(bag["actions"], ["OPEN"])
        self.assertIn("20 + direct bags - 1", bag["summary"])
        self.assertNotIn("reserved", str(bag))
        self.assertIn("similar stack", bag["failure_or_cancel"])
        self.assertNotIn("spill", bag["failure_or_cancel"])

    def test_specialized_bags_use_shop_flags_and_quick_open(self) -> None:
        catalog, *_ = _load_committed()
        entries = {e["id"]: e for e in catalog["playable_entries"]}
        for key, names in {
            "velvet_pouch": ("Plant.Seed", "Runestone", "GooBlob", "MetalShard"),
            "potion_bandolier": ("Potion", "LiquidMetal", "Waterskin"),
            "scroll_holder": ("Scroll", "Spell", "ArcaneResin", "Stylus"),
            "magical_holster": ("Wand", "MissileWeapon", "Bomb", "0.85", "1.2"),
        }.items():
            with self.subTest(bag=key):
                e = entries[key]
                behavior = e["behavior"]
                self.assertEqual(behavior["default_action"], "OPEN")
                self.assertCountEqual(behavior["actions"], ["OPEN", "DROP", "THROW"])
                self.assertIn("OPEN 0", behavior["turn_cost"])
                self.assertIn("empty", behavior["failure_or_cancel"])
                for name in ("19 slots", *names):
                    self.assertIn(name, behavior["summary"])
                stock = e["acquisition"]["preconditions"]
                for word in ("LimitedDrops", "highest", "VelvetPouch", "tie"):
                    self.assertIn(word, stock)
                self.assertNotIn(">= 2", stock)
                self.assertIn("cannot be selected", e["lifecycle"]["persistence_notes"])
        self.assertNotIn("ArcaneResin", entries["magical_holster"]["behavior"]["summary"])


class BombAndSupplySourceTests(_BaselineIntegrityMixin, unittest.TestCase):
    def setUp(self) -> None:
        super().setUp()
        catalog, *_ = _load_committed()
        self.entries = {e["id"]: e for e in catalog["playable_entries"]}
        self.transforms = {t["id"]: t for t in catalog["non_alchemy_transformations"]}

    def test_lighting_and_throwing_are_separate(self) -> None:
        effects = {
            "bomb": ("range 1", "drRoll"),
            "arcane_bomb": ("range 2", "bypasses armor"),
            "firebomb": ("range 2", "Fire"),
            "flash_bang_bomb": ("electricity", "Paralysis"),
            "frost_bomb": ("Freezing", "Frost"),
            "holy_bomb": ("50%", "demonic"),
            "noisemaker": ("same cell", "6 ticks"),
            "regrowth_bomb": ("range 3", "allied"),
            "shrapnel_bomb": ("range 8", "drRoll"),
            "smoke_bomb": ("range 2", "SmokeScreen"),
            "woolly_bomb": ("200", "20 on boss"),
        }
        for key, terms in effects.items():
            with self.subTest(item=key):
                row = self.entries[key]
                b = row["behavior"]
                self.assertEqual(b["default_action"], "LIGHTTHROW")
                self.assertIn("unlit", b["environment_effects"][0])
                self.assertIn("pit", b["environment_effects"][0])
                self.assertIn("2 turns", b["environment_effects"][0])
                self.assertIn("ShopRoom" if key == "bomb" else "EnhanceBomb", row["acquisition"]["preconditions"])
                for term in terms:
                    self.assertIn(term, b["summary"])
        self.assertIn("cannot be picked up", self.entries["noisemaker"]["behavior"]["failure_or_cancel"])
        self.assertIn("collection fails", self.entries["double_bomb"]["behavior"]["failure_or_cancel"])
        self.assertIn("success", self.transforms["tx__double_bomb_pickup"]["preconditions"])

    def test_supplies_and_honeypot(self) -> None:
        for key, cost, condition in (
            ("honeypot", "SHATTER 0", "cardinal"),
            ("shattered_pot", "1.0 turn", "enemy Bee"),
            ("stylus", "INSCRIBE 2", "curse glyph"),
            ("torch", "LIGHT 1", "target"),
            ("dewdrop", "PICKUP 1", "stairs"),
            ("waterskin", "DRINK 1", "empty"),
        ):
            with self.subTest(item=key):
                b = self.entries[key]["behavior"]
                self.assertIn(cost, b["turn_cost"])
                self.assertIn(condition, b["failure_or_cancel"])
        self.assertIn("non-pit", self.transforms["tx__honeypot_shatter"]["preconditions"])
        self.assertIn("cardinal", self.transforms["tx__honeypot_shatter"]["preconditions"])

    def test_bomb_fuse_and_alarm_restore(self) -> None:
        rule = self.entries["bomb"]["behavior"]["failure_or_cancel"]
        self.assertIn("before collection", rule)
        self.assertIn("prior freeze", rule)
        saved = self.entries["noisemaker"]["lifecycle"]["persistence_notes"]
        self.assertIn("fuse", saved)
        self.assertIn("left and triggered", saved)
        self.assertIn("volume", self.entries["waterskin"]["lifecycle"]["persistence_notes"])

    def test_pickup_only_pair_keeps_inherited_declarations(self) -> None:
        pair = self.entries["double_bomb"]
        for source in ("1/4", "2/4", "ShopRoom", "RingOfWealth", "SecretArtilleryRoom"):
            self.assertIn(source, pair["acquisition"]["preconditions"])
        behavior = pair["behavior"]
        self.assertIn("PICKUP", behavior["actions"])
        self.assertEqual(behavior["default_action"], "LIGHTTHROW")
        for action in ("DROP", "THROW", "LIGHTTHROW"):
            self.assertIn("unreachable", behavior["action_conditions"][action])
        for entry in self.entries.values():
            if entry["category"] == "bomb" and entry["id"] not in ("bomb", "double_bomb"):
                with self.subTest(item=entry["id"]):
                    pre = entry["acquisition"]["preconditions"]
                    self.assertIn("all inputs identified", pre)
                    self.assertIn("exact Bomb class", pre)

    def test_full_health_drink_and_broken_pot(self) -> None:
        drink = self.entries["waterskin"]["behavior"]
        self.assertIn("at least 1 drop", drink["summary"])
        self.assertIn("full health", drink["failure_or_cancel"])
        self.assertIn("1 turn", drink["turn_cost"])
        pot = self.entries["shattered_pot"]["lifecycle"]
        self.assertFalse(pot["bones"])
        self.assertIn("bones=false", pot["persistence_notes"])

    def test_ankh_blessing_is_an_item_effect(self) -> None:
        normal, blessed = (self.entries[key] for key in ("ankh", "ankh__blessed"))
        self.assertIn("ShopRoom only", normal["acquisition"]["preconditions"])
        self.assertIn("BLESS 1", normal["behavior"]["turn_cost"])
        self.assertNotIn("BLESS", blessed["behavior"]["actions"])
        self.assertIn("HT / 4", blessed["behavior"]["summary"])
        self.assertIn("affectItem", blessed["variant_condition"])
        self.assertIn("affectItem", self.transforms["tx__bless_ankh"]["preconditions"])


class TrinketSourceTests(_BaselineIntegrityMixin, unittest.TestCase):
    def test_generation_and_combat_chances(self) -> None:
        catalog, *_ = _load_committed()
        entries = {e["id"]: e for e in catalog["playable_entries"]}
        for key, tokens in {
            "cracked_spyglass": ("0.375", "floor(", "zero"),
            "trap_mechanism": ("TRAPS", "CHASM", "25%", "10%"),
            "exotic_crystals": ("20%", "L / 3", "extra"),
            "wondrous_resin": ("25%", "12.5%", "positive"),
            "thirteen_leaf_clover": ("25%", "60%", "40%"),
            "chaotic_censer": ("non-passive", "Regrowth", "2-6"),
        }.items():
            with self.subTest(trinket=key):
                behavior = entries[key]["behavior"]
                self.assertEqual([behavior["summary"]], behavior["passive_effects"])
                for token in tokens:
                    self.assertIn(token, behavior["summary"])

    def test_catalyst_retains_choices_after_declining_confirmation(self) -> None:
        catalog, *_ = _load_committed()
        item = next(e for e in catalog["playable_entries"] if e["id"] == "trinket_catalyst")
        self.assertIn("depths 1-3", item["acquisition"]["preconditions"])
        self.assertIn("6 energy", item["behavior"]["summary"])
        rule = item["behavior"]["failure_or_cancel"]
        for token in ("confirmation", "four choices", "no refund"):
            self.assertIn(token, rule)
        self.assertIn("rolled_trinkets", item["lifecycle"]["persistence_notes"])
        self.assertIn("alchemy costs no turn", item["behavior"]["turn_cost"])
        self.assertIn("pickup costs 1 turn", item["behavior"]["turn_cost"])


class WandSourceTests(_BaselineIntegrityMixin, unittest.TestCase):
    def test_menu_charge_and_cast_rejection_are_distinct(self) -> None:
        catalog, *_ = _load_committed()
        wands = [e for e in catalog["playable_entries"] if e["category"] == "wand"]
        self.assertEqual(len(wands), 13)
        for e in wands:
            with self.subTest(wand=e["id"]):
                b = e["behavior"]
                self.assertEqual("positive charge or charge unknown", b.get("action_conditions", {}).get("ZAP"))
                for token in ("MagicImmune", "chargesPerCast", "WildMagicTracker", "SHIELD_BATTERY"):
                    self.assertIn(token, b["failure_or_cancel"])
                self.assertIn("Wandmaker", e["acquisition"]["preconditions"])

    def test_specific_zap_branches(self) -> None:
        catalog, *_ = _load_committed()
        entries = {e["id"]: e for e in catalog["playable_entries"]}
        for key, fragments in {
            "wand_frost": ("Frost", "reduces damage", "water"),
            "wand_blast_wave": ("3x3", "TenguDartTrap"),
            "wand_magic_missile": ("lower-level", "MagicCharge"),
            "wand_of_transfusion": ("5%", "freeCharge", "undead"),
            "wand_prismatic_light": ("below 6", "chance"),
            "wand_of_corruption": ("Doom",),
            "wand_of_warding": ("energy", "tier 4"),
            "wand_fireblast": ("30%", "1-3"),
            "wand_of_regrowth": ("30%", "Lotus"),
        }.items():
            with self.subTest(wand=key):
                for fragment in fragments:
                    self.assertIn(fragment, entries[key]["behavior"]["summary"])

    def test_artifact_material_spawns_and_pickup(self) -> None:
        catalog, *_ = _load_committed()
        entries = {e["id"]: e for e in catalog["playable_entries"]}
        for key, quota, failure in [
            ("rose_petal", ("Ghost quest", "11", "droppedPetals"), ("absent", "at cap")),
            ("hourglass_sand_bag", ("20%", "25%", "50%", "80%"), ("cursed", "no level cap check")),
        ]:
            with self.subTest(material=key):
                e = entries[key]
                self.assertEqual(e["behavior"]["actions"], ["PICKUP"])
                for token in ("identified", "uncursed", *quota):
                    self.assertIn(token, e["acquisition"]["preconditions"])
                for token in failure:
                    self.assertIn(token, e["behavior"]["failure_or_cancel"])
        self.assertIn("+1 internal", entries["hourglass_sand_bag"]["behavior"]["summary"])


class EquipmentSourceTests(_BaselineIntegrityMixin, unittest.TestCase):

    def test_class_armor_delegates_ability_and_separates_transfer(self) -> None:
        catalog, *_ = _load_committed()
        armor = {e["id"]: e["behavior"] for e in catalog["playable_entries"] if e["category"] == "armor" and e["id"].endswith("_armor")}
        cases = {
            "warrior": "Endure 3 turns",
            "rogue": "Death Mark 0 turns",
            "mage": "Warp Beacon",
            "duelist": "Challenge 0 turns",
            "huntress": "Spectral Blades uses attackDelay",
            "cleric": "active artifact",
        }
        self.assertEqual(set(armor), {hero + "_armor" for hero in cases})
        for hero, example in cases.items():
            with self.subTest(hero=hero):
                entry = armor[hero + "_armor"]
                for token in ("DETACH 0", "TRANSFER 1", "confirming a skill costs 1 turn", "ABILITY", example):
                    self.assertIn(token, entry["turn_cost"])
                for token in ("Opening or cancelling", "low charge", "itself", "A curse prevents"):
                    self.assertIn(token, entry["failure_or_cancel"])

    def test_shard_loot_multiplier_counts_trackers_and_caps(self) -> None:
        catalog, *_ = _load_committed()
        entry = next(e["behavior"] for e in catalog["playable_entries"] if e["id"] == "shard_of_oblivion")
        self.assertEqual([entry["summary"]], entry["passive_effects"])
        for token in ("loot", "1 + 0.2", "level + 1", "adds the excess over 1", "WandUseTracker", "ThrownUseTracker"):
            self.assertIn(token, entry["summary"])

    def test_summon_elemental_recall_does_not_spend_a_copy(self) -> None:
        catalog, *_ = _load_committed()
        spells = [e for e in catalog["playable_entries"] if e["id"].startswith("summon_elemental")]
        self.assertEqual(len(spells), 5)
        for spell in spells:
            with self.subTest(spell=spell["id"]):
                entry = spell["behavior"]
                for token in ("InvisAlly", "1 turn without consuming", "1 turn and 1 copy", "IMBUE 0"):
                    self.assertIn(token, entry["turn_cost"])
                for token in ("MagicImmune blocks CAST only", "empty passable neighbor", "nothing"):
                    self.assertIn(token, entry["failure_or_cancel"])

    def test_ring_and_ordinary_armor_removal_exceptions(self) -> None:
        catalog, *_ = _load_committed()
        rings = [e for e in catalog["playable_entries"] if e["category"] == "ring"]
        armor = [e for e in catalog["playable_entries"] if e["id"].startswith("armor_")]
        self.assertEqual((len(rings), len(armor)), (12, 5))
        for entry in rings + armor:
            with self.subTest(item=entry["id"]):
                rule = entry["behavior"]["failure_or_cancel"]
                for token in ("without MagicImmune", "inventory is not lost", "keptThroughLostInventory is true"):
                    self.assertIn(token, rule)
                if entry["category"] == "ring":
                    self.assertIn("min(0, level - 2)", rule)
                else:
                    self.assertIn("speed by 1.2 and evasion by 1.5", rule)
                    self.assertNotIn("satiety", rule)

    def test_ordinary_armor_upgrades_and_cloth_sources(self) -> None:
        catalog, *_ = _load_committed()
        entries = {e["id"]: e for e in catalog["playable_entries"]}
        for tier, name in enumerate(("cloth", "leather", "mail", "scale", "plate"), start=1):
            with self.subTest(armor=name):
                summary = entries["armor_" + name]["behavior"]["summary"]
                self.assertIn(f"0..{2*tier} base DR (+1..{tier} per upgrade", summary)
                self.assertIn("unaugmented without NO_ARMOR", summary)
        cloth = entries["armor_cloth"]["acquisition"]
        self.assertIn("generator:ARMOR", cloth["sources"])
        self.assertEqual(len(cloth["hero_classes"]), 6)
        for token in ("identified", "zero weight", "UNENCUMBERED_SPIRIT", "3 points", "full"):
            self.assertIn(token, cloth["preconditions"])

    def test_spirit_bow_level_is_not_its_minimum_damage(self) -> None:
        catalog, *_ = _load_committed()
        bow = next(e for e in catalog["playable_entries"] if e["id"] == "spirit_bow")
        rule = bow["acquisition"]["preconditions"]
        self.assertIn("L = floor(hero level / 5)", rule)
        self.assertIn("Curse Infusion adds 1 + floor(L / 6)", rule)
        self.assertIn("base minimum damage is 1 + L", rule)
        self.assertNotIn("1 + lvl/5", rule)


class AlchemySourceTests(_BaselineIntegrityMixin, unittest.TestCase):
    def test_sources_and_consumable_resources(self) -> None:
        catalog, *_ = _load_committed()
        entries = {e["id"]: e for e in catalog["playable_entries"] if e["p3_owner"] == "P3-07"}
        for key, entry in entries.items():
            if entry["category"] not in ("brew_elixir", "spell") or key.startswith("summon_elemental"):
                continue
            with self.subTest(item=key):
                source = entry["acquisition"]
                self.assertEqual(source["sources"], ["alchemy_recipe"])
                self.assertEqual("ShopRoom" in source["preconditions"], key == "alchemize")
                wealth = key in ("unstable_brew", "unstable_spell")
                self.assertEqual("RingOfWealth" in source["preconditions"], wealth)
                self.assertEqual(source["availability"] == "alchemy_or_wealth", wealth)
                self.assertNotIn("not dropped naturally", source["preconditions"])
        energy = entries["energy_crystal"]
        self.assertIn("SecretLaboratoryRoom", energy["acquisition"]["preconditions"])
        self.assertEqual(energy["behavior"]["actions"], ["PICKUP"])
        self.assertIn("Dungeon.energy", energy["lifecycle"]["persistence_notes"])
        metal = entries["liquid_metal"]["behavior"]
        self.assertIn("APPLY 0 turns", metal["turn_cost"])
        for phrase in ("MagicalHolster", "excluding Dart", "one missing weapon", "depletion"):
            self.assertIn(phrase, metal["summary"])
        self.assertIn("Wells and pits", metal["environment_effects"][0])
        resin = entries["arcane_resin"]["behavior"]
        self.assertIn("APPLY 1 turn", resin["turn_cost"])
        for phrase in ("level+1", "identified wand", "below +3", "resinBonus", "current charges"):
            self.assertIn(phrase, resin["summary"])

    def test_brew_impact_and_elixir_drinking(self) -> None:
        catalog, *_ = _load_committed()
        potions = {e["id"]: e["behavior"] for e in catalog["playable_entries"] if e["category"] == "brew_elixir"}
        summaries = {
            "unstable_brew": ("NO_HEALING", "Levitation"),
            "blizzard_brew": ("120 Blizzard", "blocked"),
            "infernal_brew": ("120 Inferno", "blocked"),
            "shocking_brew": ("20 Electricity", "distance 3"),
            "caustic_brew": ("Ooze", "distance 3"),
            "aqua_brew": ("GeyserTrap", "including the hero"),
            "elixir_of_arcane_armor": ("5 + lvl/2", "80"),
            "elixir_of_aquatic_rejuvenation": ("1.5*HT", "not flying", "NO_HEALING"),
            "elixir_of_dragons_blood": ("50 turns", "1/2", "Burning"),
            "elixir_of_icy_touch": ("50 turns", "3 turns of Chill"),
            "elixir_of_toxic_essence": ("50 turns", "Poison"),
            "elixir_of_honeyed_healing": ("0.8*HT+14", "HUNGRY/2", "Bee", "NO_HEALING"),
            "elixir_of_might": ("1 permanent Strength", "5 level-ups"),
            "elixir_of_feather_fall": ("50 turns", "10 turns"),
        }
        self.assertEqual(set(potions), set(summaries))
        for key, b in potions.items():
            with self.subTest(item=key):
                for phrase in summaries[key]:
                    self.assertIn(phrase, b["summary"])
                choice = key in ("elixir_of_honeyed_healing", "unstable_brew")
                self.assertEqual(b["default_action"], "CHOOSE" if choice else "THROW" if key.endswith("_brew") else "DRINK")
                self.assertEqual("DRINK" in b["actions"], choice or key.startswith("elixir_"))
                self.assertEqual("quickslot" in b["turn_cost"], choice)
                self.assertEqual("without pressing" in b["environment_effects"][0], key == "aqua_brew")
                self.assertIn("DROP or THROW 1 turn", b["turn_cost"])

    def test_spell_confirmation_collision_and_variants(self) -> None:
        catalog, *_ = _load_committed()
        spells = {e["id"]: e["behavior"] for e in catalog["playable_entries"] if e["category"] == "spell"}
        for key, phrases in {
            "alchemize": ("eligible", "1 charge", "pickup delay"),
            "unstable_spell": ("visible enemies", "doRead", "already consumed"),
            "wild_energy": ("cursedZap", "wands by 1", "artifacts by 4", "8 turns"),
            "telekinetic_grab": ("PinCushion", "0 turns", "at most 1 turn", "non-heap"),
            "phase_shift": ("collision", "minibosses", "still consumes"),
            "recycle": ("excluding Elixir and Brew", "exotic", "challenge-blocked"),
            "curse_infusion": ("Spirit Bow", "1 + level/6", "Rings"),
            "magical_infusion": ("upgradable", "WndUpgrade confirmation", "reopens selection"),
            "beacon_of_returning": ("BeaconTracker", "1 turn without spending"),
            "beacon_of_returning__set": ("final charge", "Amulet", "branch 1", "without an explicit turn"),
            "reclaim_trap": ("visible active", "collision", "1 turn", "No charge"),
            "reclaim_trap__stored": ("collision", "reclaimed", "1 charge", "preserves"),
        }.items():
            with self.subTest(spell=key):
                b = spells[key]
                self.assertIn("MagicImmune", b["failure_or_cancel"])
                for phrase in phrases:
                    self.assertIn(phrase, " ".join([b["summary"], b["turn_cost"], b["failure_or_cancel"]]))


class MissileSourceTests(_BaselineIntegrityMixin, unittest.TestCase):
    def test_non_dart_hits_delays_and_special_landings(self) -> None:
        catalog, *_ = _load_committed()
        thrown = {e["id"]: e["behavior"] for e in catalog["playable_entries"]
                  if e["category"] == "thrown_weapon" and e["id"] != "dart"}
        self.assertEqual(len(thrown), 15)
        for key, behavior in thrown.items():
            with self.subTest(item=key):
                self.assertIn("delayFactor", behavior["turn_cost"])
                self.assertNotIn("movement", behavior["turn_cost"])
                self.assertIn("stack 3", behavior["summary"])
                wear = behavior["failure_or_cancel"]
                if key == "force_cube":
                    self.assertIn("empty pit", wear)
                    self.assertIn("once", wear)
                    self.assertIn("half damage", behavior["summary"])
                else:
                    self.assertIn("hit", wear)
                    self.assertIn("miss", wear)
                    self.assertNotIn("per throw", wear)
        self.assertIn("ShurikenInstantTracker", thrown["shuriken"]["turn_cost"])
        self.assertIn("DURATION - 1", thrown["shuriken"]["summary"])
        self.assertIn("5 ticks", thrown["heavy_boomerang"]["summary"])
        self.assertIn("branch", thrown["heavy_boomerang"]["summary"])
        self.assertIn("return hit", thrown["heavy_boomerang"]["failure_or_cancel"])
        self.assertIn("HP / 2", thrown["fishing_spear"]["summary"])
        self.assertIn("baseUses 5", thrown["throwing_stone"]["summary"])
        for key in ("throwing_hammer", "throwing_club"):
            self.assertIn("baseUses 12", thrown[key]["summary"])
            self.assertIn("instant pickup", thrown[key]["summary"])

    def test_tier_one_and_transmutation_quantities(self) -> None:
        catalog, *_ = _load_committed()
        entries = {e["id"]: e for e in catalog["playable_entries"]}
        for key in ("throwing_stone", "throwing_knife", "throwing_spike"):
            acq = entries[key]["acquisition"]
            self.assertIn("generator:MIS_T1", acq["sources"])
            self.assertIn("not rolled by ordinary floors or shops", acq["preconditions"])
        tx = {t["id"]: t for t in catalog["non_alchemy_transformations"]}
        summary = tx["tx__transmute_missile_weapon"]["effect_summary"]
        self.assertIn("positive trueLevel", summary)
        self.assertIn("default quantity of 3", summary)
        conversion = tx["tx__tipped_dart_to_dart"]["preconditions"]
        for token in ("IncendiaryDart", "merge", "CLEAN"):
            self.assertIn(token, conversion)

    def test_dart_actions_and_tip_loss(self) -> None:
        catalog, *_ = _load_committed()
        entries = {e["id"]: e for e in catalog["playable_entries"]}
        dart = entries["dart"]
        self.assertNotIn("burned", dart["acquisition"]["preconditions"])
        self.assertIn("merge", dart["acquisition"]["preconditions"])
        self.assertIn("TIP 1 turn", dart["behavior"]["turn_cost"])
        self.assertIn("delayFactor", dart["behavior"]["turn_cost"])
        tipped = [e for e in entries.values() if e["category"] == "tipped_dart"]
        self.assertEqual(len(tipped), 12)
        for entry in tipped:
            with self.subTest(item=entry["id"]):
                behavior = entry["behavior"]
                self.assertIn("CLEAN 1 turn", behavior["turn_cost"])
                self.assertIn("delayFactor", behavior["turn_cost"])
                rule = behavior["failure_or_cancel"]
                self.assertIn("5 uses" if entry["id"] == "rot_dart" else "DURABLE_TIPS", rule)
                if entry["id"] == "incendiary_dart":
                    self.assertIn("flammable", rule)
        shift = entries["displacing_dart"]["behavior"]["summary"]
        self.assertIn("CharAwareness", shift)
        self.assertIn("path distance 8-10", shift)
        self.assertNotIn("MindVision", shift)

    def test_seal_affix_and_glyph_origin(self) -> None:
        catalog, *_ = _load_committed()
        entries = {e["id"]: e for e in catalog["playable_entries"]}
        for key in ("broken_seal", "broken_seal__glyph"):
            with self.subTest(item=key):
                seal = entries[key]
                self.assertIn("without a glyph", seal["acquisition"]["preconditions"])
                self.assertIn("AFFIX 0 turns", seal["behavior"]["turn_cost"])
                self.assertIn("INFO_WINDOW", seal["behavior"]["turn_cost"])
                for token in ("cursedKnown", "curse glyph", "Cancel"):
                    self.assertIn(token, seal["behavior"]["failure_or_cancel"])
        self.assertIn("IRON_WILL", entries["broken_seal"]["behavior"]["summary"])
        glyph = entries["broken_seal__glyph"]["variant_condition"]
        for token in ("inscribed", "RUNIC_TRANSFERENCE", "VaultMirror"):
            self.assertIn(token, glyph)


class RandomPoolAndDartBehaviorRegressionTests(_BaselineIntegrityMixin, unittest.TestCase):
    """P1-02 R1 regressions: zero-weight random outputs, Sungrass positive controls, and TippedDart branches."""

    def test_rotberry_and_rot_dart_excluded_from_random_pools_while_preserving_explicit_craft_and_sungrass(self) -> None:
        catalog, _snapshot, _blobs, _csharp = _load_committed()
        by_id = {e["id"]: e for e in catalog["playable_entries"]}  # type: ignore[index]
        tx_by_id = {t["id"]: t for t in catalog["non_alchemy_transformations"]}  # type: ignore[index]

        rotberry_cls = "com.shatteredpixel.shatteredpixeldungeon.plants.Rotberry$Seed"
        rot_dart_cls = "com.shatteredpixel.shatteredpixeldungeon.items.weapon.missiles.darts.RotDart"
        sungrass_cls = "com.shatteredpixel.shatteredpixeldungeon.plants.Sungrass$Seed"
        healing_dart_cls = "com.shatteredpixel.shatteredpixeldungeon.items.weapon.missiles.darts.HealingDart"

        # Negative controls: Rotberry$Seed (default_probs == 0) cannot be randomly rolled.
        seed_rotberry = by_id["seed_rotberry"]
        self.assertNotIn("generator:SEED", seed_rotberry["acquisition"]["sources"])
        self.assertNotIn("item_transformation", seed_rotberry["acquisition"]["sources"])
        self.assertIn("quest_item:Wandmaker_Rotberry", seed_rotberry["acquisition"]["sources"])
        self.assertEqual(seed_rotberry["acquisition"]["transformations_producing"], [])
        self.assertIn(rotberry_cls, tx_by_id["tx__transmute_seed"]["input_class_refs"])
        self.assertNotIn(rotberry_cls, tx_by_id["tx__transmute_seed"]["output_class_refs"])
        self.assertIn(rotberry_cls, tx_by_id["tx__recycle_consumable"]["input_class_refs"])
        self.assertNotIn(rotberry_cls, tx_by_id["tx__recycle_consumable"]["output_class_refs"])

        # Negative controls: RotDart cannot be rolled in ShopRoom, Recycle, or ScrollOfTransmutation,
        # but retains explicit manual tipping (Dart.AC_TIP -> TippedDart.getTipped via tx__tip_dart).
        rot_dart = by_id["rot_dart"]
        self.assertNotIn("shop:2_random_tipped_darts", rot_dart["acquisition"]["sources"])
        self.assertIn("tip_dart:Dart+Rotberry$Seed", rot_dart["acquisition"]["sources"])
        self.assertEqual(rot_dart["acquisition"]["transformations_producing"], ["tx__tip_dart"])
        self.assertIn(rot_dart_cls, tx_by_id["tx__tip_dart"]["output_class_refs"])
        self.assertIn(rotberry_cls, tx_by_id["tx__tip_dart"]["input_class_refs"])
        self.assertIn(rot_dart_cls, tx_by_id["tx__transmute_tipped_dart"]["input_class_refs"])
        self.assertNotIn(rot_dart_cls, tx_by_id["tx__transmute_tipped_dart"]["output_class_refs"])
        self.assertIn(rot_dart_cls, tx_by_id["tx__recycle_consumable"]["input_class_refs"])
        self.assertNotIn(rot_dart_cls, tx_by_id["tx__recycle_consumable"]["output_class_refs"])

        # Other prob-0 consumables are likewise excluded from random Recycle / Transmute outputs & generator:* sources.
        for prob0_id, forbidden_gen in (
            ("potion_strength", "generator:POTION"),
            ("scroll_upgrade", "generator:SCROLL"),
            ("stone_of_enchantment", "generator:STONE"),
            ("stone_of_augmentation", "generator:STONE"),
            ("mages_staff", "generator:WEP_T1"),
            ("dart", "generator:MIS_T1"),
            ("mystery_meat", "generator:FOOD"),
        ):
            with self.subTest(prob0_id=prob0_id):
                entry = by_id[prob0_id]
                self.assertNotIn(forbidden_gen, entry["acquisition"]["sources"])
                self.assertNotIn("tx__recycle_consumable", entry["acquisition"]["transformations_producing"])
                self.assertNotIn(entry["class_name"], tx_by_id["tx__recycle_consumable"]["output_class_refs"])
        self.assertNotIn("tx__recycle_consumable", by_id["potion_of_mastery"]["acquisition"]["transformations_producing"])
        self.assertNotIn("tx__recycle_consumable", by_id["scroll_of_enchantment"]["acquisition"]["transformations_producing"])
        self.assertNotIn("tx__transmute_runestone", by_id["stone_of_enchantment"]["acquisition"]["transformations_producing"])
        self.assertNotIn("tx__transmute_runestone", by_id["stone_of_augmentation"]["acquisition"]["transformations_producing"])

        # Positive controls (Sungrass$Seed & HealingDart): normal positive-weight sources must remain intact.
        seed_sungrass = by_id["seed_sungrass"]
        self.assertIn("generator:SEED", seed_sungrass["acquisition"]["sources"])
        self.assertIn("item_transformation", seed_sungrass["acquisition"]["sources"])
        self.assertEqual(
            seed_sungrass["acquisition"]["transformations_producing"],
            ["tx__recycle_consumable", "tx__transmute_seed"],
        )
        self.assertIn(sungrass_cls, tx_by_id["tx__transmute_seed"]["output_class_refs"])
        self.assertIn(sungrass_cls, tx_by_id["tx__recycle_consumable"]["output_class_refs"])

        healing_dart = by_id["healing_dart"]
        self.assertIn("tip_dart:Dart+Seed", healing_dart["acquisition"]["sources"])
        self.assertIn("shop:2_random_tipped_darts", healing_dart["acquisition"]["sources"])
        self.assertEqual(
            healing_dart["acquisition"]["transformations_producing"],
            ["tx__recycle_consumable", "tx__tip_dart", "tx__transmute_tipped_dart"],
        )
        self.assertIn(healing_dart_cls, tx_by_id["tx__transmute_tipped_dart"]["output_class_refs"])
        self.assertIn(healing_dart_cls, tx_by_id["tx__recycle_consumable"]["output_class_refs"])
        self.assertIn(healing_dart_cls, tx_by_id["tx__tip_dart"]["output_class_refs"])

        # Exact positive-weight pool sizes from SPD v4.0.3 Generator default_probs.
        self.assertEqual(len(tx_by_id["tx__transmute_seed"]["output_class_refs"]), 11)
        self.assertEqual(len(tx_by_id["tx__transmute_tipped_dart"]["output_class_refs"]), 11)
        self.assertEqual(len(tx_by_id["tx__transmute_runestone"]["output_class_refs"]), 10)
        self.assertEqual(len(tx_by_id["tx__recycle_consumable"]["input_class_refs"]), 84)
        self.assertEqual(len(tx_by_id["tx__recycle_consumable"]["output_class_refs"]), 76)
        self.assertEqual(len(tx_by_id["tx__tip_dart"]["output_class_refs"]), 12)

    def test_verifier_rejects_prob0_random_output_and_shop_leaks_and_sungrass_source_loss(self) -> None:
        base_catalog, snapshot, blobs, csharp_parsed = _load_committed()
        rotberry_cls = "com.shatteredpixel.shatteredpixeldungeon.plants.Rotberry$Seed"
        rot_dart_cls = "com.shatteredpixel.shatteredpixeldungeon.items.weapon.missiles.darts.RotDart"
        sungrass_cls = "com.shatteredpixel.shatteredpixeldungeon.plants.Sungrass$Seed"

        # 1. Re-inject Rotberry$Seed into tx__transmute_seed output -> verifier must catch it.
        c1 = copy.deepcopy(base_catalog)
        for tx in c1["non_alchemy_transformations"]:  # type: ignore[index]
            if tx["id"] == "tx__transmute_seed":
                tx["output_class_refs"] = sorted(set(tx["output_class_refs"]) | {rotberry_cls})
        for e in c1["playable_entries"]:  # type: ignore[index]
            if e["id"] == "seed_rotberry":
                e["acquisition"]["transformations_producing"] = ["tx__transmute_seed"]
        errs1 = verify_catalog_data(c1, snapshot, blobs, csharp_parsed)
        self.assertTrue(
            any(err["id"] == "tx__transmute_seed" and err["field"] == "output_class_refs" for err in errs1),
            f"Expected tx__transmute_seed output_class_refs error, got {errs1}",
        )

        # 2. Re-inject RotDart into ShopRoom random stock -> verifier must catch it.
        c2 = copy.deepcopy(base_catalog)
        for e in c2["playable_entries"]:  # type: ignore[index]
            if e["id"] == "rot_dart":
                e["acquisition"]["sources"].append("shop:2_random_tipped_darts")
        errs2 = verify_catalog_data(c2, snapshot, blobs, csharp_parsed)
        self.assertTrue(
            any(err["id"] == "rot_dart" and err["field"] == "acquisition.sources" for err in errs2),
            f"Expected rot_dart shop source error, got {errs2}",
        )

        # 3. Re-inject RotDart into tx__recycle_consumable -> verifier must catch it.
        c3 = copy.deepcopy(base_catalog)
        for tx in c3["non_alchemy_transformations"]:  # type: ignore[index]
            if tx["id"] == "tx__recycle_consumable":
                tx["output_class_refs"] = sorted(set(tx["output_class_refs"]) | {rot_dart_cls})
        for e in c3["playable_entries"]:  # type: ignore[index]
            if e["id"] == "rot_dart":
                e["acquisition"]["transformations_producing"] = sorted(
                    set(e["acquisition"]["transformations_producing"]) | {"tx__recycle_consumable"}
                )
        errs3 = verify_catalog_data(c3, snapshot, blobs, csharp_parsed)
        self.assertTrue(
            any(err["id"] == "tx__recycle_consumable" and err["field"] == "output_class_refs" for err in errs3),
            f"Expected tx__recycle_consumable output_class_refs error, got {errs3}",
        )

        # 4. Re-inject generator:SEED into prob-0 seed_rotberry -> verifier must catch it.
        c4 = copy.deepcopy(base_catalog)
        for e in c4["playable_entries"]:  # type: ignore[index]
            if e["id"] == "seed_rotberry":
                e["acquisition"]["sources"].append("generator:SEED")
        errs4 = verify_catalog_data(c4, snapshot, blobs, csharp_parsed)
        self.assertTrue(
            any(err["id"] == "seed_rotberry" and err["field"] == "acquisition.sources" for err in errs4),
            f"Expected seed_rotberry generator:SEED error, got {errs4}",
        )

        # 5. Drop Sungrass$Seed from tx__transmute_seed or drop shop source from healing_dart -> verifier must catch it.
        c5 = copy.deepcopy(base_catalog)
        for tx in c5["non_alchemy_transformations"]:  # type: ignore[index]
            if tx["id"] == "tx__transmute_seed":
                tx["output_class_refs"] = [x for x in tx["output_class_refs"] if x != sungrass_cls]
        for e in c5["playable_entries"]:  # type: ignore[index]
            if e["id"] == "seed_sungrass":
                e["acquisition"]["transformations_producing"] = [
                    t for t in e["acquisition"]["transformations_producing"] if t != "tx__transmute_seed"
                ]
            if e["id"] == "healing_dart":
                e["acquisition"]["sources"] = [
                    s for s in e["acquisition"]["sources"] if s != "shop:2_random_tipped_darts"
                ]
        errs5 = verify_catalog_data(c5, snapshot, blobs, csharp_parsed)
        self.assertTrue(
            any(err["id"] == "tx__transmute_seed" and err["field"] == "output_class_refs" for err in errs5),
            f"Expected Sungrass removal error, got {errs5}",
        )
        self.assertTrue(
            any(err["id"] == "healing_dart" and err["field"] == "acquisition.sources" for err in errs5),
            f"Expected healing_dart missing shop source error, got {errs5}",
        )

    def test_holy_dart_and_healing_dart_behavior_branches_match_upstream_source(self) -> None:
        catalog, _snapshot, _blobs, _csharp = _load_committed()
        by_id = {e["id"]: e for e in catalog["playable_entries"]}  # type: ignore[index]

        # HolyDart.java:41-74: ally 0 dmg + Bless; UNDEAD/DEMONIC bonus dmg; other enemy Bless only when !processingChargedShot; self skip on ChargedShot.
        holy = by_id["holy_dart"]["behavior"]
        holy_text = holy["summary"] + "\n" + "\n".join(holy["environment_effects"])
        for token in ("0 damage", "Bless", "UNDEAD/DEMONIC", "10+scalingDepth/3", "20+scalingDepth/3", "ChargedShot", "defender == attacker"):
            self.assertIn(token, holy_text, f"HolyDart behavior missing upstream branch detail {token!r}")

        # HealingDart.java:39-66: ally 0 dmg; PotionOfHealing.cure + Healing(0.5*HT+30); ChargedShot skips self/enemies; no anti-undead damage.
        healing = by_id["healing_dart"]["behavior"]
        healing_text = healing["summary"] + "\n" + "\n".join(healing["environment_effects"])
        for token in ("0 damage", "PotionOfHealing.cure()", "0.5*HT+30", "ChargedShot"):
            self.assertIn(token, healing_text, f"HealingDart behavior missing upstream branch detail {token!r}")
        self.assertNotIn("anti-undead", healing_text.lower())


class ArtifactBehaviorTests(_BaselineIntegrityMixin, unittest.TestCase):
    def test_artifact_menu_and_execution_are_separate(self) -> None:
        catalog, *_ = _load_committed()
        artifacts = {e["id"]: e["behavior"] for e in catalog["playable_entries"] if e["category"] == "artifact"}
        # Menu action, charge requirement in actions(), successful timing and execute()/selector checks.
        examples = {
            "alchemists_toolkit": ("ENERGIZE", False, "0 turns", "warm-up", "6 alchemical energy"),
            "chalice_of_blood": ("PRICK", False, "1 turn", "no charge", "confirm"),
            "cloak_of_shadows": ("STEALTH", True, "0 to stop", "Light Cloak", "positive charge"),
            "dried_rose": ("DIRECT", False, "SUMMON 1 turn", "stasis", "OUTFIT"),
            "ethereal_chains": ("CAST", True, "1 turn", "distance", "rooted"),
            "holy_tome": ("CAST", False, "spell", "Light Reading", "chargeUse"),
            "horn_of_plenty": ("STORE", False, "STORE 3 turns", "zero charge", "uncooked Blandfruit"),
            "master_thieves_armband": ("STEAL", True, "0 turns", "adjacent", "even without loot"),
            "sandals_of_nature": ("FEED", False, "1 turn", "no charge", "ROOT"),
            "skeleton_key": ("INSERT", False, "1 turn", "HERO_LKD_DR", "0 charge"),
            "talisman_of_foresight": ("SCRY", False, "1 turn", "at least 5 charge", "distance"),
            "timekeepers_hourglass": ("ACTIVATE", True, "5 turns", "stasis", "freeze"),
            "unstable_spellbook": ("ADD", False, "ADD 2 turns", "first two", "Blindness"),
        }
        self.assertEqual(set(artifacts), set(examples))
        for key, (action, needs_charge, timing, *checks) in examples.items():
            with self.subTest(key=key):
                behavior = artifacts[key]
                self.assertEqual("charge" in behavior["action_conditions"][action], needs_charge)
                self.assertIn(timing, behavior["turn_cost"])
                for check in checks:
                    self.assertIn(check, behavior["failure_or_cancel"])
                if key not in ("cloak_of_shadows", "holy_tome"):
                    self.assertNotIn("unequipped activation", behavior["failure_or_cancel"])

    def test_artifact_charging_and_class_sources(self) -> None:
        catalog, *_ = _load_committed()
        entries = {e["id"]: e for e in catalog["playable_entries"]}
        for key, hero in (("cloak_of_shadows", "ROGUE"), ("holy_tome", "CLERIC")):
            with self.subTest(key=key):
                sources = entries[key]["acquisition"]
                self.assertEqual(sources["generator_categories"], ["ARTIFACT"])
                self.assertIn("default weight 0", sources["preconditions"])
                self.assertIn(f"starting_inventory:{hero}", sources["sources"])
                self.assertIn(f"quest_reward:VaultMirror:{hero}", sources["sources"])
        self.assertIn("tiers 1-4", entries["holy_tome"]["behavior"]["summary"])
        horn = entries["horn_of_plenty"]["behavior"]
        self.assertIn("SNACK/EAT 3 turns", horn["turn_cost"])
        self.assertIn("1 with", horn["turn_cost"])
        self.assertIn("Stored food upgrades", horn["summary"])
        armband = entries["master_thieves_armband"]["behavior"]
        self.assertIn("pickup delay", armband["turn_cost"])
        self.assertIn("lose gold", armband["summary"])
        for behavior in (horn, armband):
            self.assertIn("XP recharges", behavior["summary"])


class ActionCoverageTests(_BaselineIntegrityMixin, unittest.TestCase):
    def test_equipment_inheritance_and_exceptions(self) -> None:
        catalog, *_ = _load_committed()
        entries = catalog["playable_entries"]
        equippable = {"armor", "melee_weapon", "ring", "artifact"}
        self.assertEqual(sum(e["category"] in equippable for e in entries), 71)
        for entry in entries:
            behavior = entry["behavior"]
            actions = behavior["actions"]
            self.assertEqual(len(actions), len(set(actions)), entry["id"])
            for action in ("EQUIP", "UNEQUIP"):
                self.assertEqual(action in actions, entry["category"] in equippable, entry["id"])
            if entry["category"] == "armor":
                self.assertIn("DETACH", actions)
            if entry["category"] == "melee_weapon":
                self.assertIn("Duelist", behavior["action_conditions"]["ABILITY"])
            self.assertFalse({"CLEAVE", "STAFF_STRIKE", "WEAPON_ABILITY", "MINE", "AUGMENT"} & set(actions))

    def test_melee_ability_names_and_effects(self) -> None:
        catalog, *_ = _load_committed()
        weapons = {entry["id"]: entry["behavior"] for entry in catalog["playable_entries"]
                   if entry["category"] == "melee_weapon"}
        # ABILITY is the shared action key. The weapon determines its displayed name and effect.
        for key, ability in (
            ("worn_shortsword", "Cleave"),
            ("shortsword", "Cleave"),
            ("cudgel", "Heavy Blow"),
            ("katana", "Lunge"),
            ("greataxe", "Retribution"),
            ("rapier", "Lunge"),
        ):
            with self.subTest(weapon=key):
                self.assertIn(ability, weapons[key]["summary"])
        with self.subTest(effect="greataxe"):
            self.assertIn("below 50% HP", weapons["greataxe"]["summary"])
        with self.subTest(effect="rapier"):
            self.assertIn("0-1 physical damage reduction", weapons["rapier"]["summary"])
            self.assertNotIn("evasion", weapons["rapier"]["summary"])
        with self.subTest(effect="unequip"):
            rule = weapons["shortsword"]["failure_or_cancel"]
            for token in ("without MagicImmune", "inventory is not lost", "keptThroughLostInventory"):
                self.assertIn(token, rule)

    def test_pickaxe_is_given_before_entering_the_mine(self) -> None:
        catalog, *_ = _load_committed()
        pickaxe = next(entry for entry in catalog["playable_entries"] if entry["id"] == "pickaxe")
        self.assertEqual(pickaxe["acquisition"]["sources"], ["quest_giver:Troll_Blacksmith"])
        for token in ("CavesLevel", "depths 12-14", "branch 0", "full backpack"):
            self.assertIn(token, pickaxe["acquisition"]["preconditions"])
        for action in ("DROP", "THROW"):
            self.assertEqual(pickaxe["behavior"]["action_conditions"][action], "outside MiningLevel")

    def test_starting_weapons_use_tier_one_for_transmutation(self) -> None:
        catalog, *_ = _load_committed()
        entries = {entry["id"]: entry for entry in catalog["playable_entries"]}
        for key in ("worn_shortsword", "dagger", "gloves", "rapier", "cudgel"):
            with self.subTest(weapon=key):
                acquisition = entries[key]["acquisition"]
                self.assertIn("generator:WEP_T1", acquisition["sources"])
                self.assertIn("tx__transmute_melee_weapon", acquisition["transformations_producing"])
                self.assertIn("not rolled by ordinary floors or shops", acquisition["preconditions"])
        self.assertIn("UNENCUMBERED_SPIRIT", entries["gloves"]["acquisition"]["preconditions"])

    def test_melee_transmutation_includes_mirror_sword_only_as_input(self) -> None:
        catalog, *_ = _load_committed()
        transmute = next(tx for tx in catalog["non_alchemy_transformations"]
                         if tx["id"] == "tx__transmute_melee_weapon")
        weapons = {entry["id"]: entry["class_name"] for entry in catalog["playable_entries"]
                   if entry["category"] == "melee_weapon"}
        self.assertEqual(set(transmute["input_class_refs"]), set(weapons.values()) - {weapons["mages_staff"]})
        self.assertNotIn(weapons["mirror_sword"], transmute["output_class_refs"])

    def test_explicit_action_branches(self) -> None:
        catalog, *_ = _load_committed()
        items = {entry["id"]: entry["behavior"] for entry in catalog["playable_entries"]}
        for prefix, count, action in (("seed_", 12, "PLANT"), ("summon_elemental", 5, "IMBUE")):
            matching = [v for k, v in items.items() if k.startswith(prefix)]
            self.assertEqual(len(matching), count)
            for behavior in matching:
                self.assertIn(action, behavior["actions"])
        for key, action, tokens in (
            ("seed_sungrass", "PLANT", ("hero", "1 turn")),
            ("shard_of_oblivion", "IDENTIFY", ("unidentified", "ready")),
            ("alchemists_toolkit", "ENERGIZE", ("uncursed", "below level cap")),
            ("chalice_of_blood", "PRICK", ("no MagicImmune", "not invulnerable")),
            ("horn_of_plenty", "EAT", ("positive charge",)),
            ("horn_of_plenty", "STORE", ("below level cap", "uncursed")),
            ("unstable_spellbook", "ADD", ("equipped", "below level cap")),
            ("ring_force", "ABILITY", ("equipped", "Duelist")),
            ("pickaxe", "THROW", ("outside MiningLevel",)),
            ("dried_rose", "DIRECT", ("ghostID != 0",)),
            ("dried_rose", "OUTFIT", ("identified", "outside VaultLevel")),
            ("sandals_of_nature", "FEED", ("uncursed", "no MagicImmune")),
        ):
            self.assertIn(action, items[key]["actions"])
            for token in tokens:
                self.assertIn(token, items[key]["action_conditions"][action])
        self.assertNotIn("uncursed", items["horn_of_plenty"]["action_conditions"]["EAT"])
        self.assertNotIn("positive charge", items["horn_of_plenty"]["action_conditions"]["STORE"])

    def test_missing_inherited_action_wrong_guard_and_unreachable_equipment(self) -> None:
        catalog, snapshot, blobs, csharp = _load_committed()
        items = {entry["id"]: entry["behavior"] for entry in catalog["playable_entries"]}
        items["seed_rotberry"]["actions"].remove("PLANT")
        items["armor_cloth"]["actions"].remove("UNEQUIP")
        items["horn_of_plenty"]["action_conditions"]["STORE"] = "always"
        items["spirit_bow"]["actions"].append("EQUIP")
        items["dart"]["actions"].append("UNEQUIP")
        errors = verify_catalog_data(catalog, snapshot, blobs, csharp)
        self.assertEqual({(e["id"], e["field"]) for e in errors}, {
            ("seed_rotberry", "behavior.actions"), ("armor_cloth", "behavior.actions"),
            ("horn_of_plenty", "behavior.action_conditions"), ("spirit_bow", "behavior.actions"),
            ("dart", "behavior.actions"),
        })

    def test_research_table_matches_all_action_lists(self) -> None:
        catalog, *_ = _load_committed()
        text = (ROOT / "docs/research/item-catalog.md").read_text(encoding="utf8")
        self.assertIn(hashlib.sha256((HERE / "item-catalog.json").read_bytes()).hexdigest(), text)
        rows = [line.split(" | ") for line in text.splitlines() if "动作=[" in line]
        by_id = {row[1].strip("`"): row[-2] for row in rows}
        self.assertEqual(len(rows), len(catalog["playable_entries"]))
        for entry in catalog["playable_entries"]:
            behavior = entry["behavior"]
            cell = by_id[entry["id"]]
            self.assertIn("动作=[" + ", ".join(behavior["actions"]) + "]", cell)
            for key, value in behavior.get("action_conditions", {}).items():
                self.assertIn(f"{key}={value}", cell)


if __name__ == "__main__":
    unittest.main()
