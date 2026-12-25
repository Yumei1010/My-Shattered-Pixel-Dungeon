"""Prepare the pinned, silent desktop reference for private visual checks."""
import hashlib
import io
import os
from pathlib import Path
import tempfile
from urllib.request import Request, urlopen
import zipfile

URL = ("https://github.com/00-Evan/shattered-pixel-dungeon/releases/download/"
       "v4.0.4/ShatteredPD-v4.0.4-Java.jar")
SIZE = 54851727
# 仅适用于 v4.0.4。两个半开区间之间是全部音乐、音效的本地记录及数据。
PARTS = (
    (0, 7421110, "dbf116b28bcb5c9cc2c04bf88917a0de38c9c4f3e5bf75aed2ea5464fa4749ee"),
    (26113739, SIZE, "d25c537a2a328ea6ebe6ad5e5cc5e2a13e22db796b184b6fa547beb8b461291c"),
)
NAME = "ShatteredPD-4.0.4-visual.jar"
SHA256 = "76932ae81dfd9b3382425675948d1358f72a1b3e82d193143720d06cd566d9bc"


def fetch(start, stop, expected):
    interval = f"bytes={start}-{stop - 1}"
    request = Request(URL, headers={"Range": interval, "Accept-Encoding": "identity"})
    with urlopen(request, timeout=90) as response:
        if (response.status != 206 or not response.url.startswith("https://")
                or response.headers.get("Content-Range") != f"bytes {start}-{stop - 1}/{SIZE}"):
            raise SystemExit("Expected an HTTPS partial response for the pinned release.")
        data = response.read(stop - start + 1)
    if len(data) != stop - start or hashlib.sha256(data).hexdigest() != expected:
        raise SystemExit(f"Reference size or SHA-256 mismatch for {interval}.")
    return data


def build(target):
    # 保持 ZIP 索引偏移，空洞里的记录永远不读取。固定时间和存储方式以便跨机器校验。
    buffer = io.BytesIO()
    for start, stop, digest in PARTS:
        buffer.seek(start)
        buffer.write(fetch(start, stop, digest))
    with zipfile.ZipFile(buffer) as source, zipfile.ZipFile(target, "x") as output:
        for item in source.infolist():
            excluded = item.filename.startswith(("music/", "sounds/"))
            if excluded != (PARTS[0][1] <= item.header_offset < PARTS[1][0]):
                raise SystemExit("Unexpected audio layout in reference release.")
            if not excluded:
                output.writestr(zipfile.ZipInfo(item.filename), source.read(item))


def verify(folder):
    jar = folder / NAME
    if jar.is_symlink() or not jar.is_file() or list(folder.iterdir()) != [jar]:
        raise SystemExit(f"Expected only {NAME} in {folder}. Run setup --reference with a clean cache.")
    with jar.open("rb") as stream:
        if hashlib.file_digest(stream, "sha256").hexdigest() != SHA256:
            raise SystemExit(f"SHA-256 mismatch for {jar}.")
    return jar


def install(home):
    folder = home / "reference"
    if folder.exists() or folder.is_symlink():
        return verify(folder)
    if os.environ.get("CLOUD_OFFLINE") == "1":
        raise SystemExit("Missing prepared reference. Prepare a new cache with --reference.")
    print("Preparing Shattered Pixel Dungeon 4.0.4 visual reference", flush=True)
    with tempfile.TemporaryDirectory(dir=home) as temp:
        staged = Path(temp) / "reference"
        staged.mkdir()
        build(staged / NAME)
        verify(staged)
        staged.rename(folder)
    return folder / NAME
