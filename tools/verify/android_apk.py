"""Check a signed Android test build. Run with Android SDK build-tools on PATH."""
import argparse
import json
import subprocess
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PUBLISH = "assets/.godot/mono/publish/arm64/"
GAME = "My-Shattered-Pixel-Dungeon"


def require(ok, message):
    if not ok:
        raise SystemExit(message)


def verify_payload(apk):
    # Godot may finish signing even when the .NET publish step has failed.
    with zipfile.ZipFile(apk) as package:
        names = set(package.namelist())
        required = {
            "assets/project.binary",
            "assets/scenes/ui/spd/title_page.tscn.remap",
            "lib/arm64-v8a/libgodot_android.so",
            "lib/arm64-v8a/libmonosgen-2.0.so",
            PUBLISH + GAME + ".deps.json",
            PUBLISH + GAME + ".runtimeconfig.json",
        }
        for assembly in (GAME, "GodotSharp", "GFramework.Core", "GFramework.Godot",
                         "System.Private.CoreLib", "System.Text.Json"):
            required.add(PUBLISH + assembly + ".dll")
        for name in sorted(required):
            require(name in names and package.getinfo(name).file_size > 0, f"Missing {name}")
        deps = json.loads(package.read(PUBLISH + GAME + ".deps.json"))
        require(deps["runtimeTarget"]["name"].endswith("/android-arm64"), "Wrong .NET target")
        forbidden = ("assets/tests/", "assets/tools/", "assets/artifacts/", "assets/docs/")
        for name in names:
            require(not name.startswith(forbidden) and not name.endswith((".keystore", ".jks", ".pdb")),
                    f"Unexpected entry {name}")
        # These files are loaded by path at runtime, outside the scene dependency graph.
        data = sorted(ROOT.glob("resource/localization/*/*.json")) + sorted(ROOT.glob("resource/catalog/*.json"))
        require(data, "No source data found")
        for source in data + [ROOT / "LICENSE", ROOT / "THIRD_PARTY_NOTICES.md", ROOT / "assets/fonts/LICENSE.txt"]:
            name = "assets/" + source.relative_to(ROOT).as_posix()
            require(name in names and package.read(name) == source.read_bytes(), f"Missing or stale {name}")
        require(package.testzip() is None, "APK checksum error")
        print(f"Verified Android .NET payload and {len(data)} data files")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("apk", type=Path)
    apk = parser.parse_args().apk
    verify_payload(apk)
    subprocess.run(["apksigner", "verify", "--verbose", apk], check=True)
    subprocess.run(["zipalign", "-c", "-P", "16", "4", apk], check=True)
    info = subprocess.check_output(["aapt", "dump", "badging", apk], encoding="utf-8")
    require("package: name='io.github.yumei1010.dungeon.test'" in info, "Unexpected package name")
    require("native-code: 'arm64-v8a'" in info.splitlines(), "Expected arm64-v8a only")
    for permission in ("INTERNET", "READ_EXTERNAL_STORAGE", "WRITE_EXTERNAL_STORAGE"):
        require(f"android.permission.{permission}" not in info, f"Unexpected permission {permission}")
    print("ANDROID APK PASS")


if __name__ == "__main__":
    main()
