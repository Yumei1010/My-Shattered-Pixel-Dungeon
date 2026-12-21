"""Audit P5-05-A-01 paired evidence without launching either game. Requires Pillow."""
import csv
import gzip
import json
from pathlib import Path
import re
import sys
import xml.etree.ElementTree as ET

from PIL import Image

SIZES = ((720, 400), (1152, 720), (1280, 720))
LANGUAGES = {"zhs": "zh", "zht": "zh-hant", "eng": "en"}
STEAM = "title select warrior intro entry walk aim cancel reaim throw pickup menu returned slots details continued"
GODOT = ("01-title 01-about 02-warrior 02-seeded 03-story 04-start 05-aim 06-cancel "
         "07-thrown 08-recovered 09-pause 10-list 11-details 12-resumed")


def require(ok, message):
    if not ok:
        raise ValueError(message)


def check_frames(folder, steps, extension, size):
    for step in steps.split():
        path = folder / f"{step}.{extension}"
        with Image.open(path) as image:
            require(image.size == size, f"{path}: {image.size} != {size}")
            image.load()


def steam(folder, size):
    outer = (size[0] + 2, size[1] + 32)
    settings, = (folder / "profile").rglob("settings.xml")
    options = {entry.attrib["key"]: entry.text for entry in ET.parse(settings).findall("entry")}
    expected = {"language": LANGUAGES[folder.name.rsplit("-", 1)[1]], "system_font": "true",
                "scale": "2", "window_width": str(size[0]), "window_height": str(size[1])}
    require(all(options.get(k) == v for k, v in expected.items()), "Steam settings mismatch")
    check_frames(folder, STEAM, "jpg", outer)
    with (folder / "trace.tsv").open(encoding="utf-8") as stream:
        trace = list(csv.reader(stream, delimiter="\t"))
    # Allow extra observations while the screen fades.
    steps = iter(row[0] for row in trace)
    require(all(step in steps for step in STEAM.split()), "Missing or out-of-order Steam step")
    previous = 0
    for label, action, width, height, start, end, capture in trace:
        require((int(width), int(height)) == outer and previous <= int(start) <= int(end) <= int(capture), label)
        previous = int(capture)
    save, = (folder / "profile").rglob("game.dat")
    with gzip.open(save) as stream:
        game = json.load(stream)
    hero = game["hero"]
    rock, = (i for i in hero["inventory"] if i["__className"].endswith(".ThrowingStone"))
    require((hero["class"], hero["HP"], game["depth"], game["duration"], rock["quantity"],
             rock["quickslotpos"]) == ("WARRIOR", 20, 1, 4, 3, 0), "Steam save mismatch")
    return game["version"], game["seed"], hero["pos"]


def godot(base, sample, size):
    folder = base / "godot" / sample
    prefs = json.loads((folder / "saves/desktop.json").read_text(encoding="utf-8-sig"))
    require(prefs["Language"] == sample.rsplit("-", 1)[1] and prefs["SystemFont"] is True
            and prefs["Zoom"] == 2, "Godot settings mismatch")
    check_frames(folder, GODOT, "png", size)
    log = (base / f"{sample}.log").read_text(encoding="utf-8-sig")
    if "P505 examine=" in log:
        check_frames(folder, "03-folded 03-restored 04-examine", "png", size)
    require(f"P505 sample={sample} seed=20260401 display=Windows" in log, "Wrong client")
    require(f"P5-05 DESKTOP PASS {sample}" in log, "Missing pass marker")
    require(not re.search(r"ERROR:|were leaked|still in use at exit", log), "Engine error or leak")
    require(log.count("Dispatching command: SubmitHeroIntentCommand.") == 5, "Wrong intent count")
    events = re.findall(r"^Feedback \d+ \S+/\d+ turn=\d+ (\w+)", log, re.M)
    require(events == ["HeroMoved", "ProjectileThrown", "HeroMoved", "ItemPickedUp"], str(events))
    data = json.loads((folder / "saves/slot_1.json").read_text(encoding="utf-8-sig"))
    hero = data["dungeon"]["hero"]
    require(int(data["random"]["rootSeedHex"], 16) == 20260401 and hero["heroClassId"] == "warrior"
            and data["run"]["currentFloor"]["depth"] == 1, "Wrong Godot run")
    rock, = (i for i in hero["backpack"] if i["definitionId"] == "throwing_stone")
    require((hero["hp"], hero["cell"], data["dungeon"]["turnCount"], rock["quantity"]) ==
            (20, 1005, 4, 3), "Godot save mismatch")
    require(hero["quickSlots"][0]["itemId"] == rock["itemId"], "Unbound stone")
    run = data["run"]["runId"]
    snapshots = re.findall(r"^P505 state=(\[.*?\]) identity=(\[.*?\]) feedback=(\d+)", log, re.M)
    require(len(snapshots) == 7 and all(json.loads(row[1])[0] == run for row in snapshots),
            "Inconsistent run IDs")
    expected = [[0, 1037, 3], [1, 1038, 3], [1, 1038, 3], [2, 1038, 2],
                [4, 1005, 3], [4, 1005, 3], [5, 1005, 3]]
    require([json.loads(row[0]) for row in snapshots] == expected, "Wrong turn, cell or stone count")
    require(snapshots[-3][:2] == snapshots[-2][:2] and snapshots[-2][2] == "0", "Resume mismatch")
    return run


def main(base):
    print("sample\tsteam_version\tsteam_seed\tsteam_cell\tgodot_run")
    for size in SIZES:
        for lang in LANGUAGES:
            sample = f"{size[0]}x{size[1]}-{lang}"
            try:
                print(sample, *steam(base / "steam" / sample, size), godot(base, sample, size), sep="\t")
            except (ValueError, KeyError, OSError, IndexError, ET.ParseError) as error:
                raise SystemExit(f"{sample}: {error}") from error


if __name__ == "__main__":
    main(Path(sys.argv[1]) if len(sys.argv) > 1 else
         Path(__file__).resolve().parents[2] / "artifacts/p5/P5-05-A-01")
