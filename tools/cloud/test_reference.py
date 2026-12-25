"""Check reference cache and range validation using only synthetic bytes."""
import hashlib
import io
import os
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch

import reference
import reference_window


DATA = b"hello"
DIGEST = hashlib.sha256(DATA).hexdigest()
CONTENT_RANGE = f"bytes 2-6/{reference.SIZE}"


class ReferenceTests(unittest.TestCase):
    def setUp(self):
        self.open = self.enterContext(patch.object(reference, "urlopen"))
        self.home = Path(self.enterContext(tempfile.TemporaryDirectory()))
        self.target = self.home / "reference" / reference.NAME
        self.enterContext(patch.object(reference, "SHA256", DIGEST))

    def test_offline_cache_miss_and_reuse(self):
        with patch.dict(os.environ, CLOUD_OFFLINE="1"):
            with self.assertRaises(SystemExit):
                reference.install(self.home)
            self.target.parent.mkdir(exist_ok=True)
            self.target.write_bytes(DATA)
            for _ in range(2):
                self.assertEqual(reference.install(self.home), self.target)
        self.open.assert_not_called()

    def test_invalid_cache_is_never_refetched(self):
        self.target.parent.mkdir()
        self.target.write_bytes(b"wrong")
        with self.assertRaises(SystemExit):
            reference.install(self.home)
        self.assertEqual(self.target.read_bytes(), b"wrong")
        self.target.write_bytes(DATA)
        (self.target.parent / "profile").mkdir()
        with self.assertRaises(SystemExit):
            reference.install(self.home)
        self.open.assert_not_called()

    def test_link_to_matching_file_rejected(self):
        other = self.home / "fixture"
        other.write_bytes(DATA)
        self.target.parent.mkdir()
        self.target.symlink_to(other)
        with self.assertRaises(SystemExit):
            reference.install(self.home)
        self.open.assert_not_called()

    def test_failed_build_leaves_no_cache(self):
        with patch.dict(os.environ, CLOUD_OFFLINE="0"), \
                patch.object(reference, "build", lambda path: path.write_bytes(b"invalid")):
            with self.assertRaisesRegex(SystemExit, "SHA-256"):
                reference.install(self.home)
        self.assertEqual(list(self.home.iterdir()), [])
        self.open.assert_not_called()

    def response(self, body=DATA, status=206, header=CONTENT_RANGE, url="https://example.invalid/data"):
        stream = io.BytesIO(body)
        stream.status, stream.url = status, url
        stream.headers = {"Content-Range": header}
        self.open.return_value = stream

    def test_exact_range(self):
        self.response()
        self.assertEqual(reference.fetch(2, 7, DIGEST), DATA)
        self.open.assert_called_once()
        self.assertEqual(self.open.call_args.args[0].get_header("Range"), "bytes=2-6")

    def test_invalid_response_rejected(self):
        for case in (dict(status=200), dict(header=None), dict(header=f"bytes 3-7/{reference.SIZE}"),
                     dict(header="bytes 2-6/8"), dict(url="http://example.invalid/data"),
                     dict(body=DATA[:-1]), dict(body=DATA + b"!"), dict(body=b"wrong")):
            with self.subTest(case=case), self.assertRaises(SystemExit):
                self.response(**case)
                reference.fetch(2, 7, DIGEST)


class ReferenceWindowTests(unittest.TestCase):
    def test_profile_and_credentials_are_isolated(self):
        profile = Path(self.enterContext(tempfile.TemporaryDirectory()))
        with patch.dict(os.environ, SPD_SAVE_DIR="/private", JAVA_TOOL_OPTIONS="private",
                        XAUTHORITY="./cookie", EXTRA_SECRET="private"), \
                patch.object(reference_window.subprocess, "Popen") as launch:
            reference_window.launch(Path("/test.jar"), profile)
        env = launch.call_args.kwargs["env"]
        self.assertEqual(launch.call_args.kwargs["cwd"], profile)
        self.assertEqual(env["HOME"], str(profile))
        self.assertEqual(env["XAUTHORITY"], str(Path.cwd() / "cookie"))
        self.assertTrue({"SPD_SAVE_DIR", "JAVA_TOOL_OPTIONS", "EXTRA_SECRET"}.isdisjoint(env))
        settings, = profile.rglob("settings.xml")
        for key in ("music", "soundfx"):
            self.assertIn(f'<entry key="{key}">false</entry>', settings.read_text())

    def test_blank_or_incomplete_frames_are_not_ready(self):
        for frame in (b"", bytes(960 * 600 * 3), b"\xff" * (960 * 600 * 3)):
            for hero in (False, True):
                self.assertFalse(reference_window.matches(frame, hero))


if __name__ == "__main__":
    unittest.main()
