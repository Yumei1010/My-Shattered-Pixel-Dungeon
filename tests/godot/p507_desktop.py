"""Check paired 4.0.4 Java desktop and Godot saves from isolated P5-07 runs."""
import argparse
import csv
import gzip
import json
from pathlib import Path
from uuid import UUID

from p507_camera import check_camera
from p507_evidence import STEP, USE, WALK, audit_sequence


def read(path):
    with (gzip.open(path, "rt", encoding="utf-8") if path.suffix == ".dat"
          else path.open(encoding="utf-8-sig")) as stream:
        return json.load(stream)


def check_game(game, slot, depth=1):
    hero, dungeon = game["hero"], slot["dungeon"]
    if (game["version"], game["depth"], hero["class"], slot["run"]["currentFloor"]["depth"],
            dungeon["hero"]["heroClassId"]) != (937, depth, "WARRIOR", depth, "warrior"):
        raise ValueError(f"Expected Java build 937 and two warriors on floor {depth}")


def check_entrance(folder):
    game = read(folder / "java/game.dat")
    level = read(folder / "java/depth1.dat")["level"]
    slot = read(folder / "godot/slot_1.json")
    check_game(game, slot)
    dungeon = slot["dungeon"]
    floor = dungeon["floors"][0]
    if (game["seed"] != 494175135946 or int(slot["random"]["rootSeedHex"], 16) != game["seed"]
            or (game["duration"], dungeon["turnCount"], slot["run"]["simulationNow"]) != (0, 0, 0)
            or game["hero"]["pos"] != 476 or dungeon["hero"]["cell"] != 476
            or floor["entranceCell"] != 476 or len(floor["visible"]) != 1320 or not floor["visible"][476]
            or sum(floor["visible"]) != 47 or floor["visible"] != floor["visited"]):
        raise ValueError("Expected the initial CJN-SKV-JPY observation at 476")
    for data in (level, floor):
        if (data["width"], data["height"]) != (40, 33):
            raise ValueError("Unexpected floor dimensions")
    for java, godot in (("map", "terrain"), ("visited", "visited"), ("mapped", "mapped")):
        if len(level[java]) != 1320 or len(floor[godot]) != 1320:
            raise ValueError(f"Incomplete {godot}")
        for cell, (left, right) in enumerate(zip(level[java], floor[godot])):
            if left != right:
                raise ValueError(f"{godot} differs at {cell}: Java {left}, Godot {right}")
    print("Entrance: 1320 cells agree on terrain, visited and mapped; 47 visited")


def check_log(raw, run_id, intents, *, rejected_index=None):
    run = UUID(run_id).hex
    commits = [(i, line) for i, line in enumerate(raw.splitlines()) if "Completed CommitRunSuspendCommand." in line]
    if len(commits) != 1 or f"RunId={run}." not in commits[0][1]:
        raise ValueError("Expected a single matching save commit")
    audit_sequence(raw, "desktop", intents, commits[0][0], run_id=run, rejected_index=rejected_index)


def displacement(first, last, width):
    y, x = divmod(first, width)
    end_y, end_x = divmod(last, width)
    return end_x - x, y - end_y


def check_route(folder, action, godot_result, java_result=None):
    game, end = (read(folder / stage / "java/game.dat") for stage in ("before", "after"))
    level, last = (read(folder / stage / "java/depth1.dat")["level"] for stage in ("before", "after"))
    slot, saved = (read(folder / stage / "godot/slot_1.json") for stage in ("before", "after"))
    check_game(game, slot)
    check_game(end, saved)
    initial, final = slot["dungeon"], saved["dungeon"]
    start, dest = initial["hero"], final["hero"]
    if ((level["width"], last["width"], initial["floors"][0]["width"], final["floors"][0]["width"]) != (37, 37, 33, 33)
            or (game["hero"]["pos"], start["cell"]) != (267, 1037)
            or slot["random"]["rootSeedHex"] != saved["random"]["rootSeedHex"]
            or game["seed"] != end["seed"] or slot["run"]["runId"] != saved["run"]["runId"]
            or (game["duration"], initial["turnCount"], slot["run"]["simulationNow"]) != (0, 0, 0)
            or (game["hero"]["HP"], start["hp"], end["hero"]["HP"], dest["hp"]) != (20, 20, 20, 20)
            or saved["run"]["simulationNow"] != final["turnCount"]):
        raise ValueError(f"{folder.name}: different run, time or health")
    check_targets(folder.name, level, initial["floors"][0])
    if folder.name != "mapped":
        check_targets(folder.name, last, final["floors"][0])
    left = (end["duration"], *displacement(game["hero"]["pos"], end["hero"]["pos"], level["width"]))
    right = (final["turnCount"], *displacement(start["cell"], dest["cell"], initial["floors"][0]["width"]))
    if right != godot_result or left != (java_result or godot_result):
        raise ValueError(f"{folder.name}: unexpected (turns, east, north): Java {left}, Godot {right}")
    check_log((folder / "godot.log").read_text(encoding="utf-8-sig"), slot["run"]["runId"],
              [action] * godot_result[0])
    if folder.name in ("diagonal", "arrows", "roll"):
        for side in ("java", "godot"):
            check_trace(folder / side, folder.name)
    label = "MATCH" if left == right else "DIFFERENCE"
    print(f"{label} {folder.name}: Java {left}, Godot {right}")


def check_trace(folder, name):
    """Both cameras track a fixed door. Account for the different initial camera offsets."""
    keys = read(folder / "input.json")
    up, right = ("Up", "Right") if name == "arrows" else ("w", "d")
    roll = name == "roll"
    order = [right, up, up, right] if roll else [up, right, up, right]
    if ([(key, down) for _, key, down in keys] != list(zip(order, (1, 1, 0, 0)))
            or any(a[0] >= b[0] for a, b in zip(keys, keys[1:]))):
        raise ValueError(f"{folder}: unexpected input order")
    with (folder / "trace.tsv").open(encoding="utf-8") as stream:
        frames = [(int(row["ms"]), int(row["east_px"]), int(row["north_px"]))
                  for row in csv.DictReader(stream, delimiter="\t")]
    if (not frames or keys[0][0] < 0 or frames[0][0] < 0 or frames[-1][0] <= keys[-1][0]
            or any(a[0] >= b[0] for a, b in zip(frames, frames[1:]))):
        raise ValueError(f"{folder}: incomplete or unordered camera trace")
    steps = [(1, 0), (2, 1), (3, 2), (4, 3)] if roll else [(1, 1), (2, 2), (3, 3), (4, 3), (5, 3)]
    _, x, y = frames[0]
    it = iter(frames)
    for east, north in steps:
        if not any(abs(dx - x - 32 * east) < 16 and abs(dy - y - 32 * north) < 16 for _, dx, dy in it):
            raise ValueError(f"{folder}: missing camera movement near ({east}, {north})")
    if frames[-1][1:] != (x + steps[-1][0] * 32, y + steps[-1][1] * 32):
        raise ValueError(f"{folder}: camera ended at the wrong cell")


def read_pair(folder, depth):
    game = read(folder / "java/game.dat")
    slot = read(folder / "godot/slot_1.json")
    check_game(game, slot, depth)
    return game, slot


def check_tome(folder):
    game, slot = read_pair(folder / "before", 1)
    run_id = slot["run"]["runId"]
    for stage, charge, bound in (("before", 3, False), ("bound", 1, True), ("after", 1, False)):
        current, save = read_pair(folder / stage, 1)
        java = current["hero"]["artifact"]
        godot = save["dungeon"]["hero"]["equippedArtifact1"]
        spell = "class com.shatteredpixel.shatteredpixeldungeon.actors.hero.spells.HolyWeapon"
        if (current["seed"] != game["seed"] or save["run"]["runId"] != run_id
                or save["random"]["rootSeedHex"] != slot["random"]["rootSeedHex"]
                or (current["duration"], save["run"]["simulationNow"], save["dungeon"]["turnCount"]) != (0, 0, 0)
                or not java["__className"].endswith(".HolyTome") or godot["definitionId"] != "holy_tome"
                or (java["charge"], godot["curCharges"]) != (charge, charge)
                or java.get("quick_cls") != (spell if bound else None)
                or godot["artifact"].get("quickSpell") != (13 if bound else None)):
            raise ValueError(f"Unexpected tome charge, binding or time at {stage}")
    for stage, actions in (("bound", [USE, USE]), ("after", [USE])):
        check_log((folder / stage / "godot.log").read_text(encoding="utf-8-sig"), run_id, actions)
    print("MATCH tome: bound, cast, restored, unbound at zero time; 3 -> 1 charge")


def java_field(level, name):
    return {blob["start"] + i: value for blob in level["blobs"] if blob["__className"].endswith(name)
            for i, value in enumerate(blob.get("cur", [])) if value}


def check_fire(folder):
    """Each row checks a separate load, action sequence and save, including zero-cost rejections."""
    name = folder.name
    inside = name == "inside"
    origin = 1495 if inside else 1425
    blocked = name in ("step", "click")
    throwing = name in ("inside", "pure", "frost", "wait")
    actions = {"step": [STEP], "click": [WALK], "adjacent": ["RestStep"] * 3,
               "wait": ["RestStep", "ThrowItem"]}.get(name, ["ThrowItem"])
    steps = [("before", []), ("saved" if throwing and not inside else "after", actions)]
    if throwing and not inside:
        steps.append(("after", [STEP]))
    run_id, seed, root_seed = None, None, None
    for stage, intents in steps:
        root = folder / stage
        game, slot = read_pair(root, 2)
        level = read(root / "java/depth2.dat")["level"]
        dungeon = slot["dungeon"]
        hero, floor = dungeon["hero"], dungeon["floors"][-1]
        if stage == "before":
            seed, run_id, root_seed = game["seed"], slot["run"]["runId"], slot["random"]["rootSeedHex"]
        else:
            check_log((root / "godot.log").read_text(encoding="utf-8-sig"), run_id, intents,
                      rejected_index=0 if blocked else None)
        cleared = throwing and stage != "before"
        crossed = cleared and stage == "after" and not inside
        turn = 2 + (0 if blocked or stage == "before" else len(actions) + int(crossed))
        cell = 1460 if crossed else origin
        if (game["seed"] != seed or slot["run"]["runId"] != run_id or slot["random"]["rootSeedHex"] != root_seed
                or (game["duration"], slot["run"]["simulationNow"], dungeon["turnCount"]) != (turn, turn, turn)
                or (game["hero"]["pos"], hero["cell"]) != (cell, cell)
                or (level["width"], floor["width"], floor["depth"]) != (35, 35, 2)
                or level["map"] != floor["terrain"] or level["visited"] != floor["visited"]
                or level["mapped"] != floor["mapped"]):
            raise ValueError(f"{name}/{stage}: unexpected run, position, time or floor")
        wall = set() if cleared else set(range(1460, 1467))
        ice = {}
        if cleared and name != "pure":
            cells = (1495, 1496, 1530, 1531) if inside else (1390, 1391, 1425, 1426)
            ice = dict.fromkeys(cells, 9 - int(crossed))
        if (set(java_field(level, "$EternalFire")) != wall
                or set(map(int, floor.get("liquidFire") or {})) != wall
                or floor.get("fireExtinguished", False) != cleared
                or java_field(level, ".Freezing") != ice
                or {int(c): v for c, v in (floor.get("freezing") or {}).items()} != ice):
            raise ValueError(f"{name}/{stage}: wrong fire or ice cells")
        java = {b["__className"].split(".")[-1]: b for b in game["hero"]["buffs"]}
        buffs = {b["kindId"]: b["remaining"] for b in hero["buffs"]}
        ticks = turn - 2 if name in ("adjacent", "frost", "wait") else 0
        burning = 3 - int(crossed) if ticks else None
        chill = 2 if inside and cleared else None
        if (java.get("Burning", {}).get("left") != burning or buffs.get("burning") != burning
                or java.get("Chill", {}).get("time") != chill or buffs.get("chill") != chill
                or any(not ticks <= 100 - hp <= 3 * ticks for hp in (game["hero"]["HP"], hero["hp"]))):
            raise ValueError(f"{name}/{stage}: unexpected status or damage range")
    print(f"MATCH fire/{name}: time {turn}, cell {cell}, HP Java {game['hero']['HP']}, Godot {hero['hp']}")


def check_targets(name, level, floor):
    """A zero-turn menu only counts if the intended object is still there."""
    if name == "mapped":
        if any(not side["mapped"][cell] or side["visited"][cell]
               for side, cell in ((level, 277), (floor, 1047))):
            raise ValueError("Destination was not mapped and unvisited")
    elif name in ("mimic", "ebony"):
        expected = [("EbonyMimic", "mimic", 6)] if name == "ebony" else [
            ("Mimic", "mimic", 0), ("GoldenMimic", "golden_mimic", 0), ("CrystalMimic", "mimic", 5)]
        for i, (kind, kind_id, variant) in enumerate(expected):
            if not (any(m["pos"] == 268 + i and m["__className"].endswith("." + kind)
                        and m["state"] == "PASSIVE" for m in level["mobs"])
                    and any(m["cell"] == 1038 + i and m["kindId"] == kind_id and m["variant"] == variant
                            and m["isHiddenMimic"] for m in floor["mobs"])):
                raise ValueError(f"Missing concealed {kind}")
    elif name == "heap":
        if not (any(h["pos"] == 268 and h["type"] == "CHEST" for h in level["heaps"])
                and any(h["cell"] == 1038 and h["kindId"] == "chest" for h in floor["heaps"])):
            raise ValueError("Missing chest")
    elif name == "stack":
        if not (any(p["pos"] == 268 and p["__className"].endswith(".Starflower") for p in level["plants"])
                and any(h["pos"] == 268 and h["items"][0]["__className"].endswith(".PotionOfHealing")
                        for h in level["heaps"])
                and any(p["cell"] == 1038 and p["kindId"] == "starflower" for p in floor["plants"])
                and any(i["cell"] == 1038 and i["definitionId"] == "potion_healing" for i in floor["items"])):
            raise ValueError("Expected a potion and starflower in one cell")


def check_spent_mine(level, floor):
    for traps, field in ((level["traps"], "pos"), (floor["traps"], "cell")):
        states = {t[field]: (t["active"], t["visible"]) for t in traps}
        if states.get(1204) != (False, True) or states.get(1257) != (True, True):
            raise ValueError("Expected a revealed spent mine and a live adjacent mine")
    java = [item for h in level["heaps"] if h["pos"] == 1204 and h["seen"] for item in h["items"]]
    ours = [item for item in floor["items"] if item["cell"] == 1204]
    if (len(java) != 1 or not java[0]["__className"].endswith(".ThrowingSpear")
            or len(ours) != 1 or ours[0]["definitionId"] != "throwing_spear"
            or floor["terrain"][1151] != 9 or not floor["visible"][1204]):
        raise ValueError("Expected a single spear on the visible mine and embers at the door")


def check_view(folder, depth, start, cell, hp, intents=()):
    """Compare the input masks and clocks separately from the visual review."""
    name = folder.name
    identity = health = None
    stages = ("before", "after", "restored") if name == "controlled" else ("before", "after")
    for stage in stages:
        after = stage != "before"
        game, save = read_pair(folder / stage, depth)
        level = read(folder / stage / f"java/depth{depth}.dat")["level"]
        dungeon = save["dungeon"]
        hero, floor = dungeon["hero"], dungeon["floors"][-1]
        run = (game["seed"], save["run"]["runId"], save["random"]["rootSeedHex"])
        if after:
            log = "resume.log" if stage == "restored" else "godot.log"
            check_log((folder / log).read_text(encoding="utf-8-sig"), run[1], [] if stage == "restored" else intents)
        else:
            identity = run
        turns = len(intents) if after else 0
        # Search costs two time units and submits one command.
        duration = start + turns + int(after and "SearchAround" in intents)
        position = cell + (2 if after and name == "grass" else 0)
        if (run != identity or (game["duration"], save["run"]["simulationNow"]) != (duration, duration)
                or dungeon["turnCount"] != start + turns or (game["hero"]["pos"], hero["cell"]) != (position, position)
                or (level["width"], level["height"]) != (floor["width"], floor["height"]) or floor["depth"] != depth):
            raise ValueError(f"{name}/{stage}: wrong run, clock, position or floor")
        size = floor["width"] * floor["height"]
        for key, other in (("map", "terrain"), ("visited", "visited"), ("mapped", "mapped")):
            if len(level[key]) != size or len(floor[other]) != size:
                raise ValueError(f"{name}/{stage}: incomplete {key}")
            changes = [(c, a, b) for c, (a, b) in enumerate(zip(level[key], floor[other], strict=True)) if a != b]
            # One remote gnoll trampled tall grass outside the explosion. Record this exact difference.
            expected = [(1362, 15, 2)] if after and name == "explosion" and key == "map" else []
            if changes != expected:
                raise ValueError(f"{name}/{stage}: {key} differs: {changes[:3]}")
        previous = health
        health = (game["hero"]["HP"], hero["hp"])
        if stage == "restored" and health != previous:
            raise ValueError("Reload repeated or reversed blast damage")
        if not after or name not in ("attack", "explosion", "controlled"):
            if health != (hp, hp):
                raise ValueError(f"{name}/{stage}: unexpected damage")
        elif not all(0 < value < hp for value in health):
            raise ValueError(f"{name}: missing hit or unexpected death")
        if name == "torch":
            light = [b["time"] for b in game["hero"]["buffs"] if b["__className"].endswith(".Light")]
            buffs = [b["remaining"] for b in hero["buffs"] if b["kindId"] == "light"]
            if (light != buffs or light != ([249] if after else [])
                    or floor["visible"][756:759] != [True, after, False]):
                raise ValueError("Expected a torch and exactly one more tile of sight to the east")
        if name == "grass" and floor["terrain"][707] != (2 if after else 15):
            raise ValueError("Wrong trampled grass state")
        if name in ("mind", "expired"):
            active = name == "mind"
            if not floor["visited"][394] or floor["visible"][394:397] != [active, active, False]:
                raise ValueError("Wrong remembered pool or mind vision boundary")
        if name.startswith("fog-") and (floor["visited"][1099:1102] != [False, True, False]
                                        or floor["mapped"][1099:1102] != [False, False, True]
                                        or any(floor["visible"][1099:1102])):
            raise ValueError("Expected consecutive unknown, visited and mapped-only cells")
        if name.startswith("rockfall"):
            java = {t["pos"]: t for t in level["traps"]}
            ours = {t["cell"]: t for t in floor["traps"]}
            if (not java[895]["__className"].endswith(".RockfallTrap") or ours[895]["kindId"] != "rockfall"
                    or floor["terrain"][895] != (19 if after else 18) or not floor["visible"][895]
                    or any(t[895]["active"] == after or not t[895]["visible"] or not t[975]["active"]
                           or t[975]["visible"] for t in (java, ours))):
                raise ValueError(f"{name}/{stage}: rockfall or intervening hidden trap changed unexpectedly")
        if name in ("mine", "flock", "explosion", "controlled"):
            target = 975 if name == "flock" else 1204
            traps = {t["pos"]: (t["active"], t["visible"]) for t in level["traps"]}
            ours = {t["cell"]: (t["active"], t["visible"]) for t in floor["traps"]}
            if traps[target] != (not after or name == "mine", after) or traps[target] != ours[target]:
                raise ValueError(f"{name}: wrong trap state")
            if name in ("explosion", "controlled") and after:
                check_spent_mine(level, floor)
    label = "DIFFERENCE" if name == "explosion" else "MATCH"
    print(f"{label} views/{name}: time {duration}, cell {position}, visited {sum(floor['visited'])}, "
          f"HP Java {health[0]}, Godot {health[1]}" + (", terrain 1362: 15 vs 2" if name == "explosion" else ""))


def hud_samples(folder):
    """Read the top scanline of the 20 HP bar, outside the text, at 960 x 600 and 2x."""
    from PIL import Image

    for file in sorted(folder.glob("*.png")):
        with Image.open(file) as image:
            if image.size != (960, 600):
                raise ValueError(f"Unexpected combat window size at {file}")
            pixels = image.convert("RGB").load()
            hp = shield = 0
            for x in range(60, 314):
                _, green, blue = pixels[x, 560]
                hp += abs(green - 80) <= 1 and abs(blue - 57) <= 1
                shield += green > 200 and blue > 200
            # In this room the yellow dodge label is the only gold text above the hero.
            yellow = sum(r > 200 and g > 180 and b < 65 for x in range(402, 555) for y in range(212, 304)
                         for r, g, b in (pixels[x, y],))
            yield int(file.stem), round(hp * 20 / 254), round(shield * 20 / 254), yellow, pixels[300, 560][0] - 37


def check_beats(samples, ready):
    expected = [(11, 0), (11, 1), (7, 0)] if ready else [(11, 0), (7, 0), (2, 0)]
    states = []
    changes = []
    flashes = []
    last = dodge = -1
    for ms, hp, shield, yellow, red in samples:
        if ms <= last:
            raise ValueError("Unordered combat frames")
        last = ms
        if not states or states[-1] != (hp, shield):
            states.append((hp, shield))
            changes.append(ms)
            flashes.append(red)
        flashes[-1] = max(red, flashes[-1])
        if yellow > 70 and dodge < 0:
            dodge = ms
    targets = (0, 0, 31) if ready else (0, 24, 85)
    if (states != expected or changes[0] > 50 or not changes[1] < dodge < changes[2] < last
            or any(abs(actual - peak) > 4 for actual, peak in zip(flashes, targets))):
        raise ValueError(f"Wrong HP, shield, dodge timing or red flash: {states}, {changes}, {dodge}, {flashes}")
    return [changes[1], dodge, changes[2]], flashes


def check_combat(folder):
    name = folder.name
    combo = name in ("cooldown", "ready")
    depth = 1 if combo else 5
    intents = ["RestStep"] if combo else [STEP, WALK if name == "escape" else "RestStep"]
    final_hp = {"cooldown": 2, "ready": 7, "slam": 8, "still": 8, "escape": 22}[name]
    identity = None
    for stage in ("before", "after"):
        after = stage == "after"
        game, save = read_pair(folder / stage, depth)
        pair = (game["seed"], save["run"]["runId"], save["random"]["rootSeedHex"])
        if not after:
            identity = pair
        level = read(folder / stage / f"java/depth{depth}.dat")["level"]
        dungeon = save["dungeon"]
        hero, floor = dungeon["hero"], dungeon["floors"][-1]
        warrior = hero["warrior"]
        seal, = (b for b in game["hero"]["buffs"] if b["__className"].endswith("$WarriorShield"))
        elapsed = (0 if combo else 270) + (len(intents) if after else 0)
        position = 706 if combo else (484 if not after else 569 if name == "escape" else 527)
        hp = final_hp if after else (11 if combo else 21)
        cooldown = 40 - elapsed if name == "cooldown" else 149 if after and name != "escape" else 0
        if (pair != identity or (game["duration"], save["run"]["simulationNow"], dungeon["turnCount"]) != (elapsed,) * 3
                or (game["hero"]["pos"], hero["cell"]) != (position, position)
                or (game["hero"]["HP"], hero["hp"]) != (hp, hp)
                or (seal["cooldown"], warrior["cooldown"], seal["shielding"], warrior["shield"]) != (cooldown, cooldown, 0, 0)):
            raise ValueError(f"{name}/{stage}: wrong game, clock, cell, HP or seal")
        if combo:
            actors = sorted((m["pos"], m["__className"].split(".")[-1].lower(), m["HP"]) for m in level["mobs"])
            ours = sorted((m["cell"], m["kindId"], m["hp"]) for m in floor["mobs"])
            if actors != ours or actors != [(667, "rat", 8), (705, "crab", 15), (707, "crab", 15)]:
                raise ValueError(f"{name}/{stage}: wrong attackers")
        else:
            goo, = (m for m in level["mobs"] if m["__className"].endswith(".Goo"))
            ours, = (m for m in floor["mobs"] if m["kindId"] == "goo")
            target = (484 if after and name == "escape" else 441, 78, int(not after))
            ooze = after and name in ("slam", "still")
            if ((goo["pos"], goo["HP"], goo["pumpedup"]) != target
                    or (ours["cell"], ours["hp"], ours["pumpedUp"]) != target
                    or any(b["__className"].endswith(".Ooze") for b in game["hero"]["buffs"]) != ooze
                    or any(b["kindId"] == "ooze" for b in hero["buffs"]) != ooze):
                raise ValueError(f"{name}/{stage}: wrong Goo state or ooze")
    check_log((folder / "godot.log").read_text(encoding="utf-8-sig"), identity[1], intents)
    if combo:
        for side in ("java", "godot"):
            ms, red = check_beats(hud_samples(folder / side / "video"), name == "ready")
            print(f"{name}/{side}: first hit, dodge and last hit at {ms} ms, red peaks {red}")
    print(f"MATCH combat/{name}: time {elapsed}, cell {position}, HP {hp}, seal cooldown {cooldown}")


def check_portrait(folder):
    from PIL import Image

    def count(region, color):
        colors = region.getcolors(region.width * region.height)
        return sum(n for n, rgb in colors if max(abs(a - b) for a, b in zip(rgb, color)) <= 1)

    strike = folder.name == "enrage"
    initial = 51 if strike else 50
    before, start = read_pair(folder / "before", 5)
    after, end = read_pair(folder / "after", 5)
    if (before["seed"] != after["seed"] or start["run"]["runId"] != end["run"]["runId"]
            or start["random"]["rootSeedHex"] != end["random"]["rootSeedHex"]):
        raise ValueError("Different boss encounters")
    for stage, game, slot in (("before", before, start), ("after", after, end)):
        hit = stage == "after" and strike
        level = read(folder / stage / "java/depth5.dat")["level"]
        goo, = (m for m in level["mobs"] if m["__className"].endswith(".Goo"))
        mob, = (m for m in slot["dungeon"]["floors"][-1]["mobs"] if m["kindId"] == "goo")
        hp = (goo["HP"], mob["hp"])
        if ((goo["pos"], mob["cell"], goo["HT"], mob["maxHp"]) != (441, 441, 100, 100)
                or (game["duration"], slot["run"]["simulationNow"], slot["dungeon"]["turnCount"]) != (270 + hit,) * 3
                or (game["hero"]["pos"], slot["dungeon"]["hero"]["cell"]) != (484, 484)
                or (goo["pumpedup"], mob["pumpedUp"]) != (1 + hit,) * 2
                or (not hit and hp != (initial, initial)) or (hit and not all(0 < h <= 50 for h in hp))):
            raise ValueError(f"Wrong Goo encounter at {folder.name}/{stage}")
    check_log((folder / "godot.log").read_text(encoding="utf-8-sig"), start["run"]["runId"], ["Attack"] if strike else [])
    for side in ("java", "godot"):
        with Image.open(folder / side / "settled.png") as image:
            if image.size != (960, 600):
                raise ValueError("Unexpected boss window dimensions")
            frame = image.convert("RGB")
            face = frame.crop((364, 33, 400, 63))
            body = frame.crop((462, 261, 499, 289))
            if count(face, (61, 0, 0)) < 50 or count(face, (88, 27, 27)) < 80 or count(body, (38, 38, 38)) < 40:
                raise ValueError(f"Expected tint on the portrait and neutral colors on the map: {folder.name}/{side}")
    print(f"MATCH combat/{folder.name}: Goo {initial} -> {hp}, portrait and map colors")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("root", type=Path, help="Extracted desktop evidence directory")
    root = parser.parse_args().root
    check_entrance(root / "seed")
    check_tome(root / "tome")
    for name in ("cooldown", "ready", "slam", "still", "escape"):
        check_combat(root / "combat" / name)
        if name in ("slam", "still"):
            check_camera(root / "combat" / name)
    for name in ("half", "enrage"):
        check_portrait(root / "combat" / name)
    views = root / "views"
    for name in ("fields", "fog-normal", "fog-bright"):
        check_view(views / name, 2, 2, 1425, 100)
    check_view(views / "door", 1, 0, 615, 100, [STEP] * 4)
    check_view(views / "grass", 1, 1, 706, 100, [STEP] * 2)
    check_view(views / "torch", 2, 1, 752, 100, ["UseItem"])
    check_view(views / "mind", 1, 1, 278, 100)
    check_view(views / "expired", 1, 20, 278, 100)
    check_view(views / "fish", 1, 0, 543, 100)
    check_view(views / "attack", 1, 0, 543, 100, ["RestStep"] * 2)
    check_view(views / "mine", 4, 1, 1205, 40, ["SearchAround"])
    check_view(views / "explosion", 4, 1, 1205, 40, ["SearchAround", "ThrowItem"])
    check_view(views / "controlled", 4, 1, 1205, 40, ["SearchAround", "ThrowItem"])
    check_view(views / "flock", 2, 1, 1015, 40, ["ThrowItem"] + ["RestStep"] * 9)
    for name in ("rockfall", "rockfall-still"):
        check_view(views / name, 2, 1, 1015, 40, ["ThrowItem"])
        check_camera(views / name)
    for name in ("step", "click", "adjacent", "pure", "frost", "wait", "inside"):
        check_fire(root / "fire" / name)
    for name in ("heap", "stack", "mimic", "ebony"):
        check_route(root / name, WALK, (0, 0, 0))
    check_route(root / "mapped", WALK, (5, 5, 0))
    check_route(root / "direct", WALK, (7, 7, 0))
    check_route(root / "gesture", WALK, (2, 2, 0))
    check_route(root / "cancel", WALK, (1, 1, 0))
    # These three sessions include two warm-up steps (south, north).
    for name in ("diagonal", "arrows"):
        check_route(root / name, STEP, (7, 5, 3))
    check_route(root / "roll", STEP, (6, 4, 3))
    # Report project-specific cancellation rules separately from matching routes.
    check_route(root / "stale", WALK, (5, 5, 0), (7, 7, 0))
    check_route(root / "off", STEP, (1, 1, 0), (2, 2, 0))
    check_route(root / "held", STEP, (5, 5, 0), (6, 6, 0))


if __name__ == "__main__":
    main()
