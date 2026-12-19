"""Negative controls for a successful compare.py --replay. Never edit the source traces."""
from contextlib import redirect_stdout
import csv
import io
from pathlib import Path
import shutil
import tempfile

from compare import DATA, FIELDS, compare


def verify(folder):
    shutil.copyfile(DATA / "jvm.txt", folder / "jvm.txt")
    trace = folder / "managed.txt"
    original = (DATA / trace.name).read_text(encoding="utf-8-sig").splitlines()
    first = {}
    for index, line in enumerate(original):
        parts = line.split()
        if parts[0] == "floor":
            seed, depth = parts[1:3]
        first.setdefault(parts[0], (index, seed, depth))

    def run(rows):
        trace.write_text("\n".join(rows), encoding="utf-8")
        with redirect_stdout(io.StringIO()):
            return compare(folder)

    if run(original):
        raise AssertionError("A matching pair of traces is required.")
    count = 0

    def check(field, replacement):
        nonlocal count
        index, seed, depth = first[field]
        if run(original[:index] + replacement + original[index + 1:]) != 1:
            raise AssertionError(f"Undetected change in {field}")
        with (folder / "diff.tsv").open(encoding="utf-8") as result:
            diff = [(r["seed"], r["depth"], r["field"]) for r in csv.DictReader(result, delimiter="\t")]
        if diff != [(seed, depth, field)]:
            raise AssertionError(f"Wrong location for {field}: {diff}")
        count += 1

    # Missing rows must fail even when a field is absent on most floors.
    for field in FIELDS:
        if field != "floor":
            check(field, [])
    item = original[first["item"][0]]
    check("item", [item, item])
    _, cell, host, value = item.split()
    check("item", [f"item -1 {host} {value}"])
    check("item", [f"item {cell} CHEST_INVALID {value}"])
    for part in range(1, 7):
        attrs = value.split(":")
        if part < 3:
            attrs[part] = str(int(attrs[part]) + 1)
        elif part == 6:
            attrs[part] = "invalid"
        else:
            attrs[part] = str(attrs[part] != "true").lower()
        check("item", [f"item {cell} {host} " + ":".join(attrs)])
    _, cell, pages = original[first["book"][0]].split()
    check("book", [f"book {cell} " + ",".join(reversed(pages.split(",")))])
    terrain = original[first["map"][0]]
    check("map", [terrain[:-1] + ("1" if terrain.endswith("0") else "0")])
    for bad in (original + [original[0]], original[:first["floor"][0] + 1]):
        try:
            run(bad)
        except ValueError:
            count += 1
        else:
            raise AssertionError("Duplicate or incomplete run accepted.")
    print(f"{count} negative controls passed")


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as tmp:
        verify(Path(tmp))
