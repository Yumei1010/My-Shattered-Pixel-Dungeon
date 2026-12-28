"""A successful last line cannot override a native or managed runtime failure."""
from pathlib import Path
import subprocess
import tempfile
import unittest
from unittest.mock import patch

from p507_lifetime import MARKERS, check, main, run


class LifetimeTests(unittest.TestCase):
    def test_exit_and_unique_marker(self):
        marker = MARKERS["save"]
        check(marker, "save", 0)
        for raw, code in [("", 0), (marker, 1), (marker, -6), (marker + " extra", 0),
                          (marker + "\n" + marker, 0), (marker + "\nP507 INTERRUPT PASS walk", 0)]:
            with self.subTest(raw=raw, code=code), self.assertRaises(ValueError):
                check(raw, "save", code)

    def test_errors_before_and_after_success(self):
        marker = MARKERS["android_touch"] + " warrior"
        check(marker, "android_touch", 0)
        for error in ["SCRIPT ERROR: failed", "ERROR: failed", "System.InvalidOperationException: failed",
                      "Handle is not initialized.", "Unhandled exception", "Leaked unsafe reference",
                      "WARNING: ObjectDB instances leaked at exit", "resources still in use at exit",
                      "Condition \"!rc_owner\" is true", "1 RID allocations of type Texture were leaked"]:
            for raw in (f"{error}\n{marker}", f"{marker}\n{error}"):
                with self.subTest(raw=raw), self.assertRaises(ValueError):
                    check(raw, "android_touch", 0)

    def test_first_error_and_focus_evidence(self):
        with self.assertRaisesRegex(ValueError, "2: ERROR: original"):
            check("start\nERROR: original\nERROR: later", "save", 1)
        with self.assertRaises(ValueError):
            check(MARKERS["combo"], "combo", 0)

    def test_save_reserves_a_fresh_slot_and_archives_failures(self):
        with tempfile.TemporaryDirectory() as temp, patch("p507_lifetime.R9", Path(temp)):
            root = Path(temp)
            slot = root / "check-save"
            slot.mkdir()
            with self.assertRaises(FileExistsError):
                run("unused", "save", root)
            slot.rmdir()

            def fail(command, *, env, stdout, **kwargs):
                self.assertEqual(Path(env["SPD_SAVE_DIR"]), slot)
                self.assertEqual(list(slot.iterdir()), [])
                (slot / "slot_1.json").write_text("fixture", encoding="utf-8")
                stdout.write(MARKERS["save"].encode())
                return subprocess.CompletedProcess(command, 7)

            with patch("p507_lifetime.subprocess.run", fail), self.assertRaisesRegex(ValueError, "exit=7"):
                run("unused", "save", root)
            self.assertFalse(slot.exists())
            self.assertTrue((root / "save/slot_1.json").is_file())
            self.assertEqual((root / "exit.txt").read_text().strip(), "7")

    def test_timeout_after_pass_fails_and_preserves_evidence(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            sample = root / "samples/multi/slot_1.json"
            sample.parent.mkdir(parents=True)
            sample.touch()

            def hang(command, *, env, stdout, timeout, **kwargs):
                (Path(env["SPD_SAVE_DIR"]) / "slot_1.json").write_bytes(b"partial save")
                stdout.write(MARKERS["save"].encode())
                raise subprocess.TimeoutExpired(command, timeout)

            with patch("p507_lifetime.P5", root), patch("p507_lifetime.R9", root), \
                    patch("sys.argv", ["p507_lifetime.py", "--godot", "unused", "--case", "save"]), \
                    patch("p507_lifetime.subprocess.run", hang), patch("builtins.print"):
                self.assertEqual(main(), 1)
            folder, = root.glob("lifetime-*/01-save")
            self.assertEqual((folder / "exit.txt").read_text().strip(), "timeout")
            self.assertEqual((folder / "godot.log").read_bytes(), MARKERS["save"].encode())
            self.assertEqual((folder / "save/slot_1.json").read_bytes(), b"partial save")
