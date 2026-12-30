"""Replay P5-09 window checks, including cold starts, only in newly allocated profiles."""
import argparse
from concurrent.futures import ThreadPoolExecutor
from datetime import datetime, timedelta, timezone
import gzip
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import tempfile

from p507_evidence import runtime_errors, summary_errors

PROJECT = Path(__file__).resolve().parents[2]
FIXTURES = PROJECT / "tests/fixtures/presentation/p509"

# Identifiers name evidence directories as well as CLI selections.
CASES = {}


def group(script, names, lang="zhs", size="960x600", zoom=2):
    for name in names.split():
        CASES[name] = (script, name, lang, size, zoom)


for language, size, zoom in (("zhs", "960x600", 2), ("zht", "1152x720", 3), ("eng", "720x400", 2)):
    for suite in ("intro", "update", "bindings"):
        group(suite, f"{suite}-{language}", language, size, zoom)
    group("windows", f"log-{language}", language)
    group("windows", f"level-{language}", language)
    CASES[f"badges-{language}"] = ("profile", "badges", language, size, zoom)
    CASES[f"journal-{language}"] = ("profile", "journal", language, size, zoom)
group("windows", "hero talents toolbar seventh drag turn-dial")
group("endings", "revive restart")
group("endings", "water menu", "eng", "720x400")
group("endings", "short", "zht")
group("endings", "blessed")
group("rewards", "rage double first seeded")
group("rewards", "repeat rat door", size="720x400")
group("profile", "natural custom points shuffle invalid delete duplicate gated language spending icons catalog badge-scroll")
group("profile", "sorting", "eng", "720x400")
group("profile", "cooldown legacy barrier long-seed", "eng", "720x400")
group("profile", "max", "zht", "1152x720", 3)
for name in ("long-seed", "duplicate", "points", "shuffle"):
    CASES[name + "-zht"] = ("profile", name, "zht", "1152x720", 3)


def read(name):
    with gzip.open(FIXTURES / (name + ".json.gz"), "rt", encoding="utf-8") as stream:
        return json.load(stream)


def write(target, data):
    target.parent.mkdir(parents=True, exist_ok=True)
    target.write_text(json.dumps(data, ensure_ascii=False), encoding="utf-8")


def profile(slot, name):
    dungeon = slot["dungeon"]
    hero = dungeon["hero"]
    trained = name in ("points", "max", "shuffle", "custom")
    hero.update(gold=51, hp=17, maxHp=33 if trained else 22, level=3 if trained else 1)
    if name != "legacy":
        hero["goldCollected"] = 73
    if name in ("points", "custom", "max"):
        hero["customSeed"] = "20 260 401"
    hero["equippedRing1"] = dict(hero["backpack"][0], definitionId="ring_might", quantity=1, level=1,
                                 itemId=dungeon["nextItemId"], identified=True, cursedKnown=True,
                                 durability=0 if name == "invalid" else 100)
    dungeon["nextItemId"] += 1
    warrior = hero["warrior"]
    warrior.update(shield=3, initialShield=3)
    if name == "max":
        warrior["ranks"] = {"HeartyMeal": 2}
    if name == "cooldown":
        warrior.update(shield=0, cooldown=97)
    if name == "spending":
        hero["gold"] = 73
        hero["artifactIds"] = {"master_thieves_armband": dungeon["nextItemId"]}
        hero["equippedArtifact1"] = dict(hero["equippedWeapon"], itemId=dungeon["nextItemId"],
                                         definitionId="master_thieves_armband", artifact={}, cursed=True,
                                         curChargeKnown=True, maxCharges=5)
        dungeon["nextItemId"] += 1
    if name == "journal":
        hero["keys"] = [dict(depth=1, kindId="iron", count=2), dict(depth=1, kindId="crystal", count=1)]
    if name == "badge-scroll":
        # 五个职业、等级 6 和第一位首领，七枚徽章刚好超过本局列表的可见高度。
        hero["milestones"] = dict(badges=31 | 2048 | 32)
    if name == "catalog":
        # Give the known ring a different appearance from its definition sprite.
        labels = hero["identification"]["ringLabels"]
        labels["ring_might"], labels["ring_wealth"] = labels["ring_wealth"], labels["ring_might"]
        hero["identification"]["knownTypes"].append("ring_might")
        hero["identifiedTypes"].append("ring_might")
    if name == "language":
        hero["buffs"].extend([dict(kindId="healing", remaining=20, flatPerTick=1),
                              dict(kindId="chill", remaining=4)])
    if name == "barrier":
        warrior.update(barrier=7, barrierFromGlyph=True)
    if name == "icons":
        hero["buffs"].extend(dict(kindId=kind, remaining={"haste": 19, "stamina": 99}.get(kind, 5)) for kind in
                             ("roots", "vertigo", "haste", "stamina", "artifact_recharge", "recharging"))
        hero["buffs"].extend([dict(kindId="earthen_armor", remaining=99),
                              dict(kindId="arcane_armor", remaining=399),
                              dict(kindId="bleeding", remaining=2.25),
                              dict(kindId="poison", remaining=4)])


def rewards(slot, name):
    dungeon = slot["dungeon"]
    hero = dungeon["hero"]
    floor = dungeon["floors"][-1]
    goo = next(m for m in floor["mobs"] if m["kindId"] == "goo")
    floor["battle"]["qualified"] = name in ("double", "seeded")
    if name == "seeded":
        hero["customSeed"] = "295"
    if name in ("first", "rat", "door"):
        hero["dewCharges"] = 1
    if name in ("rage", "rat", "door"):
        goo["hp"] = 51
    if name in ("rat", "door"):
        cell = hero["cell"] = 1199 if name == "rat" else 1152
        floor.update(isLocked=False, battle=None)
        goo.update(aiStateId="sleeping", targetCell=-1, pumpedUp=0, sawHeroLastTurn=False)
        floor["terrain"][439] = 7
        for i in range(len(floor["terrain"])):
            x, y = i % 43, i // 43
            visible = (35 <= x <= 41 and 25 <= y <= 31) if name == "rat" else (
                abs(x - cell % 43) <= 1 and abs(y - cell // 43) <= 1)
            floor["visible"][i] = visible
            floor["visited"][i] |= visible


def endings(slot, name):
    dungeon = slot["dungeon"]
    hero = dungeon["hero"]
    hero.update(hp=1, hungerLevel=450, hungerPartialDamage=.99)
    if name not in ("restart", "menu"):
        definition = "ankh__blessed" if name == "blessed" else "ankh"
        hero["backpack"].append(dict(hero["backpack"][1], definitionId=definition, itemId=dungeon["nextItemId"]))
        dungeon["nextItemId"] += 1


def windows(slot, name):
    dungeon = slot["dungeon"]
    hero = dungeon["hero"]
    if name == "turn-dial":
        hero["equippedWeapon"]["definitionId"] = "gloves"
        rat = next(m for m in dungeon["floors"][0]["mobs"] if m["kindId"] == "rat")
        rat.update(cell=hero["cell"] + 1, hp=80, maxHp=80, aiStateId="sleeping")
    if name == "talents":
        hero["level"] = 3
    if name.startswith("level-"):
        potion = next(i for i in hero["backpack"] if i["definitionId"] == "ration")
        potion.update(definitionId="potion_experience", identified=True, cursedKnown=True)
        hero["identifiedTypes"].append("potion_experience")
        hero["identification"]["knownTypes"].append("potion_experience")
    if name in ("toolbar", "seventh"):
        hero["dewCharges"] = 0
        hero["equippedWeapon"]["level"] = 2
        next(i for i in hero["backpack"] if i["definitionId"] == "throwing_stone")["durability"] = 1
    if name == "seventh":
        slots = hero["quickSlots"]
        # The sixth slot is the only opening for the old seventh shortcut.
        slots[6:] = [dict(slots[0], slotIndex=6)]
        for index, definition in zip((0, 2, 3, 4), ("ration", "scroll_upgrade", "potion_healing", "potion_frost")):
            slots[index].update(kindId="placeholder", itemId=0, definitionId=definition)
    if name.startswith("log-"):
        # The same messages exist in history and are emitted again by two actual pickups.
        hero["hungerLevel"] = 448
        items = dungeon["floors"][0]["items"]
        for amount in (12, 37):
            items.append(dict(items[0], definitionId="gold", itemId=dungeon["nextItemId"],
                              quantity=amount, cell=hero["cell"]))
            dungeon["nextItemId"] += 1
        messages = [("Descend", 2), ("Gold", 37), ("Gold", 12), ("Starving", 0), ("RatAwake", 0)]
        dungeon["logs"] = [f"history-{i}" for i in range(10)] + ["unused"] * len(messages)
        dungeon["logMessages"] = [None] * 10 + [dict(action=k, amount=n) for k, n in messages]


def prepare(folder, suite, name, lang, zoom):
    folder.mkdir()
    if suite in ("intro", "update"):
        return
    slot = read({"rewards": "boss", "endings": "guide"}.get(suite, "start"))
    write(folder / "desktop.json", dict(Language=lang, Zoom=zoom, Follow=4, MusicMuted=True,
                                        SystemFont=True, MovementSensitivity=3))
    if suite == "profile":
        (folder / ".p509-test").touch()
        profile(slot, name)
        if name == "sorting":
            now = datetime.now(timezone.utc)
            slot["savedAtUtc"] = now.isoformat()
            for i, elapsed in enumerate((timedelta(days=3100), timedelta(days=94), timedelta(days=39),
                                         timedelta(hours=34), timedelta(minutes=75)), 2):
                other = read("start")
                other["savedAtUtc"] = (now - elapsed).isoformat()
                other["dungeon"]["hero"]["level"] = i
                if i == 3:
                    other["dungeon"]["hero"]["customSeed"] = "20 260 401"
                write(folder / f"slot_{i}.json", other)
        if name in ("badges", "catalog"):
            # Isolated copy of the observed warrior starter catalog, without the run's shuffled appearances.
            known = "worn_shortsword armor_cloth throwing_stone broken_seal waterskin velvet_pouch potion_healing scroll_identify scroll_rage ration"
            if name == "catalog":
                known += " ring_might potion_strength"
            write(folder / "profile/progress.json", dict(Version=1, Badges=1024, Pages=0, ReadPages=0,
                                                         Discoveries=known.split(), EnteredSewers=True))
        if name in ("long-seed", "duplicate"):
            write(folder / "profile/progress.json", dict(Version=1, Badges=1023, Pages=8388607, ReadPages=8388607))
    elif suite == "endings":
        endings(slot, name)
        if name in ("menu", "restart"):
            write(folder / "slot_2.json", read("start"))
    elif suite == "rewards":
        rewards(slot, name)
        if name == "repeat":
            write(folder / "profile/progress.json", dict(Version=1, Badges=32, Pages=0, ReadPages=0))
    elif suite == "windows":
        windows(slot, name)
    write(folder / ("slot_3.json" if name == "restart" else "slot_1.json"), slot)


def runs(suite, name, lang, zoom):
    if name in ("language", "sorting", "journal", "spending"):
        return [(suite, [name], name), (suite, [name, "--reload"], name)]
    if suite == "bindings":
        return [("bindings", ["--" + step], "bindings " + step) for step in ("edit", "reload")]
    if suite == "intro":
        extra = ["--triple"] if zoom == 3 else []
        return [("intro", [lang, *extra], "map " + lang), ("intro", [lang, "--pickup"], "pickup " + lang),
                ("intro", [lang, "--read"], "intro " + lang)]
    if suite == "update":
        return [("intro", [lang, "--update"] + (["--triple"] if zoom == 3 else []), "update " + lang)]
    return [(suite, [name], name)]


def check_output(text, marker):
    markers = [line for line in text.splitlines() if line.startswith("P509 PASS ")]
    # Only the numeric pickup offset is telemetry. Keep checking the rest of the flight line.
    output = re.sub(r"^(P509 FLIGHT .*) error=[+-]?(?:\d+(?:\.\d*)?|\.\d+)(?:[eE][+-]?\d+)?$",
                    r"\1", text, flags=re.MULTILINE)
    return markers == ["P509 PASS " + marker], runtime_errors(output) + summary_errors(text)


def replay(identifier, engine, root, xvfb):
    suite, name, lang, size, zoom = CASES[identifier]
    output = root / identifier
    output.mkdir()
    folder = output / "saves"
    prepare(folder, suite, name, lang, zoom)
    shutil.copytree(folder, output / "before")
    env = dict(os.environ, SPD_SAVE_DIR=str(folder), LP_NUM_THREADS="1")
    for key in ("XDG_CACHE_HOME", "XDG_DATA_HOME", "XDG_CONFIG_HOME"):
        env[key] = str(root / ".xdg" / identifier / key)
    command = [engine, "--path", str(PROJECT), "--resolution", size, "--max-fps", "120", "--audio-driver",
               "Dummy", "--rendering-method", "gl_compatibility", "--quit-after", "6500"]
    if xvfb:
        command = ["xvfb-run", "-a", "-s", "-screen 0 1600x1000x24 -nolisten tcp", *command]
    results = []
    for index, (script, args, marker) in enumerate(runs(suite, name, lang, zoom), 1):
        invocation = [*command, "--script", f"res://tests/godot/p509_{script}_smoke.gd", "--", *args]
        log = output / f"{index}.log"
        with log.open("wb") as f:
            try:
                status = subprocess.run(invocation, cwd=PROJECT, stdout=f, stderr=subprocess.STDOUT,
                                        timeout=160, env=env).returncode
            except subprocess.TimeoutExpired:
                status = 124
        passed, failures = check_output(log.read_text(encoding="utf-8", errors="replace"), marker)
        errors = [line[:250] for line in failures]
        results.append(dict(script=script, args=args, status=status, expected=marker, matched=passed, errors=errors))
        write(output / "result.json", dict(case=identifier, size=size, lang=lang, zoom=zoom, runs=results))
        if status or errors or not passed:
            raise RuntimeError(f"{identifier} exit={status} marker={passed} {errors[:2]}, see {log}")
        print(f"P509 VERIFIED {identifier} {index} {marker}", flush=True)
    return len(results)


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("--godot", default=os.getenv("GODOT", "godot"))
    cli.add_argument("--case", choices=CASES, action="append")
    cli.add_argument("--output", type=Path, help="New output directory. Existing paths are refused.")
    cli.add_argument("--jobs", type=int, default=1)
    cli.add_argument("--xvfb", action="store_true", help="Linux: create a private X server per process.")
    args = cli.parse_args()
    if args.jobs < 1 or (args.jobs > 1 and not args.xvfb):
        cli.error("Parallel execution requires isolated X servers (--xvfb).")
    engine = shutil.which(args.godot)
    if not engine or (args.xvfb and not shutil.which("xvfb-run")):
        cli.error("Missing Godot .NET or xvfb-run")
    if args.output:
        root = args.output.resolve()
        root.mkdir(parents=True)
    else:
        base = PROJECT / "artifacts/p5"
        base.mkdir(parents=True, exist_ok=True)
        root = Path(tempfile.mkdtemp(prefix="P5-09-", dir=base))
    print(root, flush=True)
    selected = list(dict.fromkeys(args.case or CASES))
    errors = []
    completed = 0
    with ThreadPoolExecutor(max_workers=args.jobs) as pool:
        futures = [pool.submit(replay, identifier, engine, root, args.xvfb) for identifier in selected]
        for future in futures:
            try:
                completed += future.result()
            except Exception as exc:
                errors.append(str(exc))
                print("FAILED", exc, flush=True)
    write(root / "report.json", dict(cases=selected, processes=completed, failed=errors))
    if errors:
        raise SystemExit(f"{len(errors)} failed cases")
    print(f"P509 PASS {len(selected)} cases, {completed} processes")


if __name__ == "__main__":
    main()
