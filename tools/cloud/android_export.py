"""Export with a throwaway identity. Only apksigner receives the optional test identity."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import secrets
import shutil
import subprocess
import sys
import tempfile
import zipfile


ROOT = Path(__file__).resolve().parents[2]
# test.1 和 test.2 已安装的证书。指纹是公开信息，任何其他签名均不可作为升级包交付。
CERTIFICATE = "87ee073917cf1b53623f8475cd03cd45dd0cfc6e4e9d2b97652554cc5c82cc47"


def export(work, apk):
    config = work / "config/godot"
    config.mkdir(parents=True)
    settings = ['[gd_resource type="EditorSettings" format=3]', '', '[resource]']
    for option, name in (("java_sdk_path", "JAVA_HOME"), ("android_sdk_path", "ANDROID_HOME")):
        settings.append(f'export/android/{option} = {json.dumps(os.environ[name], ensure_ascii=False)}')
    (config / "editor_settings-4.8.tres").write_text("\n".join(settings) + "\n", encoding="utf-8")

    # 引擎、MSBuild 和项目插件只接触一次性签名。临时目录在项目外，避免误入资源包。
    env = dict(os.environ, DOTNET_PROCESSOR_COUNT="1", XDG_CONFIG_HOME=str(config.parent),
               GODOT_ANDROID_KEYSTORE_RELEASE_PATH=str(work / "disposable.p12"),
               GODOT_ANDROID_KEYSTORE_RELEASE_USER="disposable",
               GODOT_ANDROID_KEYSTORE_RELEASE_PASSWORD=secrets.token_hex(32))
    subprocess.run(["keytool", "-genkeypair", "-alias", "disposable", "-keystore", work / "disposable.p12",
                    "-storetype", "PKCS12", "-storepass:env", "GODOT_ANDROID_KEYSTORE_RELEASE_PASSWORD",
                    "-keyalg", "RSA", "-keysize", "2048", "-validity", "2", "-dname", "CN=Export check"],
                   env=env, check=True)
    log = ROOT / "artifacts/cloud/android-export.log"
    log.parent.mkdir(parents=True, exist_ok=True)
    with log.open("w", encoding="utf-8") as stream:
        result = subprocess.run([env["GODOT"], "--headless", "--path", ROOT, "--export-release",
                                 "Android ARM64", apk], env=env, stdout=stream, stderr=subprocess.STDOUT,
                                timeout=600)
    if result.returncode or not apk.is_file() or any(
        line.startswith("ERROR:") or "SCRIPT ERROR:" in line for line in log.read_text(errors="replace").splitlines()
    ):
        raise SystemExit(f"Android export failed. See {log}")


def verify(apk):
    subprocess.run([sys.executable, ROOT / "tools/verify/android_apk.py", apk], check=True)


def temporary_parent(home):
    # 即使进程被强制终止，也不要在仓库或可复用工具目录中留下解包的签名。
    for candidate in (Path(tempfile.gettempdir()), Path("/tmp")):
        parent = candidate.resolve()
        if not parent.is_relative_to(home) and not parent.is_relative_to(ROOT):
            return parent
    raise SystemExit("Choose a temporary directory outside the checkout and CLOUD_HOME.")


def sign(work, apk, backup, password):
    store = work / "key.p12"
    with zipfile.ZipFile(backup) as archive:
        entry = archive.getinfo("DungeonTest.p12")
        if entry.file_size > 64 * 1024 or archive.namelist().count(entry.filename) != 1:
            raise SystemExit("Invalid signing backup.")
        store.write_bytes(archive.read(entry))
    signed = work / "signed.apk"
    subprocess.run(["apksigner", "sign", "--ks", store, "--ks-type", "PKCS12",
                    "--ks-key-alias", "dungeon-test", "--ks-pass", f"file:{password}",
                    "--out", signed, apk], check=True)
    details = subprocess.check_output(["apksigner", "verify", "--print-certs", signed], text=True)
    fingerprints = [line.split(": ")[-1] for line in details.splitlines() if "certificate SHA-256 digest:" in line]
    if fingerprints != [CERTIFICATE]:
        raise SystemExit("Unexpected Android signing certificate. No APK published.")
    verify(signed)
    with signed.open("rb") as stream:
        digest = hashlib.file_digest(stream, "sha256").hexdigest()
    output = ROOT / "build/android" / f"DungeonTest-arm64-{digest[:12]}.apk"
    output.parent.mkdir(parents=True, exist_ok=True)
    # 仅复制已验签的 APK。所有密钥文件和临时签名包随工作目录清理。
    with signed.open("rb") as source, output.open("xb") as target:
        shutil.copyfileobj(source, target)
    print(f"Verified Android test signing identity. APK: {output}\nSHA-256: {digest}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("files", nargs="*", type=Path)
    files = [p.resolve(strict=True) for p in parser.parse_args().files]
    home = Path(os.environ["CLOUD_HOME"]).resolve()
    if len(files) not in (0, 2) or any(
        p.is_relative_to(ROOT) or p.is_relative_to(home) or not p.is_file() for p in files
    ):
        parser.error("Keep both private signing files outside the repository and CLOUD_HOME.")
    with tempfile.TemporaryDirectory(dir=temporary_parent(home), prefix="dungeon-android-") as directory:
        work = Path(directory)
        apk = work / "export.apk"
        export(work, apk)
        verify(apk)
        if files:
            sign(work, apk, *files)
        else:
            print("Export check passed. Disposable APK discarded.")


if __name__ == "__main__":
    main()
