"""Compare formal sewer traces. Every missing or extra row is a failure."""
from collections import Counter, defaultdict
import csv
import hashlib
import json
import os
import subprocess
import sys

from replay_run import ROOT, SEEDS

DATA = ROOT / "artifacts/p310"
PIN = "3c2ef62258e2ca3a28aa20fea46f72b17bc7aa35bc47884ff8a3fc0c0ae2db04"
CATALOG = json.loads((ROOT / "tools/reference/items/item-catalog.json").read_text(encoding="utf-8"))
IDS = {e["id"]: e["class_name"].split(".")[-1] for e in CATALOG["playable_entries"] if not e.get("is_variant")}
FIELDS = ("floor", "special", "secret", "remaining", "selection", "attempts", "layout", "room",
          "draw", "paint", "door", "plant", "trap", "mobs", "mob", "ghost", "carry", "altar", "item", "book", "map", "next")


def effect(value):
    for prefix in ("curse_arm_", "curse_wep_", "glyph_", "ench_"):
        value = value.removeprefix(prefix)
    return value.replace("_", "").lower()


def item(value, managed):
    name, quantity, level, cursed, known, identified, modifier = value.split(":")
    if managed:
        name = IDS[name]
        # isIdentified() includes the warrior's run-wide identification table.
        if name in ("ScrollOfIdentify", "PotionOfHealing", "ScrollOfRage"):
            identified = "true"
    return ":".join((name, quantity, level, cursed, known, identified, effect(modifier)))


def read(path, managed):
    floors = {}
    for row in path.read_text(encoding="utf-8-sig").splitlines():
        key, *parts = row.split()
        if key not in FIELDS:
            raise ValueError(row)
        if key == "floor":
            floor = tuple(map(int, parts[:2]))
            if floor in floors:
                raise ValueError(f"duplicate floor {floor}")
            floors[floor] = rows = defaultdict(Counter)
        if key == "draw" and floor[1] == 5:
            # The boss uses its dedicated painter. Compare the complete paint boundary.
            continue
        if key in ("item", "carry", "altar"):
            parts[-1] = item(parts[-1], managed)
            if key == "item":
                parts[1] = parts[1].replace("_", "").upper()
        if key == "book" and managed:
            parts[1] = ",".join(IDS[page] for page in parts[1].split(","))
        if key == "ghost":
            parts = [item(v, managed) for v in parts[:2]] + [effect(v) for v in parts[2:]]
        if key == "map":
            rows[key].update((i, v) for i, v in enumerate(parts[0]))
        elif key == "draw":
            rows[key][(int(parts[0]), *parts[1:])] += 1
        else:
            rows[key][tuple(parts)] += 1
    if list(floors) != [(s, d) for s in SEEDS for d in range(1, 6)]:
        raise ValueError(f"incomplete or unordered run in {path}")
    return floors


def first(values):
    return " ".join(map(str, min(values))) if values else "-"


def compare(data=DATA):
    ref = data / "jvm.txt"
    if hashlib.sha256(ref.read_bytes()).hexdigest() != PIN:
        raise ValueError("JVM trace changed. Check probe and version before updating the pin.")
    left, right = read(ref, False), read(data / "managed.txt", True)
    counts, totals = Counter(), Counter()
    complete = 0
    with (data / "diff.tsv").open("w", newline="", encoding="utf-8") as output:
        writer = csv.writer(output, delimiter="\t")
        writer.writerow(("seed", "depth", "field", "missing", "extra", "first JVM", "first managed"))
        for floor, rows in left.items():
            diff = []
            for field in FIELDS:
                if floor[1] == 5 and field in ("attempts", "draw"):
                    continue
                totals[field] += 1
                a, b = rows[field], right[floor][field]
                if a == b:
                    counts[field] += 1
                    continue
                missing, extra = a - b, b - a
                writer.writerow((*floor, field, missing.total(), extra.total(), first(missing), first(extra)))
                diff.append(field)
            if diff:
                print(*floor, *diff)
            else:
                complete += 1
    print(" ".join(f"{k}={counts[k]}/{totals[k]}" for k in FIELDS))
    print(f"Full matches {complete}/{len(left)}")
    return int(complete != len(left))


def replay():
    subprocess.run([sys.executable, "tests/sewer_run/replay_run.py", "--scan"], cwd=ROOT, check=True)
    trace = DATA / "managed.new.txt"
    trace.unlink(missing_ok=True)
    subprocess.run(["dotnet", "test", "tests/managed", "-c", "Release", "--no-restore", "--filter",
                    "FullyQualifiedName~SewerRunTests|FullyQualifiedName~SewerContinuationTests"],
                   env=dict(os.environ, SPD_SEWER_TRACE=str(trace)), cwd=ROOT, check=True)
    trace.replace(DATA / "managed.txt")


if __name__ == "__main__":
    if sys.argv[1:] == ["--replay"]:
        replay()
    elif sys.argv[1:]:
        sys.exit("usage: compare.py [--replay]")
    sys.exit(compare())
