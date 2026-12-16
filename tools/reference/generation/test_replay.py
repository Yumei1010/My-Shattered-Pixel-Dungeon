"""Unit tests for P1-01 generation fixture diff localization across all 10 samples."""
from __future__ import annotations

import hashlib
import io
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
from unittest import mock

HERE = Path(__file__).resolve().parent
if str(HERE) not in sys.path:
    sys.path.insert(0, str(HERE))

from diff_locator import locate_first_diff
import replay
from replay import SAMPLES, _write_report, paths_refer_to_same_file, validate_report_path


def _replace_once(text: str, old: str, new: str) -> str:
    assert old in text, f"Target line not found: {old!r}"
    return text.replace(old, new, 1)


class GenerationDiffLocatorTests(unittest.TestCase):
    def setUp(self) -> None:
        self._before_hashes = {
            spec.filename: hashlib.sha256((HERE / spec.filename).read_bytes()).hexdigest()
            for spec in SAMPLES
        }

    def tearDown(self) -> None:
        for spec in SAMPLES:
            after = hashlib.sha256((HERE / spec.filename).read_bytes()).hexdigest()
            self.assertEqual(self._before_hashes[spec.filename], after, f"Original sample mutated: {spec.filename}")

    def test_identical_committed_samples_report_no_diff(self) -> None:
        for spec in SAMPLES:
            text = (HERE / spec.filename).read_text(encoding="ascii")
            self.assertIsNone(locate_first_diff(spec.key, text, text), spec.filename)

    def test_room_rolls_locates_room_selection_seed_and_field(self) -> None:
        actual = (HERE / "room-rolls.txt").read_text(encoding="ascii")
        tampered = _replace_once(actual, "13 4 RingTunnelRoom 6 8 ", "13 4 BridgeRoom 6 8 ")
        diff = locate_first_diff("room-rolls", tampered, actual)
        self.assertIsNotNone(diff)
        assert diff is not None
        self.assertEqual(diff.stage, "room-selection")
        self.assertEqual(diff.seed, "13")
        self.assertEqual(diff.field, "room_roll.connector")
        self.assertEqual(diff.expected, "BridgeRoom")
        self.assertEqual(diff.actual, "RingTunnelRoom")

    def test_sewer_depth3_locates_budget_layout_and_terrain_cell(self) -> None:
        actual = (HERE / "sewer-depth3.txt").read_text(encoding="ascii")
        tampered = _replace_once(actual, "edge 1 9 27 11 HIDDEN", "edge 1 9 27 11 UNLOCKED")
        diff = locate_first_diff("sewer-depth3", tampered, actual)
        assert diff is not None
        self.assertEqual(diff.stage, "painting")
        self.assertEqual(diff.seed, "0")
        self.assertEqual(diff.field, "edge(1,9).doorType")
        self.assertEqual(diff.expected, "UNLOCKED")
        self.assertEqual(diff.actual, "HIDDEN")

    def test_layouts_locates_builder_and_retry_links(self) -> None:
        actual = (HERE / "layouts.txt").read_text(encoding="ascii")
        tampered = _replace_once(actual, "builder FigureEightBuilder", "builder LoopBuilder")
        diff = locate_first_diff("layouts", tampered, actual)
        assert diff is not None
        self.assertEqual(diff.stage, "layout")
        self.assertEqual(diff.seed, "0")
        self.assertEqual(diff.field, "builder.builderClass")

    def test_regional_layouts_locates_spec_and_depth_mode_context(self) -> None:
        actual = (HERE / "regional-layouts.txt").read_text(encoding="ascii")
        tampered = _replace_once(actual, "spec SewerPipeRoom LARGE", "spec SewerPipeRoom NORMAL")
        diff = locate_first_diff("regional-layouts", tampered, actual)
        assert diff is not None
        self.assertEqual(diff.stage, "room-selection")
        self.assertEqual(diff.seed, "0 (depth=1, mode=normal)")
        self.assertEqual(diff.field, "spec.sizeCategory")
        self.assertEqual(diff.expected, "NORMAL")
        self.assertEqual(diff.actual, "LARGE")

    def test_base_paint_locates_row_and_column(self) -> None:
        actual = (HERE / "base-paint.txt").read_text(encoding="ascii")
        tampered = _replace_once(actual, "row 44444111181115115", "row 44444111111115115")
        diff = locate_first_diff("base-paint", tampered, actual)
        assert diff is not None
        self.assertEqual(diff.stage, "painting")
        self.assertEqual(diff.seed, "0")
        self.assertEqual(diff.field, "row[5].col[9]")
        self.assertEqual(diff.expected, "1")
        self.assertEqual(diff.actual, "8")

    def test_regional_paint_locates_trap_visibility_and_case_seed(self) -> None:
        actual = (HERE / "regional-paint.txt").read_text(encoding="ascii")
        tampered = _replace_once(actual, "trap 794 WornDartTrap true true", "trap 794 WornDartTrap false true")
        diff = locate_first_diff("regional-paint", tampered, actual)
        assert diff is not None
        self.assertEqual(diff.stage, "painting")
        self.assertEqual(diff.seed, "0 (depth=1, feeling=NONE)")
        self.assertEqual(diff.field, "trap[794].visible")
        self.assertEqual(diff.expected, "false")
        self.assertEqual(diff.actual, "true")

    def test_regional_rooms_locates_population_plant_cell(self) -> None:
        actual = (HERE / "regional-rooms.txt").read_text(encoding="ascii")
        tampered = _replace_once(actual, "plant 59", "plant 60")
        diff = locate_first_diff("regional-rooms", tampered, actual)
        assert diff is not None
        self.assertEqual(diff.stage, "population")
        self.assertEqual(diff.seed, "11 (case=plants_small, depth=3, feeling=NONE)")
        self.assertEqual(diff.field, "plant.cell")
        self.assertEqual(diff.expected, "60")
        self.assertEqual(diff.actual, "59")

    def test_side_rooms_locates_deck_size_paint_and_maze_fields(self) -> None:
        actual = (HERE / "side-rooms.txt").read_text(encoding="ascii")
        tampered_deck = _replace_once(actual, "deck 0 false 3 CrystalChoice,Storage,SecretMaze", "deck 0 false 3 CrystalChoice,Treasury,SecretMaze")
        d1 = locate_first_diff("side-rooms", tampered_deck, actual)
        assert d1 is not None
        self.assertEqual(d1.stage, "cross-floor")
        self.assertEqual(d1.seed, "0 (large=false, depth=3)")
        self.assertEqual(d1.field, "deck.styles[1]")

        tampered_next = _replace_once(actual, "next -2971948390163211717", "next -2971948390163211718")
        d2 = locate_first_diff("side-rooms", tampered_next, actual)
        assert d2 is not None
        self.assertEqual(d2.stage, "cross-floor")
        self.assertEqual(d2.seed, "0 (large=false)")
        self.assertEqual(d2.field, "deck.next")

        tampered_paint = _replace_once(
            actual,
            "paint CrystalVault 1 102 7 7 LOCKED eeeeee111eeb1bee111eeeeee",
            "paint CrystalVault 1 102 7 7 LOCKED eeeeeeb11ee111ee11beeeeee",
        )
        d3 = locate_first_diff("side-rooms", tampered_paint, actual)
        assert d3 is not None
        self.assertEqual(d3.stage, "painting")
        self.assertEqual(d3.seed, "102 (style=CrystalVault, dir=1)")
        self.assertEqual(d3.field, "paint.interior[6]")

        tampered_size = _replace_once(actual, "size CrystalVault 7 7 7 7", "size CrystalVault 6 7 7 7")
        d4 = locate_first_diff("side-rooms", tampered_size, actual)
        assert d4 is not None
        self.assertEqual(d4.stage, "room-selection")
        self.assertEqual(d4.seed, "static (style=CrystalVault)")
        self.assertEqual(d4.field, "size.minWidth")

        maze_line = next(line for line in actual.splitlines() if line.startswith("maze 0 ") and " true " in line)
        parts = maze_line.split()
        parts[6] = str(int(parts[6]) + 1)
        d5 = locate_first_diff("side-rooms", _replace_once(actual, maze_line, " ".join(parts)), actual)
        assert d5 is not None
        self.assertEqual(d5.stage, "painting")
        self.assertTrue(d5.seed.startswith("0 ("))
        self.assertEqual(d5.field, "maze.prizeCell")

    def test_truncation_locates_eof_and_seed(self) -> None:
        actual = (HERE / "sewer-boss.txt").read_text(encoding="ascii")
        truncated = "\n".join(actual.splitlines()[:-1]) + "\n"
        diff = locate_first_diff("sewer-boss", truncated, actual)
        assert diff is not None
        self.assertEqual(diff.seed.startswith("31 ("), True)
        self.assertEqual(diff.field, "lineCount/EOF")

    def test_sewer_boss_locates_population_boss_and_gold(self) -> None:
        actual = (HERE / "sewer-boss.txt").read_text(encoding="ascii")
        tampered_boss = _replace_once(actual, "boss 591 199", "boss 592 199")
        d1 = locate_first_diff("sewer-boss", tampered_boss, actual)
        assert d1 is not None
        self.assertEqual(d1.stage, "population")
        self.assertEqual(d1.seed, "0 (gooRoom=WalledGooRoom)")
        self.assertEqual(d1.field, "boss.gooPos")

        tampered_gold = _replace_once(actual, "gold 110 16", "gold 110 17")
        d2 = locate_first_diff("sewer-boss", tampered_gold, actual)
        assert d2 is not None
        self.assertEqual(d2.stage, "population")
        self.assertEqual(d2.seed, "0 (gooRoom=WalledGooRoom)")
        self.assertEqual(d2.field, "gold[110].amount")

    def test_tile_sheet_locates_cell_pos_and_coordinates(self) -> None:
        actual = (HERE / "tile-sheet.txt").read_text(encoding="ascii")
        tampered = _replace_once(actual, "terrain 97,12,98,96,", "terrain 97,12,99,96,")
        diff = locate_first_diff("tile-sheet", tampered, actual)
        assert diff is not None
        self.assertEqual(diff.stage, "tile-mapping")
        self.assertEqual(diff.seed, "static (case=static_sewer_topology, depth=3)")
        self.assertEqual(diff.field, "terrain[pos=2 (2,0)]")
        self.assertEqual(diff.expected, "99")
        self.assertEqual(diff.actual, "98")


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


class ReportPathProtectionTests(unittest.TestCase):
    def setUp(self) -> None:
        self._before_hashes = {
            spec.filename: hashlib.sha256((HERE / spec.filename).read_bytes()).hexdigest()
            for spec in SAMPLES
        }

    def tearDown(self) -> None:
        for spec in SAMPLES:
            after = hashlib.sha256((HERE / spec.filename).read_bytes()).hexdigest()
            self.assertEqual(self._before_hashes[spec.filename], after, f"Original sample mutated: {spec.filename}")

    def test_cli_rejects_report_overwriting_custom_expected_sample_without_mutation(self) -> None:
        actual = (HERE / "side-rooms.txt").read_bytes()
        tampered = actual.replace(b"Armory", b"Xrmory", 1)
        self.assertNotEqual(actual, tampered)

        with tempfile.TemporaryDirectory() as tmp:
            expected_dir = Path(tmp) / "expected"
            expected_dir.mkdir()
            target = expected_dir / "side-rooms.txt"
            target.write_bytes(tampered)
            before_sha = hashlib.sha256(target.read_bytes()).hexdigest()

            stderr = io.StringIO()
            with mock.patch("sys.stderr", stderr), mock.patch.object(replay, "replay") as mock_replay:
                with self.assertRaises(SystemExit) as ctx:
                    replay.main([
                        "--only", "side-rooms",
                        "--expected-dir", str(expected_dir),
                        "--report-json", str(target),
                    ])
            self.assertEqual(ctx.exception.code, 2)
            self.assertIn("PREFLIGHT ERROR:", stderr.getvalue())
            self.assertIn("conflicts with protected sample fixture", stderr.getvalue())
            mock_replay.assert_not_called()
            self.assertEqual(hashlib.sha256(target.read_bytes()).hexdigest(), before_sha)
            self.assertEqual(target.read_bytes(), tampered)

    def test_cli_rejects_unselected_and_default_dir_sample_conflicts(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            expected_dir = Path(tmp) / "expected"
            expected_dir.mkdir()
            (expected_dir / "side-rooms.txt").write_bytes((HERE / "side-rooms.txt").read_bytes())
            existing_unselected = expected_dir / "room-rolls.txt"
            existing_unselected_bytes = b"sentinel-room-rolls\n"
            existing_unselected.write_bytes(existing_unselected_bytes)
            missing_unselected = expected_dir / "layouts.txt"

            conflict_targets = [
                missing_unselected,  # unselected & non-existent in custom --expected-dir
                existing_unselected,  # unselected & existing in custom --expected-dir
                HERE / "side-rooms.txt",  # selected sample in default dir even with custom --expected-dir
                HERE / "sewer-boss.txt",  # unselected sample in default dir
                expected_dir,  # directory itself
            ]
            for report_target in conflict_targets:
                stderr = io.StringIO()
                with self.subTest(report_target=str(report_target)):
                    with mock.patch("sys.stderr", stderr), mock.patch.object(replay, "replay") as mock_replay:
                        with self.assertRaises(SystemExit) as ctx:
                            replay.main([
                                "--only", "side-rooms",
                                "--expected-dir", str(expected_dir),
                                "--report-json", str(report_target),
                            ])
                    self.assertEqual(ctx.exception.code, 2)
                    self.assertIn("PREFLIGHT ERROR:", stderr.getvalue())
                    mock_replay.assert_not_called()

            self.assertFalse(missing_unselected.exists())
            self.assertEqual(existing_unselected.read_bytes(), existing_unselected_bytes)

            # Default --expected-dir mode also rejects all sample paths.
            stderr = io.StringIO()
            with mock.patch("sys.stderr", stderr), mock.patch.object(replay, "replay") as mock_replay:
                with self.assertRaises(SystemExit) as ctx:
                    replay.main(["--only", "room-rolls", "--report-json", str(HERE / "regional-paint.txt")])
            self.assertEqual(ctx.exception.code, 2)
            mock_replay.assert_not_called()

    def test_rejects_path_aliases_dotdot_hardlink_junction_and_windows_forms(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            default_dir = root / "default_samples"
            expected_dir = root / "custom_expected"
            sub_dir = expected_dir / "sub"
            default_dir.mkdir()
            sub_dir.mkdir(parents=True)

            default_side = default_dir / "side-rooms.txt"
            default_boss = default_dir / "sewer-boss.txt"
            custom_side = expected_dir / "side-rooms.txt"
            default_side.write_text("default-side\n", encoding="ascii")
            default_boss.write_text("default-boss\n", encoding="ascii")
            custom_side.write_text("custom-side\n", encoding="ascii")

            aliases: list[tuple[str, Path]] = [
                ("dotdot_existing_custom", sub_dir / ".." / "side-rooms.txt"),
                ("dotdot_missing_unselected_custom", sub_dir / ".." / "layouts.txt"),
                ("dot_segment_default", default_dir / "." / "sewer-boss.txt"),
                ("nonexistent_parent_dotdot", expected_dir / "ghost_sub" / ".." / "tile-sheet.txt"),
            ]

            hardlink_custom = root / "report-hardlink-custom.json"
            os.link(custom_side, hardlink_custom)
            aliases.append(("hardlink_custom_sample", hardlink_custom))

            hardlink_default = root / "report-hardlink-default.json"
            os.link(default_boss, hardlink_default)
            aliases.append(("hardlink_default_unselected", hardlink_default))

            dir_alias_custom = root / "alias_custom_dir"
            dir_alias_default = root / "alias_default_dir"
            created_aliases: list[Path] = []
            try:
                if _try_make_dir_alias(dir_alias_custom, expected_dir):
                    created_aliases.append(dir_alias_custom)
                    aliases.append(("dir_alias_existing_custom", dir_alias_custom / "side-rooms.txt"))
                    aliases.append(("dir_alias_missing_unselected", dir_alias_custom / "layouts.txt"))
                    # Also verify the inverse: --expected-dir is the junction while --report-json uses the real dir.
                    with self.assertRaises(ValueError):
                        validate_report_path(custom_side, expected_dir=dir_alias_custom, default_dir=default_dir)
                    with self.assertRaises(ValueError):
                        validate_report_path(expected_dir / "layouts.txt", expected_dir=dir_alias_custom, default_dir=default_dir)
                if _try_make_dir_alias(dir_alias_default, default_dir):
                    created_aliases.append(dir_alias_default)
                    aliases.append(("dir_alias_default_unselected", dir_alias_default / "sewer-boss.txt"))

                # Test file symlinks whenever the OS permits creating them.
                sym_existing = root / "sym-existing.json"
                sym_dangling = root / "sym-dangling.json"
                try:
                    os.symlink(custom_side, sym_existing)
                    os.symlink(expected_dir / "layouts.txt", sym_dangling)
                    aliases.append(("symlink_existing_custom", sym_existing))
                    aliases.append(("symlink_dangling_unselected", sym_dangling))
                except OSError:
                    pass

                if os.name == "nt":
                    aliases.extend([
                        ("win_upper_existing", expected_dir / "SIDE-ROOMS.TXT"),
                        ("win_upper_missing_unselected", expected_dir / "LAYOUTS.TXT"),
                        ("win_extended_existing", Path("\\\\?\\" + str(custom_side.resolve()))),
                        ("win_extended_missing_unselected", Path("\\\\?\\" + str((expected_dir / "layouts.txt").resolve()))),
                        ("win_device_missing_unselected", Path("\\\\.\\" + str((expected_dir / "layouts.txt").resolve()))),
                        ("win_trailing_dot_existing", Path(str(custom_side) + ".")),
                        ("win_trailing_dot_missing_unselected", Path(str(expected_dir / "layouts.txt") + ".")),
                        ("win_trailing_space_missing_unselected", Path(str(expected_dir / "room-rolls.txt") + "  ")),
                    ])

                for label, alias_path in aliases:
                    with self.subTest(alias=label, path=str(alias_path)):
                        with self.assertRaises(ValueError):
                            validate_report_path(alias_path, expected_dir=expected_dir, default_dir=default_dir)
                        with self.assertRaises(ValueError):
                            _write_report(alias_path, {"matched": False}, expected_dir=expected_dir, default_dir=default_dir)

                self.assertEqual(custom_side.read_text(encoding="ascii"), "custom-side\n")
                self.assertEqual(default_boss.read_text(encoding="ascii"), "default-boss\n")
                self.assertFalse((expected_dir / "layouts.txt").exists())
                self.assertFalse((expected_dir / "room-rolls.txt").exists())
                self.assertTrue(paths_refer_to_same_file(hardlink_custom, custom_side))

                # Independent report path inside custom expected dir is still allowed.
                independent = expected_dir / "report.json"
                _write_report(independent, {"matched": True}, expected_dir=expected_dir, default_dir=default_dir)
                self.assertEqual(json.loads(independent.read_text(encoding="utf-8")), {"matched": True})
            finally:
                for alias_dir in created_aliases:
                    _remove_dir_alias(alias_dir)

    def test_cli_independent_report_locates_diff_and_preserves_tampered_expected(self) -> None:
        actual = (HERE / "side-rooms.txt").read_bytes()
        tampered = actual.replace(b"Armory", b"Xrmory", 1)
        actual_hash = hashlib.sha256(actual).hexdigest()

        with tempfile.TemporaryDirectory() as tmp:
            expected_dir = Path(tmp) / "expected"
            expected_dir.mkdir()
            expected_file = expected_dir / "side-rooms.txt"
            expected_file.write_bytes(tampered)
            report_file = expected_dir / "side-rooms-report.json"
            before_sha = hashlib.sha256(expected_file.read_bytes()).hexdigest()

            fake_manifest = {"upstream_commit": replay.REV, "combined_input_sha256": "deadbeef"}
            fake_results = {"side-rooms": (actual, actual_hash, actual_hash)}
            stderr = io.StringIO()
            with (
                mock.patch("sys.stderr", stderr),
                mock.patch.object(replay.subprocess, "check_output", return_value=replay.REV + "\n"),
                mock.patch.object(replay, "classpath", return_value=("", {})),
                mock.patch.object(replay, "replay", return_value=(fake_manifest, fake_results)),
            ):
                with self.assertRaises(SystemExit) as ctx:
                    replay.main([
                        "--only", "side-rooms",
                        "--expected-dir", str(expected_dir),
                        "--report-json", str(report_file),
                    ])

            self.assertEqual(ctx.exception.code, 1)
            self.assertIn(
                "MISMATCH: [side-rooms] stage=cross-floor seed=0 (large=false, depth=1) field=deck.styles[0] line=1: expected='Xrmory' actual='Armory'",
                stderr.getvalue(),
            )
            self.assertEqual(hashlib.sha256(expected_file.read_bytes()).hexdigest(), before_sha)
            self.assertEqual(expected_file.read_bytes(), tampered)

            payload = json.loads(report_file.read_text(encoding="utf-8"))
            self.assertFalse(payload["matched"])
            self.assertEqual(payload["first_mismatch"]["stage"], "cross-floor")
            self.assertEqual(payload["first_mismatch"]["seed"], "0 (large=false, depth=1)")
            self.assertEqual(payload["first_mismatch"]["field"], "deck.styles[0]")
            self.assertEqual(payload["first_mismatch"]["expected"], "Xrmory")
            self.assertEqual(payload["first_mismatch"]["actual"], "Armory")

    def test_write_time_guard_rejects_late_alias_before_writing_report(self) -> None:
        actual = (HERE / "side-rooms.txt").read_bytes()
        tampered = actual.replace(b"Armory", b"Xrmory", 1)
        actual_hash = hashlib.sha256(actual).hexdigest()

        with tempfile.TemporaryDirectory() as tmp:
            expected_dir = Path(tmp) / "expected"
            expected_dir.mkdir()
            expected_file = expected_dir / "side-rooms.txt"
            expected_file.write_bytes(tampered)
            report_file = expected_dir / "late-alias.json"
            before_sha = hashlib.sha256(expected_file.read_bytes()).hexdigest()

            def fake_replay(*_args: object, **_kwargs: object) -> tuple[dict[str, object], dict[str, tuple[bytes, str, str]]]:
                # Simulate a hardlink alias appearing after preflight, before _write_report executes.
                os.link(expected_file, report_file)
                return {"upstream_commit": replay.REV, "combined_input_sha256": "deadbeef"}, {
                    "side-rooms": (actual, actual_hash, actual_hash),
                }

            stderr = io.StringIO()
            with (
                mock.patch("sys.stderr", stderr),
                mock.patch.object(replay.subprocess, "check_output", return_value=replay.REV + "\n"),
                mock.patch.object(replay, "classpath", return_value=("", {})),
                mock.patch.object(replay, "replay", side_effect=fake_replay),
            ):
                with self.assertRaises(SystemExit) as ctx:
                    replay.main([
                        "--only", "side-rooms",
                        "--expected-dir", str(expected_dir),
                        "--report-json", str(report_file),
                    ])

            self.assertEqual(ctx.exception.code, 2)
            self.assertIn("PREFLIGHT ERROR:", stderr.getvalue())
            self.assertEqual(hashlib.sha256(expected_file.read_bytes()).hexdigest(), before_sha)
            self.assertEqual(expected_file.read_bytes(), tampered)


if __name__ == "__main__":
    unittest.main()
