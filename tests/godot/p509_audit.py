"""Read-only review of P5-09 runs. Default to the full suite, even if the report omits cases."""
import argparse
import json
import math
import re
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


def check_flight(log, text, button, size):
    # Recompute the projection from the two observed positions, independently of the pass marker.
    rows = [line for line in text.splitlines() if line.startswith("P509 FLIGHT ")]
    require(len(rows) == 1, f"{log}: expected one pickup trajectory")
    pair = r"\(([^,]+), ([^)]+)\)"
    match = re.fullmatch(rf"P509 FLIGHT {button} start={pair} point={pair} target={pair} error=(\S+)", rows[0])
    require(match, f"{log}: wrong pickup destination or missing coordinates")
    x, y, px, py, tx, ty, reported = map(float, match.groups())
    width, height = map(int, size.split("x"))
    dx, dy = tx - x, ty - y
    length = math.hypot(dx, dy)
    require(0 <= tx < width and 0 <= ty < height and math.isfinite(length) and length > 0,
            f"{log}: invalid pickup destination")
    advance = ((px - x) * dx + (py - y) * dy) / length
    offset = abs((px - x) * dy - (py - y) * dx) / length
    require(0 < advance <= length + .01 and offset <= 1 and 0 <= reported <= 1 and abs(reported - offset) < .01,
            f"{log}: pickup missed {button}")


def check_save(folder, suite, name):
    output = folder / "saves"
    before = folder / "before"
    if name in ("menu", "restart"):
        profile = read(output / "profile" / "progress.json")
        lost = "slot_3.json" if name == "restart" else "slot_1.json"
        old_id = read(before / lost)["run"]["runId"]
        require(profile["Games"] == len(profile["Rankings"]) == 1 and profile["Wins"] == 0,
                f"{folder}: wrong number of ranked games")
        entry = profile["Rankings"][0]
        require(profile["LastGame"] == entry["Id"] == old_id and not entry["Won"]
                and [entry[k] for k in ("Progress", "Treasure", "Exploration", "Boss", "Quest")] == [65, 68, 0, 0, 0],
                f"{folder}: incorrect death record or score")
        require(not (output / lost).exists()
                and (before / "slot_2.json").read_bytes() == (output / "slot_2.json").read_bytes(),
                f"{folder}: incorrect slot cleared")
        if name == "restart":
            new = read(output / "slot_1.json")
            require(new["run"]["runId"] != old_id and new["dungeon"]["turnCount"] == 0,
                    f"{folder}: old run resumed after restart")
        return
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
        profile = read(output / "profile" / "progress.json")
        require(progress["readPages"] == profile["ReadPages"] == 3 and "tutorialDoors" not in progress,
                f"{folder}: introduction or nested guide not recorded")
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
        require([n["title"] for n in notes] == ["route509" + "W" * 42, "one", "red"]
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


def checkpoints(suite, name):
    # Each replay has its own required frames. A stray screenshot cannot replace a missing step.
    if suite == "intro":
        return set(("welcome lock-mage lock-rogue lock-huntress lock-duelist lock-cleric warrior two-tabs "
                    "locked-talents intro map tutorial-menu before-pickup flight pickup story status read guide missing-page "
                    "equipment consumables").split())
    if suite == "update":
        return {"update", "changes"}
    if suite == "bindings":
        return {"same", "conflict", "tip"}
    if name.startswith("log-"):
        return {"resume", "messages", "history"}
    if name.startswith("level-") or name in ("hero", "talents"):
        required = {"talents", "detail", "remembered"}
        if name.startswith("level-"):
            required.add("level-up")
        if name == "hero":
            required.add("tab-down")
        return required
    if name in ("toolbar", "seventh"):
        return {"toolbar", "edge-0", "edge-1"} | ({"key-6"} if name == "seventh" else set())
    if name in ("natural", "custom", "cooldown", "legacy", "barrier", "points", "shuffle", "max"):
        extras = {"points": {"rank-0", "rank-1", "rank-2"}, "max": {"rank-2"}, "shuffle": {"ShuffleOne", "ShuffleAll"}}
        return {"details", "stats", "effect", "icon"} | extras.get(name, set())
    if name in ("duplicate", "long-seed"):
        extra = {"duplicate-20 260 401", "duplicate-aaa-bsi-taf"} if name == "duplicate" else set()
        return {"options", "selected", "intro", "custom", "new-details"} | extra
    if name in ("first", "double", "seeded", "repeat"):
        extra = {"banner", "clear"} if name == "first" else set()
        return {"lock", "locked", "earned", "flight", "local", "global", "badge-description", "reload"} | extra
    if name in ("revive", "water", "short"):
        return {"choice", "picker", "warning", "revived", "resumed"} | (set() if name == "short" else {"selected"})
    if name in ("invalid", "delete"):
        return {"initial", "confirm", "empty"}
    return set({
        "drag": "drag-out",
        "turn-dial": "half-turn full-turn",
        "icons": "details stats effect icon icons",
        "catalog": "rings consumables end-0 end-1",
        "badge-scroll": "local scrolled",
        "journal": ("choose-Floor choose-Type choose-Inventory input-Text input-Floor input-Type input-Inventory "
                    "where five limit written resumed readback four"),
        "badges": ("title-badges death_from_hunger unlock_mage catalog-0 catalog-1 catalog-2 catalog-3 "
                   "catalog-mages_staff catalog-worn_shortsword"),
        "language": ("language-1 language-2 languages-1 languages-2 shield-1 shield-2 "
                     "status-1-eng status-2-eng status-1-zht status-2-zht"),
        "gated": "options locked-ChallengeOption locked-DailyOption locked-SeedOption",
        "spending": "before-details after-details purse-before purse-after stats-restored",
        "sorting": "levels recent recent-reload released",
        "rat": "awake busy again flight pickup reload",
        "rage": "locked lock rage reload",
        "door": "secret found",
        "blessed": "revived resumed",
        "menu": "fade death menu ranking record score talents items badges",
        "restart": "fade death menu selected new",
    }[name].split())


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
        if suite == "intro" and "--read" in args:
            steps = [line for line in text.splitlines() if line.startswith("P509 GUIDE ")]
            require(steps == ["P509 GUIDE 3 wheel steps = 30"], f"{log}: incorrect guide scroll distance")
        if "--pickup" in args or name in ("first", "double", "seeded", "repeat", "rat"):
            check_flight(log, text, "BackpackToolButton" if name == "rat" else "HudJournalButton", size)
        for error in ("ERROR:", "FATAL:", "Unhandled exception", "Leaked unsafe", "ObjectDB instances leaked"):
            require(error not in text, f"{log}: {error}")
    shots = list((folder / "saves").glob("*.png"))
    needed = checkpoints(suite, name)
    missing = needed.difference(path.stem for path in shots)
    require(not missing, f"{folder}: missing checkpoints {sorted(missing)}")
    if suite in ("intro", "update", "bindings"):
        prefs = read(folder / "saves" / "desktop.json")
        # The Chinese first launch has no preferences file. Other fixtures supply a legacy zoom.
        expected_zoom = None if suite == "intro" and lang == "zhs" else zoom
        require((prefs["Language"], prefs["Zoom"], prefs["UiScalePercent"], prefs["Version"], prefs["Intro"])
                == (lang, expected_zoom, None, 2, False), f"{folder}: language, zoom or version acknowledgement")
        if suite == "bindings":
            require(prefs["Bindings"]["inventory"] == [71, 73], f"{folder}: expected G and I after restart")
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
