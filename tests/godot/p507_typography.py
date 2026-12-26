"""Run with Python 3, Pillow and numpy. Reads originals only, writes metrics and a 1:1 comparison sheet."""

import argparse
import csv
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[2] / "artifacts/p5"
parser = argparse.ArgumentParser()
source = parser.add_mutually_exclusive_group()
source.add_argument("--reference", type=Path, default=ROOT / "Audit-01/viewer")
source.add_argument("--desktop", type=Path, help="Paired Java and Godot 960x600 client captures")
parser.add_argument("--room", type=Path, default=ROOT / "P5-07-R2/burning")
parser.add_argument("--hud", type=Path, default=ROOT / "P5-05-A-01/godot/960x600-zhs/04-start.png")
parser.add_argument("--out", type=Path, default=ROOT / "P5-07-R3/review")
args = parser.parse_args()
HERE = args.out
HERE.mkdir(parents=True, exist_ok=True)
if args.desktop:
    names = ["Java", "Godot"]
    pairs = [("fire/frost/java/" + f, "fire/frost/godot/" + f) for f in ("hero.png", "details.png", "aim.png")]
    pairs.append(("seed/java/entry.png", "seed/godot/04-start.png"))
else:
    names = ["Steam", "Before", "After"]
    pairs = [
        ("main/0120-1.jpg", "burning/hero.png"),
        ("extra/0040-1.jpg", "frost/details.png"),
        ("extra/0041-1.jpg", "frost/aim.png"),
        ("main/0015-2.jpg", "seed/04-start.png"),
    ]
images = []
for sid, gid in pairs:
    if args.desktop:
        imgs = [Image.open(args.desktop / f).convert("RGB") for f in (sid, gid)]
    else:
        ref = Image.open(args.reference / sid).convert("RGB")
        if ref.size != (962, 632):
            raise ValueError(f"Expected 962x632 Steam window: {sid}")
        imgs = [ref.crop((1, 31, 961, 631)), Image.open(args.reference / "godot" / gid).convert("RGB")]
        imgs.append(Image.open(args.hud if gid.startswith("seed") else args.room / Path(gid).name).convert("RGB"))
    if not all(im.size == (960, 600) for im in imgs):
        raise ValueError(f"Expected 960x600 client area: {gid}")
    images.append(imgs)
gray = [[np.asarray(im.convert("L")) for im in col] for col in images]
texts = [
    (0, "力量", (356, 211, 400, 236)),
    (0, "生命", (356, 236, 400, 260)),
    (0, "经验", (356, 260, 400, 282)),
    (0, "最高层数", (356, 319, 438, 344)),
    (0, "地牢种子", (356, 344, 438, 367)),
    (1, "药剂正文前12字", (647, 499, 817, 518)),
    (1, "放下", (661, 538, 724, 562)),
    (1, "扔出", (735, 538, 806, 562)),
    (2, "选择丢出的方位", (403, 484, 524, 513)),
]
numbers = [
    ("HP 20/20", 170, 564, 36),
    ("EXP 0/10", 175, 584, 26),
    ("lv.1", 16, 584, 28),
    ("快捷 3", 616, 394, 6),
    ("快捷 0/20", 652, 394, 28),
    ("武器 :10", 610, 446, 16),
    ("护甲 :10", 646, 446, 16),
    ("投石 3", 596, 496, 6),
    ("投石力量 :9", 616, 496, 10),
    ("背包 0/20", 668, 496, 28),
    ("金币 0", 776, 449, 6),
]


def read_text(g, box, first):
    x, y, X, Y = box
    a = g[y:Y, x:X]
    mask = a >= 145
    if first:
        # Select first 12 glyphs only. Ignore cursor over later glyphs and pixels from row two.
        hits = mask.sum(axis=1)
        starts = np.flatnonzero(hits > 6)
        if not len(starts):
            raise ValueError("Missing potion text")
        k = starts[0]
        while k < len(hits) and hits[k] > 5:
            k += 1
        mask[k:] = False
        occupied = np.r_[0, np.any(mask, axis=0), 0].astype(int)
        spans = []
        for left, right in zip(
            np.flatnonzero(np.diff(occupied) == 1), np.flatnonzero(np.diff(occupied) == -1)
        ):
            # Split strokes in one CJK character occupy at most 11 columns at 2x.
            if spans and right - spans[-1][0] <= 11:
                spans[-1] = (spans[-1][0], right)
            else:
                spans.append((left, right))
        if len(spans) < 12:
            raise ValueError("Cannot separate potion text from the cursor")
        mask[:, spans[11][1] :] = False
    v, u = np.nonzero(mask)
    if not len(u):
        raise ValueError(f"No text in {box}")
    region = np.asarray(Image.fromarray(mask.astype(np.uint8)).filter(ImageFilter.MaxFilter(5))) > 0
    return (
        int(u.min() + x),
        int(v.min() + y),
        int(np.ptp(u) + 1),
        int(np.ptp(v) + 1),
        len(u),
        int(np.count_nonzero(region & (a < 27))),
    )


def read_number(g, x, y, ref):
    # Compare each expected bitmap against a local search window. Missing is explicit.
    h, w = ref.shape
    x0 = max(x - (17 if y == 446 else 5), 0)
    y0 = y - 5
    source = g[y0 : y + h + 7, x0 : x + w + 6] >= 145
    views = np.lib.stride_tricks.sliding_window_view(source, ref.shape)
    mismatch = np.count_nonzero(views != ref, axis=(-1, -2))
    j, i = np.unravel_index(mismatch.argmin(), mismatch.shape)
    errors = int(mismatch[j, i])
    return (int(x0 + i), int(y0 + j), errors) if errors <= 0.15 * w * h else (None, None, errors)


def save(name, rows):
    with (HERE / (name + ".csv")).open("w", encoding="utf-8-sig", newline="") as f:
        writer = csv.writer(f)
        for row in rows:
            writer.writerow(row)


text_rows = [
    [
        "label",
        "source",
        "x",
        "y",
        "width",
        "height",
        "ink",
        "dark_within_2px",
        "dx",
        "dy",
        "dw",
        "dh",
        "dink",
        "ddark",
    ]
]
num_rows = [["label", "source", "x", "y", "mask_errors", "dx", "dy"]]
for i, label, box in texts:
    vals = [read_text(g, box, label.startswith("药剂")) for g in gray[i]]
    for name, val in zip(names, vals):
        text_rows.append([label, name, *val, *(a - b for a, b in zip(val, vals[0]))])
    print(label, *vals)
for label, x, y, w in numbers:
    ref = gray[3][0][y : y + 10, x : x + w] >= 145
    vals = [read_number(g, x, y, ref) for g in gray[3]]
    for name, (a, b, n) in zip(names, vals):
        num_rows.append(
            [label, name, a, b, n, None if a is None else a - x, None if b is None else b - y]
        )
    print(label, *vals)
save("text", text_rows)
save("numbers", num_rows)
boxes = [
    (0, (337, 154, 614, 375)),
    (1, (615, 435, 920, 575)),
    (2, (330, 430, 600, 550)),
    (3, (0, 494, 320, 600)),
    (3, (578, 373, 815, 584)),
]
sheet = Image.new(
    "RGB", (332 * len(names), 36 + sum(box[3] - box[1] + 12 for _, box in boxes)), (20, 22, 26)
)
draw = ImageDraw.Draw(sheet)
for j, name in enumerate(names):
    draw.text((332 * j + 11, 9), name, fill="white")
    y = 36
    for i, box in boxes:
        sheet.paste(images[i][j].crop(box), (332 * j + 6, y))
        y += box[3] - box[1] + 12
sheet.save(HERE / "compare.png")

# The captured window includes JPEG compression and OS chrome. Compare local
# bitmap masks, not full frames from unrelated dungeon layouts.
for label, source, x, y, errors, dx, dy in num_rows[1:]:
    if source == names[-1] and (errors or abs(dx) > 1 or abs(dy) > 1):
        raise SystemExit(f"Bitmap mismatch: {label} at {x},{y}, errors={errors}")
for row in text_rows[1:]:
    label, source = row[:2]
    if source == names[-1] and max(map(abs, row[8:12])) > 3:
        raise SystemExit(f"Text bounds changed: {label} {row[8:12]}")
for source in names:
    # Same three short labels, same background, no cursor or markup in this crop.
    dark = sum(
        row[7] for row in text_rows[1:] if row[1] == source and row[0] in ("力量", "生命", "经验")
    )
    if source == names[0]:
        reference_dark = dark
    print(source, "stat outline pixels", dark)
    if source == names[-1] and abs(dark - reference_dark) > reference_dark * 0.15:
        raise SystemExit(f"Stat outline differs from {names[0]} by more than 15%")
print("P507 TYPOGRAPHY PASS", len(numbers), "bitmaps,", len(texts), "text regions")
