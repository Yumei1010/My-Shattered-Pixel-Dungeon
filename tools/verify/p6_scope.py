"""Recheck the P6-01 historical evidence index, not product acceptance.

Run in a checkout with the full candidate history. Read product evidence from
the pinned commit so later route or inventory changes cannot rewrite the audit.
"""
import ast
from collections import Counter
import csv
import io
import json
from pathlib import Path
import posixpath
import re
import subprocess

ROOT = Path(__file__).resolve().parents[2]
INDEX = "docs/execution/submissions/P6-01.md"
PRODUCT = "334b0cb85a370a7a7c190a1b3991afbf58e8d43c"
# Keep the reviewed minimum evidence set independent of edits to the live report.
LEDGER = "61c94e4b5a3143326b19bcbd254eac328ea6b9e7"
P510 = "aff97ff0f9a0c9840a65cba5f6c2753b6d384d8b"


def git(*args):
    return subprocess.check_output(["git", *args], cwd=ROOT, encoding="utf-8")


def read(path, revision=PRODUCT):
    return git("show", f"{revision}:{path}")


def rows(path):
    return list(csv.DictReader(io.StringIO(read(path)), delimiter="\t"))


def require(ok, detail):
    if not ok:
        raise ValueError(detail)


def check_index(text):
    expected = {"FAST-001": "docs/work-packages/FAST-001-view-consistency.md"}
    for phase in range(1, 6):
        path = f"docs/work-packages/phases/p{phase}.md"
        spec = read(path)
        for package in re.findall(r"^## (P\d-\d\d|FAST-\d{3})$", spec, re.M):
            for group in "AB":
                require(f"{package}-{group}" in spec, f"{package}: missing {group} group")
            expected[package] = path + "#" + package.lower()
    require(len(expected) == 39, "unexpected scope in pinned specifications")
    baseline = {}
    for line in read(INDEX, LEDGER).splitlines():
        match = re.match(r"^\| \[(P\d-\d\d|FAST-\d{3})\]", line)
        if match:
            baseline[match[1]] = [cell.strip() for cell in line.strip("|").split("|")]
    require(set(baseline) == set(expected), "missing historical ledger")
    seen = set()
    for line in text.splitlines():
        match = re.match(r"^\| \[((?:P\d-\d\d|FAST-\d{3}))\]", line)
        if not match:
            continue
        package = match[1]
        require(package in expected and package not in seen, f"{package}: unexpected or repeated")
        seen.add(package)
        fields = [cell.strip() for cell in line.strip("|").split("|")]
        require(len(fields) == 7 and all(fields), f"{package}: incomplete row")
        links = [posixpath.normpath(posixpath.join(posixpath.dirname(INDEX), link))
                 for link in re.findall(r"\]\(([^)]+)\)", line)]
        report = "P1-02-R2" if package == "P1-02" else package
        require(len(links) == 4 and links[:3] == [
            expected[package], f"docs/execution/submissions/{package}.md",
            f"docs/acceptance/reports/{report}.md"], f"{package}: wrong evidence links")
        original = baseline[package]
        require(links[3].startswith(("tools/", "tests/")) and fields[5] == original[5],
                f"{package}: replay entry")
        require(set(original[2].split()).issubset(fields[2].split()), f"{package}: missing key revision")
        require(fields[1] == original[1], f"{package}: missing acceptance IDs")
        for path in (links[1], links[3]):
            git("cat-file", "-e", f"{PRODUCT}:{path}")
        receipt = re.search(r"\[([a-f0-9]{7,40})\]", fields[3])
        require(receipt, f"{package}: missing report commit")
        revision = receipt[1]
        require(links[2] in git("diff-tree", "-r", "--name-only", "--no-commit-id", revision).splitlines(),
                f"{package}: commit did not record this report")
        git("merge-base", "--is-ancestor", revision, PRODUCT)
        history = read(links[2], revision)
        require("Accepted" in history, f"{package}: check historical outcome")
        method = "独立" if package in ("P1-01", "FAST-001") else "单人"
        require(fields[4] == method and method in history, f"{package}: review attribution")
        delivery = read(links[1], revision)
        for rev in fields[2].split():
            require(re.fullmatch(r"`[0-9a-f]{7,40}`", rev), f"{package}: revision {rev}")
            require(rev[1:-1] in history or rev[1:-1] in delivery, f"{package}: unreferenced {rev}")
            git("merge-base", "--is-ancestor", rev[1:-1], revision)
    require(seen == set(expected), f"Missing rows: {sorted(set(expected) - seen)}")
    section = text.partition("## P6-01-B ")[2].split("\n## ", 1)[0]
    for group in ("逐包表中全部", "FAST-003、P4-04", "P3-10", "P5-07 旧集成 R12", "P5-04 至 10"):
        matches = [line for line in section.splitlines() if line.startswith("| " + group)]
        require(len(matches) == 1 and len(matches[0].split("|")) == 4
                and matches[0].split("|")[2].strip(), f"P6-01-B: missing disposition for {group}")
    print("History: 38 packages x A/B + FAST-001, 2 independent and 37 single-review records")


def check_items():
    catalog = json.loads(read("tools/reference/items/item-catalog.json"))
    excluded = rows("docs/execution/p3_09/excluded.tsv")
    source = {(r["class_name"], r["exclusion_category"], r["rationale"], r["source_git_blob"])
              for r in catalog["excluded_classes"]}
    require(len(excluded) == len(source) == 68 and
            {(r["class"], r["category"], r["rationale"], r["blob"]) for r in excluded} == source,
            "P1-02 / P3-09: exclusions or source evidence differ")
    items = rows("docs/execution/p3_09/items.tsv")
    owners = {r["id"]: r["p3_owner"] for r in catalog["playable_entries"]}
    classes = {r["class_name"] for r in catalog["playable_entries"]}
    require(len(classes) == 304 and not classes.intersection(r["class"] for r in excluded),
            "P3-09: missing or excluded playable class")
    require(len(items) == len(owners) == 334 and {r["id"]: r["owner"] for r in items} == owners,
            "P3-09: ID or primary owner mismatch")
    require(all(r["open_sources"] == "-" for r in items), "P3-09: unresolved sources")
    print("Items: 304 playable classes, 68 exclusions, 334 IDs and owners")


def check_routes():
    source = ast.parse(read("tests/sewer_run/replay_run.py"))
    seeds = [ast.literal_eval(node.value) for node in source.body if isinstance(node, ast.Assign)
             and any(isinstance(n, ast.Name) and n.id == "SEEDS" for n in node.targets)]
    require(seeds == [(0, 1, 4, 11, 86, 301004, 431, 137, 2)], "P3-10: seed list changed")
    states = rows("docs/acceptance/reports/FAST-003-states.tsv")
    finals = {r["route"]: r["normalized"] for r in states if r["file"] == "413.json"}
    require(len(states) == 40 and set(finals) == {"straight", "cold"} and
            finals["straight"] == finals["cold"] and len(finals["cold"]) == 64, "FAST-003: old checkpoint")
    inputs = {}
    for table, steps, turn, hp in (("return", 104, 105, 12), ("return_r7", 104, 105, 10),
                                   ("goo", 413, 409, 5), ("goo_r7", 364, 360, 14),
                                   ("goo_p510", 364, 362, 15), ("ghost", 98, 98, 9),
                                   ("ghost_r11", 121, 122, 6)):
        route = rows(f"tests/godot/sewer_{table}.tsv")
        require((len(route), int(route[-1]["turn"]), int(route[-1]["hp"])) == (steps, turn, hp),
                f"FAST-003: unexpected route {table}")
        inputs[table] = [step["key"] for step in route]
    for old, new, first in (("return", "return_r7", 31), ("ghost", "ghost_r11", 68),
                            ("goo", "goo_r7", 41), ("goo_r7", "goo_p510", 42)):
        pairs = zip(inputs[old], inputs[new])
        require(next((i for i, (a, b) in enumerate(pairs, 1) if a != b), None) == first,
                f"FAST-003: first input difference {old} -> {new}")
    print("Routes: 9 generation seeds, 40 historical snapshots, 7 distinct input tables")


def check_ui():
    menu = read("docs/execution/submissions/P5-01.md").split("## 双端条件")[0]
    require(len(re.findall(r"^\| A-\d\d", menu, re.M)) == 9, "P5-01: UI checklist")
    groups = rows("docs/research/p5-sewers-groups.tsv")
    require(len({r["组号"] for r in groups}) == 648 and
            all(r["P5-10样本"] and r["P5-10条件及限制"] for r in groups), "P5-10: incomplete index")
    require(Counter(r["P5-10复核"] for r in groups) ==
            {"同类复现": 609, "条件变化": 21, "同种子复跑": 13, "跨区边界": 5}, "P5-10: classification")
    git("merge-base", "--is-ancestor", P510, PRODUCT)
    delta = f"{P510}..{PRODUCT}"
    print(f"UI: 9 navigation rows, 648 groups. Delta: {git('rev-list', '--count', delta).strip()} commits, "
          f"{len(git('diff', '--name-only', P510, PRODUCT).splitlines())} paths")


if __name__ == "__main__":
    check_index((ROOT / INDEX).read_text(encoding="utf-8"))
    check_items()
    check_routes()
    check_ui()
    print("P6-01 INDEX PASS (traceability only, no acceptance or freeze)")
