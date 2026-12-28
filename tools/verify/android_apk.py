"""Check a signed Android test build. Run with Android SDK build-tools on PATH."""
import argparse
import configparser
import json
import re
import subprocess
import xml.etree.ElementTree as ET
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PUBLISH = "assets/.godot/mono/publish/arm64/"
GAME = "My-Shattered-Pixel-Dungeon"
TEST_ID = "io.github.yumei1010.dungeon.test"
R11_PREVIEW = (TEST_ID + ".r11", "3", "0.1.0-r11.3")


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
        for assembly in (GAME, "GodotSharp", "GFramework.Core", "GFramework.Godot", "GFramework.Cqrs",
                         "System.Private.CoreLib", "System.Text.Json"):
            required.add(PUBLISH + assembly + ".dll")
        for name in sorted(required):
            require(name in names and package.getinfo(name).file_size > 0, f"Missing {name}")
        deps = json.loads(package.read(PUBLISH + GAME + ".deps.json"))
        runtime = json.loads(package.read(PUBLISH + GAME + ".runtimeconfig.json"))["runtimeOptions"]
        require(runtime["tfm"] == "net10.0", "Expected .NET 10 on Android")
        require(deps["runtimeTarget"]["name"] == ".NETCoreApp,Version=v10.0/android-arm64", "Wrong .NET target")
        project = ET.parse(ROOT / (GAME + ".csproj")).getroot()
        versions = {"GodotSharp": project.attrib["Sdk"].split("/")[1]}
        for ref in project.iter("PackageReference"):
            if ref.attrib["Include"].startswith("GeWuYou.GFramework."):
                versions[ref.attrib["Include"]] = ref.attrib["Version"]
        for dependency, version in versions.items():
            require(f"{dependency}/{version}" in deps["libraries"], f"Expected {dependency} {version}")
        forbidden = ("assets/tests/", "assets/tools/", "assets/artifacts/", "assets/docs/")
        for name in names:
            require(not name.startswith(forbidden) and not name.lower().endswith((".keystore", ".jks", ".pdb", ".p12", ".pfx")),
                    f"Unexpected entry {name}")
        # These files are loaded by path at runtime, outside the scene dependency graph.
        data = sorted(ROOT.glob("resource/localization/*/*.json")) + sorted(ROOT.glob("resource/catalog/*.json"))
        require(data, "No source data found")
        for source in data + [ROOT / "LICENSE", ROOT / "THIRD_PARTY_NOTICES.md", ROOT / "assets/fonts/LICENSE.txt"]:
            name = "assets/" + source.relative_to(ROOT).as_posix()
            require(name in names and package.read(name) == source.read_bytes(), f"Missing or stale {name}")
        require(package.testzip() is None, "APK checksum error")
        print(f"Verified Android .NET payload and {len(data)} data files")


def preset_identity():
    config = configparser.ConfigParser(interpolation=None)
    config.read(ROOT / "export_presets.cfg", encoding="utf-8")
    options = config["preset.0.options"]
    require(json.loads(options["package/unique_name"]) == TEST_ID, "Unexpected test package in export preset")
    return TEST_ID, options["version/code"], json.loads(options["version/name"])


def verify_schemes(report):
    for scheme in ("v2", "v3"):
        results = [line for line in report.splitlines() if line.startswith(f"Verified using {scheme} scheme ")]
        require(len(results) == 1 and results[0].endswith(": true"), f"Missing or invalid {scheme} signature")
    signers = [line for line in report.splitlines() if line.startswith("Number of signers:")]
    require(signers == ["Number of signers: 1"], "Expected one signer")


def verify_manifest(info, identity):
    packages = [line for line in info.splitlines() if line.startswith("package:")]
    require(len(packages) == 1, "Expected one package declaration")
    for key, expected in zip(("name", "versionCode", "versionName"), identity, strict=True):
        values = re.findall(rf"\s{key}='([^']*)'", packages[0])
        require(values == [expected], f"Expected {key}={expected}, got {values}")
    abis = [line for line in info.splitlines() if line.startswith("native-code:")]
    require(abis == ["native-code: 'arm64-v8a'"], "Expected arm64-v8a only")
    for permission in ("INTERNET", "READ_EXTERNAL_STORAGE", "WRITE_EXTERNAL_STORAGE"):
        require(f"android.permission.{permission}" not in info, f"Unexpected permission {permission}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("apk", type=Path)
    parser.add_argument("--standalone-r11", action="store_true", help="Check the isolated R11 preview only")
    args = parser.parse_args()
    apk = args.apk
    identity = R11_PREVIEW if args.standalone_r11 else preset_identity()
    verify_payload(apk)
    report = subprocess.check_output(["apksigner", "verify", "--verbose", apk], encoding="utf-8")
    print(report, end="")
    verify_schemes(report)
    subprocess.run(["zipalign", "-c", "-P", "16", "4", apk], check=True)
    info = subprocess.check_output(["aapt", "dump", "badging", apk], encoding="utf-8")
    verify_manifest(info, identity)
    print("Verified package", *identity)
    print("ANDROID APK PASS")


if __name__ == "__main__":
    main()
