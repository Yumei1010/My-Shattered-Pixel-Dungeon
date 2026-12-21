"""Compare the two Godot captures with Steam Sewers #8. Requires Pillow and NumPy."""

import argparse
import csv
import json
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

root = Path(__file__).resolve().parents[2] / "artifacts/p5"
run = root / "P5-07-R4"
parser = argparse.ArgumentParser()
parser.add_argument("--before", type=Path, default=run / "before")
parser.add_argument("--after", type=Path, default=run / "verify")
parser.add_argument("--steam", type=Path, default=root / "Steam-Sewers-01/frames/0008-3.jpg")
parser.add_argument("--out", type=Path, default=run)
args = parser.parse_args()
args.out.mkdir(parents=True, exist_ok=True)


def entrance(folder):
    save = json.loads((folder / "saves/slot_1.json").read_text(encoding="utf-8-sig"))["dungeon"]
    floor = save["floors"][0]
    if save["hero"]["cell"] != 476 or floor["width"] != 40 or sum(floor["visible"]) != 47:
        raise ValueError("Expected CJN-SKV-JPY entrance at cell 476")
    return floor


before, after = map(entrance, (args.before, args.after))
for key in ("terrain", "tileVariance", "visible", "visited", "mapped"):
    diff = np.flatnonzero(np.asarray(before[key]) != np.asarray(after[key]))
    if diff.size:
        raise ValueError(f"{key} differs at cell {diff[0]}")
mask1, mask2 = [np.asarray(Image.open(p / "mask.png")) for p in (args.before, args.after)]
if not np.array_equal(mask1, mask2):
    raise ValueError(f"Different fog pixels at {np.argwhere(mask1 != mask2)[0]}")

steam = Image.open(args.steam).convert("RGB").crop((1, 31, 961, 631))
frames = [Image.open(p / "04-start.png").convert("RGB") for p in (args.before, args.after)]
if any(frame.size != (960, 600) for frame in frames):
    raise ValueError("Expected 960x600 screenshots")


def gray(image):
    return np.asarray(image.convert("L"), dtype=float)


# 以上方砖墙配准，避开教程门、指南和角色。固定同一偏移量，禁止各区独立寻找最佳匹配。
anchor = gray(frames[0])[100:136, 391:532]
reference = gray(steam)
_, dx, dy = min((np.abs(reference[100+y:136+y, 391+x:532+x] - anchor).mean(), x, y)
                for x in range(-5, 6) for y in range(-6, 7))
print(f"Steam offset ({dx}, {dy}), Godot terrain, visibility and masks unchanged")
regions = {
    "water": (376, 255, 392, 271),
    "lower floor": (408, 287, 424, 303),
    "grass": (424, 303, 440, 351),
    "east wall": (516, 143, 544, 199),
}
aligned = steam.crop((dx, dy, 960+dx, 600+dy))
with (args.out / "fog.csv").open("w", encoding="utf-8", newline="") as handle:
    writer = csv.writer(handle)
    writer.writerow(("region", "x0", "y0", "x1", "y1", "before_mae", "after_mae"))
    for name, box in regions.items():
        target = gray(aligned.crop(box))
        errors = [round(float(np.abs(gray(frame.crop(box)) - target).mean()), 2) for frame in frames]
        print(name, *errors)
        writer.writerow((name, *box, *errors))

sheet = Image.new("RGB", (1200, 682), "#14171d")
draw = ImageDraw.Draw(sheet)
for index, (name, frame) in enumerate(zip(("Steam 4.0.4", "Godot R3", "Godot R4"), [aligned, *frames])):
    x = index * 400
    draw.text((x + 14, 8), name, fill="white")
    sheet.paste(frame.crop((280, 66, 680, 388)), (x, 30))
    draw.text((x + 14, 362), "Water / grass    3x", fill="white")
    detail = frame.crop((348, 248, 472, 344)).resize((372, 288), Image.Resampling.NEAREST)
    sheet.paste(detail, (x + 14, 382))
sheet.save(args.out / "compare.png")
