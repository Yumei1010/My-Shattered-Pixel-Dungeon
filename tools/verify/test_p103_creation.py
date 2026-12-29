"""Exercise the P1-04 verifier against the checked-in 0..63 JVM sample."""
from io import BytesIO
from pathlib import Path
import unittest
from unittest.mock import patch
import xml.etree.ElementTree as ET

from tools.verify import p103_creation as replay


class LayoutTests(unittest.TestCase):
    def setUp(self):
        fixture = Path(__file__).resolve().parents[2] / "tests/managed/generation/planned-layouts.txt"
        self.data = fixture.read_text(encoding="ascii").encode("ascii")
        self.enterContext(patch.object(replay, "SEEDS", range(64)))
        self.enterContext(patch.object(replay, "LAYOUT_SHA256",
                                       "069dca52875210d57f5bf2c87c29d594cbb94bde02827e9f6a68a400b0f024e7"))
        self.cases = replay.check_layout(self.data)

    def test_consecutive_slices_cover_exactly_four_floors_per_root(self):
        pos = 0
        for root, (seed, offset, size) in enumerate(self.cases):
            self.assertEqual((root, pos), (seed, offset))
            lines = self.data[offset:offset + size].splitlines()
            self.assertEqual([line.split()[:2] for line in lines if len(line.split()) == 4],
                             [[str(root).encode(), str(d).encode()] for d in range(1, 5)])
            pos += size
        self.assertEqual((64, len(self.data)), (len(self.cases), pos))

    def test_corrupt_jvm_output(self):
        changed = self.data.replace(b"next -", b"next ", 1)
        for data, previous, message in (
            (changed, self.data, "mismatch seed=0 depth=1"),
            (changed, None, "SHA-256"),
            (self.data[:-1], None, "seed=63 depth=4"),
            (self.data.replace(b"0 2 CHASM", b"0 1 CHASM", 1), None, "seed=0 depth=2"),
        ):
            with self.subTest(message=message), self.assertRaisesRegex(SystemExit, message):
                replay.check_layout(data, previous)

    def test_trx_requires_exact_cases_and_successful_exit(self):
        def report(cases, outcome="Passed"):
            results = ET.Element("Results", xmlns="urn:test")
            for seed, offset, length in cases:
                name = f"{replay.LAYOUT_METHOD}(root: {seed}, offset: {offset}, length: {length})"
                ET.SubElement(results, "UnitTestResult", testName=name, outcome=outcome)
            return BytesIO(ET.tostring(results))

        replay.check_trx(report(reversed(self.cases)), 0, self.cases)
        for cases, outcome, status in (
            (self.cases, "Passed", 1),
            (self.cases, "NotExecuted", 0),
            (self.cases[:-1], "Passed", 0),
            (self.cases[1:] + [self.cases[1]], "Passed", 0),
            ([(0, 0, 1)] + self.cases[1:], "Passed", 0),
        ):
            with self.subTest(outcome=outcome, status=status), self.assertRaises(SystemExit):
                replay.check_trx(report(cases, outcome), status, self.cases)
