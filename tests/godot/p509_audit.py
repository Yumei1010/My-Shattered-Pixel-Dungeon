"""Read-only review of P5-09 runs. Default to the full suite, even if the report omits cases."""
import argparse
import json
from pathlib import Path
import struct
import zlib

from p509 import CASES, runs


def require(condition, message):
    if not condition:
        raise ValueError(message)


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def picture(path, size):
    # Verify all chunks, not just the file extension or header of an interrupted capture.
    with path.open("rb") as f:
        require(f.read(8) == b"\x89PNG\r\n\x1a\n", f"{path}: PNG signature")
        has_data = False
        for index in range(10000):
            head = f.read(8)
            require(len(head) == 8, f"{path}: truncated chunk")
            length, kind = struct.unpack(">I4s", head)
            require(length <= 32 * 1024 * 1024, f"{path}: invalid chunk length")
            data = f.read(length)
            require(len(data) == length and f.read(4) == struct.pack(">I", zlib.crc32(kind + data)),
                    f"{path}: corrupt PNG")
            if index == 0:
                require(kind == b"IHDR" and len(data) == 13, f"{path}: missing dimensions")
                w, h = struct.unpack(">II", data[:8])
                require(size == f"{w}x{h}", f"{path}: expected {size}, got {w}x{h}")
            if kind == b"IDAT" and length:
                has_data = True
            if kind == b"IEND":
                require(has_data and length == 0 and not f.read(1), f"{path}: missing data or trailing bytes")
                return
    raise ValueError(f"{path}: missing IEND")


def check_save(folder, suite, name):
    output = folder / "saves"
    before = folder / "before"
    if name in ("delete", "invalid", "sorting"):
        slots = {path.stem for path in output.glob("slot_*.json")}
        expected = {"slot_1", "slot_2", "slot_3", "slot_4", "slot_6"} if name == "sorting" else set()
        require(slots == expected and (before / "slot_1.json").is_file(), f"{folder}: deletion")
        return
    if name not in ("journal", "spending", "language", "rat", "rage", "first", "double", "repeat",
                    "seeded", "revive", "water", "short", "blessed") and suite != "intro":
        return
    snapshot = read(output / "slot_1.json")
    dungeon = snapshot["dungeon"]
    hero = dungeon["hero"]
    if suite == "intro":
        progress = hero["milestones"]
        require(progress["readPages"] & 1 and "tutorialDoors" not in progress, f"{folder}: tutorial")
        return
    initial = read(before / "slot_1.json")
    require(initial["run"]["runId"] == snapshot["run"]["runId"], f"{folder}: wrong run")
    start = initial["dungeon"]
    old = start["hero"]
    if name in ("language", "journal"):
        require((dungeon["turnCount"], hero["cell"]) == (start["turnCount"], old["cell"]),
                f"{folder}: window advanced the game")
    if name == "language":
        require(read(output / "desktop.json")["Language"] == "zht" and dungeon["logs"] == start["logs"],
                f"{folder}: language or retained history")
    elif name == "journal":
        notes = hero["journalNotes"]
        require([n["title"] for n in notes] == ["route509", "one", "red"]
                and notes[0]["body"] == "[b]page5[/b]\n_x_" and notes[1]["depth"] == 1
                and notes[2]["definitionId"] == "potion_experience"
                and "potion_experience" not in hero["identifiedTypes"] and hero["keys"] == old["keys"]
                and len(hero["itemNotes"]) == 1 and hero["itemNotes"][0]["itemId"] == old["equippedWeapon"]["itemId"],
                f"{folder}: mixed notes or identification")
    elif name == "spending":
        require(old["gold"] == old["goldCollected"] == hero["goldCollected"] == 73 and hero["gold"] == 72
                and dungeon["turnCount"] > start["turnCount"], f"{folder}: purse and cumulative total")
    elif name == "rat":
        require(dungeon["turnCount"] == start["turnCount"] + 1 and hero["gold"] == hero["goldCollected"] == 7,
                f"{folder}: Rat King time or loot")
    elif name in ("revive", "water", "short", "blessed"):
        require(hero["hp"] == (5 if name == "blessed" else 20) and not hero.get("pendingResurrection"),
                f"{folder}: incomplete resurrection")
    else:
        floor = dungeon["floors"][-1]
        goo = [mob["hp"] for mob in floor["mobs"] if mob["kindId"] == "goo"]
        if name == "rage":
            require(floor["isLocked"] and len(goo) == 1 and 0 < goo[0] <= 50, f"{folder}: rage")
        else:
            require(not floor["isLocked"] and goo == [0] and hero["cell"] == 441
                    and hero["keys"] == [dict(depth=5, kindId="worn", count=1)], f"{folder}: boss or key")


def check_case(folder, identifier):
    suite, name, lang, size, zoom = CASES[identifier]
    plan = runs(suite, name, lang, zoom)
    result = read(folder / "result.json")
    require((result["case"], result["size"], result["lang"], result["zoom"]) == (identifier, size, lang, zoom),
            f"{folder}: wrong case metadata")
    require(len(plan) == len(result["runs"]), f"{folder}: process count")
    for index, ((script, args, expected), run) in enumerate(zip(plan, result["runs"]), 1):
        log = folder / f"{index}.log"
        require(run == dict(script=script, args=args, status=0, expected=expected, matched=True, errors=[]),
                f"{log}: unexpected exit or arguments")
        text = log.read_text(errors="replace")
        markers = [line for line in text.splitlines() if line.startswith("P509 PASS ")]
        require(markers == ["P509 PASS " + expected], f"{log}: missing, duplicate or wrong marker")
        for error in ("ERROR:", "FATAL:", "Unhandled exception", "Leaked unsafe", "ObjectDB instances leaked"):
            require(error not in text, f"{log}: {error}")
    shots = list((folder / "saves").glob("*.png"))
    needed = set()
    if suite == "intro":
        needed.update(("welcome", "locked-talents", "tutorial-menu", "map", "before-pickup", "pickup", "story", "read", "guide"))
    if name.startswith("log-"):
        needed.update(("resume", "messages", "history"))
    if name == "journal":
        needed.update(("limit", "resumed", "readback", "four"))
    if name == "language":
        needed.update(("languages-1", "shield-1", "languages-2", "shield-2"))
    if name == "spending":
        needed.update(("purse-before", "purse-after", "stats-restored"))
    require(shots or name in ("hero", "seventh", "talents", "toolbar"), f"{folder}: missing pictures")
    require(needed.issubset({s.stem for s in shots}), f"{folder}: missing checkpoint")
    for path in shots:
        picture(path, size)
    check_save(folder, suite, name)
    return len(plan), len(shots)


def audit(root, cases=None):
    selected = list(dict.fromkeys(cases or CASES))
    report = read(root / "report.json")
    require(not report["failed"] and len(report["cases"]) == len(selected)
            and set(selected) == set(report["cases"]), f"{root}: failed or incomplete case list")
    total = frames = 0
    for identifier in selected:
        count, images = check_case(root / identifier, identifier)
        total += count
        frames += images
    require(total == report["processes"], f"{root}: report process count")
    print(f"P509 AUDIT PASS {len(selected)} cases, {total} processes, {frames} screenshots")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folder", type=Path)
    parser.add_argument("--case", choices=CASES, action="append", help="Only when reviewing a deliberately partial suite.")
    options = parser.parse_args()
    audit(options.folder, options.case)
