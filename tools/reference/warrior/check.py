"""Freeze the P2-01 source-derived review matrix. Never writes to upstream."""
import argparse
import hashlib
import json
from pathlib import Path
import re
import subprocess

ROOT = Path(__file__).resolve().parents[3]
SPEC = ROOT / "docs/research/warrior-sewers.md"
SNAPSHOT = ROOT / "tests/fixtures/shattered/4.0.3/warrior/cases.json"
REV = "0fbf411d7e785c4cd99e2459d5361e2c534d65f6"


def read_cases(markdown):
    cases = {}
    for line in markdown.splitlines():
        if not line.startswith(("| A-", "| B-")):
            continue
        fields = [part.strip() for part in line.strip("|").split("|")]
        if len(fields) != 6 or not all(fields):
            raise ValueError(f"Invalid case: {line}")
        key, mode, given, expected, random, refs = fields
        if key in cases or mode not in ("N", "D"):
            raise ValueError(f"Duplicate ID or invalid mode: {key}")
        cases[key] = dict(mode=mode, input=given, expected=expected,
                          random=random, refs=refs.split())
    for group in ("A", "B"):
        for section in "HTSCMPQG":
            if not any(k.startswith(f"{group}-{section}") for k in cases):
                raise ValueError(f"Missing group: {group}-{section}")
    return cases


def talent_limits(source):
    tiers = re.findall(r"case WARRIOR: default:\s*Collections.addAll\(tierTalents, ([A-Z_, ]+)\);", source)
    if len(tiers) != 3 or not re.search(r"Talent\(\s*int icon\s*\)\s*\{\s*this\(icon, 2\)", source):
        raise ValueError("Unexpected warrior talent layout")
    limits = {}
    for tier in tiers:
        for name in tier.split(", "):
            match = re.search(rf"\b{name}\(\d+(?:, (\d+))?\)", source)
            if not match:
                raise ValueError(f"Unknown talent: {name}")
            limits[name] = list(range(1, int(match[1] or 2) + 1))
    return limits


def mob_stats(texts, name):
    """Resolve only literal base stats, following the sewer classes' inheritance."""
    lineage = []
    while name != "Mob":
        body = texts[name]
        lineage.append(body)
        name = re.search(rf"class {name} extends (\w+)", body)[1]
    lineage.append(texts["Mob"])
    values = []
    for pattern in (r"\bHT\s*=\s*(\d+)", r"int attackSkill\([^)]*\)\s*\{\s*return (\d+)",
                    r"\bdefenseSkill\s*=\s*(\d+)", r"\bEXP\s*=\s*(\d+)",
                    r"\bmaxLvl\s*=\s*(\d+)"):
        for body in lineage:
            match = re.search(pattern, body)
            if match:
                values.append(int(match[1]))
                break
        else:
            raise ValueError(f"Unresolved mob stat: {pattern}")
    return values


def build(source):
    def git(*args):
        return subprocess.check_output(["git", "-C", source, *args]).decode("utf-8")

    if git("rev-parse", "HEAD").strip() != REV:
        raise ValueError("Wrong upstream HEAD")
    paths = {}
    for line in git("ls-tree", "-r", REV, "core/src/main/java", "SPD-classes/src/main/java").splitlines():
        meta, path = line.split("\t")
        if path.endswith(".java"):
            paths.setdefault(Path(path).stem, []).append((path, meta.split()[-1]))
    cases = read_cases(SPEC.read_text(encoding="utf-8"))
    names = sorted({ref.split(".")[0] for c in cases.values() for ref in c["refs"]})
    files = {}
    for name in names:
        if len(paths.get(name, [])) != 1:
            raise ValueError(f"Missing or ambiguous class: {name}")
        path, blob = paths[name][0]
        files[name] = dict(path=path, blob=blob)
    blobs = subprocess.check_output(["git", "-C", source, "cat-file", "--batch"],
                                    input="".join(f"{f['blob']}\n" for f in files.values()).encode())
    texts = {}
    for name in names:
        header, blobs = blobs.split(b"\n", 1)
        size = int(header.split()[-1])
        texts[name], blobs = blobs[:size].decode("utf-8"), blobs[size + 1:]
    for key, case in cases.items():
        for ref in case["refs"]:
            name, symbol = ref.split(".")
            if not re.search(rf"\b{re.escape(symbol)}\b", texts[name]):
                raise ValueError(f"{key}: missing {ref}")
    limits = talent_limits(texts["Talent"])
    for name, ranks in limits.items():
        case = cases["A-T-" + name]
        if case["input"].split()[0] != "/".join(map(str, ranks)):
            raise ValueError(f"Missing rank: {name}")
    rotation = texts["MobSpawner"].split("// Sewers", 1)[1].split("// Prison", 1)[0]
    decks = [re.findall(r"(\w+)\.class", part)
             for part in re.findall(r"Arrays.asList\((.*?)\)", rotation, re.S)]
    if len(decks) != 4:
        raise ValueError("Unexpected rotation count")
    for depth, deck in enumerate(decks, 1):
        if cases[f"A-P{depth}"]["expected"].split("。")[0] != " ".join(deck):
            raise ValueError(f"Rotation mismatch: depth {depth}")
    mobs = {name for deck in decks for name in deck}
    mobs.add("Thief")
    alts = re.findall(r"RARE_ALTS\.put\((\w+)\.class,\s+(\w+)\.class", texts["MobSpawner"])
    mobs |= {alt for base, alt in alts if base in mobs}
    mobs.update(["FetidRat", "GnollTrickster", "GreatCrab"])
    stats = {}
    for name in sorted(mobs):
        stats[name] = mob_stats(texts, name)
        label = name + " " + "/".join(map(str, stats[name]))
        if not any(re.search(rf"\b{label}\b", c["input"]) for c in cases.values()):
            raise ValueError(f"Missing or incorrect mob stats: {label}")
    return dict(kind="source-derived", revision=REV, files=files, ranks=limits,
                mobs=stats, cases=cases)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--source", type=Path, default=ROOT.parent / "shattered-pixel-dungeon")
    parser.add_argument("--generate", action="store_true")
    args = parser.parse_args()
    data = build(args.source)
    raw = (json.dumps(data, ensure_ascii=False, indent=2) + "\n").encode()
    if args.generate:
        SNAPSHOT.parent.mkdir(parents=True, exist_ok=True)
        SNAPSHOT.write_bytes(raw)
    elif SNAPSHOT.read_bytes() != raw:
        old = json.loads(SNAPSHOT.read_bytes())
        for key in sorted(old["cases"].keys() | data["cases"].keys()):
            if old["cases"].get(key) != data["cases"].get(key):
                raise SystemExit(f"Changed case: {key}")
        raise SystemExit("Changed metadata or encoding")
    print(len(data["cases"]), "cases,", sum(map(len, data["ranks"].values())),
          "ranks, SHA256", hashlib.sha256(raw).hexdigest())


if __name__ == "__main__":
    main()
