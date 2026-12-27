"""Validate the P5-10 group index against unpacked captures, without starting the games."""
from argparse import ArgumentParser
from collections import Counter
from hashlib import sha256
from pathlib import Path
import re

from PIL import Image

from p505_evidence import require

# First nine columns of docs/research/p5-sewers-groups.tsv at 9aadf9a.
HISTORICAL = "5791de2b8fafe077df7c2899c709ed3bc7597032e205e6affae98a2e4efced02"
BOTH = ("java", "godot")
ROUTES = {"J": ("full-fresh", BOTH[:1]), "G": ("full-fresh", BOTH[1:]),
          "F": ("full-fresh", BOTH), "V": ("origin-five", BOTH[1:])}
LABELS = {"同种子复跑", "条件变化", "同类复现", "单端", "未配对", "跨区边界"}


def frames(ref, roots):
    package, sep, sample = ref.partition(":")
    require(sep and re.fullmatch(r"[\w/-]+(?:#[\w-]+)?(?:,[\w-]+)*", sample)
            and not sample.startswith("/"), f"bad sample {ref}")
    if package in ROUTES:
        case, sides = ROUTES[package]
        folder, names = roots["10"] / case, sample
    else:
        case, _, names = sample.partition("#")
        folder, sides = roots[package] / case, BOTH
    for side in sides:
        base = folder / side
        images = [base / (name + ".png") for name in names.split(",")] if names else sorted(base.rglob("*.png"))
        require(images, f"missing images in {base}")
        for image in images:
            yield side, image


def check(index, roots):
    rows = [line.split("\t") for line in index.read_text(encoding="utf-8").splitlines()]
    require(all(len(row) == 12 for row in rows), "wrong number of columns")
    require(rows[0][-3:] == ["P5-10复核", "P5-10样本", "P5-10条件及限制"], "wrong headings")
    legacy = "".join("\t".join(row[:9]) + "\n" for row in rows)
    require(sha256(legacy.encode()).hexdigest() == HISTORICAL, "historical columns changed")
    seen, checked = {}, set()
    for row in rows[1:]:
        key, (label, samples, note) = row[0], row[-3:]
        require(label in LABELS and note.strip(), f"missing verdict {key}")
        require((label == "未配对") == (samples == "-"), f"inconsistent reference {key}")
        require((label == "跨区边界") == (key in ("599", "600", "601", "602", "603")), f"boundary {key}")
        if label == "未配对":
            continue
        if label == "同种子复跑":
            require(f"10:frontier/cjn#r{int(key):03d}" in samples.split("|"), f"not CJN {key}")
        sides = set()
        for ref in samples.split("|"):
            if ref not in seen:
                seen[ref] = set()
                for side, file in frames(ref, roots):
                    if file not in checked:
                        with Image.open(file) as image:
                            require(image.format == "PNG", str(file))
                            image.verify()
                        checked.add(file)
                    seen[ref].add(side)
            sides.update(seen[ref])
        require(len(sides) == (1 if label == "单端" else 2), f"mismatched clients {key}")
    for name, group in (("main", rows[1:604]), ("extra", rows[604:])):
        print(name, len(group), dict(sorted(Counter(row[-3] for row in group).items())))
    print(f"P510 INDEX OK {len(seen)} references, {len(checked)} PNG")


if __name__ == "__main__":
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("index", type=Path)
    for number in (7, 8, 9, 10):
        parser.add_argument(f"p5_{number:02}", type=Path, help="extracted evidence root")
    args = parser.parse_args()
    check(args.index, {"7": args.p5_07 / "paired", "8": args.p5_08 / "paired",
                       "9": args.p5_09 / "manual", "10": args.p5_10 / "live"})
