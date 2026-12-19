"""Drive only the exported game's own window. No editor, autoload or in-process hooks."""
import ctypes as ct
from ctypes import wintypes as wt
import os
from pathlib import Path
import re
import subprocess
import time

USER = ct.WinDLL("user32", use_last_error=True)
ENUM = ct.WINFUNCTYPE(wt.BOOL, wt.HWND, wt.LPARAM)
USER.PostMessageW.argtypes = [wt.HWND, wt.UINT, wt.WPARAM, wt.LPARAM]

# Client pixels at 960 x 600. Clicking the visible controls exercises GUI hit testing.
BUTTONS = {
    "play": (480, 317), "warrior": (65, 159), "options": (270, 557),
    "seed": (387, 296), "edit": (480, 285), "apply": (360, 337),
    "start": (168, 557), "story": (480, 404), "pause": (944, 27),
    "save": (480, 239), "suspend": (480, 293), "slot": (480, 285),
    "resume": (389, 470), "restart": (480, 375), "exit": (930, 30),
    "potion": (719, 518), "drink": (867, 543),
}
TITLE = b"Completed command: QuerySaveSlotSummaryCommand."
SAVE = b"Completed command: SaveActiveRunCommand."
ACTION = b"Completed command: SubmitHeroIntentCommand."
RESULT = re.compile(rb"Completed SubmitHeroIntent:(\w+)\. RunId=(\w+); RequestId=(\w+); "
                    rb"Status=(\w+); ReasonCode=(\w+); BeforeRevision=(\d+); AfterRevision=(\d+)\.")


def require(ok, message):
    if not ok:
        raise RuntimeError(message)


def game_window(pid):
    found = []

    @ENUM
    def check(hwnd, _):
        owner = wt.DWORD()
        USER.GetWindowThreadProcessId(hwnd, ct.byref(owner))
        if owner.value == pid:
            rect = wt.RECT()
            USER.GetClientRect(hwnd, ct.byref(rect))
            if (rect.right, rect.bottom) == (960, 600):
                found.append(hwnd)
        return True

    USER.EnumWindows(check, 0)
    require(len(found) == 1, f"Expected one 960x600 game window for {pid}, got {found}")
    return found[0]


class Game:
    def __init__(self, exe: Path, folder: Path, name: str):
        self.exe, self.folder, self.name = exe, folder, name
        self.slot = folder / "saves/slot_1.json"
        self.log = folder / (name + ".log")
        self.keys = []
        self.hwnd = None

    def __enter__(self):
        env = {k: v for k, v in os.environ.items() if not k.upper().startswith(("SPD_", "GODOT_"))}
        env["SPD_SAVE_DIR"] = str(self.slot.parent)
        args = [self.exe, "--verbose", "--windowed", "--resolution", "960x600",
                "--audio-driver", "Dummy", "--max-fps", "60", "--position", "-3000,-3000"]
        with self.log.open("xb") as stream:
            self.proc = subprocess.Popen(args, cwd=self.exe.parent, stdout=stream,
                                         stderr=subprocess.STDOUT, env=env,
                                         creationflags=subprocess.CREATE_NO_WINDOW)
        try:
            self.wait(TITLE, 0, 6)
            self.hwnd = game_window(self.proc.pid)
            time.sleep(.45)
            return self
        except BaseException:
            self.stop()
            raise

    def stop(self):
        if self.proc.poll() is None:
            if self.hwnd:
                USER.PostMessageW(self.hwnd, 0x10, 0, 0)
            try:
                self.proc.wait(timeout=3)
            except subprocess.TimeoutExpired:
                self.proc.kill()
                self.proc.wait()

    def __exit__(self, exc_type, *_):
        try:
            if exc_type is None:
                self.click("exit")
                require(self.proc.wait(timeout=10) == 0, f"Exit failed: {self.log}")
                data = self.log.read_bytes()
                require(not re.search(rb"ERROR:|SCRIPT ERROR|\[ERR\]|Unhandled exception|Stack overflow", data),
                        f"Engine or application error: {self.log}")
                require(len(RESULT.findall(data)) == len(self.keys) == data.count(ACTION),
                        f"Unexpected command count: {self.log}")
        finally:
            self.stop()

    def mark(self):
        return self.log.stat().st_size

    def wait(self, marker, start, count=1):
        deadline = time.monotonic() + 20
        with self.log.open("rb") as stream:
            while self.proc.poll() is None and time.monotonic() < deadline:
                stream.seek(start)
                data = stream.read()
                if data.count(marker) >= count:
                    return data
                time.sleep(.012)
        raise RuntimeError(f"{self.log} exit={self.proc.poll()} after {self.keys[-3:]} waiting for {marker}")

    def post(self, msg, arg, detail):
        owner = wt.DWORD()
        USER.GetWindowThreadProcessId(self.hwnd, ct.byref(owner))
        require(owner.value == self.proc.pid and self.proc.poll() is None, "Window owner changed")
        if not USER.PostMessageW(self.hwnd, msg, arg, detail):
            raise ct.WinError(ct.get_last_error())

    def click(self, name):
        x, y = BUTTONS[name]
        point = y << 16 | x
        self.post(0x200, 0, point)
        time.sleep(.06)
        self.post(0x201, 1, point)
        self.post(0x202, 0, point)
        time.sleep(.30)

    def start(self, seed, restart=False):
        self.click("restart" if restart else "play")
        time.sleep(1.3)
        self.click("warrior")
        if not restart:
            for name in ("options", "seed", "edit"):
                self.click(name)
            for char in str(seed):
                self.post(0x102, ord(char), 1)  # WM_CHAR in the custom seed field
                time.sleep(.08)
            self.click("apply")
        mark = self.mark()
        self.click("start")
        data = self.wait(SAVE, mark)
        require(f"RootSeed={seed}.".encode() in data, "Custom seed not applied")
        time.sleep(.4)
        self.click("story")
        time.sleep(.35)

    def resume(self, run_id, seed):
        for name in ("play", "slot", "resume"):
            self.click(name)
        data = self.wait(b"Completed command: LoadSavedRunCommand.", 0)
        require(f"RestoreRandomModelForRunCommand. RunId={run_id}; RootSeed={seed}.".encode() in data,
                "Wrong run or seed restored")
        time.sleep(1.2)

    def save(self, suspend):
        mark = self.mark()
        self.click("pause")
        self.click("suspend" if suspend else "save")
        self.wait(SAVE, mark)
        if suspend:
            self.wait(TITLE, mark, 6)
        time.sleep(.25)

    def action(self, key, expected, run_id):
        mark = self.mark()
        if key == "P":
            self.click("potion")
            self.click("drink")
        else:
            vk = 0x60 + int(key) if key.isdigit() else ord("2" if key == "Q" else key)
            info = USER.MapVirtualKeyW(vk, 0) << 16 | 1
            self.post(0x100, vk, info)
            self.post(0x101, vk, info | 0xC0000000)
        self.keys.append(key)
        result = RESULT.findall(self.wait(ACTION, mark))
        require(len(result) == 1, f"Missing or repeated command {len(self.keys)}: {result}")
        kind, identity, request, status, reason, before, after = (x.decode() for x in result[0])
        accepted = key != "Q"
        require((kind, identity, status, reason) == (expected, run_id,
                "Accepted" if accepted else "Rejected", "none" if accepted else "invalid_target")
                and int(after) == int(before) + int(accepted),
                f"Unexpected command {len(self.keys)}: {result}")
        if key == "E":
            self.wait(SAVE, mark)
            time.sleep(.15)
        time.sleep(.05)
        return [key, kind, identity, request, status, int(before), int(after)]
