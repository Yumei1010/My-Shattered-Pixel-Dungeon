"""Run the smoke wrapper with disposable stand-ins for dotnet and Godot."""
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import unittest


class SmokeTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name)
        self.script = self.root / "repo/tools/cloud/dev.sh"
        self.script.parent.mkdir(parents=True)
        shutil.copyfile(Path(__file__).with_name("dev.sh"), self.script)
        self.cache = self.root / "tools"
        dotnet = self.cache / "dotnet/dotnet"
        dotnet.parent.mkdir(parents=True)
        dotnet.symlink_to("/bin/true")
        godot = self.cache / "godot/Godot_v4.8-stable_mono_linux_x86_64/Godot_v4.8-stable_mono_linux.x86_64"
        godot.parent.mkdir(parents=True)
        godot.write_text("""#!/bin/bash
echo 'Godot Engine v4.8.stable.mono.official'
case "$*" in
    *--import*) exit 0 ;;
    *application_cqrs_smoke.gd*) echo 'SMOKE PASS: startup' ;;
    *desktop_ui_smoke.gd*) echo 'DESKTOP UI SMOKE PASS: resume' ;;
    *android_touch_smoke.gd*) echo "$OUTPUT"; exit "$STATUS" ;;
    *dungeon_view_session_smoke.gd*) echo 'DUNGEON VIEW SESSION SMOKE PASS: session' ;;
    *asset_preview_smoke.gd*) echo 'ASSET PREVIEW SMOKE PASS: catalog' ;;
    *title_background_preview_smoke.gd*) echo 'TITLE BACKGROUND PREVIEW SMOKE PASS' ;;
    *menu_layers_smoke.gd*) echo 'MENU LAYERS SMOKE PASS' ;;
    *) exit 2 ;;
esac
""")
        godot.chmod(0o700)

    def smoke(self, output, status=0):
        env = dict(os.environ, CLOUD_HOME=str(self.cache), OUTPUT=output, STATUS=str(status))
        return subprocess.run(["bash", self.script, "smoke"], env=env, capture_output=True,
                              text=True, timeout=15)

    def test_one_marker_and_ordinary_warnings(self):
        run = self.smoke("WARNING: unrelated\nPASS android touch: resume")
        self.assertEqual(run.returncode, 0, run.stderr)
        self.assertEqual(run.stdout.count("_smoke OK"), 7)

    def test_reject_partial_or_failed_run_even_after_pass(self):
        marker = "PASS android touch: resume"
        for output, status in [
            ("", 0), ("expected " + marker, 0), ("PASS android touch:bad", 0),
            (marker + "\n" + marker, 0), (marker, 134),
            ("SCRIPT ERROR: invalid\n" + marker, 0),
            ("System.InvalidOperationException: Handle is not initialized.\n" + marker, 0),
            (marker + "\nWARNING: Leaked unsafe reference to object", 0),
            (marker + "\nWARNING: ObjectDB instances leaked at exit", 0),
            (marker + "\nWARNING: 1 RID allocations of type Texture were leaked", 0),
            (marker + "\nWARNING: 2 resources still in use at exit", 0),
            (marker + "\nSystem.ObjectDisposedException: fixture", 0),
            (marker + "\nERROR: shutdown", 0),
            (marker + "\nFATAL: Condition \"!rc_owner\" is true.", 0),
            (marker + "\nUnhandled exception. System.Exception", 0),
        ]:
            with self.subTest(output=output, status=status):
                run = self.smoke(output, status)
                self.assertNotEqual(run.returncode, 0)
                self.assertIn("android_touch_smoke.log", run.stderr)
                self.assertNotIn("android_touch_smoke OK", run.stdout)
