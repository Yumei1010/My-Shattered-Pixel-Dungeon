import unittest
from unittest.mock import patch

import check


class MatrixTests(unittest.TestCase):
    def setUp(self):
        self.spec = check.SPEC.read_text(encoding="utf-8")

    def reject(self, before, after, message):
        self.assertIn(before, self.spec)
        with patch.object(check, "SPEC") as spec:
            spec.read_text.return_value = self.spec.replace(before, after, 1)
            with self.assertRaisesRegex(ValueError, message):
                check.build(check.ROOT.parent / "shattered-pixel-dungeon")

    def test_repeated_case(self):
        self.reject("A-H2 |", "A-H1 |", "Duplicate ID")

    def test_missing_rank(self):
        self.reject("1/2/3 基础力14", "1/2 基础力14", "Missing rank: STRONGMAN")

    def test_rotation_order(self):
        self.reject("Rat Rat Rat Snake", "Rat Rat Snake Rat", "Rotation mismatch: depth 1")

    def test_inherited_stat(self):
        self.reject("Albino 12/8", "Albino 12/9", "incorrect mob stats: Albino")

    def test_missing_symbol(self):
        self.reject("Ghost.spawn", "Ghost.unknownSymbol", "A-Q1: missing Ghost.unknownSymbol")

    def test_missing_boundary_group(self):
        with self.assertRaisesRegex(ValueError, "Missing group: B-G"):
            check.read_cases(self.spec.replace("| B-G", "| X-G"))


if __name__ == "__main__":
    unittest.main()
