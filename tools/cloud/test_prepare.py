"""Exercise preparation without connecting to package feeds or touching personal data."""
import hashlib
import os
from pathlib import Path
import subprocess
import tempfile
import unittest
from unittest.mock import patch

import prepare
import reference
import runtime


class PreparationTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.base = Path(tmp.name)
        self.cache = self.base / "cache"
        self.cache.mkdir()

    def test_move_only_tool_directories_and_link_verification_copy(self):
        source = self.base / "install"
        for name in (*prepare.TOOLS, "data/godot/keystores", "data/godot/app_userdata", "cli",
                     "downloads", "config", "cache", "android-stale"):
            (source / name).mkdir(parents=True)
        (source / "jdk17/java").touch()
        (source / "jdk17/javac").symlink_to("java")
        (source / "reference" / reference.NAME).write_bytes(b"fixture")
        prepare.transfer(source, self.cache, link=False)
        with patch.object(reference, "SHA256", hashlib.sha256(b"fixture").hexdigest()):
            prepare.check_cache(self.cache)
        trial = self.base / "trial"
        prepare.transfer(self.cache, trial, link=True)
        for folder in prepare.TOOLS:
            self.assertEqual((trial / folder).resolve(), self.cache / folder)
        self.assertTrue((source / "data/godot/keystores").exists())
        self.assertFalse((trial / "data/godot/app_userdata").exists())
        self.assertFalse((self.cache / "downloads").exists())

    def test_unexpected_cache_files_stop_preparation(self):
        for filename in ("data/godot/app_userdata/save", "cli/state", "nuget/secret.p12",
                         "jdk17/DungeonTest-recovery-abc.txt", "nuget/DungeonTest-signing-abc.zip",
                         "data/godot/export_templates/4.8.stable.mono/test.apk",
                         "data/godot/export_templates/4.8.stable.mono/android_release.apk",
                         "reference/settings.xml", f"reference/{reference.NAME}"):
            with self.subTest(filename=filename), tempfile.TemporaryDirectory() as folder:
                path = Path(folder) / filename
                path.parent.mkdir(parents=True, exist_ok=True)
                path.write_bytes(b"fixture")
                with self.assertRaises(SystemExit):
                    prepare.check_cache(Path(folder))

    def test_cache_link_cannot_escape(self):
        (self.cache / "nuget").mkdir()
        (self.cache / "nuget/ref").symlink_to("../..")
        with self.assertRaisesRegex(SystemExit, "cache link"):
            prepare.check_cache(self.cache)

    def test_missing_tools_never_trigger_a_download_during_check(self):
        with patch.dict(os.environ, CLOUD_OFFLINE="1"), patch.object(runtime.subprocess, "run") as run:
            with self.assertRaisesRegex(SystemExit, "Missing prepared"):
                runtime.archive(self.cache, *runtime.SDK_ARCHIVE)
            run.assert_not_called()

    def test_second_checkout_has_no_remote_sources_or_inherited_sdk(self):
        for folder in ("android-sdk", "jdk17", "nuget"):
            (self.cache / folder).mkdir()
        inherited = dict(JAVA_HOME="unexpected", ANDROID_HOME="unexpected", SPD_SAVE_DIR="unexpected",
                         RestoreSources="unexpected", NUGET_FALLBACK_PACKAGES="unexpected")
        work = self.base / "check"
        with patch.dict(os.environ, inherited), patch.object(subprocess, "run") as run:
            prepare.run_stage(work, ["--android"], self.cache)
        self.assertNotIn("https:", (work / "repo/NuGet.Config").read_text())
        commands = [call.args[0][2] for call in run.call_args_list[1:]]
        self.assertEqual(commands, ["setup", "run", "smoke", "android"])
        for call in run.call_args_list[1:]:
            env = call.kwargs["env"]
            self.assertEqual(env["CLOUD_OFFLINE"], "1")
            self.assertEqual(env["HOME"], str(work))
            self.assertTrue(inherited.keys().isdisjoint(env))

    def test_reference_is_opt_in_and_works_without_android(self):
        for options in ([], ["--reference"], ["--desktop", "--android", "--reference"]):
            with self.subTest(options=options), tempfile.TemporaryDirectory() as folder, \
                    patch.object(subprocess, "run") as run:
                prepare.run_stage(Path(folder), options, self.cache)
                commands = [call.args[0][2:] for call in run.call_args_list[1:]]
                self.assertEqual(commands[0], ["setup", *options])
                self.assertEqual(["reference-smoke"] in commands, "--reference" in options)
                self.assertEqual(["android"] in commands, "--android" in options)

    def test_failed_verification_does_not_install_candidate(self):
        def stage(work, options, cache=None):
            if cache is None:
                (work / "tools/dotnet").mkdir(parents=True)
            else:
                raise SystemExit("expected failure")

        with patch.dict(os.environ, CLOUD_HOME=str(self.cache)), patch("sys.argv", ["prepare.py"]), \
                patch.object(subprocess, "check_output", return_value=b""), patch.object(prepare, "run_stage", stage):
            with self.assertRaisesRegex(SystemExit, "expected failure"):
                prepare.main()
        self.assertEqual(list(self.cache.iterdir()), [])
        self.assertEqual(list(self.base.iterdir()), [self.cache])


if __name__ == "__main__":
    unittest.main()
