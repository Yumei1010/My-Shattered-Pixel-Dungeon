"""Install the pinned Linux x64 .NET SDK, Godot editor and requested export templates."""
import argparse
import hashlib
import os
import platform
import shutil
import subprocess
import tarfile
import tempfile
import zipfile
from pathlib import Path

import reference


SDK = "10.0.100"
ENGINE = "Godot_v4.8-stable_mono_linux_x86_64"
EXECUTABLE = "Godot_v4.8-stable_mono_linux.x86_64"
RELEASE = "https://github.com/godotengine/godot/releases/download/4.8-stable"
SDK_ARCHIVE = (
    f"https://builds.dotnet.microsoft.com/dotnet/Sdk/{SDK}/dotnet-sdk-{SDK}-linux-x64.tar.gz",
    "a9631cc6bfad0ef167383ac654b54254bad95a6fb4b6f4309fa78f558055e637",
)
EDITOR_ARCHIVE = (
    f"{RELEASE}/{ENGINE}.zip",
    "f470bda737ca82c46049b8a94886f56242652b3d65e3dae40606a34a53d60324",
)
TEMPLATE_ARCHIVE = (
    f"{RELEASE}/Godot_v4.8-stable_mono_export_templates.tpz",
    "f2c760514f465d963bd50a213e3f13c8eac1dd225cd2ed1985f854e80ff79cfd",
)
TEMPLATE_VERSION = "636c19c9962683a1ca1b48ea2ea0e6820b2579720dba01313b16249382fbc916"
ANDROID = {
    "android_debug.apk": "07bd6bf607d14340b3b2648770f06cb59da0e8c40ee83dc29cd2f06d62db615f",
    "android_release.apk": "9025e2b68476cc44322bfb484f46d1d8138eec0ef39df5da1be2dc94adb34a34",
}
DESKTOP = {
    "linux_release.x86_64": "9619fc3217c6b8158889193cdf6a3aa99c75cb9bac75292425f468921b6944de",
    "windows_release_x86_64.exe": "d5d52e21721b9e49ad3ce770e65fe28b280daebc5b13c8cd29f396d522c0d60b",
    "windows_release_x86_64_console.exe": "28787b4aeb83c644e938baf9bb672c665cf52c84d09f1404395c1f82cda394fb",
}


def verify(path, expected):
    digest = hashlib.sha256()
    with path.open("rb") as source:
        for block in iter(lambda: source.read(1024 * 1024), b""):
            digest.update(block)
    if digest.hexdigest() != expected:
        raise SystemExit(f"SHA-256 mismatch for {path}. Check the file before retrying.")


def archive(home, url, expected):
    target = home / "downloads" / url.rsplit("/", 1)[1]
    if target.exists():
        verify(target, expected)
    else:
        if os.environ.get("CLOUD_OFFLINE") == "1":
            raise SystemExit(f"Missing prepared tool or template: {target.name}")
        target.parent.mkdir(parents=True, exist_ok=True)
        print(f"Downloading {target.name}", flush=True)
        with tempfile.TemporaryDirectory(dir=target.parent) as temp:
            part = Path(temp) / target.name
            subprocess.run(["curl", "-q", "--proto", "=https", "--fail", "--location", "--retry", "3",
                            "--connect-timeout", "30", "--max-time", "1800",
                            "--silent", "--show-error", "--output", str(part), url], check=True)
            verify(part, expected)
            part.replace(target)
    return target


def install_runtime(home):
    dotnet = home / "dotnet"
    if not (dotnet / "dotnet").is_file():
        if not hasattr(tarfile, "data_filter"):
            raise SystemExit("Use Python with tarfile.data_filter support (Python 3.12 or a patched 3.11).")
        with tempfile.TemporaryDirectory(dir=home) as temp:
            staged = Path(temp) / "dotnet"
            with tarfile.open(archive(home, *SDK_ARCHIVE)) as package:
                package.extractall(staged, filter="data")
            staged.rename(dotnet)
    if not os.access(dotnet / "dotnet", os.X_OK) or not (dotnet / "sdk" / SDK / "dotnet.dll").is_file():
        raise SystemExit(f"Missing or incomplete .NET SDK {SDK} in {dotnet}")

    editor = home / "godot" / ENGINE
    if not (editor / EXECUTABLE).is_file():
        package_path = archive(home, *EDITOR_ARCHIVE)
        editor.parent.mkdir(parents=True, exist_ok=True)
        with tempfile.TemporaryDirectory(dir=editor.parent) as temp:
            with zipfile.ZipFile(package_path) as package:
                package.extractall(temp)
            staged = Path(temp) / ENGINE
            (staged / EXECUTABLE).chmod(0o755)
            staged.rename(editor)
    verify(editor / EXECUTABLE, "5970ef01d0da189387ad3ff3106d8024a7861053ce94f68105e78dc7ad33889c")
    if not os.access(editor / EXECUTABLE, os.X_OK) or not (editor / "GodotSharp/Api/Debug/GodotSharp.dll").is_file():
        raise SystemExit(f"Incomplete Godot .NET editor in {editor}")


def install_templates(home, files):
    folder = home / "data/godot/export_templates/4.8.stable.mono"
    files["version.txt"] = TEMPLATE_VERSION
    missing = []
    for name, expected in files.items():
        if (folder / name).exists():
            verify(folder / name, expected)
        else:
            missing.append(name)
    if not missing:
        return
    # 模板全集较大，只解压当前导出目标所用的文件，保留其他平台已有模板。
    package_path = archive(home, *TEMPLATE_ARCHIVE)
    folder.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(package_path) as package, tempfile.TemporaryDirectory(dir=folder) as temp:
        for name in missing:
            staged = Path(temp) / name
            with package.open(f"templates/{name}") as source, staged.open("wb") as target:
                shutil.copyfileobj(source, target)
            verify(staged, files[name])
            if name.startswith("linux_"):
                staged.chmod(0o755)
            staged.replace(folder / name)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("home", type=Path)
    parser.add_argument("--android", action="store_true", help="Install Android debug and release templates")
    parser.add_argument("--desktop", action="store_true", help="Install Linux and Windows x64 release templates")
    parser.add_argument("--reference", action="store_true", help="Cache the silent v4.0.4 desktop reference")
    args = parser.parse_args()
    if platform.system() != "Linux" or platform.machine() != "x86_64":
        parser.error("This installer requires Linux x86_64.")
    home = args.home.expanduser().resolve()
    home.mkdir(parents=True, exist_ok=True)
    install_runtime(home)
    files = {}
    if args.android:
        files.update(ANDROID)
    if args.desktop:
        files.update(DESKTOP)
    if files:
        install_templates(home, files)
    if args.reference:
        reference.install(home)
    print(f"Godot 4.8 .NET and .NET SDK {SDK} ready in {home}")


if __name__ == "__main__":
    main()
