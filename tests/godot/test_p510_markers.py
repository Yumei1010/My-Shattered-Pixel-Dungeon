"""P5-10 scripted probe boundaries. Only frame and save inspection are stubbed."""
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch

import p510_evidence as evidence
from test_p510_requests import RUN, pair


NAME = "960x600-zhs"
HEADER = f"P510 requested=3 sample={NAME}"
PASS = f"P5-10 DESKTOP PASS {NAME}"
HUD = "P505 HUD scale=(2.0, 2.0) tile zoom=2"


def state(turn, cell=1005, count=3):
    return f'P505 state=[{turn}, {cell}, {count}] identity=["{RUN}", 1, {turn}, 80, 2] feedback=0'


class MarkerTests(unittest.TestCase):
    def setUp(self):
        temp = TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.rows = [
            HEADER, HUD, "P510 first=[P: (610.0, 388.0), S: (40.0, 40.0)]",
            "P510 detail=sample scale=(2.0, 2.0) title=投石 x3", *[state(0, 1037)] * 4,
            *pair(1, "WalkToCell", 2), state(1, 1038), state(1, 1038),
            *pair(2, "ThrowItem", 3), state(2, 1038, 2),
            *pair(3, "WalkToCell", 4), *pair(4, "PickUp", 5), state(4), HUD, state(4),
            *pair(5, "RestStep", 7), state(5),
        ]

    def check(self, *lines):
        (self.root / f"{NAME}.log").write_bytes(("\r\n".join(lines) + "\r\n").encode("utf-8-sig"))
        with patch.object(evidence, "check_frames"), patch.object(evidence, "godot", return_value=RUN):
            self.assertEqual(evidence.scripted(self.root, NAME, (960, 600), "zhs", 3), RUN)

    def test_one_pass_then_shutdown(self):
        self.check(*self.rows, PASS)
        self.check("Godot Engine", *self.rows, PASS, "Unloading: Finished disposing tracked instances.",
                   'XR: Removed interface "OpenXR"', "Accessibility: window 0 adapter destroyed.")
        with self.assertRaises(ValueError):
            self.check(*self.rows, PASS, "WARNING: ObjectDB instances leaked at exit")

    def test_only_the_exact_sample_can_pass_once(self):
        for markers in ([], [PASS, PASS], [PASS + "-different"], ["prefix " + PASS], [PASS + " " + PASS],
                        [PASS, "P5-10 DESKTOP PASS 720x400-eng"], ["P5-05 DESKTOP PASS " + NAME, PASS]):
            with self.subTest(markers=markers), self.assertRaises(ValueError):
                self.check(*self.rows, *markers)

    def test_pass_cannot_precede_a_probe_or_completion(self):
        for i in (0, 1, -3, -2, -1):
            with self.subTest(index=i), self.assertRaises(ValueError):
                self.check(*self.rows[:i], PASS, *self.rows[i:])
        with self.assertRaises(ValueError):
            self.check(*self.rows[:-2], self.rows[-1], PASS, self.rows[-2])

    def test_probe_starts_with_a_single_matching_header(self):
        for headers in ([], [HEADER + "-different"], [HEADER, HEADER], [HEADER.replace("=3", "=2"), HEADER]):
            with self.subTest(headers=headers), self.assertRaises(ValueError):
                self.check(*headers, *self.rows[1:], PASS)
        with self.assertRaises(ValueError):
            self.check(*self.rows[1:], HEADER, PASS)
