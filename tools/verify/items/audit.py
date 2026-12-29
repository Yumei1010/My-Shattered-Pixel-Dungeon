"""P3-09. Join the frozen JVM catalog to actual xUnit results. No product imports."""
import argparse
import csv
import hashlib
import json
import subprocess
import xml.etree.ElementTree as ET
from collections import Counter, defaultdict
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
REFERENCE = ROOT / "tools/reference/items"
HOSTS = {
    "backpack": "HeroBelongingsState",
    "lost_backpack": "GroundHeapKind.LostBackpack",
    "broken_seal__glyph": "broken_seal",
    "beacon_of_returning__set": "beacon_of_returning",
    "reclaim_trap__stored": "reclaim_trap",
}
HEROES = {"warrior", "rogue", "mage", "duelist", "cleric", "huntress"}


def require(condition, message):
    if not condition:
        raise ValueError(message)


class Run:
    def __init__(self, path, split_boundary=False):
        self.tests = defaultdict(list)
        self.samples = defaultdict(set)
        self.count = 0
        self.read(path)
        require(self.count and self.has("B_DisabledProductionRun"), f"{path}: no production control")
        if split_boundary:
            require(not self.has("KeyAndLock"), "boundary tests already included")
            self.read(path.with_name(path.stem + "-boundary.trx"), supplementary=True)

    def read(self, path, supplementary=False):
        doc = ET.parse(path)
        for case in doc.findall(".//{*}UnitTestResult"):
            name = case.attrib["testName"]
            require(not supplementary or ".items.SourceBoundaryTests." in name,
                    f"{path}: unexpected supplementary test {name}")
            require(case.attrib["outcome"] == "Passed", f"{path}: {name} did not pass")
            self.count += 1
            method = name.split("(")[0].rsplit(".", 1)[1]
            self.tests[method].append(name)
            if ".items.AcquisitionAuditTests." in name or ".items.SourceRuleTests." in name:
                for line in case.findtext("{*}Output/{*}StdOut", "").splitlines():
                    if line.startswith("P309 "):
                        _, route, item, sample = line.split()
                        self.samples[route, item].add(sample)

    def has(self, method, *args):
        return any(all(f'{key}: "{value}"' in case for key, value in args)
                   for case in self.tests.get(method, []))

    def need(self, method, **args):
        require(self.has(method, *args.items()), f"missing test: {method} {args}")
        return method


# Use a named assertion for shared cases. Theory rows also require the exact argument.
SHARED = {
    "backpack": "P301_FullContainersMergeFallbackAndAtomicFailure",
    "lost_backpack": "P303_ResurrectionSelectionAndBagRecovery",
    "broken_seal": "EachGlyphHasExactlyOneOwnerAfterDetachAndReaffix",
    "broken_seal__glyph": "ConflictRequiresChoiceBeforeDetachingEvenWithFullBag",
    "spirit_bow": "BowAcceptsEnchantmentAndAugmentationWithoutNormalUpgrade",
    "mirror_sword": "EnchantedGreatswordCanFightUpgradeAndTransmuteButCannotBeRolled",
    "pickaxe": "P308_PickaxeStrike",
    "mages_staff": "UnimbuedStaffRejectsBindingAndCastingThenAcceptsOnlyOwnedWand",
    "mages_staff__imbued": "TransmutationReplacesSpellNotWeaponAndKeepsSlot",
    "rose_petal": "RosePetalRequiresOwnershipUpgradesOnceAndConsumesAtCap",
    "hourglass_sand_bag": "P305_AB_SandBagNeedsUncursedHourglassAndStopsAtCap",
    "trinket_catalyst": "CatalystChoices",
    "double_bomb": "P303_DoublePickupAndSnuffBeforeDetonation",
    "ankh": "P303_ResurrectionSelectionAndBagRecovery",
    "ankh__blessed": "P303_WellBlessesAndBlessedResurrectionTakesPriority",
    "dewdrop": "P303_FullSkinUsesSingleRoundedDropAndLeavesSurplus",
    "waterskin": "P303_WaterskinCollectHealAndBless",
    "honeypot": "P303_PotPickupThrowAndBrokenAnchorValidation",
    "shattered_pot": "P303_PotPickupThrowAndBrokenAnchorValidation",
    "torch": "P303_TorchAndStylus", "stylus": "P303_TorchAndStylus",
    "energy_crystal": "EnergyCrystalThenEnergyConversion",
    "gold": "P308_DocumentsAndMoneyBypassFullBag",
    "amulet": "P308_AmuletChoice", "kings_crown": "CrownRequiresAnExplicitChoiceAndCurrentArmor",
    "tengus_mask": "P308_Mask", "vault_beacon": "P308_BeaconAndWrongArea",
    "escape_crystal": "P308_Vault", "corpse_dust": "P308_DustAndDelivery",
    "dark_gold": "P308_MineAndSmith", "embers": "P308_Ritual",
    "ceremonial_candle": "P308_Ritual", "dwarf_token": "P308_Vault", "imp_statue": "P308_Vault",
}
THEORIES = {
    "bag": ("P301_AutoSortSplitTransferAndStaleReferences", "bagId"),
    "food": ("P303_ConsumeOrRejectAndResume", "id"),
    "seed": ("P303_ThrowResumeStepAndResumeEffect", "id"),
    "potion": ("P303_DrinkAndResume", "id"),
    "scroll": ("P303_ReadAndResumeEachScroll", "id"),
    "stone": ("P303_StoneActionAndResume", "id"),
    "bomb": ("P303_LightThrowContinuesAfterSave", "id"),
    "wand": ("OneCastOneDebitAndOneTickThenRestore", "id"),
    "ring": ("DualRingEffectsFollowSlotsAcrossResumeAndRemoval", "id"),
    "artifact": ("P305_AB_OneIdentityAcrossFloorsDroppingAndRestart", "id"),
    "trinket": ("P306_GradesAndOwnership", "id"),
    "remains": ("P308_Remains", "id"),
    "key": ("P308_DepthKeys", "id"),
    "quest": ("P308_CarryOnly", "id"),
    "tipped_dart": ("TipCleanHitAndResume", "tip"),
}


def behavior(run, entry):
    item, group = entry["id"], entry["category"].removeprefix("exotic_")
    if item in SHARED:
        return run.need(SHARED[item])
    if group == "journal":
        return run.need("P308_DocumentsAndMoneyBypassFullBag")
    if group in THEORIES:
        method, arg = THEORIES[group]
        return run.need(method, **{arg: item})
    if entry["p3_owner"] == "P3-02":
        return run.need("OriginalEquipmentStats", id=item)
    if item.startswith("summon_elemental__"):
        return run.need("InfuseAndRecall", result=item)
    return run.need("P307_FromIngredientsThroughUse", output=entry["base_entry_id"])


def brew(run, entry):
    item = entry["id"]
    if entry["category"] == "trinket":
        return "CatalystChoices" if run.samples["catalyst", item] else None
    if item.startswith("summon_elemental__"):
        return run.need("InfuseAndRecall", result=item)
    if item == "blandfruit":
        return None  # Uncooked ingredient, not the output of cook_fruit.
    if run.has("BombVariants", ("bomb", item)):
        return "BombVariants"
    if run.has("MappedOutputs", ("output", item)):
        return "MappedOutputs"
    return run.need("P307_FromIngredientsThroughUse", output=HOSTS.get(item, item))

# These sources each have one regional witness. Match both item and source
# before broader quest and boss checks can accept an unrelated label.
REGIONAL_SOURCES = {
    "amulet": ("level_spawn:LastLevel_depth26", 'LaterBoss(depth: 26, id: "amulet")'),
    "ceremonial_candle": ("quest_item:Wandmaker_RitualSite",
                          'QuestSource(depth: 8, trigger: RitualSite, id: "ceremonial_candle", count: 4)'),
    "supply_ration": ("talent:ROGUE_CACHED_RATIONS", "CachedRations"),
}
REGIONAL_KEYS = {key for key, _ in REGIONAL_SOURCES.values()}

SOURCE_CASES = {
    "level_guaranteed:LimitedDrops.STRENGTH_POTIONS": "CreationMatchesJvmBeforeLayout",
    "level_guaranteed:LimitedDrops.UPGRADE_SCROLLS": "CreationMatchesJvmBeforeLayout",
    "resurrection:unblessed_ankh": "P303_ResurrectionSelectionAndBagRecovery",
    "world_element:Fire_on_MysteryMeat": "P303_HeatAndColdMergeOnlyLooseFood",
    "world_element:Frost_on_MysteryMeat": "P303_HeatAndColdMergeOnlyLooseFood",
    "world_event:Honeypot_shatter": "P303_PotPickupThrowAndBrokenAnchorValidation",
    "world_event:cooked_blandfruit_throw": "P303_ThrowFruitWithoutLearningPotion",
    "holiday_event:LUNAR_NEW_YEAR_Pasty_eat": "P303_FishCreatesOneLeftoverAfterDetachment",
    "dungeon_drop:Sewers_depth1_to_4": "P306_CatalystOnceAndPairedPlans",
    "quest_item:Blacksmith_MiningLevel": "P308_MineAndSmith",
    "quest_item:Wandmaker_NewbornElemental": "P308_Ritual",
    "shop_sell": "SaleConservesGoldAndItems",
    "room:LaboratoryRoom": "LabPagesAndEnergy",
    "challenge:IntoDarkness": "ChallengeTorches",
    "dungeon_loot:DemonHalls": "HallsTorches",
    "dungeon_drop:DriedRose_owned": "RoseProgress",
    "talent:HUNTRESS_NATURES_BOUNTY": "Bounty",
    "generator_or_room:Bomb_random": "BombPool",
    "mob_or_wealth_drop:RingOfWealth": "WealthSources",
    "level_guaranteed:LimitedDrops.ENCH_STONE": "GuaranteedStone",
    "shop:TimekeepersHourglass_owned": "ShopSand",
    "alchemy_energize": "EnergyCrystalThenEnergyConversion",
}
TX_CASES = {
    "bless_ankh": "P303_WaterskinCollectHealAndBless",
    "cook_mystery_meat_fire": "P303_HeatAndColdMergeOnlyLooseFood",
    "freeze_mystery_meat": "P303_HeatAndColdMergeOnlyLooseFood",
    "honeypot_shatter": "P303_PotPickupThrowAndBrokenAnchorValidation",
    "lunar_new_year_fish_leftover": "P303_FishCreatesOneLeftoverAfterDetachment",
    "double_bomb_pickup": "P303_DoublePickupAndSnuffBeforeDetonation",
    "tipped_dart_to_dart": "TipCleanHitAndResume",
    "transmute_mages_staff": "TransmutationReplacesSpellNotWeaponAndKeepsSlot",
    "transmute_potion": "CounterpartPairs",
    "transmute_scroll": "CounterpartPairs",
    "unblessed_ankh_lost_backpack": "P303_ResurrectionSelectionAndBagRecovery",
}


def observed(run, route, item):
    samples = run.samples.get((route, item))
    return f"{route}={','.join(sorted(samples))}" if samples else None


def transform(run, tx, item):
    name = tx.removeprefix("tx__")
    if name in TX_CASES:
        return run.need(TX_CASES[name])
    if name == "tip_dart":
        return run.need("TipCleanHitAndResume", tip=item)
    if name == "kings_crown_class_armor":
        return run.need("CrownKeepsStatsAndClassChoicesThroughSave", expected=item)
    if name == "transmute_trinket":
        return observed(run, "trinket_scroll", item)
    if name == "transmute_artifact":
        return observed(run, "artifact", item)
    return observed(run, "recycle" if name == "recycle_consumable" else "transmute", item)


REVISION = "0fbf411d7e785c4cd99e2459d5361e2c534d65f6"
JAVA = "core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/"
SHOP = "levels/rooms/special/ShopRoom"
RECLASSIFIED = {
    ("ankh", "secret_room"): ("shop_only", SHOP, "new Ankh()"),
    ("ankh__blessed", "secret_room"): ("bless_after_purchase", SHOP, "new Ankh()"),
    ("ankh__blessed", "shop:depths_6_11_16_20"): ("bless_after_purchase", SHOP, "new Ankh()"),
    ("small_ration", "dungeon_loot"): ("shop_only", SHOP, "new SmallRation()"),
    ("broken_seal__glyph", "starting_inventory:WARRIOR"):
        ("plain_seal_at_start", "actors/hero/HeroClass", "affixSeal(new BrokenSeal())"),
    ("mages_staff__imbued", "quest_reward:VaultMirror:MAGE"):
        ("unimbued_reward", "actors/mobs/npcs/VaultMirror", "new MagesStaff().upgrade(3)"),
    ("blandfruit", "alchemy_recipe"):
        ("ingredient_from_bush", "items/food/Blandfruit", "return new Blandfruit().cook("),
    ("worn_key", "room_lock:special_vault_or_prison_door"):
        ("goo_drop", "actors/mobs/Goo", "drop( new WornKey("),
}


def verify_corrections(repo):
    def git(*args):
        return subprocess.check_output(["git", "-C", str(repo), *args]).decode("utf-8")

    for _, file, needle in [*RECLASSIFIED.values(), ("shop", SHOP, "new Alchemize().quantity(")]:
        require(needle in git("show", f"{REVISION}:{JAVA}{file}.java"), f"missing original: {file}/{needle}")
    hits = git("grep", "-l", "-E", r"new (Ankh|SmallRation) *[(]", REVISION, "--", JAVA)
    require(hits.splitlines() == [f"{REVISION}:{JAVA}{SHOP}.java"], "unexpected ankh or ration constructor")
    for area in ("levels/rooms/secret", "levels/rooms/special"):
        names = git("ls-tree", "-r", "--name-only", REVISION, JAVA + area).splitlines()
        require(names, f"empty source tree: {area}")
        for file in names:
            if file == JAVA + SHOP + ".java":
                continue
            body = git("show", f"{REVISION}:{file}")
            require("Ankh" not in body and "SmallRation" not in body, f"unexpected room reference: {file}")


def corrected(run, item, key):
    reason, file, _ = RECLASSIFIED[item, key]
    if reason in ("shop_only", "bless_after_purchase"):
        witness = source(run, {"id": item.split("__")[0], "acquisition": {}}, "shop")
        if witness and reason == "bless_after_purchase":
            witness += " + " + run.need("P303_WaterskinCollectHealAndBless")
    elif reason == "ingredient_from_bush":
        witness = observed(run, "floor", item)
        if witness:
            witness += " + " + run.need("P307_FromIngredientsThroughUse", recipe="cook_fruit")
    elif reason == "goo_drop":
        witness = observed(run, "goo", item)
    else:
        witness = run.need("EntranceAndVariants") + " + " + run.need(SHARED[item])
    return f"RECLASSIFIED {reason} ({file}) {witness}" if witness else None


def source(run, row, key):
    item, acq = row["id"], row["acquisition"]
    prefix, _, kind = key.partition(":")
    if item in REGIONAL_SOURCES:
        expected, case = REGIONAL_SOURCES[item]
        if key != expected:
            return None
        method = case.partition("(")[0]
        require(any(test.endswith(".RegionalLootTests." + case) for test in run.tests[method]),
                f"missing test: {case}")
        return method
    if key in REGIONAL_KEYS:
        return None
    if (item, key) in RECLASSIFIED:
        return corrected(run, item, key)
    if key in SOURCE_CASES:
        return run.need(SOURCE_CASES[key])
    if prefix == "shop":
        if item in {"scroll_holder", "potion_bandolier", "magical_holster"}:
            return run.need("ShopBag", id=item)
        expected = {"20", "21"} if item == "torch" else {"6", "11", "16", "20", "21"}
        depths = {sample.split("/")[0] for sample in run.samples.get(("stock", item), set())}
        return observed(run, "stock", item) if expected == depths else None
    if prefix == "bones_remains":
        return run.need("Bones", holder=kind.lower(), id=item)
    if prefix in {"quest_item", "quest_giver", "level_spawn"}:
        return run.need("QuestSource", id=item)
    if prefix in {"boss_drop", "boss_room"} and item != "goo_blob":
        return run.need("LaterBoss", id=item)
    if prefix == "mob_drop":
        for enemy in kind.split("_"):
            require(any(f"(source: {enemy}," in test and f'id: "{item}"' in test
                        for test in run.tests["MeatDrop"]), f"missing drop: {enemy}/{item}")
        return "MeatDrop " + kind
    if key in {"room:Sewers_depth1_entrance", "dungeon_drop:EntranceRoom_and_RegularLevel"}:
        return run.need("EntranceAndVariants") + " + " + run.need("GuideDrops")
    if prefix == "dungeon_drop" and item.startswith("region_lore_page_"):
        return run.need("Lore", id=item)
    if key == "room:SecretRunestoneRoom" or (key == "dungeon_loot" and item == "honeypot"):
        return observed(run, "secret", item)
    if prefix == "room_lock" and item in {"iron_key", "golden_key", "crystal_key"}:
        return run.need("KeyAndLock", id=item)
    if key == "quest_reward:VaultMirror:WARRIOR" and item == "broken_seal__glyph":
        return run.need("WarriorMirrorInscription")
    if prefix == "starting_inventory":
        required = HEROES if kind == "all_heroes" else set(kind.lower().split(","))
        if required <= run.samples.get(("starter", item), set()):
            return observed(run, "starter", item)
    if prefix == "generator":
        if kind.startswith(("WEP_", "MIS_")) or kind == "ARMOR":
            return observed(run, "tier" if kind.endswith("_T1") or item == "armor_cloth" else "gear", item)
        if kind in {"ARTIFACT", "FOOD"}:
            return observed(run, "deck" if kind == "ARTIFACT" else "food", item)
        if kind in {"WAND", "POTION", "SCROLL", "RING", "GOLD"}:
            return observed(run, "floor", item)
        if kind == "SEED":
            return observed(run, "seed", item)
        if kind == "STONE":
            return observed(run, "stone", item)
        if kind == "TRINKET":
            return observed(run, "catalyst", item)
    if prefix == "quest_reward" and not row["is_variant"]:
        return run.need("P308_Mirror", holder=kind.split(":")[-1].lower(), gift=item)
    if prefix in {"alchemy", "alchemy_recipe"}:
        return brew(run, row)
    if prefix == "item_transformation":
        # The umbrella source has at least one witness. Check each linked operation separately.
        witnesses = [transform(run, tx, item) for tx in acq["transformations_producing"]]
        return " + ".join(filter(None, witnesses)) or None
    if prefix in {"tip_dart", "class_upgrade"}:
        return transform(run, "tip_dart" if prefix == "tip_dart" else "kings_crown_class_armor", item)
    if prefix == "terrain" and item == "dewdrop":
        return observed(run, "grass", item)
    if key == "dungeon_loot" and item in {"gold", "stylus"}:
        return observed(run, "floor", item)
    if key == "boss_drop:Goo_depth5":
        return observed(run, "goo", item)
    return None


def write_table(path, header, rows):
    with path.open("w", encoding="utf-8", newline="") as stream:
        writer = csv.writer(stream, delimiter="\t", lineterminator="\n")
        writer.writerow(header.split())
        writer.writerows([value if value != "" else "-" for value in row] for row in rows)


def audit(catalog, debug, release, out):
    entries = catalog["playable_entries"]
    ids = {row["id"] for row in entries}
    frozen = {row["id"] for row in catalog["csharp_definition_mappings"]}
    require(len(frozen) == 90 and frozen <= ids, "invalid frozen mapping")
    require(len(entries) == len(ids) == 334, "missing or duplicate ID")
    require(len({row["category"] for row in entries}) == 26, "unexpected number of families")
    require({x["p3_owner"] for x in entries} == {f"P3-0{i}" for i in range(1, 9)}, "bad owner")
    require(all(debug.tests.get(test) and not release.tests.get(test)
                for test in ("LabLoadAndPickup", "LabHostedState")),
            "wrong build or unexpected development entry")
    require(debug.samples == release.samples, "source samples differ across builds")
    for depth in (6, 10, 11, 15, 16, 20, 21, 26):
        require(any(s.startswith(f"{depth}/") for (route, _), hits in release.samples.items()
                    if route == "later" for s in hits), f"missing depth {depth}")
    for run in (debug, release):
        for depth in (6, 11, 16, 20, 21):
            require(any(f"(depth: {depth}," in test for test in run.tests["ShopInventory"]),
                    f"missing shop tier at depth {depth}")
        for item in ("greatsword", "armor_plate", "trident"):
            run.need("UseHighTierEquipment", id=item)
        for name in ("DefinitionsAreBidirectional", "GooLoot", "FloorSources", "TrinketScroll",
                     "EveryTrinketAndMaximum", "Piranha_Mimic_Chest_And_TombWraith_CoreLoopsWorkEndToEnd"):
            run.need(name)
        for recipe in catalog["recipes"]:
            if not recipe["abstract"]:
                for name in ("P307_FromIngredientsThroughUse", "Review_RejectEveryMissingSlotThenBrewReversed"):
                    run.need(name, recipe=recipe["id"].removeprefix("recipe__"))
    debug.need("AllModifierIdsResolveToTheCorrectFamilyAndCurseStatus")
    for modifier in catalog["equipment_modifiers"]:
        debug.need("ModifierVisibilityAndOwnership", id=modifier["id"])
    debug.need("FrozenCatalog")
    items, sources, transforms = [], [], []
    for entry in entries:
        item, acq = entry["id"], entry["acquisition"]
        require(acq["sources"] and entry["behavior"]["summary"], f"incomplete: {item}")
        if item in HOSTS:
            lab = debug.need("LabHostedState", id=item)
        else:
            lab = debug.need("LabLoadAndPickup", id=item)
            for run in (debug, release):
                run.need("FactoryAndGroundRoundTrip", id=item)
        if entry["p3_owner"] == "P3-02":
            debug.need("PrimaryItem", id=item)
        case = behavior(release, entry)
        require(case == behavior(debug, entry), f"behavior mismatch: {item}")
        missing = []
        for key in acq["sources"]:
            result = source(release, entry, key)
            require(result == source(debug, entry, key), f"source mismatch: {item}/{key}")
            sources.append([item, key, result or "OPEN"])
            if not result:
                missing.append(key)
        for tx in acq["transformations_producing"]:
            witness = transform(release, tx, item)
            require(witness == transform(debug, tx, item), f"transformation mismatch: {item}/{tx}")
            transforms.append([item, tx, witness or "OPEN"])
        runtime = HOSTS.get(item, "mages_staff" if item == "mages_staff__imbued" else item)
        items.append([item, entry["p3_owner"], entry["category"], "mapped" if item in frozen else "added",
                      runtime, lab, case,
                      ",".join(entry["behavior"]["actions"]), ",".join(acq["recipes_producing"]), ",".join(missing),
                      "backpack" if item == "backpack" else "ground",
                      entry["class_name"].removeprefix("com.shatteredpixel.shatteredpixeldungeon."),
                      entry["variant_condition"] or "", entry["behavior"]["turn_cost"],
                      entry["behavior"]["failure_or_cancel"], entry["lifecycle"]["persistence_notes"],
                      f"../../acceptance/reports/{entry['p3_owner']}.md"])
    require(len(sources) == 599, "source count changed")
    require(set(RECLASSIFIED) <= {(i, k) for i, k, _ in sources}, "stale correction")
    extra = []
    for item, key, route in (("alchemize", "shop", "stock"), ("blandfruit", "bush", "floor"),
                             ("worn_key", "boss_drop:Goo_depth5", "goo")):
        witness = observed(release, route, item)
        require(witness, f"missing additional source: {item}/{key}")
        extra.append([item, key, witness])
    require({tx for _, tx, _ in transforms} == {x["id"] for x in catalog["non_alchemy_transformations"]},
            "unlinked transformation")
    out.mkdir(parents=True, exist_ok=True)
    write_table(out / "items.tsv", "id owner family p1_mapping runtime lab behavior actions recipes open_sources "
                "placement java_class variant original_cost original_failure original_persistence upstream_report", items)
    write_table(out / "sources.tsv", "id source evidence", sources)
    write_table(out / "additional.tsv", "id source evidence", extra)
    write_table(out / "transforms.tsv", "id transformation evidence", transforms)
    write_table(out / "observed.tsv", "route id sample",
                [(r, i, s) for (r, i), hits in sorted(release.samples.items()) for s in sorted(hits)])
    write_table(out / "excluded.tsv", "class category rationale blob",
                [(x["class_name"], x["exclusion_category"], x["rationale"], x["source_git_blob"])
                 for x in catalog["excluded_classes"]])
    missing = Counter(i for i, _, w in sources if w == "OPEN")
    empty = [x["id"] for x in entries if missing[x["id"]] == len(x["acquisition"]["sources"])]
    tx_gaps = Counter(t for _, t, w in transforms if w == "OPEN")
    print(f"Debug {debug.count}, Release {release.count}, IDs {len(ids)}, families {len({x[2] for x in items})}")
    print(f"Direct {len(ids)-len(HOSTS)}, hosted {len(HOSTS)}, excluded {len(catalog['excluded_classes'])}")
    print(f"Open sources {sum(missing.values())}/{len(sources)} on {len(missing)} IDs, no source witness {len(empty)}")
    print(f"Open transformation links {sum(tx_gaps.values())}/{len(transforms)}: {dict(tx_gaps)}")
    print(f"Reclassified {len(RECLASSIFIED)}, additional {len(extra)}")
    return int(bool(missing or tx_gaps))


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("directory", type=Path, help="catalog.json and Debug/Release.trx")
    parser.add_argument("--source", type=Path, default=ROOT.parent / "shattered-pixel-dungeon")
    parser.add_argument("--split-boundary", action="store_true",
                        help="SourceBoundaryTests ran separately in Debug/Release-boundary.trx")
    args = parser.parse_args()
    verify_corrections(args.source)
    base = args.directory
    proof = json.loads((base / "catalog.json").read_bytes())
    data = (REFERENCE / "item-catalog.json").read_bytes()
    digest = hashlib.sha256((REFERENCE / "probe-snapshot.json").read_bytes()).hexdigest()
    require(proof["matched"] and proof["jvm_verified"] and proof["catalog_sha256"] == hashlib.sha256(data).hexdigest()
            and all(proof["probe"][k + "_sha256"] == digest for k in ("run1", "run2", "snapshot")),
            "missing or stale double JVM verification")
    debug = Run(base / "Debug.trx", args.split_boundary)
    release = Run(base / "Release.trx", args.split_boundary)
    return audit(json.loads(data), debug, release, base / "audit")


if __name__ == "__main__":
    raise SystemExit(main())
