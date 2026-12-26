"""Measure camera motion in the paired P5-07 recordings, independently of engine logs."""
import json
from xml.etree import ElementTree


def measure_frames(folder, rockfall):
    import numpy as np
    from PIL import Image

    # A fixed wall joint and a separate HUD landmark. Green excludes the red hit overlay.
    wall = (443, 261, 28, 37) if rockfall else (491, 337, 29, 33)
    hud = (30, 555, 42, 28) if rockfall else (354, 16, 47, 16)

    def offset(reference, frame, box, radius):
        x, y, w, h = box
        patch = reference[y:y+h, x:x+w]
        region = frame[y-radius:y+h+radius, x-radius:x+w+radius]
        candidates = np.lib.stride_tricks.sliding_window_view(region, (h, w))
        cost = np.square(candidates - patch, dtype=np.int32).sum(axis=(-2, -1))
        dy, dx = np.unravel_index(cost.argmin(), cost.shape)
        return int(dx) - radius, int(dy) - radius

    first = None
    for file in sorted(folder.glob("*.png")):
        with Image.open(file) as image:
            if image.size != (960, 600):
                raise ValueError(f"Unexpected camera frame dimensions at {file}")
            frame = np.asarray(image.convert("RGB").getchannel("G"), dtype=np.int16)
        if first is None:
            first = frame
        yield int(file.stem), *offset(first, frame, wall, 15), *offset(first, frame, hud, 8)


def audit_motion(samples, expected):
    last, contacts, peak = -1, 0, 0
    moving = []
    for ms, x, y, hud_x, hud_y in samples:
        if ms <= last or (last < 0 and ms > 50):
            raise ValueError("Missing start or unordered camera frames")
        if hud_x or hud_y:
            raise ValueError(f"HUD moved at {ms} ms")
        distance = max(abs(x), abs(y))
        if distance > 12 or (distance and (not expected or ms < 100)):
            raise ValueError(f"Unexpected displacement at {ms} ms: {x}, {y}")
        if distance:
            moving.append(ms)
        peak = max(peak, distance)
        contacts += 250 <= ms <= 850
        last = ms
    if last < 1300 or contacts < 6 or bool(peak) != expected:
        raise ValueError("Missing impact frames, motion or settled camera")
    # Measure the envelope relative to the first movement. Dispatch and flight precede it.
    if moving and (len(moving) < 5 or not 300 <= moving[-1] - moving[0] <= 850 or last - moving[-1] < 150):
        raise ValueError("Missing rockfall decay or stable frames after motion")
    return peak


def check_camera(folder):
    rockfall = folder.name.startswith("rockfall")
    enabled = not folder.name.endswith("still")
    before = folder / "before"
    settings = ElementTree.parse(before / "java/settings.xml")
    java = settings.findtext("./entry[@key='screen_shake']", "2")
    godot = json.loads((before / "godot/desktop.json").read_text(encoding="utf-8-sig"))
    if (int(java), godot.get("ScreenShake", 2)) != ((2, 2) if enabled else (0, 0)):
        raise ValueError(f"Wrong shake settings in {folder}")
    for side in ("java", "godot"):
        samples = measure_frames(folder / side / "video", rockfall)
        peak = audit_motion(samples, enabled and rockfall)
        print(f"MATCH camera/{folder.name}/{side}: peak {peak} px, fixed HUD, settled map")
