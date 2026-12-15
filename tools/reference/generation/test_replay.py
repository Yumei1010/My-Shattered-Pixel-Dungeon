"""Unit tests for P1-01 generation fixture diff localization across all 10 samples."""
from __future__ import annotations

import hashlib
from pathlib import Path
import sys
import unittest

HERE = Path(__file__).resolve().parent
if str(HERE) not in sys.path:
    sys.path.insert(0, str(HERE))

from diff_locator import locate_first_diff
from replay import SAMPLES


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


if __name__ == "__main__":
    unittest.main()
