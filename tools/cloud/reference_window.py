"""Launch a private desktop profile or verify the two opening screens under X11."""
import argparse
import os
from pathlib import Path
import signal
import struct
import subprocess
import tempfile
import time

import reference


SETTINGS = """<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE properties SYSTEM "http://java.sun.com/dtd/properties.dtd">
<properties>
<entry key="system_font">true</entry>
<entry key="scale">2</entry>
<entry key="language">zh</entry>
<entry key="fullscreen">false</entry>
<entry key="window_width">960</entry>
<entry key="window_height">600</entry>
<entry key="music">false</entry>
<entry key="soundfx">false</entry>
</properties>
"""


def launch(jar, home):
    settings = home / ".local/share/.shatteredpixel/shattered-pixel-dungeon/settings.xml"
    settings.parent.mkdir(parents=True)
    settings.write_text(SETTINGS, encoding="utf-8")
    # 只传显示和运行库所需变量。存档、首选项、临时解压与原生库缓存随进程清理。
    env = {key: os.environ[key] for key in ("DISPLAY", "PATH", "LD_LIBRARY_PATH") if key in os.environ}
    env["XAUTHORITY"] = str(Path(os.environ.get("XAUTHORITY") or Path.home() / ".Xauthority").absolute())
    env.update(HOME=str(home), XDG_DATA_HOME=str(home / ".local/share"), XDG_CONFIG_HOME=str(home / ".config"),
               XDG_CACHE_HOME=str(home / ".cache"), XDG_RUNTIME_DIR=str(home), TMPDIR=str(home),
               LANG="C.UTF-8", LIBGL_ALWAYS_SOFTWARE="1", LP_NUM_THREADS="2", ALSOFT_DRIVERS="none")
    return subprocess.Popen(["java", "-Xmx512m", "-Duser.language=zh", "-Duser.country=CN",
                             f"-Duser.home={home}", f"-Djava.io.tmpdir={home}", "-jar", str(jar)],
                            env=env, cwd=home)


def matches(frame, hero):
    # 窗口为 960 × 600，避开动态背景。检查标题与按钮，或选角黄字与右侧灰色面板。
    if len(frame) != 960 * 600 * 3:
        return False

    def region(x, y, width, height):
        for row in range(y, y + height):
            offset = 3 * (960 * row + x)
            yield from struct.iter_unpack("BBB", frame[offset:offset + 3 * width])

    if hero:
        return (sum(r > 175 and g > 175 and b < 80 for r, g, b in region(25, 5, 270, 50)) > 90
                and sum(38 <= min(rgb) <= max(rgb) <= 55 for rgb in region(600, 300, 40, 40)) > 1500)
    return (sum(min(rgb) > 180 for rgb in region(410, 395, 140, 29)) > 100
            and sum(g > 90 and 0 <= g - r < 28 and g - b > 18
                    for r, g, b in region(320, 80, 320, 100)) > 3000)


def smoke(process):
    window = None
    for hero in (False, True):
        label = "hero selection" if hero else "welcome"
        consecutive = 0
        deadline = time.monotonic() + 30
        while time.monotonic() < deadline:
            time.sleep(0.3)
            if process.poll() is not None:
                raise SystemExit(f"Reference exited before {label}.")
            if window is None:
                found = subprocess.run(["xdotool", "search", "--onlyvisible", "--all", "--pid", str(process.pid),
                                        "--name", "^Shattered Pixel Dungeon$"], stdout=subprocess.PIPE,
                                       text=True, timeout=5).stdout.splitlines()
                if len(found) != 1:
                    continue
                window = found[0]
                subprocess.run(["xdotool", "windowsize", window, "960", "600"], check=True, timeout=5)
                continue
            frame = subprocess.check_output(["import", "-depth", "8", "-silent", "-window", window, "rgb:-"],
                                            timeout=5)
            consecutive = consecutive + 1 if matches(frame, hero) else 0
            if consecutive >= 2:
                print(f"Reference 4.0.4: {label} OK (960x600)", flush=True)
                break
        else:
            raise SystemExit(f"Timed out waiting for reference {label}.")
        if not hero:
            subprocess.run(["xdotool", "mousemove", "--window", window, "480", "410",
                            "click", "--window", window, "1"],
                           check=True, timeout=5)


def on_terminate(signum, frame):
    raise SystemExit(128 + signum)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--smoke", action="store_true")
    args = parser.parse_args()
    if args.smoke and os.environ.get("REFERENCE_TEST_DISPLAY") != os.environ["DISPLAY"]:
        parser.error("Use dev.sh reference-smoke with a dedicated test display.")
    signal.signal(signal.SIGTERM, on_terminate)
    jar = reference.verify(Path(os.environ["CLOUD_HOME"]) / "reference")
    with tempfile.TemporaryDirectory(prefix="dungeon-visual-") as temp:
        process = launch(jar, Path(temp))
        try:
            if args.smoke:
                smoke(process)
            else:
                raise SystemExit(process.wait())
        finally:
            if process.poll() is None:
                process.terminate()
                try:
                    process.wait(timeout=5)
                except subprocess.TimeoutExpired:
                    process.kill()
                    process.wait()


if __name__ == "__main__":
    main()
