import tempfile
import unittest
from pathlib import Path
from xml.etree import ElementTree as ET

from audit import Run, source


class AuditTests(unittest.TestCase):
    def results(self, outcome="Passed", split_boundary=False):
        doc = ET.Element("TestRun")
        for method, body in [
            ("run.SewerLabTests.B_DisabledProductionRun", ""),
            ("items.SourceBoundaryTests.KeyAndLock", ""),
            ('items.ItemAuditTests.LabLoadAndPickup(id: "wand_frost")', "P309 floor wand_frost 1/1/1"),
            ("items.AcquisitionAuditTests.FloorSources", "P309 floor wand_fireblast 1/1/2"),
            ("items.AcquisitionAuditTests.Starter", "P309 starter velvet_pouch warrior"),
            ("items.AcquisitionAuditTests.TransmutePool", "P309 transmute wand_frost wand_fireblast/1"),
        ]:
            case = ET.SubElement(doc, "UnitTestResult", testName="Tests." + method, outcome=outcome)
            ET.SubElement(ET.SubElement(case, "Output"), "StdOut").text = body
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / "cases.trx"
            ET.ElementTree(doc).write(path)
            return Run(path, split_boundary)

    def test_failed_or_skipped_run_is_not_evidence(self):
        for outcome in ("Failed", "NotExecuted"):
            with self.assertRaises(ValueError):
                self.results(outcome)

    def test_parameter_must_match_exactly(self):
        run = self.results()
        self.assertTrue(run.has("LabLoadAndPickup", ("id", "wand_frost")))
        self.assertFalse(run.has("LabLoadAndPickup", ("id", "wand")))

    def test_dev_and_conversion_do_not_prove_floor_source(self):
        run = self.results()
        row = {"id": "wand_frost", "acquisition": {"transformations_producing": ["tx__transmute_wand"]}}
        self.assertTrue(source(run, row, "item_transformation"))
        self.assertIsNone(source(run, row, "generator:WAND"))
        self.assertTrue(source(run, dict(row, id="wand_fireblast"), "generator:WAND"))

    def test_warrior_alone_does_not_prove_universal_start(self):
        run = self.results()
        row = {"id": "velvet_pouch", "acquisition": {}}
        self.assertTrue(source(run, row, "starting_inventory:WARRIOR"))
        self.assertIsNone(source(run, row, "starting_inventory:all_heroes"))
        self.assertIsNone(source(run, row, "shop:backup_if_missing"))

    def test_no_double_counting_supplementary_results(self):
        with self.assertRaisesRegex(ValueError, "already included"):
            self.results(split_boundary=True)

    def test_mob_group_requires_every_enemy(self):
        run = self.results()
        row = {"id": "mystery_meat", "acquisition": {}}
        run.tests["MeatDrop"].append('MeatDrop(source: Piranha, id: "mystery_meat")')
        with self.assertRaisesRegex(ValueError, "Crab"):
            source(run, row, "mob_drop:Piranha_Crab")

    def test_regional_sources_require_matching_item_and_evidence(self):
        run = self.results()
        cases = (
            ("amulet", "level_spawn:LastLevel_depth26", "boss_room:YogDzewa_depth26",
             'LaterBoss(depth: 26, id: "amulet")', "26", "25"),
            ("ceremonial_candle", "quest_item:Wandmaker_RitualSite", "quest_item:Wandmaker_CorpseDust_or_Ritual",
             'QuestSource(depth: 8, trigger: RitualSite, id: "ceremonial_candle", count: 4)', "RitualSite", "MassGrave"),
            ("supply_ration", "talent:ROGUE_CACHED_RATIONS", "talent:ROGUE_MYSTICAL_MEAL_OR_CACHE",
             "CachedRations", "RegionalLootTests", "UnrelatedTests"),
        )
        for item, key, old_key, case, token, wrong in cases:
            with self.subTest(item=item):
                row = {"id": item, "acquisition": {}}
                method = case.split("(")[0]
                test = "Tests.items.RegionalLootTests." + case
                run.tests[method] = [test]
                self.assertEqual(source(run, row, key), method)
                self.assertIsNone(source(run, row, old_key))
                self.assertIsNone(source(run, dict(row, id="wand_frost"), key))
                run.tests[method] = [test.replace(token, wrong)]
                with self.assertRaisesRegex(ValueError, method):
                    source(run, row, key)

    def test_partial_shop_or_unrelated_source_cannot_pass(self):
        run = self.results()
        row = {"id": "velvet_pouch", "acquisition": {}}
        run.samples["stock", "velvet_pouch"].add("11/0")
        self.assertIsNone(source(run, row, "shop:backup_if_missing"))
        run.samples["stock", "velvet_pouch"].update(["6/0", "16/0", "20/0", "21/0"])
        self.assertTrue(source(run, row, "shop:backup_if_missing"))
        self.assertIsNone(source(run, row, "unknown"))

    def test_blessed_variant_needs_a_purchase_and_blessing(self):
        run = self.results()
        row = {"id": "ankh__blessed", "acquisition": {}}
        key = "shop:depths_6_11_16_20"
        self.assertIsNone(source(run, row, key))
        run.samples["stock", "ankh"].update(["6/0", "11/0", "16/0", "20/0", "21/0"])
        with self.assertRaisesRegex(ValueError, "Bless"):
            source(run, row, key)
        run.tests["P303_WaterskinCollectHealAndBless"].append("Bless")
        self.assertIn("RECLASSIFIED", source(run, row, key))

    def test_catalyst_cannot_prove_scroll(self):
        run = self.results()
        row = {"id": "salt_cube", "acquisition": {"transformations_producing": ["tx__transmute_trinket"]}}
        run.samples["catalyst", "salt_cube"].add("0/0")
        self.assertIsNone(source(run, row, "item_transformation"))
        run.samples["trinket_scroll", "salt_cube"].add("1")
        self.assertTrue(source(run, row, "item_transformation"))
