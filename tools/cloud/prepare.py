"""Prepare a clean dependency cache, then exercise it from a second, temporary checkout."""
import argparse
import os
from pathlib import Path
import subprocess
import tempfile

import reference
import runtime

ROOT = Path(__file__).resolve().parents[2]
# 只保留工具及还原依赖。Godot 的 keystores、app_userdata 与模板同级。
TOOLS = ("dotnet", "godot", "nuget", "data/godot/export_templates", "jdk17", "android-sdk", "reference")
TEMPLATES = {**runtime.ANDROID, **runtime.DESKTOP, "version.txt": runtime.TEMPLATE_VERSION}


def check_cache(home):
    templates = home / "data/godot/export_templates"
    for parent, allowed in (("", {p.split("/")[0] for p in TOOLS}), ("data", {"godot"}),
                            ("data/godot", {"export_templates"}), ("data/godot/export_templates", {"4.8.stable.mono"})):
        directory = home / parent
        if directory.exists():
            for item in directory.iterdir():
                if item.name not in allowed or item.is_symlink() or not item.is_dir():
                    raise SystemExit(f"Unexpected cache entry: {item}. Choose a clean CLOUD_HOME.")
    if (home / "reference").exists():
        reference.verify(home / "reference")
    for item in home.rglob("*"):
        if item.is_symlink() and (item.readlink().is_absolute() or not item.resolve(strict=True).is_relative_to(home)):
            raise SystemExit(f"Non-portable cache link: {item}")
        if item.parent == templates / "4.8.stable.mono":
            if item.is_symlink() or not item.is_file() or item.name not in TEMPLATES:
                raise SystemExit(f"Unexpected template: {item}")
            runtime.verify(item, TEMPLATES[item.name])
        elif (item.suffix.lower() in {".keystore", ".p12", ".pfx", ".jks", ".apk", ".idsig"}
              or item.name.lower().startswith(("dungeontest-signing-", "dungeontest-recovery-"))):
            raise SystemExit(f"Unexpected signing file or package: {item}")


def transfer(source, dest, *, link):
    for name in TOOLS:
        src, dst = source / name, dest / name
        if src.is_dir():
            dst.parent.mkdir(parents=True, exist_ok=True)
            if link:
                dst.symlink_to(src, target_is_directory=True)
            else:
                src.rename(dst)


def verification_directory(home):
    # 复验只读已有缓存。先排除仓库和缓存，避免 tempfile 在其中试写探测文件。
    for location in (os.environ.get("TMPDIR"), "/tmp", "/var/tmp", ROOT.parent):
        if not location:
            continue
        parent = Path(location).resolve()
        if parent.is_relative_to(ROOT) or parent.is_relative_to(home):
            continue
        try:
            return tempfile.TemporaryDirectory(dir=parent, prefix=".dungeon-prepare-")
        except OSError:
            continue
    raise SystemExit("Set TMPDIR to a writable directory outside the checkout and CLOUD_HOME.")


def run_stage(work, options, cache=None):
    repo, tools = work / "repo", work / "tools"
    repo.mkdir(parents=True)
    subprocess.run(["git", "checkout-index", "--all", f"--prefix={repo}/"], cwd=ROOT, check=True)
    env = dict(os.environ, HOME=str(work), CLOUD_HOME=str(tools), NUGET_HTTP_CACHE_PATH=str(work / "http"),
               TMPDIR=str(work), PYTHONDONTWRITEBYTECODE="1")
    for key in ("SPD_SAVE_DIR", "CLOUD_OFFLINE", "GIT_DIR", "GIT_WORK_TREE", "RestoreSources",
                "RestoreAdditionalProjectSources", "RestoreFallbackFolders", "NUGET_FALLBACK_PACKAGES"):
        env.pop(key, None)
    if cache is not None:
        # 没有下载目录、编译产物和 HTTP 缓存，NuGet 只从预热包还原。
        transfer(cache, tools, link=True)
        env["CLOUD_OFFLINE"] = "1"
        env.pop("ANDROID_SDK_LICENSE_ACCEPTED", None)
        if "--android" in options or "--reference" in options:
            for name, folder in (("JAVA_HOME", "jdk17"), ("ANDROID_HOME", "android-sdk")):
                if name == "ANDROID_HOME" and "--android" not in options:
                    continue
                if (cache / folder).is_dir():
                    env.pop(name, None)
                elif env.get(name):
                    print(f"External dependency: retain {name} in the environment.", flush=True)
        (repo / "NuGet.Config").write_text(
            "<configuration><packageSources><clear /></packageSources></configuration>\n", encoding="utf-8")

    def dev(*args):
        subprocess.run(["bash", "tools/cloud/dev.sh", *args], cwd=repo, env=env, check=True)

    dev("setup", *options)
    if cache is not None:
        dev("run", "dotnet", "build", "tests/random_kernel_compile/RandomKernelCompile.csproj", "--no-restore")
        dev("smoke")
        if "--reference" in options:
            dev("reference-smoke")
        if "--android" in options:
            dev("android")


def main():
    # 环境准备和离线验收只使用一次性证书，Git 也无需继承签名凭据。
    for name in ("DUNGEON_TEST_SIGNING_ZIP_B64", "DUNGEON_TEST_SIGNING_PASSWORD"):
        os.environ.pop(name, None)
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--desktop", action="store_true")
    parser.add_argument("--android", action="store_true")
    parser.add_argument("--reference", action="store_true", help="Include the desktop visual reference and X11 check")
    parser.add_argument("--check", action="store_true", help="Only verify an existing prepared cache")
    args = parser.parse_args()
    options = [f"--{name}" for name in ("desktop", "android", "reference") if getattr(args, name)]
    os.umask(0o077)
    home = Path(os.environ.get("CLOUD_HOME") or Path.home() / ".local/share/dungeon-dev").resolve()
    if home.is_relative_to(ROOT) or ROOT.is_relative_to(home):
        parser.error("Set CLOUD_HOME outside the checkout, in its own directory.")
    if subprocess.check_output(["git", "status", "--porcelain", "--ignored"], cwd=ROOT):
        parser.error("Use a clean checkout without local files, ignored artifacts or pending changes.")
    if args.check and not home.is_dir():
        parser.error("No prepared cache. Run without --check first.")
    install = not args.check and (not home.exists() or not any(home.iterdir()))
    if install:
        # 首次安装保持同盘，复验成功后才能原子移入缓存。
        home.parent.mkdir(mode=0o700, parents=True, exist_ok=True)
        directory = tempfile.TemporaryDirectory(dir=home.parent, prefix=".dungeon-prepare-")
    else:
        directory = verification_directory(home)
    with directory as temp:
        work = Path(temp)
        candidate = home
        if install:
            run_stage(work / "install", options)
            candidate = work / "candidate"
            transfer(work / "install/tools", candidate, link=False)
        check_cache(candidate)
        run_stage(work / "check", options, candidate)
        check_cache(candidate)
        if candidate != home:
            candidate.rename(home)
    print(f"Clean cache verified at {home}. Review the environment before publishing.")


if __name__ == "__main__":
    main()
