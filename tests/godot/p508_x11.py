"""Replay native input on a private X server, using stock saves and optional live build 937."""
import argparse
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile
from time import monotonic, sleep

from PIL import Image, ImageChops, ImageGrab
import numpy as np

from p508_actions import perform
from p508_desktop import SCENARIOS, check_pair

PROJECT = Path(__file__).resolve().parents[2]
PROFILE = Path(".local/share/.shatteredpixel/shattered-pixel-dungeon")
MENU = (368, 309, 589, 335)
TITLE = (263, 301, 441, 322)


class Desktop:
    def __init__(self, process, folder, controls, save):
        self.process = process
        self.folder = folder
        self.java = folder.name == "java"
        self.save = save
        self.controls = controls
        title = "^Shattered Pixel Dungeon$" if self.java else "^My.*Dungeon"
        self.window = self.find_window(title)
        if not self.window.isdigit():
            raise RuntimeError("Expected a single game window")
        self.xd("windowactivate", "--sync", self.window)
        sleep(.2)
        info = subprocess.check_output(["xwininfo", "-id", self.window], text=True, timeout=5)
        if "Width: 960" not in info or "Height: 600" not in info:
            raise RuntimeError("Expected a 960x600 window")
        x, y = map(int, re.findall(r"Absolute upper-left [XY]: +(-?\d+)", info))
        self.bounds = (x, y, x + 960, y + 600)

    def xd(self, *args, timeout=5):
        if self.process.poll() is not None:
            raise RuntimeError("Game closed before command " + str(args))
        return subprocess.check_output(["xdotool", *map(str, args)], timeout=timeout, text=True).strip()

    def find_window(self, title):
        # A transient X window can disappear between XQueryTree and XGetWindowAttributes.
        # Only repeat this read before playing any input.
        end = monotonic() + 35
        while self.process.poll() is None and monotonic() < end:
            result = subprocess.run(["xdotool", "search", "--onlyvisible", "--name", title],
                                    text=True, capture_output=True, timeout=5)
            if result.returncode == 0:
                return result.stdout.strip()
            if result.returncode != 1 or (result.stderr and "BadWindow" not in result.stderr):
                raise RuntimeError("X window search failed: " + result.stderr)
            sleep(.12)
        raise RuntimeError("No visible game window for " + title)

    def move(self, x, y):
        self.xd("mousemove", "--window", self.window, x, y)

    def frame(self):
        return ImageGrab.grab(bbox=self.bounds, xdisplay=os.environ["DISPLAY"]).convert("RGB")

    def capture(self, tag):
        shot = self.frame()
        # The first projectile can take longer to draw on software GL. Wait for the cancel button
        # before recording, without sending any extra input or assuming which target is marked.
        if tag.endswith("-aim") or tag == "6-frost":
            until = monotonic() + 3
            while monotonic() < until:
                r, g, b = np.asarray(shot)[492:514, 529:551].transpose(2, 0, 1)
                if ((r > 128) & (g < 80) & (b < 80)).sum() > 160:
                    break
                sleep(.08)
                shot = self.frame()
            else:
                shot.save(self.folder / (tag + ".png"))
                raise RuntimeError("Aiming prompt not visible at " + tag)
        shot.save(self.folder / (tag + ".png"))

    def save_payment(self):
        shutil.copyfile(self.save / "slot_1.json", self.folder.parent / "paid.json")

    def wait_for(self, tag, rect, limit=12):
        with Image.open(self.controls / (tag + "-" + self.folder.name + ".png")) as image:
            reference = image.convert("RGB").crop(rect)
        until = monotonic() + limit
        while monotonic() < until:
            diff = ImageChops.difference(self.frame().crop(rect), reference)
            if (np.asarray(diff).max(axis=2) > 45).mean() <= .22:
                return True
            sleep(.12)
        return False

    def steps(self, script):
        for command in script.split():
            if command.startswith("@"):
                sleep(.45)
                self.capture(command[1:])
            elif command.startswith("~"):
                sleep(float(command[1:]))
            elif command.startswith("h,"):
                self.move(*command.split(",")[1:])
                self.xd("mousedown", 1)
                sleep(.76)
                self.xd("mouseup", 1)
            elif command.startswith(("d,", "u,")):
                self.xd("keydown" if command.startswith("d,") else "keyup", command[2:])
            elif command.startswith("t,"):
                self.xd("type", "--delay", 60, command[2:])
            elif "," in command:
                x, y, *button = command.split(",")
                self.xd("mousemove", "--window", self.window, x, y, "click", button[0] if button else "1")
            else:
                self.xd("key", command)

    def play(self, case):
        for tag, rect, click in (("00-title", TITLE, "360,311"), ("01-list", (360, 246, 592, 282), "470,268"),
                                 ("02-info", (365, 398, 468, 423), "417,410")):
            if not self.wait_for(tag, rect):
                raise RuntimeError("Cannot locate " + tag)
            self.steps("~.16 " + click + " ~.32")
        if not self.wait_for("03-start", (875, 383, 955, 429), 20):
            raise RuntimeError("Inventory toolbar not visible after continue")
        self.steps("~.35 @start")
        perform(self, case)
        # A cancelled aim, details or picker can consume the first Esc.
        for index in range(4):
            self.steps("Escape ~.38")
            if self.wait_for("07-menu", MENU, 1):
                break
            self.capture("90-close-" + str(index))
        else:
            raise RuntimeError("Save menu never opened")
        self.capture("menu")
        self.steps("478,322 ~.68")
        if not self.wait_for("00-title", TITLE):
            raise RuntimeError("Save did not return to title")
        self.xd("key", "alt+F4")
        if self.process.wait(timeout=15):
            raise RuntimeError("Abnormal exit")


def files(source, target, names):
    target.mkdir(parents=True, exist_ok=True)
    for name in names:
        shutil.copyfile(source / name, target / name)


def play(case, out, controls, side, engine):
    folder = out / side
    folder.mkdir()
    source = out / "before" / side
    with tempfile.TemporaryDirectory(prefix="p508-") as temp:
        home = Path(temp)
        env = dict(os.environ, HOME=temp, XDG_CONFIG_HOME=str(home / ".config"),
                   XDG_DATA_HOME=str(home / ".local/share"), XDG_CACHE_HOME=str(home / ".cache"), TMPDIR=temp)
        if side == "godot":
            cwd = PROJECT
            save = home / "saves"
            env["SPD_SAVE_DIR"] = str(save)
            files(source, save, ["desktop.json", "slot_1.json"])
            args = [engine, "--path", ".", "--resolution", "960x600", "--max-fps", "120",
                    "--rendering-method", "gl_compatibility", "--audio-driver", "Dummy"]
        else:
            cwd = home
            save = home / PROFILE / "game1"
            names = ["game.dat", "depth2.dat" if (source / "depth2.dat").exists() else "depth1.dat"]
            files(source, save, names)
            files(source, save.parent, ["settings.xml"] + (["journal.dat"] if case == "manual" else []))
            args = ["java", "-Xmx512m", "-Duser.language=zh", "-Duser.country=CN", f"-Duser.home={home}",
                    f"-Djava.io.tmpdir={home}", "-jar", engine]
        with (folder / "app.log").open("wb") as log:
            proc = subprocess.Popen(args, env=env, cwd=cwd, stdout=log, stderr=subprocess.STDOUT)
            ui = None
            try:
                ui = Desktop(proc, folder, controls, save)
                ui.play(case)
            except Exception:
                if ui:
                    ui.capture("99-unexpected")
                raise
            finally:
                if proc.poll() is None:
                    proc.terminate()
                    try:
                        proc.wait(timeout=8)
                    except subprocess.TimeoutExpired:
                        proc.kill()
                        proc.wait()
        if side == "godot":
            files(save, folder, ["slot_1.json"])
        else:
            files(save, folder, names)
            if case == "manual":
                files(save.parent, folder, ["journal.dat"])


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("bundle", type=Path, help="Directory containing paired/ and controls/")
    parser.add_argument("--godot", required=True, type=Path)
    parser.add_argument("--case", choices=SCENARIOS, action="append")
    parser.add_argument("--reference", type=Path, help="Also replay on the verified stock build in this cache directory")
    args = parser.parse_args()
    display = os.getenv("DISPLAY")
    if not display or os.getenv("P508_DISPLAY") != display or "xvfb-run" not in os.getenv("XAUTHORITY", ""):
        raise SystemExit("Use bash tests/godot/p508_x11.sh on its private display")
    jar = None
    if args.reference:
        sys.path.insert(0, str(PROJECT / "tools/cloud"))
        from reference import verify
        jar = verify(args.reference.resolve())
    base = PROJECT / "artifacts/p5/P5-08"
    base.mkdir(parents=True, exist_ok=True)
    target = Path(tempfile.mkdtemp(prefix="x11-", dir=base))
    print(target, flush=True)
    controls = args.bundle / "controls"
    for case in dict.fromkeys(args.case or SCENARIOS):
        source = args.bundle / "paired" / case
        out = target / case
        print("X11", case, flush=True)
        shutil.copytree(source / "before", out / "before")
        # A full replay must restart the actual result of the preceding note edit.
        if case == "reload" and (target / "check").exists():
            files(target / "check/godot", out / "before/godot", ["slot_1.json"])
            if jar:
                files(target / "check/java", out / "before/java", ["game.dat", "depth1.dat"])
        if jar:
            play(case, out, controls, "java", jar)
        else:
            shutil.copytree(source / "java", out / "java")
        play(case, out, controls, "godot", args.godot.resolve())
        check_pair(case, out)
    print("P508 X11 PASS", flush=True)


if __name__ == "__main__":
    main()
