"""Exercise the signing boundary without any real credential or SDK."""
import tempfile
import unittest
import zipfile
from pathlib import Path
from unittest.mock import patch

import android_export as android


class SigningTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.work = Path(tmp.name)
        self.backup = self.work / "test.zip"
        self.password = self.work / "pass"
        self.password.write_text("fixture-only")
        self.enterContext(patch.object(android, "ROOT", self.work))
        self.run_tool = self.enterContext(patch.object(android.subprocess, "run"))
        self.output = self.enterContext(patch.object(android.subprocess, "check_output"))

    def sign(self):
        android.sign(self.work, self.work / "in.apk", self.backup, self.password)

    def test_signing_does_not_use_checkout_or_persistent_cache(self):
        home = self.work / "tools"
        for candidate in (self.work, home, home / "subdirectory"):
            with self.subTest(candidate=candidate), patch.object(tempfile, "gettempdir", return_value=str(candidate)):
                self.assertFalse(android.temporary_parent(home).is_relative_to(self.work))
        with patch.object(tempfile, "gettempdir", return_value=str(self.work)), self.assertRaises(SystemExit):
            android.temporary_parent(Path("/tmp").resolve())

    def test_only_expected_entry_is_read(self):
        with zipfile.ZipFile(self.backup, "w") as z:
            z.writestr("DungeonTest.p12", b"invalid" * 10000)
        with self.assertRaisesRegex(SystemExit, "Invalid signing backup"):
            self.sign()
        self.run_tool.assert_not_called()

    def test_mismatched_or_extra_signer_never_publishes(self):
        with zipfile.ZipFile(self.backup, "w") as z:
            z.writestr("DungeonTest.p12", b"fixture")
            z.writestr("unexpected.txt", b"ignored")
        line = "Signer #1 certificate SHA-256 digest: "
        for output in ("", line + "wrong", line + android.CERTIFICATE + "\n" + line + "extra"):
            with self.subTest(output=output), self.assertRaisesRegex(SystemExit, "Unexpected Android"):
                self.output.return_value = output
                self.sign()
        self.assertNotIn(self.password.read_text(), str(self.run_tool.call_args))
        self.assertFalse((self.work / "unexpected.txt").exists())
        self.assertFalse((self.work / "build").exists())


if __name__ == "__main__":
    unittest.main()
