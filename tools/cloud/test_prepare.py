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

    def test_incomplete_offline_tools_do_not_create_editor_or_template_directories(self):
        sdk = self.cache / "dotnet"
        (sdk / "sdk" / runtime.SDK).mkdir(parents=True)
        (sdk / "sdk" / runtime.SDK / "dotnet.dll").touch()
        (sdk / "dotnet").touch(mode=0o700)
        with patch.dict(os.environ, CLOUD_OFFLINE="1"):
            with self.assertRaisesRegex(SystemExit, "Missing prepared"):
                runtime.install_runtime(self.cache)
            with self.assertRaisesRegex(SystemExit, "Missing prepared"):
                runtime.install_templates(self.cache, dict(runtime.DESKTOP))
        self.assertEqual(list(self.cache.iterdir()), [sdk])

    def test_check_uses_writable_scratch_and_preserves_read_only_cache(self):
        scratch = self.base / "scratch"
        scratch.mkdir()
        source = self.cache / "nuget"
        source.mkdir()
        (source / "fixture").write_text("cached")
        self.base.chmod(0o500)
        self.addCleanup(self.base.chmod, 0o700)
        self.cache.chmod(0o500)
        self.addCleanup(self.cache.chmod, 0o700)

        def stage(work, options, cache):
            self.assertEqual(work.parent.parent, scratch)
            self.assertEqual(cache, self.cache)
            prepare.transfer(cache, work / "tools", link=True)
            self.assertTrue((work / "tools/nuget/fixture").samefile(source / "fixture"))
            if "--android" in options:
                raise SystemExit("failed in check")

        with patch.dict(os.environ, CLOUD_HOME=str(self.cache), TMPDIR=str(scratch)), \
                patch.object(subprocess, "check_output", return_value=b""), patch.object(prepare, "run_stage", stage):
            for args in (["--check"], []):
                with self.subTest(args=args), patch("sys.argv", ["prepare.py", *args]):
                    prepare.main()
                    self.assertEqual(list(scratch.iterdir()), [])
            with patch("sys.argv", ["prepare.py", "--check", "--android"]):
                with self.assertRaisesRegex(SystemExit, "failed in check"):
                    prepare.main()
        self.assertEqual(list(scratch.iterdir()), [])
        self.assertEqual(list(self.cache.iterdir()), [source])
        self.assertEqual((source / "fixture").read_text(), "cached")

    def test_scratch_avoids_checkout_cache_and_unusable_tmpdir(self):
        alias = self.base / "alias"
        alias.symlink_to(self.cache, target_is_directory=True)
        for tmp in (prepare.ROOT, self.cache, alias, self.base / "missing"):
            with self.subTest(tmp=tmp), patch.dict(os.environ, TMPDIR=str(tmp)):
                with prepare.verification_directory(self.cache) as folder:
                    self.assertFalse(Path(folder).is_relative_to(self.cache))
                    self.assertFalse(Path(folder).is_relative_to(prepare.ROOT))
                self.assertFalse(Path(folder).exists())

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
            self.assertEqual(work.parent.parent, self.cache.parent)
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

    def test_vault_values_removed_before_git_and_cache_checks(self):
        vault = {"DUNGEON_TEST_SIGNING_ZIP_B64": "fixture", "DUNGEON_TEST_SIGNING_PASSWORD": "fixture"}

        def check(*args, **kwargs):
            self.assertTrue(vault.keys().isdisjoint(os.environ))
            return b""

        with patch.dict(os.environ, vault, CLOUD_HOME=str(self.cache)), \
                patch("sys.argv", ["prepare.py", "--check"]), \
                patch.object(subprocess, "check_output", side_effect=check), patch.object(prepare, "run_stage", check):
            prepare.main()


if __name__ == "__main__":
    unittest.main()
