"""Audit the P5-10 X11 pairs and the independent Godot control replay. Requires NumPy and Pillow."""
import argparse
import csv
import gzip
import json
import math
from pathlib import Path
import re
import xml.etree.ElementTree as ET

import numpy as np
from PIL import Image

from p505_evidence import GODOT, LANGUAGES, SIZES, check_frames, require
from p507_evidence import audit_output, paired_intents, summary_errors

SEED = 20260401
LABELS = {"eng": "Throwing Stone", "zhs": "投石", "zht": "石子"}
REQUESTS = ["WalkToCell", "ThrowItem", "WalkToCell", "PickUp", "RestStep"]
CAPTURES = """title about select warrior option input typed ok intro fold restore fold2 restore2 start stone
rest foldbag openbag normal last lastcancel hover0 edge0 hover1 edge1 restore-edge examine no-examine move
aim cancel reaim flight throw pickup pause returned list details continued wait pause2 end""".split()
# Used by p510_rejections to select the captured tokens for mutation.
INTENT = re.compile(r"Completed SubmitHeroIntent:(\w+)\. RunId=([a-f0-9]{32}); RequestId=([a-f0-9]{32}); "
                    r"Status=Accepted; ReasonCode=none; BeforeRevision=(\d+); AfterRevision=(\d+)\.")


def read(file):
    return json.loads(file.read_text(encoding="utf-8-sig"))


def inputs(folder, size):
    w, h = size
    previous, events = 0.0, []
    with (folder / "input.tsv").open(encoding="utf-8") as stream:
        for start, end, action in csv.reader(stream, delimiter="\t"):
            require(previous <= float(start) <= float(end) and math.isfinite(float(end)), "nonmonotonic input")
            previous = float(end)
            if not action.startswith("~"):
                events.append(action)
    require([a[1:] for a in events if a.startswith(("@", "#"))] == CAPTURES, "capture order")
    require(events.count("^20260401") == 1, "seed entry")
    # 在固定尺寸和 UI 布局下，独立核对输入坐标，不能只查截图文件名。
    toolbar = h - 190
    c, cy = w // 2, (111 if h == 400 else h // 2 + 11)
    sequence = f"""@start $initial {w-352},{h-84} @stone Escape m,201,155 @rest {w-24},{toolbar}
        @foldbag {w-24},{h-21} @openbag m,104,155 @normal {w-129},{toolbar} @last Escape @lastcancel
        m,{w-350},{toolbar} @hover0 {w-350},{toolbar} @edge0 Escape m,213,149
        m,{w-349},{toolbar} @hover1 {w-349},{toolbar} @edge1 Escape m,213,149 @restore-edge
        e @examine Escape @no-examine {c+32},{cy} @move {w-332},{toolbar} @aim Escape @cancel
        m,216,172 1 @reaim {c},{cy-32} #flight @throw {c},{cy-32} @pickup Escape @pause
        {c},{h//2+22} @returned $saved {c-112},{round(.528*h)} @list {c},{h//2-32} @details
        {c-60},{h//2+111} @continued space @wait Escape @pause2 {c},{h//2+22} @end $final alt+F4""".split()
    require(events[events.index("@start"):] == sequence, "wrong source, edge, cancel, throw or resume input")
    return events


def pixels(folder, size):
    w, h = size

    def frame(name):
        with Image.open(folder / (name + ".png")) as im:
            require(im.size == size and im.format == "PNG", f"bad frame {name}")
            return np.asarray(im.convert("RGB"), dtype=np.int16)

    def aim(image):
        r, g, b = image[-197:-40, 65:-374].transpose(2, 0, 1)
        return np.count_nonzero((r > 150) & (g < 71) & (b < 71))

    def selector(image):
        r, g, b = image[-162:-130, -130:-16].transpose(2, 0, 1)
        return np.count_nonzero((r > 115) & (g > 113) & (b < 51))

    def hair(image):
        r, g, b = image[:h // 2 + 41, w // 2 - 21:w // 2 + 22].transpose(2, 0, 1)
        rows, _ = np.where((r > 190) & (g > 48) & (g < 129) & (b < 73))
        require(len(rows) >= 48, "hero missing")
        return rows.min()

    def hint(image):
        return image[-254:-212, -350:-201]

    def changes(image):
        return int((np.abs(hint(image) - normal).max(axis=2) > 14).sum())

    def buttons(image):
        r, g, b = image[-60:-12, -346:-20].transpose(2, 0, 1)
        _, xs = np.where((r > 151) & (g < 65) & (b < 65))
        return int(np.ptp(xs)) + 1 if len(xs) else 0

    def count(image):
        digits = image[-212:-193, -350:-332]
        return np.count_nonzero(digits.min(axis=2) > 189)

    def story(image):
        return np.count_nonzero(image[h//2-131:h//2+132, w//2-179:w//2+180].min(axis=2) > 208)

    # 仅对这组种子、缩放和画面区域使用像素判据。数量另据存档和命令复核。
    normal = hint(frame("normal")).copy()
    hints, centers, digits, chapters = [], [], [], []
    for name in CAPTURES:
        image = frame(name)
        if name in ("intro", "fold", "restore", "fold2", "restore2"):
            chapters.append(story(image))
        if name in ("normal", "foldbag", "openbag"):
            centers.append(hair(image))
        if name in ("normal", "throw", "pickup", "continued"):
            digits.append(count(image))
        if name == "stone":
            require(buttons(image) == 240, "wrong button strip width")
        if name in ("last", "lastcancel"):
            require(selector(image) >= 25 if name == "last" else selector(image) == 0, "last slot selection")
        if name in ("hover0", "hover1"):
            hints.append(changes(image))
        if name in ("edge0", "edge1"):
            require(changes(image) == 0, f"stale tooltip at {name}")
        if name in ("edge0", "edge1", "aim", "reaim", "cancel", "throw"):
            require(aim(image) == (0 if name in ("cancel", "throw") else 212), f"wrong aiming state {name}")
    require(min(chapters[::2]) > 1800 and max(chapters[1::2]) < 200, f"story visibility {chapters}")
    y = h // 2 - 13
    require(centers == [y, y - 100, y - 100] if h == 400 else centers == [y] * 3, f"inventory offset {centers}")
    require(digits == [28, 32, 28, 28], f"stack glyphs {digits}")
    require(min(hints) >= 60, f"missing hover {hints}")
    return hints


def preferences(folder, lang, zoom):
    prefs = read(folder / "desktop.json")
    require(prefs["Language"] == lang and prefs["SystemFont"] is True and prefs["Zoom"] == zoom,
            "Godot language or requested zoom")


def java(folder, size, lang, zoom):
    for stage, turn, cell in [("initial", 0, 1037), ("saved", 4, 1005), ("final", 5, 1005)]:
        path = folder / stage
        prefs = {x.attrib["key"]: x.text for x in ET.parse(path / "settings.xml").findall("entry")}
        expected = dict(language=LANGUAGES[lang], scale=str(zoom), window_width=str(size[0]),
                        window_height=str(size[1]), system_font="true", music="false")
        require(all(prefs.get(k) == v for k, v in expected.items()), f"Java settings {stage}")
        with gzip.open(path / "game1/game.dat") as f:
            game = json.load(f)
        hero = game["hero"]
        stone, = [i for i in hero["inventory"] if i["__className"].endswith(".ThrowingStone")]
        require((game["version"], game["seed"], game["custom_seed"], game["depth"], game["duration"],
                 hero["class"], hero["HP"], hero["pos"], stone["quantity"], stone["quickslotpos"]) ==
                (937, SEED, str(SEED), 1, turn, "WARRIOR", 20, cell, 3, 0), f"Java slot {stage}")


def godot(folder, lang, zoom, turn, cell, revision):
    preferences(folder, lang, zoom)
    slot = read(folder / "slot_1.json")
    run, dungeon = slot["run"], slot["dungeon"]
    hero = dungeon["hero"]
    stone, = [i for i in hero["backpack"] if i["definitionId"] == "throwing_stone"]
    require((int(slot["random"]["rootSeedHex"], 16), hero["customSeed"], run["currentFloor"]["depth"],
             run["simulationNow"], run["stateRevision"], dungeon["turnCount"], hero["heroClassId"],
             hero["hp"], hero["cell"], stone["quantity"], hero["quickSlots"][0]["itemId"]) ==
            (SEED, str(SEED), 1, turn, revision, turn, "warrior", 20, cell, 3, stone["itemId"]), f"Godot slot {folder.name}")
    return run["runId"]


def requests(log, run):
    errors = summary_errors(log)
    if errors:
        raise ValueError(errors[0])
    results = paired_intents(log)
    require([row[0] for row in results] == REQUESTS and all(row[3:5] == ("Accepted", "none") for row in results),
            "unexpected or rejected intent")
    require({row[1] for row in results} == {run.replace("-", "")}, "wrong run")
    revisions = [(int(before), int(after)) for *_, before, after in results]
    require(revisions == [(i, i + 1) for i in (2, 3, 4, 5, 7)], "wrong revisions")


def scripted(base, name, size, lang, zoom):
    folder = base / name
    check_frames(folder, GODOT + " 03-folded 03-restored 04-examine edge-0 edge-1 edge-last hover-0 hover-1 stone",
                 "png", size)
    log = (base / (name + ".log")).read_text(encoding="utf-8-sig")
    lines, passed_at = audit_output(log, f"P5-10 DESKTOP PASS {name}")
    headers = [i for i, line in enumerate(lines) if "P510 requested=" in line]
    require(len(headers) == 1 and lines[headers[0]] == f"P510 requested={zoom} sample={name}", "wrong probe header")
    start, = headers
    # Probe output must finish before PASS. Keep normal shutdown logs for full error checking.
    for i, line in enumerate(lines):
        if i != start and (line.startswith(("P505 ", "P510 ")) or "Dispatching SubmitHeroIntentCommand" in line
                           or "Completed SubmitHeroIntent:" in line):
            require(start < i < passed_at, f"probe outside sample at line {i + 1}")
    require(log.count("P505 HUD scale=(2.0, 2.0) tile zoom=2") == 2
            and f"scale=(2.0, 2.0) title={LABELS[lang]} x3" in log, "HUD, detail scale or title")
    require(f"P510 first=[P: ({size[0]-350}.0, {size[1]-212}.0)" in log, "first slot rect")
    run = godot(folder / "saves", lang, zoom, 4, 1005, 6)
    requests(log, run)
    states = re.findall(r"^P505 state=(\[.*?\]) identity=(\[.*?\]) feedback=(\d+)", log, re.M)
    expected = [[0, 1037, 3]] * 4 + [[1, 1038, 3]] * 2 + [[2, 1038, 2], [4, 1005, 3], [4, 1005, 3], [5, 1005, 3]]
    require([json.loads(s[0]) for s in states] == expected and all(json.loads(s[1])[0] == run for s in states),
            "probe states or identity")
    require(states[-3][:2] == states[-2][:2] and states[-2][2] == "0", "resume replayed feedback")
    return run


def detail(folder):
    # 两倍 HUD 的投石正文位于右下角。只在同一客户端、同一语言内逐像素比较。
    with Image.open(folder / "stone.png") as image:
        w, h = image.size
        return image.crop((w - 300, h - 195, w - 62, h - 59)).convert("RGB").tobytes()


def check_detail(crops, client, language, folder):
    sample = detail(folder)
    known = crops.setdefault(client, {})
    if language in known:
        require(sample == known[language], f"{client} detail changed within {language}")
    else:
        require(sample not in known.values(), f"{client} reused detail across languages")
        known[language] = sample


def audit(pairs, controls):
    seen, crops = set(), {}
    for w, h in (*SIZES, (960, 600)):
        zoom = 3 if w == 960 else 2
        for lang in LANGUAGES:
            name = f"{w}x{h}-{lang}"
            try:
                size = w, h
                script_id = scripted(controls, name, size, lang, zoom)
                check_detail(crops, "godot", lang, controls / name)
                pair = pairs / name
                traces, hints = [], []
                for client in ("java", "godot"):
                    d = pair / client
                    require((d / "exit.log").read_text().strip() == "0", f"{client} exit")
                    traces.append(inputs(d, size))
                    hints.append(pixels(d, size))
                    check_detail(crops, client, lang, d)
                require(traces[0] == traces[1], "different inputs")
                java(pair / "java", size, lang, zoom)
                d = pair / "godot"
                initial = godot(d / "initial", lang, zoom, 0, 1037, 2)
                saved = godot(d / "saved", lang, zoom, 4, 1005, 6)
                final = godot(d / "final", lang, zoom, 5, 1005, 8)
                require(initial == saved == final and len(seen | {script_id, saved}) == len(seen) + 2, "run identity")
                seen.update((script_id, saved))
                requests((d / "app.log").read_text(encoding="utf-8-sig"), saved)
                print(name, "hover", *hints, "native", saved, "controls", script_id, flush=True)
            except (ValueError, OSError, IndexError, KeyError, ET.ParseError) as exc:
                raise SystemExit(f"{name}: {exc}") from exc
    print("P510 EVIDENCE PASS 12 pairs + 12 control runs")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("pairs", type=Path)
    parser.add_argument("controls", type=Path)
    args = parser.parse_args()
    audit(args.pairs, args.controls)
