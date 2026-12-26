"""Compare Steam Sewers #8 or a paired desktop capture at the same entrance. Requires Pillow and NumPy."""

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
source = parser.add_mutually_exclusive_group()
source.add_argument("--desktop", type=Path, help="Paired Java and Godot 960x600 client captures")
source.add_argument("--steam", type=Path, default=root / "Steam-Sewers-01/frames/0008-3.jpg")
parser.add_argument("--out", type=Path, default=run)
args = parser.parse_args()
args.out.mkdir(parents=True, exist_ok=True)


def entrance(folder):
    save = json.loads((folder / "saves/slot_1.json").read_text(encoding="utf-8-sig"))["dungeon"]
    floor = save["floors"][0]
    if save["hero"]["cell"] != 476 or floor["width"] != 40 or sum(floor["visible"]) != 47:
        raise ValueError("Expected CJN-SKV-JPY entrance at cell 476")
    return floor


if args.desktop:
    from p507_desktop import check_entrance

    check_entrance(args.desktop / "seed")
    origin = Image.open(args.desktop / "seed/java/entry.png").convert("RGB")
    frames = [Image.open(args.desktop / "seed/godot/04-start.png").convert("RGB")]
    names = ["Java 4.0.4", "Godot"]
    columns = ["mae"]
else:
    before, after = map(entrance, (args.before, args.after))
    for key in ("terrain", "tileVariance", "visible", "visited", "mapped"):
        diff = np.flatnonzero(np.asarray(before[key]) != np.asarray(after[key]))
        if diff.size:
            raise ValueError(f"{key} differs at cell {diff[0]}")
    mask1, mask2 = [np.asarray(Image.open(p / "mask.png")) for p in (args.before, args.after)]
    if not np.array_equal(mask1, mask2):
        raise ValueError(f"Different fog pixels at {np.argwhere(mask1 != mask2)[0]}")

    origin = Image.open(args.steam).convert("RGB").crop((1, 31, 961, 631))
    frames = [Image.open(p / "04-start.png").convert("RGB") for p in (args.before, args.after)]
    names = ["Steam 4.0.4", "Godot R3", "Godot R4"]
    columns = ["before_mae", "after_mae"]
    print("Godot terrain, visibility and masks unchanged")
if any(frame.size != (960, 600) for frame in [origin, *frames]):
    raise ValueError("Expected 960x600 screenshots")


def gray(image):
    return np.asarray(image.convert("L"), dtype=float)


# 以上方砖墙配准，避开教程门、指南和角色。固定同一偏移量，禁止各区独立寻找最佳匹配。
anchor = gray(frames[0])[100:136, 391:532]
reference = gray(origin)
_, dx, dy = min((np.abs(reference[100+y:136+y, 391+x:532+x] - anchor).mean(), x, y)
                for x in range(-5, 6) for y in range(-6, 7))
print(f"{names[0]} offset ({dx}, {dy})")
regions = {
    "water": (376, 255, 392, 271),
    "lower floor": (408, 287, 424, 303),
    "grass": (424, 303, 440, 351),
    "east wall": (516, 143, 544, 199),
}
aligned = origin.crop((dx, dy, 960+dx, 600+dy))
with (args.out / "fog.csv").open("w", encoding="utf-8", newline="") as handle:
    writer = csv.writer(handle)
    writer.writerow(("region", "x0", "y0", "x1", "y1", *columns))
    for name, box in regions.items():
        target = gray(aligned.crop(box))
        errors = [round(float(np.abs(gray(frame.crop(box)) - target).mean()), 2) for frame in frames]
        print(name, *errors)
        writer.writerow((name, *box, *errors))

sheet = Image.new("RGB", (400 * len(names), 682), "#14171d")
draw = ImageDraw.Draw(sheet)
for index, (name, frame) in enumerate(zip(names, [aligned, *frames])):
    x = index * 400
    draw.text((x + 14, 8), name, fill="white")
    sheet.paste(frame.crop((280, 66, 680, 388)), (x, 30))
    draw.text((x + 14, 362), "Water / grass    3x", fill="white")
    detail = frame.crop((348, 248, 472, 344)).resize((372, 288), Image.Resampling.NEAREST)
    sheet.paste(detail, (x + 14, 382))
sheet.save(args.out / "compare.png")


# Fields 1099–1101 in the paired fire room. Fix the sampled area across brightness settings and clients.
if args.desktop:
    deltas = []
    with (args.out / "brightness.csv").open("w", encoding="utf-8", newline="") as handle:
        writer = csv.writer(handle)
        writer.writerow(("brightness", "zoom", "client", "cell", "x", "y", "r", "g", "b"))
        for zoom, frame, xs, y in ((2, "pan", (440, 472, 504), 270), (3, "zoom", (420, 468, 516), 252)):
            for brightness in ("normal", "bright"):
                folder = args.desktop / "views" / ("fog-" + brightness)
                samples = []
                for client in ("java", "godot"):
                    image = Image.open(folder / client / (frame + ".png")).convert("RGB")
                    if image.size != (960, 600):
                        raise ValueError(f"Wrong client geometry: {folder}/{client}/{frame}")
                    colors = np.array([np.asarray(image.crop((x-4, y-4, x+4, y+4))).mean(axis=(0, 1)) for x in xs])
                    for cell, x, rgb in zip((1099, 1100, 1101), xs, colors):
                        writer.writerow((brightness, zoom, client, cell, x, y, *rgb.round(2)))
                    unknown, visited, mapped = colors
                    if not (unknown.max() < visited.min() and mapped[2] > mapped[1] > mapped[0] > visited.max()):
                        raise ValueError(f"Wrong fog categories at {zoom}x: {folder}/{client}")
                    samples.append(colors)
                deltas.append(np.abs(samples[0] - samples[1]).max())
                if brightness == "normal":
                    normal = np.array(samples)
                elif not np.all(np.array(samples)[:, 1:] > normal[:, 1:]):
                    raise ValueError(f"Brightness did not increase for visited and mapped cells at {zoom}x")
    print(f"Maximum mean RGB channel difference across both zoom levels: {max(deltas):.2f}")
