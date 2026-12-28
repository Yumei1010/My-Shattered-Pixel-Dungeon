"""Exercise the signing boundary without any real credential or SDK."""
import base64
import contextlib
import io
import os
import subprocess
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


class VaultTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.temp = Path(tmp.name)
        self.repo = self.temp / "repo"
        self.enterContext(patch.object(android, "ROOT", self.repo))
        self.enterContext(patch.object(tempfile, "gettempdir", return_value=str(self.temp)))
        backup = io.BytesIO()
        with zipfile.ZipFile(backup, "w") as z:
            z.writestr("DungeonTest.p12", b"fixture-store")
        self.encoded = base64.b64encode(backup.getvalue()).decode("ascii")
        self.secret = "fixture password!"
        self.enterContext(patch.dict(os.environ, {android.VAULT_ZIP: self.encoded,
            android.VAULT_PASSWORD: self.secret, "CLOUD_HOME": str(self.temp / "cache")}))
        self.export = self.enterContext(patch.object(android, "export", side_effect=self.clean_env))
        self.verify = self.enterContext(patch.object(android, "verify", side_effect=self.clean_env))
        self.run = self.enterContext(patch.object(android.subprocess, "run", side_effect=self.sign))
        self.enterContext(patch.object(android.subprocess, "check_output",
            return_value="Signer #1 certificate SHA-256 digest: " + android.CERTIFICATE))

    def clean_env(self, *args):
        self.assertNotIn(android.VAULT_ZIP, os.environ)
        self.assertNotIn(android.VAULT_PASSWORD, os.environ)
        self.assertFalse(list(self.temp.rglob("*.p12")))

    def sign(self, cmd, *, input, check):
        self.verify.assert_called_once()
        self.assertEqual(cmd[:2], ["apksigner", "sign"])
        self.assertEqual(cmd[cmd.index("--ks-pass") + 1], "stdin")
        self.assertEqual(input, self.secret.encode() + b"\n")
        self.assertNotIn(self.secret, str(cmd))
        self.assertNotIn(self.encoded, str(cmd))
        self.assertNotIn(android.VAULT_PASSWORD, os.environ)
        self.assertNotIn(android.VAULT_ZIP, os.environ)
        store = cmd[cmd.index("--ks") + 1]
        self.assertEqual(store.stat().st_mode & 0o777, 0o600)
        self.assertEqual(store.parent.stat().st_mode & 0o777, 0o700)
        self.assertEqual(store.read_bytes(), b"fixture-store")
        cmd[cmd.index("--out") + 1].write_bytes(b"fixture-apk")

    def invoke(self, *args):
        output = io.StringIO()
        with patch("sys.argv", ["android_export.py", *args]), contextlib.redirect_stdout(output), \
                contextlib.redirect_stderr(output):
            try:
                android.main()
            finally:
                self.assertNotIn(self.secret, output.getvalue())
                self.assertNotIn(self.encoded, output.getvalue())
                self.assertFalse(list(self.temp.glob("dungeon-android-*")))

    def test_vault_signs_only_after_verifying_export(self):
        self.invoke("--vault")
        self.run.assert_called_once()
        self.assertEqual(self.verify.call_count, 2)
        self.assertEqual([p.read_bytes() for p in self.repo.rglob("*.apk")], [b"fixture-apk"])

    def test_default_drops_even_valid_variables(self):
        self.invoke()
        self.run.assert_not_called()
        self.assertFalse(self.repo.exists())

    def test_invalid_inputs_never_publish_or_fall_back(self):
        for name, value in [(android.VAULT_ZIP, None), (android.VAULT_PASSWORD, None),
                            (android.VAULT_PASSWORD, "x\ny"), (android.VAULT_PASSWORD, ""),
                            (android.VAULT_ZIP, "!not-base64"), (android.VAULT_ZIP, "YmFk")]:
            with self.subTest(name=name, value=value), patch.dict(os.environ):
                if value is None:
                    del os.environ[name]
                else:
                    os.environ[name] = value
                with self.assertRaises(SystemExit) as exc:
                    self.invoke("--vault")
                self.assertNotIn(self.secret, str(exc.exception))
                self.assertNotIn(self.encoded, str(exc.exception))
        with self.assertRaisesRegex(SystemExit, "without signing files"):
            self.invoke("--vault", __file__, __file__)
        self.run.assert_not_called()
        self.assertFalse(self.repo.exists())

    def test_failed_signer_cleans_material_and_never_publishes(self):
        self.run.side_effect = subprocess.CalledProcessError(1, "apksigner")
        with self.assertRaises(subprocess.CalledProcessError):
            self.invoke("--vault")
        self.assertFalse(self.repo.exists())

    def test_bad_final_apk_never_publishes(self):
        self.verify.side_effect = [None, SystemExit("bad final APK")]
        with self.assertRaisesRegex(SystemExit, "bad final APK"):
            self.invoke("--vault")
        self.assertFalse(self.repo.exists())


if __name__ == "__main__":
    unittest.main()
