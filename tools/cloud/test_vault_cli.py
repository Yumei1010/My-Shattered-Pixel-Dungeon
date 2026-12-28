"""Check the shell wrapper with synthetic vault values and offline tool stand-ins."""
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import unittest


PROBE = """#!/bin/bash
set -eu
tool=${0##*/}
[[ "$*" != *Zml4dHVyZQ==* && "$*" != *fixture-pass* ]] || exit 43
if [[ $tool == python3 && "$*" == "-I -B tools/cloud/android_export.py --vault" ]]; then
    [[ $DUNGEON_TEST_SIGNING_ZIP_B64 == Zml4dHVyZQ== && $DUNGEON_TEST_SIGNING_PASSWORD == fixture-pass ]]
    tool=vault
elif [[ -v DUNGEON_TEST_SIGNING_ZIP_B64 || -v DUNGEON_TEST_SIGNING_PASSWORD ]]; then
    echo "unexpected credentials in $tool" >> "$CLOUD_HOME/calls"
fi
case "$tool" in
    dirname|realpath) exec "/usr/bin/$tool" "$@" ;;
    Godot*) echo 'Godot Engine v4.8.stable.mono.official'; tool=import ;;
esac
echo "$tool" >> "$CLOUD_HOME/calls"
"""


class VaultCliTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.script = Path(tmp.name) / "repo/tools/cloud/dev.sh"
        self.script.parent.mkdir(parents=True)
        shutil.copyfile(Path(__file__).with_name("dev.sh"), self.script)
        self.cache = Path(tmp.name) / "tools"
        template = self.cache / "data/godot/export_templates/4.8.stable.mono/android_release.apk"
        template.parent.mkdir(parents=True)
        template.write_bytes(b"fixture")
        godot = self.cache / "godot/Godot_v4.8-stable_mono_linux_x86_64/Godot_v4.8-stable_mono_linux.x86_64"
        for path in [godot, self.script.with_name("android_sdk.sh"),
                     *(self.cache / "dotnet" / name for name in ("dotnet", "python3", "dirname", "realpath"))]:
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_text(PROBE)
            path.chmod(0o700)

    def check_calls(self, args, calls):
        env = dict(HOME=str(self.cache.parent), CLOUD_HOME=str(self.cache),
                   PATH=f"{self.cache}/dotnet:{os.defpath}",
                   DUNGEON_TEST_SIGNING_ZIP_B64="Zml4dHVyZQ==", DUNGEON_TEST_SIGNING_PASSWORD="fixture-pass")
        run = subprocess.run(["bash", "-x", self.script, *args], env=env, capture_output=True, text=True, timeout=15)
        self.assertEqual(run.returncode, 0, run.stderr)
        for name in ("DUNGEON_TEST_SIGNING_ZIP_B64", "DUNGEON_TEST_SIGNING_PASSWORD"):
            self.assertNotIn(env[name], run.stdout + run.stderr)
        self.assertEqual((self.cache / "calls").read_text().splitlines(), calls)

    def test_run_strips_both_values(self):
        self.check_calls(["run", "dotnet"], ["dotnet"])

    def test_disposable_export_strips_both_values(self):
        self.check_calls(["android"], ["android_sdk.sh", "dotnet", "import", "python3"])

    def test_only_explicit_export_receives_both_values(self):
        self.check_calls(["android", "--vault"], ["android_sdk.sh", "dotnet", "import", "vault"])
