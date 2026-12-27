"""Run targeted negative controls on temporary copies of P5-10 evidence."""
import argparse
from contextlib import contextmanager
import gzip
import json
from pathlib import Path
import shutil
from tempfile import TemporaryDirectory

import p510_evidence as check


@contextmanager
def reject(reason):
    try:
        yield
    except ValueError as error:
        if reason not in str(error):
            raise
        print("Rejected:", error)
    else:
        raise AssertionError(f"Expected rejection: {reason}")


@contextmanager
def replace(path, data):
    original = path.read_bytes()
    try:
        path.write_bytes(data)
        yield
    finally:
        path.write_bytes(original)


def verify(pairs, controls, temp):
    size = 960, 600
    name = "960x600-zhs"
    java, godot = [temp / client for client in ("java", "godot")]
    for base in (java, godot):
        source = pairs / name / base.name
        base.mkdir()
        for stage in ("initial", "saved", "final"):
            shutil.copytree(source / stage, base / stage)
        for path in (*source.glob("*.png"), source / "input.tsv", source / "app.log"):
            shutil.copyfile(path, base / path.name)

    check.java(java, size, "zhs", 3)
    run = check.godot(godot / "saved", "zhs", 3, 4, 1005, 6)
    log = (godot / "app.log").read_text(encoding="utf-8-sig")
    check.requests(log, run)
    check.inputs(godot, size)
    check.pixels(godot, size)
    samples = {}
    check.check_detail(samples, "godot", "zhs", controls / name)
    check.check_detail(samples, "godot", "zhs", godot)

    first, second = [m[2] for m in check.INTENT.findall(log)[:2]]
    with reject("duplicate request"):
        check.requests(log.replace(second, first), run)
    with reject("unexpected or rejected intent"):
        check.requests(log.replace("SubmitHeroIntent:PickUp.", "SubmitHeroIntent:RestStep."), run)
    with reject("wrong revisions"):
        check.requests(log.replace("BeforeRevision=7; AfterRevision=8.", "BeforeRevision=6; AfterRevision=7."), run)
    with reject("Java settings"):
        check.java(java, size, "zht", 3)
    with reject("Godot language or requested zoom"):
        check.godot(godot / "saved", "zhs", 2, 4, 1005, 6)

    file = godot / "input.tsv"
    with replace(file, file.read_bytes().replace(b"\t610,410\n", b"\t611,410\n")), reject("wrong source"):
        check.inputs(godot, size)
    for target, replacement, reason in (
        ("hover1", "normal", "missing hover"), ("edge0", "hover0", "stale tooltip"), ("cancel", "aim", "wrong aiming state"),
        ("pickup", "throw", "stack glyphs"), ("lastcancel", "last", "last slot selection"),
    ):
        with replace(godot / f"{target}.png", (godot / f"{replacement}.png").read_bytes()), reject(reason):
            check.pixels(godot, size)
    with reject("reused detail across languages"):
        check.check_detail(samples, "godot", "eng", godot)
    with reject("detail changed within zhs"):
        check.check_detail(samples, "godot", "zhs", pairs / "960x600-eng" / "godot")

    file = java / "final/game1/game.dat"
    game = json.loads(gzip.decompress(file.read_bytes()))
    game["duration"] = 4
    with replace(file, gzip.compress(json.dumps(game).encode())), reject("Java slot final"):
        check.java(java, size, "zhs", 3)
    for stage, turn, cell, revision in (("initial", 0, 1037, 2), ("saved", 4, 1005, 6)):
        file = godot / stage / "slot_1.json"
        slot = check.read(file)
        if stage == "initial":
            slot["dungeon"]["hero"]["quickSlots"][0]["itemId"] += 1
        else:
            slot["run"]["simulationNow"] = 5
        with replace(file, json.dumps(slot).encode()), reject(f"Godot slot {stage}"):
            check.godot(godot / stage, "zhs", 3, turn, cell, revision)
    print("P510 NEGATIVE CONTROLS PASS")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("pairs", type=Path)
    parser.add_argument("controls", type=Path)
    args = parser.parse_args()
    with TemporaryDirectory() as tmp:
        verify(args.pairs, args.controls, Path(tmp))
