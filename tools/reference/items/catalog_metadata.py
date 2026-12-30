"""Static, source-grounded metadata tables for P1-02 item and recipe catalog."""
from __future__ import annotations

UPSTREAM_REPO = "00-Evan/shattered-pixel-dungeon"
UPSTREAM_VERSION = "4.0.3 (versionCode 932)"
UPSTREAM_REV = "0fbf411d7e785c4cd99e2459d5361e2c534d65f6"
UPSTREAM_JAVA_COUNT = 1306
UPSTREAM_JAVA_TREE_SHA256 = "b608b04f86a04b8a0f9a247945faaff4c4fb9102ab491b27f72c41a4bfda31d4"
PROBE_SOURCE_SHA256 = "236288e7af76818d7f78568122477ff145c9ebe3791ffcfe96eaeb1a63f0d9b2"
PROBE_SNAPSHOT_SHA256 = "ac63ed1988808c5a85af5f9e7241b624ed7d28229801f1c41c01fb73bd8901aa"

PKG = "com.shatteredpixel.shatteredpixeldungeon."
P3_OWNERS = ("P3-01", "P3-02", "P3-03", "P3-04", "P3-05", "P3-06", "P3-07", "P3-08")

# All public const string constants in scripts/world/items/ItemDefinitionId.cs -> (entry_id, class_name)
CSHARP_ID_MAP: dict[str, tuple[str, str]] = {
    "BrokenSeal": ("broken_seal", f"{PKG}items.BrokenSeal"),
    "VelvetPouch": ("velvet_pouch", f"{PKG}items.bags.VelvetPouch"),
    "WornShortsword": ("worn_shortsword", f"{PKG}items.weapon.melee.WornShortsword"),
    "MagesStaff": ("mages_staff", f"{PKG}items.weapon.melee.MagesStaff"),
    "Dagger": ("dagger", f"{PKG}items.weapon.melee.Dagger"),
    "Gloves": ("gloves", f"{PKG}items.weapon.melee.Gloves"),
    "Rapier": ("rapier", f"{PKG}items.weapon.melee.Rapier"),
    "Cudgel": ("cudgel", f"{PKG}items.weapon.melee.Cudgel"),
    "Shortsword": ("shortsword", f"{PKG}items.weapon.melee.Shortsword"),
    "HandAxe": ("hand_axe", f"{PKG}items.weapon.melee.HandAxe"),
    "Spear": ("spear", f"{PKG}items.weapon.melee.Spear"),
    "Quarterstaff": ("quarterstaff", f"{PKG}items.weapon.melee.Quarterstaff"),
    "Dirk": ("dirk", f"{PKG}items.weapon.melee.Dirk"),
    "Sword": ("sword", f"{PKG}items.weapon.melee.Sword"),
    "Mace": ("mace", f"{PKG}items.weapon.melee.Mace"),
    "ArmorCloth": ("armor_cloth", f"{PKG}items.armor.ClothArmor"),
    "ArmorLeather": ("armor_leather", f"{PKG}items.armor.LeatherArmor"),
    "ArmorMail": ("armor_mail", f"{PKG}items.armor.MailArmor"),
    "ArmorScale": ("armor_scale", f"{PKG}items.armor.ScaleArmor"),
    "ArmorPlate": ("armor_plate", f"{PKG}items.armor.PlateArmor"),
    "ThrowingStone": ("throwing_stone", f"{PKG}items.weapon.missiles.ThrowingStone"),
    "ThrowingKnife": ("throwing_knife", f"{PKG}items.weapon.missiles.ThrowingKnife"),
    "ThrowingSpike": ("throwing_spike", f"{PKG}items.weapon.missiles.ThrowingSpike"),
    "FishingSpear": ("fishing_spear", f"{PKG}items.weapon.missiles.FishingSpear"),
    "ThrowingClub": ("throwing_club", f"{PKG}items.weapon.missiles.ThrowingClub"),
    "Dart": ("dart", f"{PKG}items.weapon.missiles.darts.Dart"),
    "Waterskin": ("waterskin", f"{PKG}items.Waterskin"),
    "Ration": ("ration", f"{PKG}items.food.Food"),
    "MysteryMeat": ("mystery_meat", f"{PKG}items.food.MysteryMeat"),
    "Gold": ("gold", f"{PKG}items.Gold"),
    "Dewdrop": ("dewdrop", f"{PKG}items.Dewdrop"),
    "IronKey": ("iron_key", f"{PKG}items.keys.IronKey"),
    "GoldenKey": ("golden_key", f"{PKG}items.keys.GoldenKey"),
    "CrystalKey": ("crystal_key", f"{PKG}items.keys.CrystalKey"),
    "WornKey": ("worn_key", f"{PKG}items.keys.WornKey"),
    "SeedRotberry": ("seed_rotberry", f"{PKG}plants.Rotberry$Seed"),
    "SeedFirebloom": ("seed_firebloom", f"{PKG}plants.Firebloom$Seed"),
    "SeedSwiftthistle": ("seed_swiftthistle", f"{PKG}plants.Swiftthistle$Seed"),
    "SeedSungrass": ("seed_sungrass", f"{PKG}plants.Sungrass$Seed"),
    "SeedIcecap": ("seed_icecap", f"{PKG}plants.Icecap$Seed"),
    "SeedStormvine": ("seed_stormvine", f"{PKG}plants.Stormvine$Seed"),
    "SeedSorrowmoss": ("seed_sorrowmoss", f"{PKG}plants.Sorrowmoss$Seed"),
    "SeedMageroyal": ("seed_mageroyal", f"{PKG}plants.Mageroyal$Seed"),
    "SeedEarthroot": ("seed_earthroot", f"{PKG}plants.Earthroot$Seed"),
    "SeedStarflower": ("seed_starflower", f"{PKG}plants.Starflower$Seed"),
    "SeedFadeleaf": ("seed_fadeleaf", f"{PKG}plants.Fadeleaf$Seed"),
    "SeedBlindweed": ("seed_blindweed", f"{PKG}plants.Blindweed$Seed"),
    "PotionStrength": ("potion_strength", f"{PKG}items.potions.PotionOfStrength"),
    "PotionHealing": ("potion_healing", f"{PKG}items.potions.PotionOfHealing"),
    "PotionMindVision": ("potion_mind_vision", f"{PKG}items.potions.PotionOfMindVision"),
    "PotionFrost": ("potion_frost", f"{PKG}items.potions.PotionOfFrost"),
    "PotionLiquidFlame": ("potion_liquid_flame", f"{PKG}items.potions.PotionOfLiquidFlame"),
    "PotionToxicGas": ("potion_toxic_gas", f"{PKG}items.potions.PotionOfToxicGas"),
    "PotionHaste": ("potion_haste", f"{PKG}items.potions.PotionOfHaste"),
    "PotionInvisibility": ("potion_invisibility", f"{PKG}items.potions.PotionOfInvisibility"),
    "PotionLevitation": ("potion_levitation", f"{PKG}items.potions.PotionOfLevitation"),
    "PotionParalyticGas": ("potion_paralytic_gas", f"{PKG}items.potions.PotionOfParalyticGas"),
    "PotionPurity": ("potion_purity", f"{PKG}items.potions.PotionOfPurity"),
    "PotionExperience": ("potion_experience", f"{PKG}items.potions.PotionOfExperience"),
    "ScrollUpgrade": ("scroll_upgrade", f"{PKG}items.scrolls.ScrollOfUpgrade"),
    "ScrollIdentify": ("scroll_identify", f"{PKG}items.scrolls.ScrollOfIdentify"),
    "ScrollRemoveCurse": ("scroll_remove_curse", f"{PKG}items.scrolls.ScrollOfRemoveCurse"),
    "ScrollMirrorImage": ("scroll_mirror_image", f"{PKG}items.scrolls.ScrollOfMirrorImage"),
    "ScrollRecharging": ("scroll_recharging", f"{PKG}items.scrolls.ScrollOfRecharging"),
    "ScrollTeleportation": ("scroll_teleportation", f"{PKG}items.scrolls.ScrollOfTeleportation"),
    "ScrollLullaby": ("scroll_lullaby", f"{PKG}items.scrolls.ScrollOfLullaby"),
    "ScrollMagicMapping": ("scroll_magic_mapping", f"{PKG}items.scrolls.ScrollOfMagicMapping"),
    "ScrollRage": ("scroll_rage", f"{PKG}items.scrolls.ScrollOfRage"),
    "ScrollRetribution": ("scroll_retribution", f"{PKG}items.scrolls.ScrollOfRetribution"),
    "ScrollTerror": ("scroll_terror", f"{PKG}items.scrolls.ScrollOfTerror"),
    "ScrollTransmutation": ("scroll_transmutation", f"{PKG}items.scrolls.ScrollOfTransmutation"),
    "WandMagicMissile": ("wand_magic_missile", f"{PKG}items.wands.WandOfMagicMissile"),
    "WandFireblast": ("wand_fireblast", f"{PKG}items.wands.WandOfFireblast"),
    "WandFrost": ("wand_frost", f"{PKG}items.wands.WandOfFrost"),
    "WandLightning": ("wand_lightning", f"{PKG}items.wands.WandOfLightning"),
    "WandDisintegration": ("wand_disintegration", f"{PKG}items.wands.WandOfDisintegration"),
    "WandBlastWave": ("wand_blast_wave", f"{PKG}items.wands.WandOfBlastWave"),
    "WandPrismaticLight": ("wand_prismatic_light", f"{PKG}items.wands.WandOfPrismaticLight"),
    "RingAccuracy": ("ring_accuracy", f"{PKG}items.rings.RingOfAccuracy"),
    "RingArcana": ("ring_arcana", f"{PKG}items.rings.RingOfArcana"),
    "RingElements": ("ring_elements", f"{PKG}items.rings.RingOfElements"),
    "RingEnergy": ("ring_energy", f"{PKG}items.rings.RingOfEnergy"),
    "RingEvasion": ("ring_evasion", f"{PKG}items.rings.RingOfEvasion"),
    "RingForce": ("ring_force", f"{PKG}items.rings.RingOfForce"),
    "RingFuror": ("ring_furor", f"{PKG}items.rings.RingOfFuror"),
    "RingHaste": ("ring_haste", f"{PKG}items.rings.RingOfHaste"),
    "RingMight": ("ring_might", f"{PKG}items.rings.RingOfMight"),
    "RingSharpshooting": ("ring_sharpshooting", f"{PKG}items.rings.RingOfSharpshooting"),
    "RingTenacity": ("ring_tenacity", f"{PKG}items.rings.RingOfTenacity"),
    "RingWealth": ("ring_wealth", f"{PKG}items.rings.RingOfWealth"),
}


# InterlevelScene.resurrect and RegularLevel.createItems share these rules across rows.
_LOST_PACK_POSITION = (
    "An unlocked floor keeps the death cell. A locked floor is regenerated and the pack "
    "drops at a random respawn cell, falling back to the entrance."
)
_REGION_LORE_GATE = (
    "Requires all guide pages found and incomplete regional lore. Drop the first missing page once per "
    "region per run, starting at the region's first depth + round(3 * found / total) on regular floors."
)


OUTSIDE_CATALOG_PLAYABLE_17: dict[str, dict[str, object]] = {
    f"{PKG}actors.hero.Belongings$Backpack": {
        "id": "backpack",
        "category": "bag",
        "p3_owner": "P3-01",
        "secondary_p3_owners": [],
        "sources": ["starting_inventory:all_heroes"],
        "hero_classes": ["WARRIOR", "MAGE", "ROGUE", "HUNTRESS", "DUELIST", "CLERIC"],
        "preconditions": "Always owned from run start in Belongings.backpack.",
        "availability": "hero_starting",
        "actions": ["OPEN"],
        "passive_effects": ["Each direct sub-bag offsets its own slot. An equipped secondary weapon still occupies one slot."],
        "turn_cost": "0 turns (UI open)",
        "environment_effects": [],
        "failure_or_cancel": "Not a tradable inventory item. When full, accepts a bag or a similar stack but rejects an unmatched new stack.",
        "summary": "Main backpack capacity is 20 + direct bags - 1 if a secondary weapon is equipped (otherwise no subtraction).",
        "persistence_notes": "Persisted in Belongings bundle; preserved across floors and LostBackpack revival.",
    },
    f"{PKG}actors.mobs.npcs.VaultMirror$MirrorSword": {
        "id": "mirror_sword",
        "category": "melee_weapon",
        "p3_owner": "P3-02",
        "secondary_p3_owners": ["P3-08"],
        "sources": ["quest_reward:VaultMirror:DUELIST"],
        "hero_classes": ["DUELIST"],
        "preconditions": "Duelist interacts with VaultMirror inside the Dwarven Vault sub-branch.",
        "availability": "vault_subbranch",
        "actions": ["DROP", "THROW", "EQUIP"],
        "passive_effects": ["Tier-5 +3 enchanted Greatsword with unique=true temporary vault flag."],
        "turn_cost": "1.0 turn",
        "environment_effects": [],
        "failure_or_cancel": "Requires STR 18 (16 at +3) for full speed/accuracy; stripped upon leaving the Vault.",
        "summary": "Temporary +3 enchanted Greatsword granted to the Duelist by VaultMirror inside the Dwarven Vault.",
        "persistence_notes": "Unique vault reward; cannot be taken out of the Dwarven Vault when using EscapeCrystal.",
    },
    f"{PKG}items.Honeypot$ShatteredPot": {
        "id": "shattered_pot",
        "category": "misc_consumable",
        "p3_owner": "P3-03",
        "secondary_p3_owners": ["P3-07"],
        "sources": ["world_event:Honeypot_shatter"],
        "hero_classes": [],
        "preconditions": "Successful Honeypot shatter or direct placement in SecretHoneypotRoom.",
        "availability": "combat_or_throw",
        "actions": ["DROP", "THROW"],
        "passive_effects": ["Tracks the home of a Bee by pot cell or holder."],
        "turn_cost": "1.0 turn (drop/throw)",
        "environment_effects": ["Redirecting bee home target to dropped cell or hero when picked up."],
        "failure_or_cancel": "No direct use action. Updates an enemy Bee on pickup or movement and can brew ElixirOfHoneyedHealing.",
        "summary": "Broken Honeypot remnant that anchors its spawned Bee and brews Elixir of Honeyed Healing.",
        "persistence_notes": "Stackable, bones=false. Pickup, drop and throw update the home of the associated enemy Bee.",
    },
    f"{PKG}items.LostBackpack": {
        "id": "lost_backpack",
        "category": "misc_consumable",
        "p3_owner": "P3-08",
        "secondary_p3_owners": ["P3-01"],
        "sources": ["resurrection:unblessed_ankh"],
        "hero_classes": [],
        "preconditions": "Revive using an unblessed Ankh. " + _LOST_PACK_POSITION,
        "availability": "resurrection_drop",
        "actions": ["PICKUP"],
        "passive_effects": ["Picking up clears LostInventory debuff and restores access/passive buffs of locked inventory."],
        "turn_cost": "1.0 turn (pickup)",
        "environment_effects": ["Removes LOST_PACK landmark note when retrieved."],
        "failure_or_cancel": "Remains on the death floor until retrieved; hero is restricted under LostInventory until pickup.",
        "summary": "Dropped recovery container spawned by unblessed Ankh resurrection that restores lost inventory access.",
        "persistence_notes": "Unique ground pickup; tracked via Notes.Landmark.LOST_PACK.",
    },
    f"{PKG}items.artifacts.DriedRose$Petal": {
        "id": "rose_petal",
        "category": "misc_consumable",
        "p3_owner": "P3-05",
        "secondary_p3_owners": [],
        "sources": ["dungeon_drop:DriedRose_owned"],
        "hero_classes": [],
        "preconditions": (
            "RegularLevel requires an identified uncursed rose and a completed Ghost quest. Spawn up to "
            "ceil((floor(depth / 2) - droppedPetals) / 3) petals when positive, stopping at 11 droppedPetals."
        ),
        "availability": "artifact_coupled",
        "actions": ["PICKUP"],
        "passive_effects": ["Upgrades the rose by one level below its cap of 10."],
        "turn_cost": "1 turn on successful pickup",
        "environment_effects": [],
        "failure_or_cancel": "If the rose is absent, pickup fails. Even at cap the petal is consumed and costs a turn.",
        "summary": "A petal is absorbed on pickup and never enters the backpack.",
        "persistence_notes": "Petal is stackable and ineligible for bones. DriedRose persists droppedPetals.",
    },
    f"{PKG}items.artifacts.TimekeepersHourglass$sandBag": {
        "id": "hourglass_sand_bag",
        "category": "misc_consumable",
        "p3_owner": "P3-05",
        "secondary_p3_owners": [],
        "sources": ["shop:TimekeepersHourglass_owned"],
        "hero_classes": [],
        "preconditions": (
            "ShopRoom requires an identified uncursed hourglass. Stock is ceil((5 - sandBags) times the depth "
            "factor), 20% at 6, 25% at 11, 50% at 16 and 80% in the 20/21 branch. Stocking increments sandBags."
        ),
        "availability": "shop_artifact_coupled",
        "actions": ["PICKUP"],
        "passive_effects": ["Consumed directly on successful pickup."],
        "turn_cost": "1 turn on successful pickup",
        "environment_effects": [],
        "failure_or_cancel": (
            "Missing or cursed hourglass rejects pickup. Trade deducts gold first and drops a rejected bag. "
            "The pickup handler has no level cap check."
        ),
        "summary": "Hourglass upgrade of +1 internal level (+2 displayed when known) and +1 charge capacity.",
        "persistence_notes": "Non-stackable shop item. TimekeepersHourglass persists sandBags.",
    },
    f"{PKG}items.bombs.Bomb$DoubleBomb": {
        "id": "double_bomb",
        "category": "bomb",
        "p3_owner": "P3-03",
        "secondary_p3_owners": [],
        "sources": ["generator_or_room:Bomb_random"],
        "hero_classes": [],
        "preconditions": (
            "Bomb.random rolls 1/4. ShopRoom rolls 2/4 directly. SecretArtilleryRoom places a pair, "
            "and RingOfWealth can upgrade a single bomb to a pair."
        ),
        "availability": "dungeon_drop",
        "actions": ["PICKUP", "DROP", "THROW", "LIGHTTHROW"],
        "passive_effects": ["Converts immediately into 2x standard Bomb on hero pickup."],
        "turn_cost": "1.0 turn (pickup)",
        "environment_effects": [],
        "failure_or_cancel": "If collection fails, the pair stays on the ground without a pickup delay.",
        "summary": "Paired floor bomb drop that converts into 2 standard Bombs upon pickup.",
        "persistence_notes": "Transient ground variant of Bomb; stackable=false before conversion.",
    },
    f"{PKG}items.food.Blandfruit$Chunks": {
        "id": "blandfruit_chunks",
        "category": "food",
        "p3_owner": "P3-03",
        "secondary_p3_owners": [],
        "sources": ["world_event:cooked_blandfruit_throw"],
        "hero_classes": [],
        "preconditions": "Frost, flame, toxic, paralytic, levitation or purity fruit shatters outside wells and pits.",
        "availability": "thrown_food_remnant",
        "actions": ["DROP", "THROW", "EAT"],
        "passive_effects": ["Restores full starving-tier satiety (450 hunger) with no potion side effect."],
        "turn_cost": "3.0 turns (1.0 with meal talent)",
        "environment_effects": [],
        "failure_or_cancel": "None; behaves as standard Food after pickup.",
        "summary": "Edible blandfruit chunks left behind when a thrown cooked Blandfruit shatters its potion effect.",
        "persistence_notes": "Stackable, bones=true, energy=450 (Hunger.STARVING).",
    },
    f"{PKG}items.food.Pasty$FishLeftover": {
        "id": "fish_leftover",
        "category": "food",
        "p3_owner": "P3-03",
        "secondary_p3_owners": [],
        "sources": ["holiday_event:LUNAR_NEW_YEAR_Pasty_eat"],
        "hero_classes": [],
        "preconditions": "Awarded when eating Pasty (Steamed Fish) during Holiday.LUNAR_NEW_YEAR.",
        "availability": "holiday_seasonal",
        "actions": ["DROP", "THROW", "EAT"],
        "passive_effects": ["Restores 150 hunger (half of Hunger.HUNGRY)."],
        "turn_cost": "3.0 turns (1.0 with meal talent)",
        "environment_effects": [],
        "failure_or_cancel": "Dropped at hero's feet if backpack is full when eating Steamed Fish.",
        "summary": "Leftover fish item awarded when eating Lunar New Year Pasty, restoring 150 hunger.",
        "persistence_notes": "Stackable, bones=true, energy=150 (Hunger.HUNGRY/2).",
    },
    f"{PKG}items.journal.AlchemyPage": {
        "id": "alchemy_page",
        "category": "journal",
        "p3_owner": "P3-08",
        "secondary_p3_owners": ["P3-07"],
        "sources": ["room:LaboratoryRoom"],
        "hero_classes": [],
        "preconditions": (
            "LaboratoryRoom targets chapter 2 if at most five pages are missing, otherwise chapter 1. "
            "Starting in that chapter, drop the first min(missing, chapter - target + 1) pages still "
            "undiscovered."
        ),
        "availability": "dungeon_room_drop",
        "actions": ["PICKUP"],
        "passive_effects": ["Unlocks the corresponding Alchemy Guide journal page on pickup."],
        "turn_cost": "1.0 turn (pickup)",
        "environment_effects": [],
        "failure_or_cancel": "Consumed immediately into Journal upon pickup.",
        "summary": "Journal pickup in Laboratory rooms that unlocks an Alchemy Guide recipe page.",
        "persistence_notes": "Journal state saved globally in Document.ALCHEMY_GUIDE.",
    },
    f"{PKG}items.journal.GuidePage": {
        "id": "guide_page",
        "category": "journal",
        "p3_owner": "P3-08",
        "secondary_p3_owners": [],
        "sources": ["dungeon_drop:EntranceRoom_and_RegularLevel"],
        "hero_classes": [],
        "preconditions": (
            "Depth 2 entrance supplies GUIDE_SEARCHING if undiscovered. Each regular floor rolls 0.25 * "
            "(depth - 1), guaranteed at depth 5 or deeper, for the first other undiscovered page."
        ),
        "availability": "dungeon_drop",
        "actions": ["PICKUP"],
        "passive_effects": ["Unlocks an Adventurer's Guide page on pickup."],
        "turn_cost": "1.0 turn (pickup)",
        "environment_effects": [],
        "failure_or_cancel": "Consumed immediately into Journal upon pickup.",
        "summary": "Journal pickup that unlocks an Adventurer's Guide tip page.",
        "persistence_notes": "Journal state saved globally in Document.ADVENTURERS_GUIDE.",
    },
    f"{PKG}items.journal.Guidebook": {
        "id": "guidebook",
        "category": "journal",
        "p3_owner": "P3-08",
        "secondary_p3_owners": [],
        "sources": ["room:Sewers_depth1_entrance"],
        "hero_classes": [],
        "preconditions": "Depth 1 entrance if GUIDE_INTRO is unread or SPDSettings.intro() is true.",
        "availability": "depth1_pickup",
        "actions": ["PICKUP"],
        "passive_effects": ["Unlocks the core 7 Adventurer's Guide tutorial pages on pickup."],
        "turn_cost": "1.0 turn (pickup)",
        "environment_effects": [],
        "failure_or_cancel": "Consumed immediately into Journal upon pickup.",
        "summary": "Depth-1 tutorial guidebook pickup that unlocks the core Adventurer's Guide pages.",
        "persistence_notes": "Journal state saved globally in Document.ADVENTURERS_GUIDE.",
    },
    f"{PKG}items.journal.RegionLorePage$Sewers": {
        "id": "region_lore_page_sewers",
        "category": "journal",
        "p3_owner": "P3-08",
        "secondary_p3_owners": [],
        "sources": ["dungeon_drop:Sewers_floors"],
        "hero_classes": [],
        "preconditions": "Sewers (depths 1-4), SEWERS_GUARD. " + _REGION_LORE_GATE,
        "availability": "region_lore_drop",
        "actions": ["PICKUP"],
        "passive_effects": ["Unlocks a Sewers lore page in Document.SEWERS_GUARD on pickup."],
        "turn_cost": "1.0 turn (pickup)",
        "environment_effects": [],
        "failure_or_cancel": "Consumed immediately into Journal upon pickup.",
        "summary": "Sewers region lore page pickup unlocking Document.SEWERS_GUARD entries.",
        "persistence_notes": "Journal state saved globally in Document.SEWERS_GUARD.",
    },
    f"{PKG}items.journal.RegionLorePage$Prison": {
        "id": "region_lore_page_prison",
        "category": "journal",
        "p3_owner": "P3-08",
        "secondary_p3_owners": [],
        "sources": ["dungeon_drop:Prison_floors"],
        "hero_classes": [],
        "preconditions": "Prison (depths 6-9), PRISON_WARDEN. " + _REGION_LORE_GATE,
        "availability": "region_lore_drop",
        "actions": ["PICKUP"],
        "passive_effects": ["Unlocks a Prison lore page in Document.PRISON_WARDEN on pickup."],
        "turn_cost": "1.0 turn (pickup)",
        "environment_effects": [],
        "failure_or_cancel": "Consumed immediately into Journal upon pickup.",
        "summary": "Prison region lore page pickup unlocking Document.PRISON_WARDEN entries.",
        "persistence_notes": "Journal state saved globally in Document.PRISON_WARDEN.",
    },
    f"{PKG}items.journal.RegionLorePage$Caves": {
        "id": "region_lore_page_caves",
        "category": "journal",
        "p3_owner": "P3-08",
        "secondary_p3_owners": [],
        "sources": ["dungeon_drop:Caves_floors"],
        "hero_classes": [],
        "preconditions": "Caves (depths 11-14), CAVES_EXPLORER. " + _REGION_LORE_GATE,
        "availability": "region_lore_drop",
        "actions": ["PICKUP"],
        "passive_effects": ["Unlocks a Caves lore page in Document.CAVES_EXPLORER on pickup."],
        "turn_cost": "1.0 turn (pickup)",
        "environment_effects": [],
        "failure_or_cancel": "Consumed immediately into Journal upon pickup.",
        "summary": "Caves region lore page pickup unlocking Document.CAVES_EXPLORER entries.",
        "persistence_notes": "Journal state saved globally in Document.CAVES_EXPLORER.",
    },
    f"{PKG}items.journal.RegionLorePage$City": {
        "id": "region_lore_page_city",
        "category": "journal",
        "p3_owner": "P3-08",
        "secondary_p3_owners": [],
        "sources": ["dungeon_drop:City_floors"],
        "hero_classes": [],
        "preconditions": "Dwarven City (depths 16-19), CITY_WARLOCK. " + _REGION_LORE_GATE,
        "availability": "region_lore_drop",
        "actions": ["PICKUP"],
        "passive_effects": ["Unlocks a City lore page in Document.CITY_WARLOCK on pickup."],
        "turn_cost": "1.0 turn (pickup)",
        "environment_effects": [],
        "failure_or_cancel": "Consumed immediately into Journal upon pickup.",
        "summary": "Dwarven City region lore page pickup unlocking Document.CITY_WARLOCK entries.",
        "persistence_notes": "Journal state saved globally in Document.CITY_WARLOCK.",
    },
    f"{PKG}items.journal.RegionLorePage$Halls": {
        "id": "region_lore_page_halls",
        "category": "journal",
        "p3_owner": "P3-08",
        "secondary_p3_owners": [],
        "sources": ["dungeon_drop:Halls_floors"],
        "hero_classes": [],
        "preconditions": "Demon Halls (depths 21-24), HALLS_KING. " + _REGION_LORE_GATE,
        "availability": "region_lore_drop",
        "actions": ["PICKUP"],
        "passive_effects": ["Unlocks a Demon Halls lore page in Document.HALLS_KING on pickup."],
        "turn_cost": "1.0 turn (pickup)",
        "environment_effects": [],
        "failure_or_cancel": "Consumed immediately into Journal upon pickup.",
        "summary": "Demon Halls region lore page pickup unlocking Document.HALLS_KING entries.",
        "persistence_notes": "Journal state saved globally in Document.HALLS_KING.",
    },
}

EXCLUDED_CLASSES_68: dict[str, tuple[str, str, str]] = {
    # 23 abstract classes
    f"{PKG}items.EquipableItem": ("abstract_class", "Abstract base class for equipable items (weapons, armor, rings, artifacts).", "Modifier.isAbstract(EquipableItem.class)"),
    f"{PKG}items.KindOfWeapon": ("abstract_class", "Abstract base class for melee and missile weapons.", "Modifier.isAbstract(KindOfWeapon.class)"),
    f"{PKG}items.KindofMisc": ("abstract_class", "Abstract base class for miscellaneous equipment slots (rings, artifacts).", "Modifier.isAbstract(KindofMisc.class)"),
    f"{PKG}items.armor.ClassArmor": ("abstract_class", "Abstract hero-specific armor base; instantiated via the 6 concrete subclass armors.", "Modifier.isAbstract(ClassArmor.class)"),
    f"{PKG}items.journal.DocumentPage": ("abstract_class", "Abstract journal pickup base; concrete pickups are GuidePage, AlchemyPage, and RegionLorePage$.", "Modifier.isAbstract(DocumentPage.class)"),
    f"{PKG}items.keys.Key": ("abstract_class", "Abstract dungeon key base; concrete keys are IronKey, GoldenKey, CrystalKey, WornKey.", "Modifier.isAbstract(Key.class)"),
    f"{PKG}items.potions.brews.Brew": ("abstract_class", "Abstract brew base class extending Potion.", "Modifier.isAbstract(Brew.class)"),
    f"{PKG}items.potions.elixirs.Elixir": ("abstract_class", "Abstract elixir base class extending Potion.", "Modifier.isAbstract(Elixir.class)"),
    f"{PKG}items.remains.RemainsItem": ("abstract_class", "Abstract hero remains pickup base; concrete items are the 6 class remains.", "Modifier.isAbstract(RemainsItem.class)"),
    f"{PKG}items.scrolls.InventoryScroll": ("abstract_class", "Abstract scroll base requiring backpack item selection.", "Modifier.isAbstract(InventoryScroll.class)"),
    f"{PKG}items.scrolls.Scroll": ("abstract_class", "Abstract scroll base class.", "Modifier.isAbstract(Scroll.class)"),
    f"{PKG}items.scrolls.exotic.ExoticScroll": ("abstract_class", "Abstract exotic scroll base class.", "Modifier.isAbstract(ExoticScroll.class)"),
    f"{PKG}items.spells.InventorySpell": ("abstract_class", "Abstract spell base requiring backpack item selection.", "Modifier.isAbstract(InventorySpell.class)"),
    f"{PKG}items.spells.Spell": ("abstract_class", "Abstract alchemy spell base class.", "Modifier.isAbstract(Spell.class)"),
    f"{PKG}items.spells.TargetedSpell": ("abstract_class", "Abstract spell base requiring cell targeting.", "Modifier.isAbstract(TargetedSpell.class)"),
    f"{PKG}items.stones.InventoryStone": ("abstract_class", "Abstract runestone base requiring backpack item selection.", "Modifier.isAbstract(InventoryStone.class)"),
    f"{PKG}items.stones.Runestone": ("abstract_class", "Abstract runestone base class.", "Modifier.isAbstract(Runestone.class)"),
    f"{PKG}items.trinkets.Trinket": ("abstract_class", "Abstract trinket base class.", "Modifier.isAbstract(Trinket.class)"),
    f"{PKG}items.wands.DamageWand": ("abstract_class", "Abstract damaging wand base class.", "Modifier.isAbstract(DamageWand.class)"),
    f"{PKG}items.wands.Wand": ("abstract_class", "Abstract wand base class.", "Modifier.isAbstract(Wand.class)"),
    f"{PKG}items.weapon.Weapon": ("abstract_class", "Abstract weapon base class defining enchantments, accuracy, and speed.", "Modifier.isAbstract(Weapon.class)"),
    f"{PKG}items.weapon.missiles.MissileWeapon": ("abstract_class", "Abstract thrown/missile weapon base class.", "Modifier.isAbstract(MissileWeapon.class)"),
    f"{PKG}items.weapon.missiles.darts.TippedDart": ("abstract_class", "Abstract tipped dart base class.", "Modifier.isAbstract(TippedDart.class)"),
    # 9 non-abstract base classes
    f"{PKG}items.Item": ("non_abstract_base_class", "Root Item base class; never spawned directly as a playable item.", "ItemCatalogProbe.skipDirectBase (Item.class)"),
    f"{PKG}items.armor.Armor": ("non_abstract_base_class", "Non-abstract armor hierarchy base used for type/reflection checks; concrete armors are Cloth..Plate and ClassArmor subclasses.", "ItemCatalogProbe.skipDirectBase (Armor.class)"),
    f"{PKG}items.artifacts.Artifact": ("non_abstract_base_class", "Non-abstract artifact hierarchy base; concrete artifacts are subclasses.", "ItemCatalogProbe.skipDirectBase (Artifact.class)"),
    f"{PKG}items.bags.Bag": ("non_abstract_base_class", "Non-abstract container base class; concrete bags are Backpack, VelvetPouch, PotionBandolier, ScrollHolder, MagicalHolster.", "ItemCatalogProbe.skipDirectBase (Bag.class)"),
    f"{PKG}items.potions.Potion": ("non_abstract_base_class", "Non-abstract potion base class hosting static color/alchemy handlers; never spawned directly.", "ItemCatalogProbe.skipDirectBase (Potion.class)"),
    f"{PKG}items.potions.exotic.ExoticPotion": ("non_abstract_base_class", "Non-abstract exotic potion base class hosting regToExo/exoToReg maps; never spawned directly.", "ItemCatalogProbe.skipDirectBase (ExoticPotion.class)"),
    f"{PKG}items.rings.Ring": ("non_abstract_base_class", "Non-abstract ring base class hosting gem icon/handler state; concrete rings are subclasses.", "ItemCatalogProbe.skipDirectBase (Ring.class)"),
    f"{PKG}items.weapon.melee.MeleeWeapon": ("non_abstract_base_class", "Non-abstract melee weapon base class; concrete weapons are subclasses.", "ItemCatalogProbe.skipDirectBase (MeleeWeapon.class)"),
    f"{PKG}plants.Plant$Seed": ("non_abstract_base_class", "Non-abstract plant seed base class; concrete seeds are Plant subclasses.", "ItemCatalogProbe.skipDirectBase (Plant.Seed.class)"),
    # 10 placeholder stubs
    f"{PKG}items.food.MysteryMeat$PlaceHolder": ("placeholder_stub", "UI/quickrecipe placeholder matching any MysteryMeat/StewedMeat/ChargrilledMeat/FrozenCarpaccio.", "MysteryMeat.PlaceHolder"),
    f"{PKG}items.potions.Potion$PlaceHolder": ("placeholder_stub", "UI/catalog placeholder matching regular and exotic potions.", "Potion.PlaceHolder"),
    f"{PKG}items.scrolls.Scroll$PlaceHolder": ("placeholder_stub", "UI/catalog placeholder matching regular and exotic scrolls.", "Scroll.PlaceHolder"),
    f"{PKG}items.stones.Runestone$PlaceHolder": ("placeholder_stub", "UI/quickrecipe placeholder matching any Runestone.", "Runestone.PlaceHolder"),
    f"{PKG}items.trinkets.Trinket$PlaceHolder": ("placeholder_stub", "UI/quickrecipe placeholder matching any Trinket.", "Trinket.PlaceHolder"),
    f"{PKG}items.trinkets.TrinketCatalyst$RandomTrinket": ("placeholder_stub", "RewardWindow checks for this placeholder. WndTrinket fills all four choices with rolled trinkets.", "TrinketCatalyst.RandomTrinket"),
    f"{PKG}items.wands.Wand$PlaceHolder": ("placeholder_stub", "UI/quickrecipe placeholder matching any Wand.", "Wand.PlaceHolder"),
    f"{PKG}items.weapon.missiles.MissileWeapon$PlaceHolder": ("placeholder_stub", "UI/quickrecipe placeholder matching any MissileWeapon.", "MissileWeapon.PlaceHolder"),
    f"{PKG}plants.Plant$Seed$PlaceHolder": ("placeholder_stub", "UI/quickrecipe placeholder matching any Plant.Seed.", "Plant.Seed.PlaceHolder"),
    f"{PKG}windows.WndBag$Placeholder": ("placeholder_stub", "Inventory bag-slot UI placeholder widget subclassing Item.", "WndBag.Placeholder"),
    # 12 anonymous UI or recipe stubs
    f"{PKG}actors.hero.abilities.cleric.Trinity$WndItemtypeSelect$1": ("anonymous_ui_or_recipe_stub", "Anonymous WornShortsword display item used as weapon-type button icon in Cleric Trinity UI.", "Trinity.WndItemtypeSelect$1"),
    f"{PKG}actors.hero.abilities.cleric.Trinity$WndItemtypeSelect$2": ("anonymous_ui_or_recipe_stub", "Anonymous ClothArmor display item used as armor-type button icon in Cleric Trinity UI.", "Trinity.WndItemtypeSelect$2"),
    f"{PKG}items.potions.Potion$SeedToPotion$1": ("anonymous_ui_or_recipe_stub", "Anonymous WndBag.Placeholder returned by SeedToPotion.sampleOutput() in Alchemy UI.", "Potion.SeedToPotion$1"),
    f"{PKG}ui.ItemSlot$1": ("anonymous_ui_or_recipe_stub", "LootIndicator uses the virtual item ItemSlot.CHEST as the icon for Heap.Type.CHEST.", "ItemSlot$1"),
    f"{PKG}ui.ItemSlot$2": ("anonymous_ui_or_recipe_stub", "Anonymous static Item sentinel for ItemSlot UI states.", "ItemSlot$2"),
    f"{PKG}ui.ItemSlot$3": ("anonymous_ui_or_recipe_stub", "Anonymous static Item sentinel for ItemSlot UI states.", "ItemSlot$3"),
    f"{PKG}ui.ItemSlot$4": ("anonymous_ui_or_recipe_stub", "Anonymous static Item sentinel for ItemSlot UI states.", "ItemSlot$4"),
    f"{PKG}ui.ItemSlot$5": ("anonymous_ui_or_recipe_stub", "Anonymous static Item sentinel for ItemSlot UI states.", "ItemSlot$5"),
    f"{PKG}ui.ItemSlot$6": ("anonymous_ui_or_recipe_stub", "Anonymous static Item sentinel for ItemSlot UI states.", "ItemSlot$6"),
    f"{PKG}ui.QuickRecipe$3": ("anonymous_ui_or_recipe_stub", "Anonymous WndBag.Placeholder icon for QuickRecipe alchemical preview.", "QuickRecipe$3"),
    f"{PKG}ui.QuickRecipe$4": ("anonymous_ui_or_recipe_stub", "Anonymous Blandfruit icon for QuickRecipe CookFruit preview.", "QuickRecipe$4"),
    f"{PKG}windows.WndCombo$1": ("anonymous_ui_or_recipe_stub", "Anonymous Item icon stub used in Duelist/Gladiator combo UI.", "WndCombo$1"),
    # 12 internal transient or VFX helpers
    f"{PKG}actors.hero.spells.HolyLance$HolyLanceVFX": ("internal_transient_or_vfx_helper", "Transient Item sprite carrier used solely for HolyLance missile animation.", "HolyLance.HolyLanceVFX"),
    f"{PKG}actors.mobs.GnollGeomancer$Boulder": ("internal_transient_or_vfx_helper", "Internal enemy projectile Item carrier used by GnollGeomancer boulder attack.", "GnollGeomancer.Boulder"),
    f"{PKG}actors.mobs.Tengu$BombAbility$BombItem": ("internal_transient_or_vfx_helper", "Internal boss ability projectile/hazard Item carrier for Tengu bomb toss.", "Tengu.BombAbility.BombItem"),
    f"{PKG}actors.mobs.Tengu$ShockerAbility$ShockerItem": ("internal_transient_or_vfx_helper", "Internal boss ability hazard Item carrier for Tengu shocker trap.", "Tengu.ShockerAbility.ShockerItem"),
    f"{PKG}items.bombs.Bomb$ConjuredBomb": ("internal_transient_or_vfx_helper", "Transient non-inventory bomb subclass spawned purely to trigger magical explosion effects.", "Bomb.ConjuredBomb"),
    f"{PKG}items.wands.WandOfRegrowth$Dewcatcher$Seed": ("internal_transient_or_vfx_helper", "Internal plant seed class for WandOfRegrowth Dewcatcher plant; never spawned as inventory item.", "WandOfRegrowth.Dewcatcher.Seed"),
    f"{PKG}items.wands.WandOfRegrowth$Seedpod$Seed": ("internal_transient_or_vfx_helper", "Internal plant seed class for WandOfRegrowth Seedpod plant; never spawned as inventory item.", "WandOfRegrowth.Seedpod.Seed"),
    f"{PKG}items.weapon.SpiritBow$SpiritArrow": ("internal_transient_or_vfx_helper", "Non-static inner projectile wrapper created per SpiritBow shot; never enters inventory.", "SpiritBow.SpiritArrow"),
    f"{PKG}items.weapon.curses.Explosive$ExplosiveCurseBomb": ("internal_transient_or_vfx_helper", "Transient ConjuredBomb subclass spawned by the Explosive weapon curse proc.", "Explosive.ExplosiveCurseBomb"),
    f"{PKG}plants.BlandfruitBush$Seed": ("internal_transient_or_vfx_helper", "Internal seed class for BlandfruitBush plant; Dungeon drops Blandfruit directly instead of seeds.", "BlandfruitBush.Seed"),
    f"{PKG}sprites.ScorpioSprite$ScorpioShot": ("internal_transient_or_vfx_helper", "Internal sprite-only projectile carrier for Scorpio attack animation.", "ScorpioSprite.ScorpioShot"),
    f"{PKG}sprites.TenguSprite$TenguShuriken": ("internal_transient_or_vfx_helper", "Internal sprite-only projectile carrier for Tengu shuriken attack animation.", "TenguSprite.TenguShuriken"),
    # 2 legacy unobtainable artifacts
    f"{PKG}items.artifacts.CapeOfThorns": ("legacy_unobtainable_artifact", "Legacy artifact omitted from Generator.Category.ARTIFACT and Catalog.ARTIFACTS with zero spawn/drop/craft paths in v4.0.3.", "Generator.Category.ARTIFACT & Catalog.ARTIFACTS"),
    f"{PKG}items.artifacts.LloydsBeacon": ("legacy_unobtainable_artifact", "Legacy artifact omitted from Generator.Category.ARTIFACT and Catalog.ARTIFACTS with zero spawn/drop/craft paths in v4.0.3.", "Generator.Category.ARTIFACT & Catalog.ARTIFACTS"),
}


BEHAVIOR_VARIANTS_8: dict[str, list[dict[str, object]]] = {
    f"{PKG}items.Ankh": [
        {
            "variant_key": "unblessed",
            "is_variant": False,
            "variant_condition": "Default state (blessed == false) when bought or found.",
            "actions": ["DROP", "THROW", "BLESS"],
            "default_action": None,
            "summary": "Opens the resurrection choice on death. Recovery of lost belongings uses a LostBackpack.",
            "turn_cost": "BLESS 1 turn. DROP or THROW 1 turn.",
            "failure_or_cancel": "BLESS appears only with a full Waterskin. It empties the Waterskin.",
        },
        {
            "variant_key": "blessed",
            "is_variant": True,
            "variant_condition": "Use BLESS with a full Waterskin or expose the Ankh itself to WaterOfHealth.affectItem.",
            "actions": ["DROP", "THROW"],
            "default_action": None,
            "summary": "Revive in place with HT / 4 HP, PotionOfHealing.cure and 3 turns of invulnerability. Keep inventory.",
            "failure_or_cancel": "Consumed on death trigger; cannot be blessed again.",
        },
    ],
    f"{PKG}items.food.Blandfruit": [
        {
            "variant_key": "uncooked",
            "is_variant": False,
            "variant_condition": "Default uncooked state (potionAttrib == null) when picked up or generated.",
            "actions": ["DROP", "THROW", "EAT"],
            "default_action": None,
            "summary": "Raw Blandfruit that cannot be eaten yet; must be cooked with a Seed in an alchemy pot.",
            "failure_or_cancel": "Eating while uncooked logs a warning and does not consume the item or grant satiety.",
            "turn_cost": "EAT 0 turns while raw. DROP or THROW 1 turn.",
        },
        {
            "variant_key": "sunfruit",
            "is_variant": True,
            "variant_condition": "Cooked with Sungrass$Seed (PotionOfHealing).",
            "actions": ["DROP", "THROW", "EAT"],
            "default_action": "EAT",
            "summary": "Cooked Blandfruit restoring starving-tier satiety (450) and applying PotionOfHealing on eat.",
        },
        {
            "variant_key": "rotfruit",
            "is_variant": True,
            "variant_condition": "Cooked with Rotberry$Seed (PotionOfStrength).",
            "actions": ["DROP", "THROW", "EAT"],
            "default_action": "EAT",
            "summary": "Cooked Blandfruit restoring starving-tier satiety (450) and granting +1 Strength (PotionOfStrength) on eat.",
        },
        {
            "variant_key": "earthfruit",
            "is_variant": True,
            "variant_condition": "Cooked with Earthroot$Seed (PotionOfParalyticGas).",
            "actions": ["DROP", "THROW", "EAT"],
            "default_action": "THROW",
            "summary": "Thrown cooked Blandfruit that shatters ParalyticGas on impact and drops Blandfruit$Chunks.",
        },
        {
            "variant_key": "blindfruit",
            "is_variant": True,
            "variant_condition": "Cooked with Blindweed$Seed (PotionOfInvisibility).",
            "actions": ["DROP", "THROW", "EAT"],
            "default_action": "EAT",
            "summary": "Cooked Blandfruit restoring starving-tier satiety (450) and granting PotionOfInvisibility on eat.",
        },
        {
            "variant_key": "firefruit",
            "is_variant": True,
            "variant_condition": "Cooked with Firebloom$Seed (PotionOfLiquidFlame).",
            "actions": ["DROP", "THROW", "EAT"],
            "default_action": "THROW",
            "summary": "Thrown cooked Blandfruit that shatters LiquidFlame on impact and drops Blandfruit$Chunks.",
        },
        {
            "variant_key": "icefruit",
            "is_variant": True,
            "variant_condition": "Cooked with Icecap$Seed (PotionOfFrost).",
            "actions": ["DROP", "THROW", "EAT"],
            "default_action": "THROW",
            "summary": "Thrown cooked Blandfruit that shatters Frost on impact and drops Blandfruit$Chunks.",
        },
        {
            "variant_key": "fadefruit",
            "is_variant": True,
            "variant_condition": "Cooked with Fadeleaf$Seed (PotionOfMindVision).",
            "actions": ["DROP", "THROW", "EAT"],
            "default_action": "EAT",
            "summary": "Cooked Blandfruit restoring starving-tier satiety (450) and granting PotionOfMindVision on eat.",
        },
        {
            "variant_key": "sorrowfruit",
            "is_variant": True,
            "variant_condition": "Cooked with Sorrowmoss$Seed (PotionOfToxicGas).",
            "actions": ["DROP", "THROW", "EAT"],
            "default_action": "THROW",
            "summary": "Thrown cooked Blandfruit that shatters ToxicGas on impact and drops Blandfruit$Chunks.",
        },
        {
            "variant_key": "stormfruit",
            "is_variant": True,
            "variant_condition": "Cooked with Stormvine$Seed (PotionOfLevitation).",
            "actions": ["DROP", "THROW", "EAT", "CHOOSE"],
            "default_action": "CHOOSE",
            "summary": "Cooked Blandfruit granting PotionOfLevitation on eat (or shattering confusion gas if thrown).",
        },
        {
            "variant_key": "dreamfruit",
            "is_variant": True,
            "variant_condition": "Cooked with Mageroyal$Seed (PotionOfPurity).",
            "actions": ["DROP", "THROW", "EAT", "CHOOSE"],
            "default_action": "CHOOSE",
            "summary": "Cooked Blandfruit granting PotionOfPurity cleansing on eat (or purifying gas if thrown).",
        },
        {
            "variant_key": "starfruit",
            "is_variant": True,
            "variant_condition": "Cooked with Starflower$Seed (PotionOfExperience).",
            "actions": ["DROP", "THROW", "EAT"],
            "default_action": "EAT",
            "summary": "Cooked Blandfruit restoring starving-tier satiety (450) and granting PotionOfExperience on eat.",
        },
        {
            "variant_key": "swiftfruit",
            "is_variant": True,
            "variant_condition": "Cooked with Swiftthistle$Seed (PotionOfHaste).",
            "actions": ["DROP", "THROW", "EAT"],
            "default_action": "EAT",
            "summary": "Cooked Blandfruit restoring starving-tier satiety (450) and granting PotionOfHaste on eat.",
        },
    ],
    f"{PKG}items.food.Pasty": [
        {
            "variant_key": "none",
            "is_variant": False,
            "variant_condition": "Holiday.NONE (outside seasonal holiday windows).",
            "summary": "Standard Cornish Pasty restoring full starving-tier satiety (450 hunger) with no seasonal bonus.",
        },
        {
            "variant_key": "lunar_new_year",
            "is_variant": True,
            "variant_condition": "Holiday.LUNAR_NEW_YEAR (Steamed Fish).",
            "summary": "At EAT the base energy changes from 450 to 300. FishLeftover supplies another 150 or drops if the bag is full.",
        },
        {
            "variant_key": "april_fools",
            "is_variant": True,
            "variant_condition": "Holiday.APRIL_FOOLS (Chocolate Amulet).",
            "summary": "Restores 450 hunger, plays a mimic sound and instantly applies 2 turns of charging to uncursed artifacts.",
        },
        {
            "variant_key": "easter",
            "is_variant": True,
            "variant_condition": "Holiday.EASTER (Easter Egg).",
            "summary": "Restores 450 hunger and instantly applies 2 turns of charging to uncursed artifacts.",
        },
        {
            "variant_key": "pride",
            "is_variant": True,
            "variant_condition": "Holiday.PRIDE (Rainbow Potion).",
            "summary": "Restores 450 hunger and charms an adjacent enemy for 5 turns, preferring the current focus and excluding BOSS and MINIBOSS.",
        },
        {
            "variant_key": "shatteredpd_birthday",
            "is_variant": True,
            "variant_condition": "Holiday.SHATTEREDPD_BIRTHDAY (Shattered Cake).",
            "summary": "Restores 450 hunger and grants 10% of current level's max XP (minimum 2 XP).",
        },
        {
            "variant_key": "halloween",
            "is_variant": True,
            "variant_condition": "Holiday.HALLOWEEN (Pumpkin Pie).",
            "summary": "Restores 450 hunger and heals 5% of max HP (minimum 3 HP).",
        },
        {
            "variant_key": "pd_birthday",
            "is_variant": True,
            "variant_condition": "Holiday.PD_BIRTHDAY (Vanilla Cake).",
            "summary": "Restores 450 hunger and grants 10% of current level's max XP (minimum 2 XP).",
        },
        {
            "variant_key": "winter_holidays",
            "is_variant": True,
            "variant_condition": "Holiday.WINTER_HOLIDAYS (Candy Cane).",
            "summary": "Restores 450 hunger and immediately adds 0.5 charge to each Wand.Charger.",
        },
        {
            "variant_key": "new_years",
            "is_variant": True,
            "variant_condition": "Holiday.NEW_YEARS (Sparkling Potion).",
            "summary": "Restores 450 hunger, plays drink SFX, and grants a Barrier shield of 10% max HP (minimum 5).",
        },
    ],
    f"{PKG}items.spells.ReclaimTrap": [
        {
            "variant_key": "empty",
            "is_variant": False,
            "variant_condition": "No ReclaimedTrap buff storing a trap class.",
            "summary": "Disarms a visible active trap at the projectile collision cell and stores its class in ReclaimedTrap.",
            "turn_cost": "CAST 1 turn after firing, even without a valid trap. No charge spent.",
            "failure_or_cancel": "MagicImmune or cancellation before firing costs nothing. Missing, hidden or inactive traps give a warning.",
        },
        {
            "variant_key": "stored",
            "is_variant": True,
            "variant_condition": "Hero has ReclaimedTrap buff storing a captured Trap class.",
            "summary": "Removes ReclaimedTrap, recreates its trap at the collision cell, marks it reclaimed and activates it.",
            "turn_cost": "CAST 1 turn and 1 charge on release.",
            "failure_or_cancel": "MagicImmune or cancellation before firing preserves the stored trap, charge and turn.",
        },
    ],
    f"{PKG}items.spells.BeaconOfReturning": [
        {
            "variant_key": "unset",
            "is_variant": False,
            "variant_condition": "No BeaconTracker buff and legacy returnDepth == -1.",
            "summary": "Stores the current depth, branch and cell on the hero in BeaconTracker and marks the location in Notes.",
            "turn_cost": "CAST sets the beacon for 1 turn without spending a charge.",
            "failure_or_cancel": "MagicImmune prevents setting the beacon without spending time or a charge.",
        },
        {
            "variant_key": "set",
            "is_variant": True,
            "variant_condition": "Hero has a BeaconTracker anchor or a legacy returnDepth != -1.",
            "summary": (
                "Choose reset or return. A successful return consumes 1 charge. The final charge clears the anchor. "
                "DROP and THROW reset the item's legacy returnDepth."
            ),
            "turn_cost": "Reset costs 1 turn and no charge. Same-floor return costs 1 turn. Interfloor return switches scenes without an explicit turn cost.",
            "failure_or_cancel": (
                "MagicImmune, cancellation or failed teleport costs nothing. Same-floor displacement needs a free neighbor. "
                "Interfloor travel rejects a locked level, MiningLevel, VaultLevel or carrying the Amulet, "
                "and destinations at depths 11-19 on branch 1."
            ),
        },
    ],
    f"{PKG}items.BrokenSeal": [
        {
            "variant_key": "no_glyph",
            "is_variant": False,
            "variant_condition": "Detached or affixed without an inscribed armor Glyph (glyph == null).",
            "summary": "On equipped Warrior armor, a ready seal grants 3 + 2 * tier + IRON_WILL points of shielding on positive non-hunger damage if HP is at or below half or the hit would bring HP there after shielding. Transfers up to one upgrade.",
        },
        {
            "variant_key": "glyph",
            "is_variant": True,
            "variant_condition": "Glyph from VaultMirror or armor inscribed while the seal is attached. On detachment RUNIC_TRANSFERENCE retains common/uncommon glyphs at rank 1 and all glyphs at rank 2.",
            "summary": "Transfers its stored Armor.Glyph onto newly affixed armor (with conflict prompt if target armor already has a different glyph).",
        },
    ],
    f"{PKG}items.weapon.melee.MagesStaff": [
        {
            "variant_key": "unimbued",
            "is_variant": False,
            "variant_condition": "Constructed with wand == null (melee-only state before imbuing).",
            "actions": ["DROP", "THROW", "EQUIP", "IMBUE", "ZAP"],
            "summary": "Tier-1 melee weapon with no imbued wand; zapping opens the item info window until imbued via AC_IMBUE.",
        },
        {
            "variant_key": "imbued",
            "is_variant": True,
            "variant_condition": "Imbued with a Wand (e.g. Mage starts with WandOfMagicMissile imbued).",
            "actions": ["DROP", "THROW", "EQUIP", "IMBUE", "ZAP"],
            "summary": "Melee staff carrying an imbued Wand, supporting AC_ZAP, wand-level scaling/charge bonus, and Battlemage on-hit wand procs.",
        },
    ],
    f"{PKG}items.spells.SummonElemental": [
        {
            "variant_key": "newborn",
            "is_variant": False,
            "variant_condition": "Default crafted state (summonClass == AllyNewBornElemental).",
            "summary": "Summons an allied Newborn Elemental at an adjacent passable tile (or teleports existing active elemental).",
        },
        {
            "variant_key": "fire",
            "is_variant": True,
            "variant_condition": "Imbued via AC_IMBUE with PotionOfLiquidFlame.",
            "summary": "Summons an allied Fire Elemental (ranged fire bolts / burning melee) when cast.",
        },
        {
            "variant_key": "frost",
            "is_variant": True,
            "variant_condition": "Imbued via AC_IMBUE with PotionOfFrost.",
            "summary": "Summons an allied Frost Elemental (chilling attacks) when cast.",
        },
        {
            "variant_key": "shock",
            "is_variant": True,
            "variant_condition": "Imbued via AC_IMBUE with ScrollOfRecharging.",
            "summary": "Summons an allied Shock Elemental (lightning attacks) when cast.",
        },
        {
            "variant_key": "chaos",
            "is_variant": True,
            "variant_condition": "Imbued via AC_IMBUE with ScrollOfTransmutation.",
            "summary": "Summons an allied Chaos Elemental (random chaotic magic effects) when cast.",
        },
    ],
}

ABSTRACT_RECIPE_SPECS_2: dict[str, dict[str, object]] = {
    f"{PKG}items.Recipe": {
        "id": "recipe__abstract_recipe",
        "inputs": [],
        "in_quantity": [],
        "cost": None,
        "output": None,
        "out_quantity": None,
        "input_class_refs": [],
        "output_class_refs": [],
    },
    f"{PKG}items.Recipe$SimpleRecipe": {
        "id": "recipe__abstract_simple_recipe",
        "inputs": [],
        "in_quantity": [],
        "cost": None,
        "output": None,
        "out_quantity": None,
        "input_class_refs": [],
        "output_class_refs": [],
    },
}

CUSTOM_RECIPE_SPECS_14: dict[str, dict[str, object]] = {
    f"{PKG}items.ArcaneResin$Recipe": {
        "id": "recipe__arcane_resin",
        "inputs": [f"{PKG}items.wands.Wand (cursedKnown && !cursed)"],
        "in_quantity": [1],
        "cost": 5,
        "output": f"{PKG}items.ArcaneResin",
        "out_quantity": "2*(level-resinBonus+1) (+WandPreservation)",
        "input_expand": "all_wands",
        "output_expand": [f"{PKG}items.ArcaneResin"],
    },
    f"{PKG}items.LiquidMetal$Recipe": {
        "id": "recipe__liquid_metal",
        "inputs": [f"{PKG}items.weapon.missiles.MissileWeapon (cursedKnown && !cursed && isUpgradable())"],
        "in_quantity": [1],
        "cost": 3,
        "output": f"{PKG}items.LiquidMetal",
        "out_quantity": "scaled_by_tier_level_quantity_durability",
        "input_expand": "all_non_dart_missiles",
        "output_expand": [f"{PKG}items.LiquidMetal"],
    },
    f"{PKG}items.bombs.Bomb$EnhanceBomb": {
        "id": "recipe__enhance_bomb",
        "inputs": [f"{PKG}items.bombs.Bomb", "static_maps.enhance_bomb[*].catalyst"],
        "in_quantity": [1, 1],
        "cost": "bombCosts[output] (0..6)",
        "output": "static_maps.enhance_bomb[*].output",
        "out_quantity": 1,
        "input_expand": "enhance_bomb_inputs",
        "output_expand": "enhance_bomb_outputs",
    },
    f"{PKG}items.food.Blandfruit$CookFruit": {
        "id": "recipe__cook_fruit",
        "inputs": [f"{PKG}items.food.Blandfruit (uncooked)", f"{PKG}plants.Plant$Seed (in SeedToPotion.types)"],
        "in_quantity": [1, 1],
        "cost": 2,
        "output": f"{PKG}items.food.Blandfruit (cooked variant)",
        "out_quantity": 1,
        "input_expand": "cook_fruit_inputs",
        "output_expand": [f"{PKG}items.food.Blandfruit"],
    },
    f"{PKG}items.food.MeatPie$Recipe": {
        "id": "recipe__meat_pie",
        "inputs": [
            f"{PKG}items.food.Pasty | {PKG}items.food.PhantomMeat",
            f"{PKG}items.food.Food",
            f"{PKG}items.food.MysteryMeat | StewedMeat | ChargrilledMeat | FrozenCarpaccio",
        ],
        "in_quantity": [1, 1, 1],
        "cost": 6,
        "output": f"{PKG}items.food.MeatPie",
        "out_quantity": 1,
        "input_expand": [
            f"{PKG}items.food.Pasty",
            f"{PKG}items.food.PhantomMeat",
            f"{PKG}items.food.Food",
            f"{PKG}items.food.MysteryMeat",
            f"{PKG}items.food.StewedMeat",
            f"{PKG}items.food.ChargrilledMeat",
            f"{PKG}items.food.FrozenCarpaccio",
        ],
        "output_expand": [f"{PKG}items.food.MeatPie"],
    },
    f"{PKG}items.potions.Potion$SeedToPotion": {
        "id": "recipe__seed_to_potion",
        "inputs": ["static_maps.seed_to_potion keys (3x Plant$Seed)"],
        "in_quantity": [3],
        "cost": 0,
        "output": "static_maps.seed_to_potion values (or random Potion if mixed seeds)",
        "out_quantity": 1,
        "input_expand": "all_seeds_in_map",
        "output_expand": "all_potions",
    },
    f"{PKG}items.potions.brews.UnstableBrew$Recipe": {
        "id": "recipe__unstable_brew",
        "inputs": ["Potion | ExoticPotion (in ExoticPotion.regToExo)", f"{PKG}plants.Plant$Seed"],
        "in_quantity": [1, 1],
        "cost": 1,
        "output": f"{PKG}items.potions.brews.UnstableBrew",
        "out_quantity": 1,
        "input_expand": "unstable_brew_inputs",
        "output_expand": [f"{PKG}items.potions.brews.UnstableBrew"],
    },
    f"{PKG}items.potions.exotic.ExoticPotion$PotionToExotic": {
        "id": "recipe__potion_to_exotic",
        "inputs": ["static_maps.exotic_potions keys (Potion)"],
        "in_quantity": [1],
        "cost": 4,
        "output": "static_maps.exotic_potions[input] (ExoticPotion)",
        "out_quantity": 1,
        "input_expand": "all_potions",
        "output_expand": "all_exotic_potions",
    },
    f"{PKG}items.scrolls.Scroll$ScrollToStone": {
        "id": "recipe__scroll_to_stone",
        "inputs": ["static_maps.scroll_to_stone keys (Scroll)"],
        "in_quantity": [1],
        "cost": 0,
        "output": "static_maps.scroll_to_stone[input] (Runestone)",
        "out_quantity": 2,
        "input_expand": "all_scrolls",
        "output_expand": "all_stones",
    },
    f"{PKG}items.scrolls.exotic.ExoticScroll$ScrollToExotic": {
        "id": "recipe__scroll_to_exotic",
        "inputs": ["static_maps.exotic_scrolls keys (Scroll)"],
        "in_quantity": [1],
        "cost": 6,
        "output": "static_maps.exotic_scrolls[input] (ExoticScroll)",
        "out_quantity": 1,
        "input_expand": "all_scrolls",
        "output_expand": "all_exotic_scrolls",
    },
    f"{PKG}items.spells.Alchemize$Recipe": {
        "id": "recipe__alchemize",
        "inputs": [f"{PKG}plants.Plant$Seed", f"{PKG}items.stones.Runestone"],
        "in_quantity": [1, 1],
        "cost": 2,
        "output": f"{PKG}items.spells.Alchemize",
        "out_quantity": 8,
        "input_expand": "alchemize_inputs",
        "output_expand": [f"{PKG}items.spells.Alchemize"],
    },
    f"{PKG}items.spells.UnstableSpell$Recipe": {
        "id": "recipe__unstable_spell",
        "inputs": ["Scroll | ExoticScroll (in ExoticScroll.regToExo)", f"{PKG}items.stones.Runestone"],
        "in_quantity": [1, 1],
        "cost": 1,
        "output": f"{PKG}items.spells.UnstableSpell",
        "out_quantity": 1,
        "input_expand": "unstable_spell_inputs",
        "output_expand": [f"{PKG}items.spells.UnstableSpell"],
    },
    f"{PKG}items.trinkets.Trinket$UpgradeTrinket": {
        "id": "recipe__upgrade_trinket",
        "inputs": [f"{PKG}items.trinkets.Trinket (level < 3)"],
        "in_quantity": [1],
        "cost": "Trinket.upgradeEnergyCost() (6+2*lvl or 10+5*lvl)",
        "output": f"{PKG}items.trinkets.Trinket (same class, level+1)",
        "out_quantity": 1,
        "input_expand": "all_trinkets",
        "output_expand": "all_trinkets",
    },
    f"{PKG}items.trinkets.TrinketCatalyst$Recipe": {
        "id": "recipe__trinket_catalyst",
        "inputs": [f"{PKG}items.trinkets.TrinketCatalyst"],
        "in_quantity": [1],
        "cost": 6,
        "output": f"{PKG}items.trinkets.Trinket (chosen from 4 rolled options)",
        "out_quantity": 1,
        "input_expand": [f"{PKG}items.trinkets.TrinketCatalyst"],
        "output_expand": "all_trinkets",
    },
}


NON_ALCHEMY_TRANSFORMATIONS_23: tuple[dict[str, object], ...] = (
    {
        "id": "tx__transmute_melee_weapon",
        "name": "Transmute Melee Weapon",
        "mechanism": "ScrollOfTransmutation",
        "source_file": "core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/scrolls/ScrollOfTransmutation.java",
        "input_expand": "transmute_melee_inputs",
        "output_expand": "positive_default_melee_weapons",
        "preconditions": "MeleeWeapon (excluding Pickaxe inside MiningLevel and MagesStaff handled separately).",
        "effect_summary": "Transforms MeleeWeapon into a different positive-weight MeleeWeapon of the same tier via Generator.randomUsingDefaults(wepTiers[tier-1]) (excludes prob-0 MagesStaff and Pickaxe from outputs), preserving level, enchantment, and augmentation.",
        "p3_owner": "P3-03",
    },
    {
        "id": "tx__transmute_missile_weapon",
        "name": "Transmute Missile Weapon",
        "mechanism": "ScrollOfTransmutation",
        "source_file": "core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/scrolls/ScrollOfTransmutation.java",
        "input_expand": "all_non_dart_missiles",
        "output_expand": "positive_default_missiles",
        "preconditions": "MissileWeapon other than untipped Dart or TippedDart.",
        "effect_summary": "Rolls a different allowed positive-weight missile of the same tier via Generator.randomUsingDefaults(misTiers[tier-1]) (excludes Dart). Restores the level and keeps the original quantity unless positive trueLevel triggers an upgrade, resetting the set to its default quantity of 3.",
        "p3_owner": "P3-03",
    },
    {
        "id": "tx__transmute_tipped_dart",
        "name": "Transmute Tipped Dart",
        "mechanism": "ScrollOfTransmutation",
        "source_file": "core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/scrolls/ScrollOfTransmutation.java",
        "input_expand": "all_tipped_darts",
        "output_expand": "random_tipped_darts",
        "preconditions": "Any TippedDart (including RotDart as input).",
        "effect_summary": "Transforms 1 TippedDart into a different random TippedDart via TippedDart.randomTipped(1) -> Generator.randomUsingDefaults(SEED) (excludes prob-0 Rotberry$Seed -> RotDart from outputs).",
        "p3_owner": "P3-03",
    },
    {
        "id": "tx__tip_dart",
        "name": "Tip Dart with Seed",
        "mechanism": "dart_tipping",
        "source_file": "core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/weapon/missiles/darts/Dart.java",
        "input_expand": "tip_dart_inputs",
        "output_expand": "all_tipped_darts",
        "preconditions": "Untipped Dart plus any Plant$Seed mapped in TippedDart.types (including Rotberry$Seed); executed via Dart.AC_TIP -> TippedDart.getTipped().",
        "effect_summary": "Consumes 1 Seed to tip 1-2 untipped Darts into the matching TippedDart (Dart.java:314,338,354; TippedDart.java:225), including deterministic crafting of RotDart from Rotberry$Seed.",
        "p3_owner": "P3-02",
    },
    {
        "id": "tx__transmute_mages_staff",
        "name": "Transmute Mage's Staff",
        "mechanism": "ScrollOfTransmutation",
        "source_file": "core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/scrolls/ScrollOfTransmutation.java",
        "input_expand": [f"{PKG}items.weapon.melee.MagesStaff"],
        "output_expand": [f"{PKG}items.weapon.melee.MagesStaff"],
        "preconditions": "MagesStaff with an imbued wand (wandClass != null).",
        "effect_summary": "Re-imbues MagesStaff with a different random Wand while keeping the staff's level and enchantment.",
        "p3_owner": "P3-04",
    },
    {
        "id": "tx__transmute_scroll",
        "name": "Transmute Scroll / Exotic Scroll",
        "mechanism": "ScrollOfTransmutation",
        "source_file": "core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/scrolls/ScrollOfTransmutation.java",
        "input_expand": "all_scrolls_and_exotics",
        "output_expand": "all_scrolls_and_exotics",
        "preconditions": "Any Scroll or ExoticScroll (cannot target itself unless stack > 1 or identifiedByUse).",
        "effect_summary": "Converts a regular Scroll into its corresponding ExoticScroll (ExoticScroll.regToExo), or an ExoticScroll back into its corresponding regular Scroll (ExoticScroll.exoToReg).",
        "p3_owner": "P3-03",
    },
    {
        "id": "tx__transmute_potion",
        "name": "Transmute Potion / Exotic Potion",
        "mechanism": "ScrollOfTransmutation",
        "source_file": "core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/scrolls/ScrollOfTransmutation.java",
        "input_expand": "all_potions_and_exotics",
        "output_expand": "all_potions_and_exotics",
        "preconditions": "Regular Potion or ExoticPotion (excludes Brew and Elixir).",
        "effect_summary": "Converts a regular Potion into its corresponding ExoticPotion (ExoticPotion.regToExo), or an ExoticPotion back into its corresponding regular Potion (ExoticPotion.exoToReg).",
        "p3_owner": "P3-03",
    },
    {
        "id": "tx__transmute_ring",
        "name": "Transmute Ring",
        "mechanism": "ScrollOfTransmutation",
        "source_file": "core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/scrolls/ScrollOfTransmutation.java",
        "input_expand": "all_rings",
        "output_expand": "all_rings",
        "preconditions": "Any Ring.",
        "effect_summary": "Transforms Ring into a different random Ring preserving level, curse, and identification.",
        "p3_owner": "P3-04",
    },
    {
        "id": "tx__transmute_wand",
        "name": "Transmute Wand",
        "mechanism": "ScrollOfTransmutation",
        "source_file": "core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/scrolls/ScrollOfTransmutation.java",
        "input_expand": "all_wands",
        "output_expand": "all_wands",
        "preconditions": "Any Wand.",
        "effect_summary": "Transforms Wand into a different random Wand preserving upgrades, resin bonus, and curse state.",
        "p3_owner": "P3-04",
    },
    {
        "id": "tx__transmute_seed",
        "name": "Transmute Seed",
        "mechanism": "ScrollOfTransmutation",
        "source_file": "core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/scrolls/ScrollOfTransmutation.java",
        "input_expand": "all_seeds_in_map",
        "output_expand": "positive_default_seeds",
        "preconditions": "Any Plant$Seed (including Rotberry$Seed as input).",
        "effect_summary": "Transforms Seed into a different random positive-weight Plant$Seed via Generator.randomUsingDefaults(SEED) (excludes prob-0 Rotberry$Seed from outputs).",
        "p3_owner": "P3-03",
    },
    {
        "id": "tx__transmute_runestone",
        "name": "Transmute Runestone",
        "mechanism": "ScrollOfTransmutation",
        "source_file": "core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/scrolls/ScrollOfTransmutation.java",
        "input_expand": "all_stones",
        "output_expand": "positive_default_stones",
        "preconditions": "Any Runestone (including StoneOfEnchantment and StoneOfAugmentation as input).",
        "effect_summary": "Transforms Runestone into a different random positive-weight Runestone via Generator.randomUsingDefaults(STONE) (excludes prob-0 StoneOfEnchantment and StoneOfAugmentation from outputs).",
        "p3_owner": "P3-03",
    },
    {
        "id": "tx__transmute_artifact",
        "name": "Transmute Artifact",
        "mechanism": "ScrollOfTransmutation",
        "source_file": "core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/scrolls/ScrollOfTransmutation.java",
        "input_expand": "positive_default_artifacts",
        "output_expand": "positive_default_artifacts_plus_rings",
        "preconditions": "Non-unique Artifact (excludes CloakOfShadows and HolyTome).",
        "effect_summary": "Transforms Artifact into another ungenerated positive-weight Artifact (transferring level), or a Ring (+0..+2) if artifact pool is exhausted.",
        "p3_owner": "P3-05",
    },
    {
        "id": "tx__transmute_trinket",
        "name": "Transmute Trinket",
        "mechanism": "ScrollOfTransmutation",
        "source_file": "core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/scrolls/ScrollOfTransmutation.java",
        "input_expand": "all_trinkets",
        "output_expand": "all_trinkets",
        "preconditions": "Any Trinket.",
        "effect_summary": "Transforms Trinket into a different random Trinket preserving its current level.",
        "p3_owner": "P3-06",
    },
    {
        "id": "tx__recycle_consumable",
        "name": "Recycle Consumable",
        "mechanism": "Recycle",
        "source_file": "core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/spells/Recycle.java",
        "input_expand": "recycle_input_pool",
        "output_expand": "recycle_output_pool",
        "preconditions": "Potion (not Brew/Elixir), ExoticPotion, Scroll, ExoticScroll, Plant$Seed, Runestone, or TippedDart.",
        "effect_summary": "Converts 1 consumable into a different random positive-default-weight item from the same category pool via Generator.randomUsingDefaults / TippedDart.randomTipped (excludes prob-0 PotionOfStrength, PotionOfMastery, ScrollOfUpgrade, ScrollOfEnchantment, Rotberry$Seed, StoneOfEnchantment, StoneOfAugmentation, and RotDart from outputs).",
        "p3_owner": "P3-07",
    },
    {
        "id": "tx__cook_mystery_meat_fire",
        "name": "Cook Meat by Fire",
        "mechanism": "world_element",
        "source_file": "core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/Heap.java",
        "input_expand": [f"{PKG}items.food.MysteryMeat", f"{PKG}items.food.FrozenCarpaccio"],
        "output_expand": [f"{PKG}items.food.ChargrilledMeat"],
        "preconditions": "MysteryMeat or FrozenCarpaccio on ground heap exposed to Fire / burn().",
        "effect_summary": "Converts stack of MysteryMeat or FrozenCarpaccio into ChargrilledMeat of equal quantity.",
        "p3_owner": "P3-03",
    },
    {
        "id": "tx__freeze_mystery_meat",
        "name": "Freeze Mystery Meat",
        "mechanism": "world_element",
        "source_file": "core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/Heap.java",
        "input_expand": [f"{PKG}items.food.MysteryMeat"],
        "output_expand": [f"{PKG}items.food.FrozenCarpaccio"],
        "preconditions": "MysteryMeat on ground heap exposed to Freezing / Frost / freeze().",
        "effect_summary": "Converts stack of MysteryMeat into FrozenCarpaccio of equal quantity.",
        "p3_owner": "P3-03",
    },
    {
        "id": "tx__tipped_dart_to_dart",
        "name": "Exhaust or Clean Tipped Dart",
        "mechanism": "combat_exhaustion",
        "source_file": "core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/weapon/missiles/darts/TippedDart.java",
        "input_expand": "all_tipped_darts",
        "output_expand": [f"{PKG}items.weapon.missiles.darts.Dart"],
        "preconditions": "Confirm AC_CLEAN, exhaust the tip on rangedHit() or an IncendiaryDart throw at a flammable empty/self cell, or recover darts lost in a stack merge via Heap.drop.",
        "effect_summary": "Reverts exhausted or cleaned TippedDart back into standard untipped Dart.",
        "p3_owner": "P3-02",
    },
    {
        "id": "tx__honeypot_shatter",
        "name": "Shatter Honeypot",
        "mechanism": "combat_exhaustion",
        "source_file": "core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/Honeypot.java",
        "input_expand": [f"{PKG}items.Honeypot"],
        "output_expand": [f"{PKG}items.Honeypot$ShatteredPot"],
        "preconditions": "SHATTER or non-pit throw. An occupied cell requires an empty non-solid cardinal neighbor.",
        "effect_summary": "Spawns a Bee and produces a ShatteredPot item anchored to the Bee.",
        "p3_owner": "P3-03",
    },
    {
        "id": "tx__double_bomb_pickup",
        "name": "Double Bomb Pickup Conversion",
        "mechanism": "pickup",
        "source_file": "core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/bombs/Bomb.java",
        "input_expand": [f"{PKG}items.bombs.Bomb$DoubleBomb"],
        "output_expand": [f"{PKG}items.bombs.Bomb"],
        "preconditions": "The hero must successfully collect two standard bombs from a DoubleBomb pickup.",
        "effect_summary": "Converts DoubleBomb directly into 2 standard Bomb items on pickup.",
        "p3_owner": "P3-03",
    },
    {
        "id": "tx__kings_crown_class_armor",
        "name": "Upgrade Armor with Dwarf King's Crown",
        "mechanism": "class_upgrade",
        "source_file": "core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/KingsCrown.java",
        "input_expand": [
            f"{PKG}items.KingsCrown",
            f"{PKG}items.armor.ClothArmor",
            f"{PKG}items.armor.LeatherArmor",
            f"{PKG}items.armor.MailArmor",
            f"{PKG}items.armor.ScaleArmor",
            f"{PKG}items.armor.PlateArmor",
        ],
        "output_expand": [
            f"{PKG}items.armor.WarriorArmor",
            f"{PKG}items.armor.MageArmor",
            f"{PKG}items.armor.RogueArmor",
            f"{PKG}items.armor.HuntressArmor",
            f"{PKG}items.armor.DuelistArmor",
            f"{PKG}items.armor.ClericArmor",
        ],
        "preconditions": "Hero wears/targets equipped regular Armor and uses KingsCrown (AC_WEAR).",
        "effect_summary": "Upgrades hero's Armor into their hero-class ClassArmor (preserving tier/level/glyph/seal) and grants chosen ArmorAbility.",
        "p3_owner": "P3-02",
    },
    {
        "id": "tx__bless_ankh",
        "name": "Bless Ankh",
        "mechanism": "blessing",
        "source_file": "core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/Ankh.java",
        "input_expand": [f"{PKG}items.Ankh", f"{PKG}items.Waterskin"],
        "output_expand": [f"{PKG}items.Ankh"],
        "preconditions": "BLESS with a full Waterskin or apply WaterOfHealth.affectItem to an unblessed Ankh.",
        "effect_summary": "Sets Ankh.blessed = true (and empties Waterskin if blessed via Waterskin).",
        "p3_owner": "P3-03",
    },
    {
        "id": "tx__unblessed_ankh_lost_backpack",
        "name": "Unblessed Ankh Resurrection Drop",
        "mechanism": "resurrection",
        "source_file": "core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/scenes/InterlevelScene.java",
        "input_expand": [f"{PKG}items.Ankh"],
        "output_expand": [f"{PKG}items.LostBackpack"],
        "preconditions": "Hero suffers fatal damage while holding an unblessed Ankh.",
        "effect_summary": "Consumes the unblessed Ankh, inflicts LostInventory and drops LostBackpack. " + _LOST_PACK_POSITION,
        "p3_owner": "P3-08",
    },
    {
        "id": "tx__lunar_new_year_fish_leftover",
        "name": "Lunar New Year Fish Leftover",
        "mechanism": "holiday_consumption",
        "source_file": "core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/food/Pasty.java",
        "input_expand": [f"{PKG}items.food.Pasty"],
        "output_expand": [f"{PKG}items.food.Pasty$FishLeftover"],
        "preconditions": "Eating Pasty while Holiday.getCurrentHoliday() == LUNAR_NEW_YEAR.",
        "effect_summary": "Grants 300 hunger from Steamed Fish and awards FishLeftover (150 hunger) to inventory or ground.",
        "p3_owner": "P3-03",
    },
)

MODIFIER_SPECS_48: dict[str, dict[str, object]] = {
    # 17 Weapon Enchantments
    f"{PKG}items.weapon.enchantments.Blazing": {"id": "ench_blazing", "rarity_tier": "common", "is_curse": False, "summary": "Chance on hit to ignite the target with Burning and deal bonus fire damage if already burning."},
    f"{PKG}items.weapon.enchantments.Chilling": {"id": "ench_chilling", "rarity_tier": "common", "is_curse": False, "summary": "Chance on hit to inflict Chill on the target, stacking duration up to a cap."},
    f"{PKG}items.weapon.enchantments.Kinetic": {"id": "ench_kinetic", "rarity_tier": "common", "is_curse": False, "summary": "Stores overkill damage from killing blows into ConservedDamage to add to the next hit."},
    f"{PKG}items.weapon.enchantments.Shocking": {"id": "ench_shocking", "rarity_tier": "common", "is_curse": False, "summary": "Chance on hit to arc lightning to nearby enemies for bonus shock damage."},
    f"{PKG}items.weapon.enchantments.Venomous": {"id": "ench_venomous", "rarity_tier": "common", "is_curse": False, "summary": "Chance on hit to inflict Poison on the target, extending existing poison."},
    f"{PKG}items.weapon.enchantments.Blocking": {"id": "ench_blocking", "rarity_tier": "uncommon", "is_curse": False, "summary": "Chance on hit to grant temporary Barrier shielding to the attacker."},
    f"{PKG}items.weapon.enchantments.Blooming": {"id": "ench_blooming", "rarity_tier": "uncommon", "is_curse": False, "summary": "Chance on hit to sprout high grass around or beneath the target."},
    f"{PKG}items.weapon.enchantments.Eldritch": {"id": "ench_eldritch", "rarity_tier": "uncommon", "is_curse": False, "summary": "Chance on hit to inflict Terror on the target, causing it to flee."},
    f"{PKG}items.weapon.enchantments.Elastic": {"id": "ench_elastic", "rarity_tier": "uncommon", "is_curse": False, "summary": "Chance on hit to knock the target back several tiles with a WandOfBlastWave-like push."},
    f"{PKG}items.weapon.enchantments.Lucky": {"id": "ench_lucky", "rarity_tier": "uncommon", "is_curse": False, "summary": "Marks slain enemies with Luck to drop extra RingOfWealth-tier loot upon death."},
    f"{PKG}items.weapon.enchantments.Projecting": {"id": "ench_projecting", "rarity_tier": "uncommon", "is_curse": False, "summary": "Increases melee attack reach by +1 tile (affecting weapon reach checks)."},
    f"{PKG}items.weapon.enchantments.Unstable": {"id": "ench_unstable", "rarity_tier": "uncommon", "is_curse": False, "summary": "Triggers a random positive weapon enchantment effect on hit."},
    f"{PKG}items.weapon.enchantments.Vorpal": {"id": "ench_vorpal", "rarity_tier": "uncommon", "is_curse": False, "summary": "Chance on hit to inflict heavy Bleeding damage over time."},
    f"{PKG}items.weapon.enchantments.Corrupting": {"id": "ench_corrupting", "rarity_tier": "rare", "is_curse": False, "summary": "Chance on lethal hit to corrupt the slain enemy into an allied unit instead of dying."},
    f"{PKG}items.weapon.enchantments.Crystal": {"id": "ench_crystal", "rarity_tier": "rare", "is_curse": False, "summary": "Deals bonus magic damage per hit while degrading crystal durability that self-repairs over time."},
    f"{PKG}items.weapon.enchantments.Grim": {"id": "ench_grim", "rarity_tier": "rare", "is_curse": False, "summary": "Chance on hit (scaling with missing enemy HP) to execute non-bosses or deal massive damage."},
    f"{PKG}items.weapon.enchantments.Vampiric": {"id": "ench_vampiric", "rarity_tier": "rare", "is_curse": False, "summary": "Chance on hit (higher at low attacker HP) to heal a portion of damage dealt."},
    # 10 Weapon Curses
    f"{PKG}items.weapon.curses.Annoying": {"id": "curse_wep_annoying", "rarity_tier": "curse", "is_curse": True, "summary": "Chance on hit for the weapon to shout loudly, alerting nearby enemies."},
    f"{PKG}items.weapon.curses.Displacing": {"id": "curse_wep_displacing", "rarity_tier": "curse", "is_curse": True, "summary": "Chance on hit to randomly teleport the enemy away."},
    f"{PKG}items.weapon.curses.Dazzling": {"id": "curse_wep_dazzling", "rarity_tier": "curse", "is_curse": True, "summary": "Chance on hit to flash and blind the attacker and nearby viewing characters."},
    f"{PKG}items.weapon.curses.Explosive": {"id": "curse_wep_explosive", "rarity_tier": "curse", "is_curse": True, "summary": "Builds heat per hit and eventually detonates an ExplosiveCurseBomb at the target."},
    f"{PKG}items.weapon.curses.Friendly": {"id": "curse_wep_friendly", "rarity_tier": "curse", "is_curse": True, "summary": "Chance on hit to charm both the target and the attacker."},
    f"{PKG}items.weapon.curses.Polarized": {"id": "curse_wep_polarized", "rarity_tier": "curse", "is_curse": True, "summary": "Randomly converts attacks into either 1.5x damage or 0 damage."},
    f"{PKG}items.weapon.curses.Pressurized": {"id": "curse_wep_pressurized", "rarity_tier": "curse", "is_curse": True, "summary": "Chance on hit to trigger a GeyserTrap knockback and water burst at the target."},
    f"{PKG}items.weapon.curses.Sacrificial": {"id": "curse_wep_sacrificial", "rarity_tier": "curse", "is_curse": True, "summary": "Chance on hit to inflict Bleeding on the attacker in exchange for bonus damage."},
    f"{PKG}items.weapon.curses.Wayward": {"id": "curse_wep_wayward", "rarity_tier": "curse", "is_curse": True, "summary": "Greatly reduces weapon accuracy for consecutive hits on enemies."},
    f"{PKG}items.weapon.curses.Wondrous": {"id": "curse_wep_wondrous", "rarity_tier": "curse", "is_curse": True, "summary": "Chance on hit to fire a random CursedWand effect toward the target."},
    # 13 Armor Glyphs
    f"{PKG}items.armor.glyphs.Obfuscation": {"id": "glyph_obfuscation", "rarity_tier": "common", "is_curse": False, "summary": "Reduces enemy detection range while worn."},
    f"{PKG}items.armor.glyphs.Swiftness": {"id": "glyph_swiftness", "rarity_tier": "common", "is_curse": False, "summary": "Increases movement speed when no enemies are adjacent."},
    f"{PKG}items.armor.glyphs.Viscosity": {"id": "glyph_viscosity", "rarity_tier": "common", "is_curse": False, "summary": "Defers a portion of incoming physical damage into a DefferedDamage bleed over turns."},
    f"{PKG}items.armor.glyphs.Potential": {"id": "glyph_potential", "rarity_tier": "common", "is_curse": False, "summary": "Chance when hit to recharge equipped/carried wands."},
    f"{PKG}items.armor.glyphs.Brimstone": {"id": "glyph_brimstone", "rarity_tier": "uncommon", "is_curse": False, "summary": "Grants fire immunity and generates shielding when standing in fire."},
    f"{PKG}items.armor.glyphs.Stone": {"id": "glyph_stone", "rarity_tier": "uncommon", "is_curse": False, "summary": "Disables evasion and converts evasion rating into flat physical damage reduction."},
    f"{PKG}items.armor.glyphs.Entanglement": {"id": "glyph_entanglement", "rarity_tier": "uncommon", "is_curse": False, "summary": "Chance when hit to grant Herbal Armor shielding while rooting the wearer briefly."},
    f"{PKG}items.armor.glyphs.Repulsion": {"id": "glyph_repulsion", "rarity_tier": "uncommon", "is_curse": False, "summary": "Chance when struck by adjacent attackers to knock them back."},
    f"{PKG}items.armor.glyphs.Camouflage": {"id": "glyph_camouflage", "rarity_tier": "uncommon", "is_curse": False, "summary": "Grants brief Invisibility upon stepping onto furrowed grass."},
    f"{PKG}items.armor.glyphs.Flow": {"id": "glyph_flow", "rarity_tier": "uncommon", "is_curse": False, "summary": "Grants greatly increased movement speed while standing in water."},
    f"{PKG}items.armor.glyphs.Affection": {"id": "glyph_affection", "rarity_tier": "rare", "is_curse": False, "summary": "Chance when hit to inflict Charm on the attacker."},
    f"{PKG}items.armor.glyphs.AntiMagic": {"id": "glyph_anti_magic", "rarity_tier": "rare", "is_curse": False, "summary": "Reduces incoming magical damage across listed spell/elemental sources."},
    f"{PKG}items.armor.glyphs.Thorns": {"id": "glyph_thorns", "rarity_tier": "rare", "is_curse": False, "summary": "Chance when hit to inflict Bleeding on the attacker."},
    # 8 Armor Curses
    f"{PKG}items.armor.curses.AntiEntropy": {"id": "curse_arm_anti_entropy", "rarity_tier": "curse", "is_curse": True, "summary": "Chance when hit to freeze the attacker while igniting the wearer."},
    f"{PKG}items.armor.curses.Corrosion": {"id": "curse_arm_corrosion", "rarity_tier": "curse", "is_curse": True, "summary": "Chance when hit to splash Caustic Ooze onto the wearer and nearby cells."},
    f"{PKG}items.armor.curses.Displacement": {"id": "curse_arm_displacement", "rarity_tier": "curse", "is_curse": True, "summary": "Chance when hit to randomly teleport the wearer away."},
    f"{PKG}items.armor.curses.Metabolism": {"id": "curse_arm_metabolism", "rarity_tier": "curse", "is_curse": True, "summary": "Chance when hit to heal a few HP at the cost of extra Hunger depletion."},
    f"{PKG}items.armor.curses.Multiplicity": {"id": "curse_arm_multiplicity", "rarity_tier": "curse", "is_curse": True, "summary": "Chance when hit to spawn a hostile duplicate of the attacker or hero mirror image."},
    f"{PKG}items.armor.curses.Stench": {"id": "curse_arm_stench", "rarity_tier": "curse", "is_curse": True, "summary": "Chance when hit to release a cloud of ToxicGas centered on the wearer."},
    f"{PKG}items.armor.curses.Overgrowth": {"id": "curse_arm_overgrowth", "rarity_tier": "curse", "is_curse": True, "summary": "Chance when hit to trigger a random Plant effect directly on the wearer."},
    f"{PKG}items.armor.curses.Bulk": {"id": "curse_arm_bulk", "rarity_tier": "curse", "is_curse": True, "summary": "Slows wearer movement speed to 1/3 whenever passing through door tiles."},
}


CATALOG_GROUP_DEFAULTS: dict[str, tuple[str, str, list[str]]] = {
    "MELEE_WEAPONS": ("melee_weapon", "P3-02", []),
    "ARMOR": ("armor", "P3-02", []),
    "THROWN_WEAPONS": ("thrown_weapon", "P3-02", []),
    "WANDS": ("wand", "P3-04", []),
    "RINGS": ("ring", "P3-04", []),
    "ARTIFACTS": ("artifact", "P3-05", []),
    "TRINKETS": ("trinket", "P3-06", ["P3-07"]),
    "MISC_EQUIPMENT": ("misc_equipment", "P3-02", []),
    "POTIONS": ("potion", "P3-03", []),
    "SEEDS": ("seed", "P3-03", []),
    "SCROLLS": ("scroll", "P3-03", []),
    "STONES": ("stone", "P3-03", ["P3-07"]),
    "FOOD": ("food", "P3-03", []),
    "EXOTIC_POTIONS": ("exotic_potion", "P3-03", ["P3-07"]),
    "EXOTIC_SCROLLS": ("exotic_scroll", "P3-03", ["P3-07"]),
    "BOMBS": ("bomb", "P3-03", []),
    "TIPPED_DARTS": ("tipped_dart", "P3-02", ["P3-07"]),
    "BREWS_ELIXIRS": ("brew_elixir", "P3-07", []),
    "SPELLS": ("spell", "P3-07", []),
    "MISC_CONSUMABLES": ("misc_consumable", "P3-08", []),
}

CLASS_P3_AND_CATEGORY_OVERRIDES: dict[str, tuple[str, str, list[str]]] = {
    f"{PKG}items.weapon.melee.MagesStaff": ("melee_weapon", "P3-04", ["P3-02", "P3-08"]),
    f"{PKG}items.quest.Pickaxe": ("melee_weapon", "P3-08", ["P3-02"]),
    f"{PKG}items.armor.WarriorArmor": ("armor", "P3-02", ["P3-08"]),
    f"{PKG}items.armor.MageArmor": ("armor", "P3-02", ["P3-08"]),
    f"{PKG}items.armor.RogueArmor": ("armor", "P3-02", ["P3-08"]),
    f"{PKG}items.armor.HuntressArmor": ("armor", "P3-02", ["P3-08"]),
    f"{PKG}items.armor.DuelistArmor": ("armor", "P3-02", ["P3-08"]),
    f"{PKG}items.armor.ClericArmor": ("armor", "P3-02", ["P3-08"]),
    f"{PKG}items.BrokenSeal": ("misc_equipment", "P3-02", ["P3-08"]),
    f"{PKG}items.weapon.SpiritBow": ("misc_equipment", "P3-02", ["P3-08"]),
    f"{PKG}items.Waterskin": ("misc_equipment", "P3-03", []),
    f"{PKG}items.bags.VelvetPouch": ("bag", "P3-01", []),
    f"{PKG}items.bags.PotionBandolier": ("bag", "P3-01", []),
    f"{PKG}items.bags.ScrollHolder": ("bag", "P3-01", []),
    f"{PKG}items.bags.MagicalHolster": ("bag", "P3-01", []),
    f"{PKG}items.Amulet": ("misc_equipment", "P3-08", []),
    f"{PKG}items.artifacts.CloakOfShadows": ("artifact", "P3-05", ["P3-08"]),
    f"{PKG}items.artifacts.HolyTome": ("artifact", "P3-05", ["P3-08"]),
    f"{PKG}plants.Rotberry$Seed": ("seed", "P3-03", ["P3-08"]),
    f"{PKG}items.food.StewedMeat": ("food", "P3-03", ["P3-07"]),
    f"{PKG}items.food.MeatPie": ("food", "P3-03", ["P3-07"]),
    f"{PKG}items.food.Blandfruit": ("food", "P3-03", ["P3-07"]),
    f"{PKG}items.food.Berry": ("food", "P3-03", ["P3-08"]),
    f"{PKG}items.food.SupplyRation": ("food", "P3-03", ["P3-08"]),
    f"{PKG}items.bombs.FrostBomb": ("bomb", "P3-03", ["P3-07"]),
    f"{PKG}items.bombs.Firebomb": ("bomb", "P3-03", ["P3-07"]),
    f"{PKG}items.bombs.SmokeBomb": ("bomb", "P3-03", ["P3-07"]),
    f"{PKG}items.bombs.RegrowthBomb": ("bomb", "P3-03", ["P3-07"]),
    f"{PKG}items.bombs.WoollyBomb": ("bomb", "P3-03", ["P3-07"]),
    f"{PKG}items.bombs.Noisemaker": ("bomb", "P3-03", ["P3-07"]),
    f"{PKG}items.bombs.FlashBangBomb": ("bomb", "P3-03", ["P3-07"]),
    f"{PKG}items.bombs.HolyBomb": ("bomb", "P3-03", ["P3-07"]),
    f"{PKG}items.bombs.ArcaneBomb": ("bomb", "P3-03", ["P3-07"]),
    f"{PKG}items.bombs.ShrapnelBomb": ("bomb", "P3-03", ["P3-07"]),
    f"{PKG}items.Gold": ("currency", "P3-08", []),
    f"{PKG}items.EnergyCrystal": ("currency", "P3-07", []),
    f"{PKG}items.Dewdrop": ("misc_consumable", "P3-03", []),
    f"{PKG}items.keys.IronKey": ("key", "P3-08", []),
    f"{PKG}items.keys.GoldenKey": ("key", "P3-08", []),
    f"{PKG}items.keys.CrystalKey": ("key", "P3-08", []),
    f"{PKG}items.keys.WornKey": ("key", "P3-08", []),
    f"{PKG}items.trinkets.TrinketCatalyst": ("misc_consumable", "P3-06", ["P3-07"]),
    f"{PKG}items.Stylus": ("misc_consumable", "P3-03", []),
    f"{PKG}items.Torch": ("misc_consumable", "P3-03", []),
    f"{PKG}items.Honeypot": ("misc_consumable", "P3-03", []),
    f"{PKG}items.Ankh": ("misc_consumable", "P3-03", []),
    f"{PKG}items.quest.Embers": ("quest", "P3-08", ["P3-07"]),
    f"{PKG}items.quest.GooBlob": ("quest", "P3-08", ["P3-07"]),
    f"{PKG}items.quest.MetalShard": ("quest", "P3-08", ["P3-07"]),
    f"{PKG}items.quest.CorpseDust": ("quest", "P3-08", []),
    f"{PKG}items.quest.CeremonialCandle": ("quest", "P3-08", []),
    f"{PKG}items.quest.DarkGold": ("quest", "P3-08", []),
    f"{PKG}items.quest.EscapeCrystal": ("quest", "P3-08", []),
    f"{PKG}items.quest.VaultBeacon": ("quest", "P3-08", []),
    f"{PKG}items.quest.DwarfToken": ("quest", "P3-08", []),
    f"{PKG}items.quest.ImpStatue": ("quest", "P3-08", []),
    f"{PKG}items.TengusMask": ("quest", "P3-08", []),
    f"{PKG}items.KingsCrown": ("quest", "P3-08", []),
    f"{PKG}items.LiquidMetal": ("misc_consumable", "P3-07", []),
    f"{PKG}items.ArcaneResin": ("misc_consumable", "P3-07", []),
    f"{PKG}items.remains.SealShard": ("remains", "P3-08", []),
    f"{PKG}items.remains.BrokenStaff": ("remains", "P3-08", []),
    f"{PKG}items.remains.CloakScrap": ("remains", "P3-08", []),
    f"{PKG}items.remains.BowFragment": ("remains", "P3-08", []),
    f"{PKG}items.remains.BrokenHilt": ("remains", "P3-08", []),
    f"{PKG}items.remains.TornPage": ("remains", "P3-08", []),
}

STARTING_HERO_CLASSES: dict[str, list[str]] = {
    f"{PKG}items.weapon.melee.WornShortsword": ["WARRIOR"],
    f"{PKG}items.weapon.melee.MagesStaff": ["MAGE"],
    f"{PKG}items.weapon.melee.Dagger": ["ROGUE"],
    f"{PKG}items.weapon.melee.Gloves": ["HUNTRESS"],
    f"{PKG}items.weapon.melee.Rapier": ["DUELIST"],
    f"{PKG}items.weapon.melee.Cudgel": ["CLERIC"],
    f"{PKG}items.armor.ClothArmor": ["WARRIOR", "MAGE", "ROGUE", "HUNTRESS", "DUELIST", "CLERIC"],
    f"{PKG}items.armor.WarriorArmor": ["WARRIOR"],
    f"{PKG}items.armor.MageArmor": ["MAGE"],
    f"{PKG}items.armor.RogueArmor": ["ROGUE"],
    f"{PKG}items.armor.HuntressArmor": ["HUNTRESS"],
    f"{PKG}items.armor.DuelistArmor": ["DUELIST"],
    f"{PKG}items.armor.ClericArmor": ["CLERIC"],
    f"{PKG}items.BrokenSeal": ["WARRIOR"],
    f"{PKG}items.weapon.SpiritBow": ["HUNTRESS"],
    f"{PKG}items.artifacts.CloakOfShadows": ["ROGUE"],
    f"{PKG}items.artifacts.HolyTome": ["CLERIC"],
    f"{PKG}items.weapon.missiles.ThrowingStone": ["WARRIOR"],
    f"{PKG}items.weapon.missiles.ThrowingKnife": ["ROGUE"],
    f"{PKG}items.weapon.missiles.ThrowingSpike": ["DUELIST"],
    f"{PKG}items.food.Food": ["WARRIOR", "MAGE", "ROGUE", "HUNTRESS", "DUELIST", "CLERIC"],
    f"{PKG}items.Waterskin": ["WARRIOR", "MAGE", "ROGUE", "HUNTRESS", "DUELIST", "CLERIC"],
    f"{PKG}items.bags.VelvetPouch": ["WARRIOR", "MAGE", "ROGUE", "HUNTRESS", "DUELIST", "CLERIC"],
    f"{PKG}items.food.Berry": ["HUNTRESS"],
    f"{PKG}items.food.SupplyRation": ["ROGUE"],
    f"{PKG}items.remains.SealShard": ["WARRIOR"],
    f"{PKG}items.remains.BrokenStaff": ["MAGE"],
    f"{PKG}items.remains.CloakScrap": ["ROGUE"],
    f"{PKG}items.remains.BowFragment": ["HUNTRESS"],
    f"{PKG}items.remains.BrokenHilt": ["DUELIST"],
    f"{PKG}items.remains.TornPage": ["CLERIC"],
}

# ShopRoom.ChooseBag uses direct backpack entries, not quantities within stacks.
_BAG_STOCK = (
    "ShopRoom considers bags not yet marked in LimitedDrops. The highest count of matching main backpack "
    "entries wins (VelvetPouch gets one extra point, first encountered wins a tie). "
    "Shops at depths 6, 11, 16 and the Imp shop at 20 if earned."
)

SPECIFIC_ITEM_NOTES: dict[str, dict[str, object]] = {
    f"{PKG}items.quest.Pickaxe": {
        "sources": ["quest_giver:Troll_Blacksmith"],
        "preconditions": "Accept the Troll Blacksmith's quest on CavesLevel (depths 12-14, branch 0). A full backpack leaves the pickaxe on the hero's tile. MiningLevel is on branch 1.",
        "availability": "quest_gated",
        "actions": ["DROP", "THROW", "EQUIP"],
        "summary": "Tier-2 mining tool and weapon used to mine dark gold ore and soft walls in the Blacksmith quest.",
    },
    f"{PKG}items.armor.WarriorArmor": {"sources": ["class_upgrade:KingsCrown"], "preconditions": "Warrior uses Dwarf King's Crown on equipped armor.", "availability": "hero_exclusive", "actions": ["DROP", "THROW", "EQUIP", "ABILITY", "TRANSFER"], "summary": "Warrior heroic armor enabling Heroic Leap, Shockwave, or Endure armor abilities."},
    f"{PKG}items.armor.MageArmor": {"sources": ["class_upgrade:KingsCrown"], "preconditions": "Mage uses Dwarf King's Crown on equipped armor.", "availability": "hero_exclusive", "actions": ["DROP", "THROW", "EQUIP", "ABILITY", "TRANSFER"], "summary": "Mage heroic armor enabling Elemental Blast, Wild Magic, or Warp Beacon armor abilities."},
    f"{PKG}items.armor.RogueArmor": {"sources": ["class_upgrade:KingsCrown"], "preconditions": "Rogue uses Dwarf King's Crown on equipped armor.", "availability": "hero_exclusive", "actions": ["DROP", "THROW", "EQUIP", "ABILITY", "TRANSFER"], "summary": "Rogue heroic armor enabling Smoke Bomb, Death Mark, or Shadow Clone armor abilities."},
    f"{PKG}items.armor.HuntressArmor": {"sources": ["class_upgrade:KingsCrown"], "preconditions": "Huntress uses Dwarf King's Crown on equipped armor.", "availability": "hero_exclusive", "actions": ["DROP", "THROW", "EQUIP", "ABILITY", "TRANSFER"], "summary": "Huntress heroic armor enabling Spectral Blades, Nature's Power, or Spirit Hawk armor abilities."},
    f"{PKG}items.armor.DuelistArmor": {"sources": ["class_upgrade:KingsCrown"], "preconditions": "Duelist uses Dwarf King's Crown on equipped armor.", "availability": "hero_exclusive", "actions": ["DROP", "THROW", "EQUIP", "ABILITY", "TRANSFER"], "summary": "Duelist heroic armor enabling Challenge, Elemental Strike, or Feint armor abilities."},
    f"{PKG}items.armor.ClericArmor": {"sources": ["class_upgrade:KingsCrown"], "preconditions": "Cleric uses Dwarf King's Crown on equipped armor.", "availability": "hero_exclusive", "actions": ["DROP", "THROW", "EQUIP", "ABILITY", "TRANSFER"], "summary": "Cleric heroic armor enabling Ascended Form, Trinity, or Power of Many armor abilities."},
    f"{PKG}items.BrokenSeal": {
        "sources": ["starting_inventory:WARRIOR", "quest_reward:VaultMirror:WARRIOR"],
        "preconditions": (
            "The Warrior starts with a seal without a glyph on starting armor if present. "
            "VaultMirror gives a +1 seal with a random glyph. Inscribing armor updates an attached seal."
        ),
        "availability": "hero_exclusive",
        "actions": ["DROP", "THROW", "AFFIX", "INFO_WINDOW"],
        "failure_or_cancel": (
            "Cancel the armor or glyph choice without changing the seal. AFFIX rejects armor with cursedKnown "
            "false and rejects cursed armor unless the seal carries a curse glyph."
        ),
        "summary": "Warrior seal for shielding on equipped armor and up to one transferable upgrade.",
    },
    f"{PKG}items.weapon.SpiritBow": {"sources": ["starting_inventory:HUNTRESS", "quest_reward:VaultMirror:HUNTRESS"], "preconditions": "Starts in Huntress inventory. Base level L = floor(hero level / 5). Curse Infusion adds 1 + floor(L / 6) to the level. The base minimum damage is 1 + L before bonuses.", "availability": "hero_exclusive", "actions": ["DROP", "THROW", "SHOOT"], "summary": "Huntress-exclusive infinite-ammo magical bow firing SpiritArrows with unlimited range."},
    f"{PKG}items.Waterskin": {
        "sources": ["starting_inventory:all_heroes"],
        "preconditions": (
            "Owned by every hero from run start (0/20 capacity); filled by Dewdrops or Wells of Health."
        ),
        "availability": "hero_starting",
        "actions": ["DROP", "THROW", "DRINK"],
        "summary": (
            "Drinking consumes at least 1 drop, based on missing health and eligible shielding, "
            "up to the available volume. A full skin enables BLESS on an Ankh."
        ),
        "turn_cost": "DRINK 1 turn on success. DROP or THROW 1 turn.",
        "failure_or_cancel": (
            "DRINK is hidden when empty. Even at full health with no shield benefit, drinking uses 1 drop and 1 turn."
        ),
    },
    f"{PKG}items.bags.VelvetPouch": {
        "sources": ["starting_inventory:all_heroes", "shop:backup_if_missing"],
        "preconditions": (
            "Every hero starts with it and sets the VELVET_POUCH flag. Shop backup requires the flag to be unset, "
            "not merely losing the pouch. " + _BAG_STOCK
        ),
        "availability": "hero_starting",
        "summary": "19 slots for Plant.Seed, Runestone, GooBlob and MetalShard.",
    },
    f"{PKG}items.bags.PotionBandolier": {
        "sources": ["shop:depths_6_11_16_20"],
        "preconditions": _BAG_STOCK,
        "availability": "shop_progression",
        "summary": "19 slots for Potion, LiquidMetal and Waterskin. Frost does not reach stored potions.",
    },
    f"{PKG}items.bags.ScrollHolder": {
        "sources": ["shop:depths_6_11_16_20"],
        "preconditions": _BAG_STOCK,
        "availability": "shop_progression",
        "summary": "19 slots for Scroll, Spell, ArcaneResin and Stylus. Burning does not reach stored scrolls.",
    },
    f"{PKG}items.bags.MagicalHolster": {
        "sources": ["shop:depths_6_11_16_20"],
        "preconditions": _BAG_STOCK,
        "availability": "shop_progression",
        "summary": (
            "19 slots for Wand, MissileWeapon and Bomb. Wand recharge uses a scale factor of 0.85 "
            "instead of 0.875. Missile durability multiplier is 1.2."
        ),
    },
    f"{PKG}items.Amulet": {
        "sources": ["level_spawn:LastLevel_depth26"],
        "preconditions": "Placed at a fixed position on depth 26 after defeating Yog-Dzewa on depth 25.",
        "availability": "endgame_objective",
        "actions": ["DROP", "THROW", "END"],
        "summary": "Amulet of Yendor allowing immediate victory or Ascension challenge return to depth 1.",
        "turn_cost": "END 0 turns. First pickup refunds the hero cooldown. DROP or THROW 1 turn.",
        "failure_or_cancel": "AscensionChallenge clears the entire menu. END opens the Amulet scene.",
    },
    f"{PKG}items.artifacts.CloakOfShadows": {"sources": ["starting_inventory:ROGUE", "quest_reward:VaultMirror:ROGUE"], "preconditions": "Rogue starting artifact and Rogue VaultMirror reward. Listed in Generator.Category.ARTIFACT with default weight 0.", "availability": "hero_exclusive", "actions": ["DROP", "THROW", "EQUIP", "STEALTH"], "summary": "Grants Invisibility while active and uses charge over time."},
    f"{PKG}items.artifacts.HolyTome": {"sources": ["starting_inventory:CLERIC", "quest_reward:VaultMirror:CLERIC"], "preconditions": "Cleric starting artifact and Cleric VaultMirror reward. Listed in Generator.Category.ARTIFACT with default weight 0.", "availability": "hero_exclusive", "actions": ["DROP", "THROW", "EQUIP", "CAST"], "summary": "Casts Cleric spells from tiers 1-4 according to unlocked abilities."},
    f"{PKG}items.weapon.melee.MagesStaff": {
        "sources": ["starting_inventory:MAGE", "quest_reward:VaultMirror:MAGE", "item_transformation"],
        "preconditions": "Mage exclusive starting weapon imbued with WandOfMagicMissile (also rewarded +3 enchanted by VaultMirror for Mage); prob 0 in WEP_T1 so never randomly rolled.",
        "availability": "hero_exclusive",
    },
    f"{PKG}items.weapon.missiles.darts.Dart": {
        "sources": ["level_spawn:VaultLevel", "item_transformation"],
        "preconditions": "Zero weight in MIS_T1. Found in VaultLevel or obtained from CLEAN, tip exhaustion or a tipped dart stack merge (Heap.drop restores lost darts).",
        "availability": "universal",
        "actions": ["DROP", "THROW", "TIP"],
        "failure_or_cancel": "Infinite durability (never breaks on throw; recoverable from targets/floor); cancelled seed selection for AC_TIP consumes neither dart nor turn.",
        "summary": "Tier-1 infinite-durability dart (stack 2) that can be tipped with Seeds (Dart.AC_TIP -> TippedDart.getTipped) or empowered by Crossbow.",
    },
    f"{PKG}items.food.MysteryMeat": {
        "sources": ["mob_drop:Crab_Piranha_Albino_Spinner_GreatCrab"],
        "preconditions": "Prob 0 in Generator.Category.FOOD; dropped by Crabs, Piranhas, Albino Rats, Spinners, and Great Crabs (150 hunger raw, risk of Burning/Rooted/Poison/Slow).",
        "availability": "mob_drop",
    },
    f"{PKG}items.potions.PotionOfStrength": {
        "sources": ["level_guaranteed:LimitedDrops.STRENGTH_POTIONS", "alchemy_recipe", "item_transformation"],
        "preconditions": (
            "LimitedDrops.STRENGTH_POTIONS schedules two per region on non-boss main floors. "
            "SeedToPotion uses 3 seeds including Rotberry at 0 energy, or transmute PotionOfMastery. "
            "Both POTION decks give it zero weight, excluding random drops and Recycle output."
        ),
        "availability": "guaranteed_progression",
    },
    f"{PKG}items.potions.exotic.PotionOfMastery": {
        "sources": ["alchemy_recipe", "item_transformation"],
        "preconditions": (
            "PotionOfStrength plus 4 energy, or transmute PotionOfStrength. Its zero weight excludes "
            "ExoticCrystals, RingOfWealth random potions and Recycle output."
        ),
        "availability": "alchemy_or_transmutation",
    },
    f"{PKG}items.scrolls.ScrollOfUpgrade": {
        "sources": ["level_guaranteed:LimitedDrops.UPGRADE_SCROLLS", "item_transformation"],
        "preconditions": (
            "LimitedDrops.UPGRADE_SCROLLS schedules three per region on non-boss main floors. NO_SCROLLS "
            "skips every second scheduled copy. Also transmute ScrollOfEnchantment. Both SCROLL decks "
            "give this zero weight, excluding random drops and Recycle output."
        ),
        "availability": "guaranteed_progression",
    },
    f"{PKG}items.scrolls.exotic.ScrollOfEnchantment": {
        "sources": ["alchemy_recipe", "item_transformation"],
        "preconditions": (
            "ScrollOfUpgrade plus 6 energy, or transmute ScrollOfUpgrade. Its zero weight excludes "
            "ExoticCrystals, RingOfWealth random scrolls and Recycle output."
        ),
        "availability": "alchemy_or_transmutation",
    },
    f"{PKG}items.stones.StoneOfEnchantment": {
        "sources": ["level_guaranteed:LimitedDrops.ENCH_STONE", "room:SecretRunestoneRoom", "mob_or_wealth_drop:RingOfWealth", "alchemy_recipe"],
        "preconditions": "Guaranteed via Level.create() (LimitedDrops.ENCH_STONE), SecretRunestoneRoom, RingOfWealth drops, or brewed from ScrollOfUpgrade (2x, 0 energy); prob 0 in STONE so never rolled by random Generator, Recycle, or ScrollOfTransmutation.",
        "availability": "guaranteed_or_alchemy",
    },
    f"{PKG}items.stones.StoneOfAugmentation": {
        "sources": ["shop:ShopRoom", "alchemy_recipe"],
        "preconditions": "Sold 1 per shop (ShopRoom.java:313) or brewed from ScrollOfTransmutation (2x, 0 energy); prob 0 in STONE so never rolled by random Generator, Recycle, or ScrollOfTransmutation.",
        "availability": "shop_or_alchemy",
    },
    f"{PKG}plants.Rotberry$Seed": {
        "sources": ["quest_item:Wandmaker_Rotberry"],
        "preconditions": (
            "RotHeart drops this seed in the Wandmaker's RotGardenRoom quest on depths 7-9. "
            "SEED default weight 0. Recycle and ScrollOfTransmutation accept it as input only."
        ),
        "availability": "quest_gated",
        "summary": (
            "Rotberry always drops one seed on withering. Activation releases 100 ToxicGas unless the "
            "Warden triggers it, gaining AdrenalineSurge (+1 strength for 200 turns) instead. "
            "SeedToPotion maps to PotionOfStrength (3 seeds, 0 energy, mixed results can vary). "
            "Cook with Blandfruit for Rotfruit (2 energy). Dart.AC_TIP uses one seed to turn "
            "1-2 plain darts into RotDart in 1 turn."
        ),
    },
    f"{PKG}items.food.Berry": {"sources": ["talent:HUNTRESS_NATURES_BOUNTY"], "preconditions": "Trampling high grass with Nature's Bounty can drop a berry, up to 2 + twice the talent rank per run.", "availability": "hero_exclusive", "summary": "Quick-eat 100-hunger berry that drops a random Seed after eating two berries."},
    f"{PKG}items.food.SupplyRation": {"sources": ["talent:ROGUE_CACHED_RATIONS"], "preconditions": "The Rogue's Cached Rations talent places a chest in an eligible special room.", "availability": "hero_exclusive", "summary": "Restores 200 hunger and up to 5 HP. Adds one charge to a carried Cloak of Shadows up to its cap."},
    f"{PKG}items.food.PhantomMeat": {"sources": ["mob_drop:PhantomPiranha"], "preconditions": "Dropped by the rare PhantomPiranha variant.", "availability": "rare_mob_drop", "summary": "Magical 450-hunger steak granting Barkskin, Invisibility, 25% max HP heal, and status cure."},
    f"{PKG}items.food.ChargrilledMeat": {"sources": ["world_element:Fire_on_MysteryMeat"], "preconditions": "MysteryMeat or FrozenCarpaccio burns on the ground. SecretLarderRoom can also supply it.", "availability": "world_transformation", "summary": "Cooked 150-hunger meat with no negative side effects."},
    f"{PKG}items.food.FrozenCarpaccio": {"sources": ["world_element:Frost_on_MysteryMeat"], "preconditions": "Produced when MysteryMeat on ground freezes.", "availability": "world_transformation", "summary": "150 hunger and one of five equal outcomes: Invisibility, Barkskin, cure, healing a quarter of max HP, or no effect."},
    f"{PKG}items.food.StewedMeat": {"sources": ["alchemy:StewedMeat_one_two_three"], "preconditions": "Brew 1, 2 or 3 MysteryMeat for 1, 2 or 2 energy respectively, yielding the same number of portions.", "availability": "alchemy_only", "summary": "Stewed 150-hunger meat cooked safely via alchemy."},
    f"{PKG}items.food.MeatPie": {"sources": ["alchemy:MeatPie_Recipe"], "preconditions": "Brewed from Pasty/PhantomMeat + Ration + Meat + 6 Energy.", "availability": "alchemy_only", "summary": "900 base hunger. WellFed pauses hunger for 450 ticks (150 under NO_FOOD), healing 1 HP every 18 ticks."},
    f"{PKG}items.Gold": {
        "sources": ["generator:GOLD", "dungeon_loot", "shop_sell"],
        "preconditions": "Spawns throughout all depths, chests, and enemy drops.",
        "availability": "universal",
        "actions": ["PICKUP"],
        "summary": "Dungeon currency spent at Shopkeepers and earned by selling items or Alchemize.",
        "turn_cost": "1 turn on pickup",
        "failure_or_cancel": "Pickup credits Dungeon.gold and Statistics.goldCollected directly, without requiring a free slot.",
        "persistence_notes": "Dungeon.gold is saved as a run total. Ground piles retain their quantity until picked up.",
    },
    f"{PKG}items.EnergyCrystal": {
        "sources": ["room:LaboratoryRoom", "alchemy_energize"],
        "preconditions": (
            "LaboratoryRoom drops 5 crystals. SecretLaboratoryRoom drops two stacks of 3-5. "
            "Energizing eligible items also credits energy."
        ),
        "availability": "universal",
        "actions": ["PICKUP"],
        "summary": "Pickup adds the stack quantity directly to Dungeon.energy.",
        "failure_or_cancel": "No inventory menu or backpack space required.",
    },
    f"{PKG}items.Dewdrop": {
        "sources": ["terrain:HighGrass_trample"],
        "preconditions": "Can drop when trampling high grass or from a Dewcatcher.",
        "availability": "universal",
        "actions": ["PICKUP"],
        "summary": (
            "Add dew to a non-full Waterskin, capped at 20. Otherwise try one drop directly for healing "
            "or Shielding Dew."
        ),
        "turn_cost": "PICKUP 1 turn on success.",
        "failure_or_cancel": "Direct pickup with no benefit fails except on stairs, where consumption is forced.",
    },
    f"{PKG}items.keys.IronKey": {
        "sources": ["room_lock:regular_locked_door"],
        "preconditions": "Spawns on the same depth as its matching locked door.",
        "availability": "universal",
        "actions": ["PICKUP"],
        "summary": "Opens a LOCKED_DOOR.",
        "failure_or_cancel": "Only valid at the matching depth on the main branch.",
    },
    f"{PKG}items.keys.GoldenKey": {
        "sources": ["room_lock:locked_chest"],
        "preconditions": "Spawns at the depth of a locked chest.",
        "availability": "universal",
        "actions": ["PICKUP"],
        "summary": "Opens a LOCKED_CHEST.",
        "failure_or_cancel": "Only valid at the matching depth on the main branch.",
    },
    f"{PKG}items.keys.CrystalKey": {
        "sources": ["room_lock:crystal_door_or_chest"],
        "preconditions": "Spawns on the same depth as crystal doors or crystal choice chests.",
        "availability": "universal",
        "actions": ["PICKUP"],
        "summary": "Opens a CRYSTAL_DOOR or CRYSTAL_CHEST.",
        "failure_or_cancel": "Only valid at the matching depth on the main branch.",
    },
    f"{PKG}items.keys.WornKey": {
        "sources": ["room_lock:special_vault_or_prison_door"],
        "preconditions": "Dropped by Goo on depth 5.",
        "availability": "quest_or_boss",
        "actions": ["PICKUP"],
        "summary": "Opens the LOCKED_EXIT.",
        "failure_or_cancel": "Only valid at the matching depth on the main branch.",
    },
    f"{PKG}items.trinkets.TrinketCatalyst": {
        "sources": ["dungeon_drop:Sewers_depth1_to_4"],
        "preconditions": (
            "On normal descent, generated once at depths 1-3. Dungeon checks depth below 5, "
            "the unused drop flag and Random.Int(4 - depth) == 0, guaranteed by depth 3."
        ),
        "availability": "guaranteed_early",
        "actions": ["DROP", "THROW"],
        "summary": "Brewing costs 6 energy up front and offers one of four rolled trinkets.",
        "failure_or_cancel": (
            "Cancel closes only the confirmation window, with no refund. Back cannot dismiss the chooser. "
            "Re-entering the game restores the same four choices until one is confirmed."
        ),
    },
    f"{PKG}items.Stylus": {
        "sources": ["dungeon_loot", "shop"],
        "preconditions": "Level may schedule a stylus. Also a rare shop item.",
        "availability": "universal",
        "actions": ["DROP", "THROW", "INSCRIBE"],
        "summary": "Replaces the glyph on the selected armor with a random inscription.",
        "failure_or_cancel": (
            "Cancellation, unknown curse status, cursed armor or a curse glyph spends no stylus or time."
        ),
        "turn_cost": "INSCRIBE 2 turns. DROP or THROW 1 turn.",
    },
    f"{PKG}items.Torch": {
        "sources": ["dungeon_loot:DemonHalls", "shop", "challenge:IntoDarkness"],
        "preconditions": (
            "Two scheduled by HallsLevel. Other sources include shops, the darkness challenge and "
            "MiningLevel."
        ),
        "availability": "late_or_challenge",
        "actions": ["DROP", "THROW", "LIGHT"],
        "summary": "Consumes a torch and applies Light for 250 turns.",
        "failure_or_cancel": "LIGHT requires no target. Cancelling a throw costs nothing.",
        "turn_cost": "LIGHT 1 turn. DROP or THROW 1 turn.",
    },
    f"{PKG}items.Honeypot": {
        "sources": ["dungeon_loot", "shop"],
        "preconditions": "Room and shop placements, including SecretHoneypotRoom. Also a RingOfWealth drop.",
        "availability": "universal",
        "actions": ["DROP", "THROW", "SHATTER"],
        "summary": (
            "SHATTER at the hero or THROW onto a non-pit cell to release a Bee and leave a ShatteredPot."
        ),
        "failure_or_cancel": (
            "An occupied cell needs a free non-solid cardinal neighbor. Otherwise the pot stays intact. "
            "Pit throws use normal item handling."
        ),
        "turn_cost": "SHATTER 0 turns. DROP or THROW 1 turn.",
    },
    f"{PKG}items.Ankh": {
        "sources": ["shop:depths_6_11_16_20", "secret_room"],
        "preconditions": "ShopRoom only, one unblessed Ankh per shop. Bless after purchase. No secret room spawn.",
        "availability": "shop_progression",
        "actions": ["DROP", "THROW", "BLESS"],
        "summary": "Grants second life on fatal damage (see unblessed vs blessed variants).",
    },
    f"{PKG}items.quest.CorpseDust": {
        "sources": ["quest_item:Wandmaker_CorpseDust"],
        "preconditions": "Found in Prison mass-grave room for Wandmaker quest.",
        "availability": "quest_gated",
        "actions": ["PICKUP"],
        "summary": "Successful pickup attaches DustGhostSpawner. Detaching the dust dispels the spawner and its wraiths.",
        "failure_or_cancel": "No inventory actions. Inaccessible dust resets spawn power.",
        "persistence_notes": "DustGhostSpawner persists across revival and saves spawn power while the dust is carried.",
    },
    f"{PKG}items.quest.Embers": {"sources": ["quest_item:Wandmaker_NewbornElemental"], "preconditions": "Dropped by Newborn Fire Elemental in Wandmaker quest.", "availability": "quest_gated", "actions": ["DROP", "THROW"], "summary": "Quest item given to Wandmaker for a Wand reward or brewed into SummonElemental."},
    f"{PKG}items.quest.CeremonialCandle": {"sources": ["quest_item:Wandmaker_RitualSite"], "preconditions": "The Wandmaker's ritual quest adds four candles to the level's random drop queue.", "availability": "quest_gated", "actions": ["DROP", "THROW"], "summary": "Place one candle on each of the four cells directly north, east, south and west of the ritual center to summon the Newborn Fire Elemental."},
    f"{PKG}items.quest.DarkGold": {
        "sources": ["quest_item:Blacksmith_MiningLevel"],
        "preconditions": (
            "Mine decorated walls in the Caves MiningLevel. The GNOLL secret room chest contains 4-5 ore. "
            "GnollGeomancer can also break decorated walls and release ore."
        ),
        "availability": "quest_gated",
        "actions": ["DROP", "THROW"],
        "summary": "Quest ore mined for the Troll Blacksmith to unlock smithing/reforge favor.",
    },
    f"{PKG}items.quest.EscapeCrystal": {
        "sources": ["quest_item:Imp_VaultLevel"],
        "preconditions": "Given upon entering the Dwarven Vault sub-branch.",
        "availability": "vault_subbranch",
        "actions": ["USE"],
        "summary": (
            "A vault exit requires 50 points and confirmation. From 250 points the hero may select an "
            "eligible item to keep. Legacy quests exit directly. Leaving restores the original belongings "
            "and fully heals the hero."
        ),
        "turn_cost": "USE 0 turns",
        "failure_or_cancel": (
            "Below 50 points or on cancellation the hero stays. Outside VaultLevel an error is shown and the "
            "crystal is removed if no belongings were stored."
        ),
        "persistence_notes": (
            "The crystal stores the original belongings, quickslots, gold and energy separately during the "
            "vault trip."
        ),
    },
    f"{PKG}items.quest.VaultBeacon": {
        "sources": ["quest_item:Imp_VaultLevel"],
        "preconditions": "Found in the Vault entrance room.",
        "availability": "vault_subbranch",
        "actions": ["DROP", "THROW", "CAST"],
        "summary": "CAST teleports the hero to the entrance of the current floor.",
        "turn_cost": "CAST 1 turn on success. DROP or THROW 1 turn.",
        "failure_or_cancel": "MagicImmune blocks CAST. Only successful teleportation consumes the beacon.",
    },
    f"{PKG}items.quest.DwarfToken": {
        "sources": ["quest_item:Imp_VaultLevel"],
        "preconditions": "Dropped by vault guardians and placed in vault treasure rooms.",
        "availability": "vault_subbranch",
        "actions": ["DROP", "THROW"],
        "summary": (
            "Opening VaultTokenDoor requires at least 10 tokens and consumes the whole stack on "
            "confirmation. Tokens or the opened door contribute to the escape score."
        ),
        "turn_cost": "Pickup 1 turn, or 0 if mirrorUsed. DROP or THROW 1 turn.",
        "failure_or_cancel": "After mirrorUsed, pickup discards the token.",
    },
    f"{PKG}items.quest.ImpStatue": {"sources": ["quest_item:Imp_VaultLevel"], "preconditions": "Found at the final chamber of the Dwarven Vault.", "availability": "vault_subbranch", "actions": ["DROP", "THROW"], "summary": "Escaping with the statuette grants 4000 points and lets the hero choose one eligible item to keep. The vault's ring candidate rolls +2 to +4."},
    f"{PKG}items.quest.GooBlob": {
        "sources": ["boss_drop:Goo_depth5"],
        "preconditions": (
            "Goo on depth 5 drops 2, 3 or 4 (weights 6:3:1). CausticSlime drops one if hero level is at most "
            "maxLvl + 2."
        ),
        "availability": "boss_drop",
        "actions": ["DROP", "THROW"],
        "summary": "Boss alchemy reagent used to brew CausticBrew, ArcaneBomb, AquaticRejuvenation, and ArcaneArmor.",
    },
    f"{PKG}items.TengusMask": {
        "sources": ["boss_drop:Tengu_depth10"],
        "preconditions": "Tengu drops the mask on depth 10 only if the hero subclass is NONE.",
        "availability": "boss_drop",
        "actions": ["DROP", "THROW", "WEAR"],
        "summary": "Grants hero Subclass selection and tier-3 subclass talents when worn.",
        "turn_cost": "WEAR 1 turn after confirmation. DROP or THROW 1 turn.",
        "failure_or_cancel": "Only confirming a subclass consumes the mask.",
    },
    f"{PKG}items.quest.MetalShard": {
        "sources": ["boss_drop:DM300_depth15"],
        "preconditions": (
            "DM300 on depth 15 drops 2, 3 or 4 (weights 6:3:1). DM201 drops one if hero level is at most "
            "maxLvl + 2."
        ),
        "availability": "boss_drop",
        "actions": ["DROP", "THROW"],
        "summary": "Boss alchemy reagent used to brew ShrapnelBomb, CurseInfusion, ReclaimTrap, and WildEnergy.",
    },
    f"{PKG}items.KingsCrown": {"sources": ["boss_drop:DwarfKing_depth20"], "preconditions": "Guaranteed drop from Dwarf King boss on depth 20.", "availability": "boss_drop", "actions": ["DROP", "THROW", "WEAR"], "summary": "Upgrades equipped Armor into hero ClassArmor and unlocks tier-4 ArmorAbility."},
    f"{PKG}items.LiquidMetal": {
        "sources": ["alchemy:LiquidMetal_Recipe"],
        "preconditions": (
            "Melt a full set of upgradable MissileWeapons with known curse status and no curse for 3 energy. "
            "Yield scales with tier, quantity, durability and level capped at 5."
        ),
        "availability": "alchemy_only",
        "actions": ["DROP", "THROW", "APPLY"],
        "summary": (
            "APPLY prefers MagicalHolster and selects a MissileWeapon excluding Dart and its subclasses. "
            "Repairs durability or restores one missing weapon if enough metal remains for one use. "
            "Keeps any surplus and removes the stack on depletion."
        ),
        "failure_or_cancel": (
            "Cancellation, an ineligible target, a complete set with full uses or insufficient metal to restore "
            "one use of a missing weapon costs neither metal nor time."
        ),
    },
    f"{PKG}items.ArcaneResin": {
        "sources": ["alchemy:ArcaneResin_Recipe"],
        "preconditions": (
            "Dissolve one wand with known curse status and no curse for 5 energy. "
            "Yield is 2*(level-resinBonus+1) plus WAND_PRESERVATION points for a non-Mage."
        ),
        "availability": "alchemy_only",
        "actions": ["DROP", "THROW", "APPLY"],
        "summary": "APPLY spends level+1 resin on an identified wand below +3, increasing resinBonus and current charges by one each.",
        "failure_or_cancel": "Cancellation, an unidentified wand, level >= 3 or insufficient resin costs nothing.",
    },
}


CATALOG_ITEM_SUMMARIES: dict[str, str] = {
    # Melee weapons (31 remaining; MagesStaff and Pickaxe handled above)
    f"{PKG}items.weapon.melee.WornShortsword": "Tier-1 Warrior starting melee sword with balanced stats and Cleave ability.",
    f"{PKG}items.weapon.melee.Dagger": "Tier-1 Rogue starting melee dagger dealing bonus surprise-attack damage with Sneak ability.",
    f"{PKG}items.weapon.melee.Gloves": "Tier-1 Huntress starting fast melee weapon (0.5x delay) with Combo Strike ability.",
    f"{PKG}items.weapon.melee.Rapier": "Tier-1 Duelist starting rapier with 0-1 physical damage reduction and Lunge dash ability.",
    f"{PKG}items.weapon.melee.Cudgel": "Tier-1 Cleric starting accurate melee mace (+40% accuracy) with Heavy Blow ability.",
    f"{PKG}items.weapon.melee.Shortsword": "Tier-2 standard sword with balanced damage and Cleave weapon ability.",
    f"{PKG}items.weapon.melee.HandAxe": "Tier-2 accurate melee axe (+32% accuracy) with Heavy Blow ability.",
    f"{PKG}items.weapon.melee.Spear": "Tier-2 reach polearm (reach 2, 1.5x delay, +damage) with Spike ability.",
    f"{PKG}items.weapon.melee.Quarterstaff": "Tier-2 defensive staff (+2 blocking armor) with Defensive Stance ability.",
    f"{PKG}items.weapon.melee.Dirk": "Tier-2 assassin dagger with high surprise-attack minimum damage and Sneak ability.",
    f"{PKG}items.weapon.melee.Sickle": "Tier-2 inaccurate (0.68x acc) high-damage bleeding sickle with Harvest ability.",
    f"{PKG}items.weapon.melee.Sword": "Tier-3 balanced melee sword with Cleave weapon ability.",
    f"{PKG}items.weapon.melee.Mace": "Tier-3 accurate melee mace (+28% accuracy) with Heavy Blow ability.",
    f"{PKG}items.weapon.melee.Scimitar": "Tier-3 fast curved sword (0.8x delay) with Sword Dance ability.",
    f"{PKG}items.weapon.melee.RoundShield": "Tier-3 defensive shield blocking incoming damage with Guard ability.",
    f"{PKG}items.weapon.melee.Sai": "Tier-3 rapid twin-strike weapon (0.5x delay) with Combo Strike ability.",
    f"{PKG}items.weapon.melee.Whip": "Tier-3 long-reach melee whip (reach 3) with Lash sweep ability.",
    f"{PKG}items.weapon.melee.Longsword": "Tier-4 balanced melee sword with Cleave weapon ability.",
    f"{PKG}items.weapon.melee.BattleAxe": "Tier-4 accurate high-damage axe (+24% accuracy) with Heavy Blow ability.",
    f"{PKG}items.weapon.melee.Flail": "Tier-4 inaccurate (0.8x acc) high-damage weapon unable to surprise attack, with Spin ability.",
    f"{PKG}items.weapon.melee.RunicBlade": "Tier-4 magical blade gaining +1/+6 scaling per upgrade with Runic Slash ability.",
    f"{PKG}items.weapon.melee.AssassinsBlade": "Tier-4 stealth blade dealing high minimum damage on surprise attacks with Sneak ability.",
    f"{PKG}items.weapon.melee.Crossbow": "Tier-4 melee weapon that empowers fired Dart/TippedDart shots with Charged Shot ability.",
    f"{PKG}items.weapon.melee.Katana": "Tier-4 defensive blocking sword (+0..3 DR) with Lunge ability.",
    f"{PKG}items.weapon.melee.Greatsword": "Tier-5 balanced heavy sword with Cleave weapon ability.",
    f"{PKG}items.weapon.melee.WarHammer": "Tier-5 accurate heavy hammer (+20% accuracy) with Heavy Blow ability.",
    f"{PKG}items.weapon.melee.Glaive": "Tier-5 heavy reach polearm (reach 2, 1.5x delay) with Spike ability.",
    f"{PKG}items.weapon.melee.Greataxe": "Tier-5 massive-damage axe with +2 higher STR requirement (20) and Retribution ability usable only below 50% HP.",
    f"{PKG}items.weapon.melee.Greatshield": "Tier-5 heavy shield blocking high physical damage with Guard ability.",
    f"{PKG}items.weapon.melee.Gauntlet": "Tier-5 rapid martial weapon (0.5x delay) with Combo Strike ability.",
    f"{PKG}items.weapon.melee.WarScythe": "Tier-5 inaccurate (0.8x acc) bleeding scythe with Harvest ability.",
    # Regular Armors
    f"{PKG}items.armor.ClothArmor": "Tier-1 starting armor (STR 10) providing 0..2 base DR (+1..1 per upgrade, unaugmented without NO_ARMOR).",
    f"{PKG}items.armor.LeatherArmor": "Tier-2 light armor (STR 12) providing 0..4 base DR (+1..2 per upgrade, unaugmented without NO_ARMOR).",
    f"{PKG}items.armor.MailArmor": "Tier-3 medium armor (STR 14) providing 0..6 base DR (+1..3 per upgrade, unaugmented without NO_ARMOR).",
    f"{PKG}items.armor.ScaleArmor": "Tier-4 heavy armor (STR 16) providing 0..8 base DR (+1..4 per upgrade, unaugmented without NO_ARMOR).",
    f"{PKG}items.armor.PlateArmor": "Tier-5 heaviest armor (STR 18) providing 0..10 base DR (+1..5 per upgrade, unaugmented without NO_ARMOR).",
    # Thrown weapons
    f"{PKG}items.weapon.missiles.ThrowingStone": "Tier-1 thrown stone (stack 3, Warrior start, baseUses 5). Does not stick except to VaultBossElemental.",
    f"{PKG}items.weapon.missiles.ThrowingKnife": "Tier-1 stealth thrown knife (stack 3, Rogue start) dealing bonus surprise-attack damage.",
    f"{PKG}items.weapon.missiles.ThrowingSpike": "Tier-1 Duelist-starting thrown spike (stack 3; Duelist starts with 2) with balanced accuracy.",
    f"{PKG}items.weapon.missiles.darts.Dart": "Tier-1 infinite-durability dart (stack 2) that can be tipped with Seeds or empowered by Crossbow.",
    f"{PKG}items.weapon.missiles.FishingSpear": "Tier-2 thrown spear (stack 3). Against Piranha, raises damage to at least current HP / 2 (integer division) before the parent proc.",
    f"{PKG}items.weapon.missiles.ThrowingClub": "Tier-2 thrown club (stack 3, baseUses 12, instant pickup). Does not stick except to VaultBossElemental.",
    f"{PKG}items.weapon.missiles.Shuriken": "Tier-2 throwing star (stack 3). An untracked throw applies ShurikenInstantTracker for DURATION - 1 (20 - 1) ticks.",
    f"{PKG}items.weapon.missiles.ThrowingSpear": "Tier-3 standard heavy thrown spear (stack 3) with solid damage scaling.",
    f"{PKG}items.weapon.missiles.Kunai": "Tier-3 assassin thrown blade (stack 3) dealing high surprise-attack damage.",
    f"{PKG}items.weapon.missiles.Bolas": "Tier-3 thrown weapon (stack 3) inflicting Cripple on hit.",
    f"{PKG}items.weapon.missiles.Javelin": "Tier-4 heavy thrown spear (stack 3) with high ranged damage.",
    f"{PKG}items.weapon.missiles.Tomahawk": "Tier-4 heavy thrown axe (stack 3) inflicting Bleeding over time.",
    f"{PKG}items.weapon.missiles.HeavyBoomerang": "Tier-4 returning weapon (stack 3). After a surviving hit or a miss, CircleBack counts 5 ticks on the same depth and branch, then returns to the original throwing cell. Catching it costs no pickup time.",
    f"{PKG}items.weapon.missiles.Trident": "Tier-5 heavy thrown trident (stack 3) dealing high ranged damage.",
    f"{PKG}items.weapon.missiles.ThrowingHammer": "Tier-5 thrown hammer (stack 3, baseUses 12, instant pickup). Does not stick except to VaultBossElemental.",
    f"{PKG}items.weapon.missiles.ForceCube": "Tier-5 kinetic cube (stack 3). Attacks the 3x3 impact area with half damage to self and allies. Does not stick.",
    # Tipped darts (verified branch-by-branch against items/weapon/missiles/darts/*Dart.java)
    f"{PKG}items.weapon.missiles.darts.RotDart": "Tipped dart (Rotberry$Seed, fixed 5 uses via MAX_DURABILITY/5f): inflicts Corrosion (5t at scalingDepth/3 vs BOSS/MINIBOSS; 10t at scalingDepth vs normal targets; skips allies during Crossbow ChargedShot).",
    f"{PKG}items.weapon.missiles.darts.HealingDart": "Tipped dart (Sungrass$Seed): deals 0 damage to allies (skipping on-hit enchants), cures debuffs via PotionOfHealing.cure(), and applies Healing (floor(0.5*HT+30), healing 25% of the remaining pool per tick rounded to nearest, minimum 1) to hit targets (both allies and enemies on normal shots; Crossbow ChargedShot skips self and enemies).",
    f"{PKG}items.weapon.missiles.darts.DisplacingDart": "Tipped dart (Fadeleaf$Seed). Skips IMMOVABLE targets and same-alignment ChargedShot targets. Seeks a legal cell at path distance 8-10 from attacker, nearest to the defender among visible cells first, then unseen. For a non-hero moved out of sight, grants attacker TalismanOfForesight.CharAwareness for 5 turns.",
    f"{PKG}items.weapon.missiles.darts.ChillingDart": "Tipped dart (Icecap$Seed): prolongs Chill (Chill.DURATION=10t on water tiles, 6t on dry tiles; enemies only during Crossbow ChargedShot).",
    f"{PKG}items.weapon.missiles.darts.IncendiaryDart": "Tipped dart (Firebloom$Seed): ignites flammable cells on empty/self throw (Fire blob 4) and applies/reignites Burning on hit (enemies only during Crossbow ChargedShot).",
    f"{PKG}items.weapon.missiles.darts.PoisonDart": "Tipped dart (Sorrowmoss$Seed): inflicts Poison (4 + scalingDepth/2; enemies only during Crossbow ChargedShot).",
    f"{PKG}items.weapon.missiles.darts.AdrenalineDart": "Tipped dart (Swiftthistle$Seed): deals 0 damage and prolongs Adrenaline (skipping on-hit enchants) on allies (skips self during Crossbow ChargedShot); prolongs Cripple (Cripple.DURATION/2) on enemies.",
    f"{PKG}items.weapon.missiles.darts.BlindingDart": "Tipped dart (Blindweed$Seed): inflicts Blindness (Blindness.DURATION; enemies only during Crossbow ChargedShot).",
    f"{PKG}items.weapon.missiles.darts.ShockingDart": "Tipped dart (Stormvine$Seed): deals bonus NormalIntRange(5+scalingDepth/4, 10+scalingDepth/4) Electricity damage with lightning arc (enemies only during Crossbow ChargedShot).",
    f"{PKG}items.weapon.missiles.darts.ParalyticDart": "Tipped dart (Earthroot$Seed): prolongs Paralysis (5t; enemies only during Crossbow ChargedShot).",
    f"{PKG}items.weapon.missiles.darts.CleansingDart": "Tipped dart (Mageroyal$Seed): deals 0 damage and cleanses allies (2x Cleanse.DURATION, skipping enchants; skips self during Crossbow ChargedShot); strips positive buffs (except ChampionEnemy/ChargedShot) from enemies and resets hunting/fleeing mobs to wandering.",
    f"{PKG}items.weapon.missiles.darts.HolyDart": "Tipped dart (Starflower$Seed): deals 0 damage and applies Bless (30t, skipping on-hit enchants) to allies; deals bonus NormalIntRange(10+scalingDepth/3, 20+scalingDepth/3) damage to UNDEAD/DEMONIC enemies; applies Bless (30t) to other non-undead/non-demonic enemies on normal shots (suppressed under Crossbow ChargedShot, which also skips self-proc when defender == attacker).",
    # Wands
    f"{PKG}items.wands.WandOfMagicMissile": "On hitting a character, grants MagicCharge if carrying a lower-level wand or refreshes an existing buff.",
    f"{PKG}items.wands.WandOfLightning": "Fires chain-lightning arcing across adjacent targets and water tiles.",
    f"{PKG}items.wands.WandOfDisintegration": "Fires a piercing beam through walls and multiple targets, scaling with obstacles pierced.",
    f"{PKG}items.wands.WandOfFireblast": "Burns in a cone with possible crippling or paralysis. Normal cost is 30% of current charges rounded up, limited to 1-3.",
    f"{PKG}items.wands.WandOfCorrosion": "Launches a bolt releasing a spreading cloud of corrosive gas at impact.",
    f"{PKG}items.wands.WandOfBlastWave": "Presses a 3x3 area except TenguDartTrap cells, then knocks characters back.",
    f"{PKG}items.wands.WandOfLivingEarth": "Deals earth damage while building Rock Armor and summoning an allied Earthen Guardian.",
    f"{PKG}items.wands.WandOfFrost": "Does not damage a target with Frost. Existing Chill reduces damage. Standing in water extends Chill.",
    f"{PKG}items.wands.WandOfPrismaticLight": "Reveals secrets and has a chance to blind. Grants light at level view distance below 6. Bonus damage against demons and undead.",
    f"{PKG}items.wands.WandOfWarding": "Creates and upgrades wards. At full ward energy an uncursed cast cannot create or upgrade tiers 1-3 but can heal a tier 4 or higher sentry.",
    f"{PKG}items.wands.WandOfTransfusion": "Heals allied or charmed mobs, converting excess to shielding. Costs 5% of caster max HP (rounded) unless freeCharge applies. Against other foes shields the caster and charms or damages undead instead.",
    f"{PKG}items.wands.WandOfCorruption": "Weakens enemies with debuffs before corruption. Corruption immunity can lead to Doom instead.",
    f"{PKG}items.wands.WandOfRegrowth": "Grows vegetation and roots characters in affected cells. Normal cost is 30% of current charges rounded up, limited to 1-3. At 3 charges spent, attempts to place a Lotus.",
    # Rings
    f"{PKG}items.rings.RingOfAccuracy": "Passively increases physical attack hit accuracy multiplicatively per upgrade.",
    f"{PKG}items.rings.RingOfArcana": "Passively amplifies weapon enchantment and armor glyph proc chance and power.",
    f"{PKG}items.rings.RingOfElements": "Passively reduces incoming elemental and magical debuff durations/damage.",
    f"{PKG}items.rings.RingOfEnergy": "Passively increases wand and artifact recharge speed.",
    f"{PKG}items.rings.RingOfEvasion": "Passively increases dodge evasion multiplicatively per upgrade.",
    f"{PKG}items.rings.RingOfForce": "Passively increases unarmed melee damage (or grants minor bonus to equipped weapon).",
    f"{PKG}items.rings.RingOfFuror": "Passively increases physical attack speed multiplicatively per upgrade.",
    f"{PKG}items.rings.RingOfHaste": "Passively increases movement speed multiplicatively per upgrade.",
    f"{PKG}items.rings.RingOfMight": "Passively increases Strength (+1 base +1/lvl) and max HP percentage.",
    f"{PKG}items.rings.RingOfSharpshooting": "Passively increases MissileWeapon and SpiritBow damage and durability.",
    f"{PKG}items.rings.RingOfTenacity": "Passively grants damage reduction scaling up as hero current HP drops.",
    f"{PKG}items.rings.RingOfWealth": "Passively increases enemy loot drops and spawns periodic Wealth bonus drops.",
    # Artifacts (11 remaining; CloakOfShadows & HolyTome in SPECIFIC_ITEM_NOTES)
    f"{PKG}items.artifacts.AlchemistsToolkit": "Portable alchemy pot usable away from Dungeon alchemy rooms; upgraded with alchemical energy.",
    f"{PKG}items.artifacts.ChaliceOfBlood": "Passively boosts HP regeneration when pricked up to +10 (dealing escalating self-damage).",
    f"{PKG}items.artifacts.DriedRose": "Summons an equippable Sad Ghost ally; upgraded by collecting up to 10 Rose Petals.",
    f"{PKG}items.artifacts.EtherealChains": "Pulls hero to walls/terrain or pulls enemies across chasms; charges via XP gain.",
    f"{PKG}items.artifacts.HornOfPlenty": "Stored food upgrades the horn. Hero XP recharges it. SNACK consumes one charge and EAT scales with hunger and available charges.",
    f"{PKG}items.artifacts.MasterThievesArmband": "Hero XP recharges the armband. A curse can make the hero lose gold. STEAL blinds and cripples mobs. Shop theft uses a separate value-based roll.",
    f"{PKG}items.artifacts.SandalsOfNature": "Grants Dewdrop/Seed bonuses, roots/heals/effects via stored Seed type, and upgrades by feeding seeds.",
    f"{PKG}items.artifacts.SkeletonKey": "Locks doors, opens locks or creates walls. Gains experience through use.",
    f"{PKG}items.artifacts.TalismanOfForesight": "Passively warns of nearby secrets and activates scrying vision over a cone/area.",
    f"{PKG}items.artifacts.TimekeepersHourglass": "Freezes time or puts hero in stasis; upgraded by buying up to 5 sandBags in shops.",
    f"{PKG}items.artifacts.UnstableSpellbook": "Reads a random scroll. After feeding a scroll, its exotic effect can be selected for an extra charge.",
    # Trinkets
    f"{PKG}items.trinkets.RatSkull": "Increases rare enemy/variant spawn chance (cost 6/8/10 energy to upgrade).",
    f"{PKG}items.trinkets.ParchmentScrap": "Multiplies enchantment/glyph frequency and curse rates on dungeon weapon/armor drops.",
    f"{PKG}items.trinkets.PetrifiedSeed": "Causes trampled grass to drop Runestones instead of Seeds at a scaling chance.",
    f"{PKG}items.trinkets.ExoticCrystals": "At level L, eligible potions and scrolls have a 20% * (L + 1) chance to become exotic. RegularLevel separately rolls L / 3 for an extra potion or scroll.",
    f"{PKG}items.trinkets.MossyClump": "Increases chance of unthemed floors generating grassy or flooded feel.",
    f"{PKG}items.trinkets.DimensionalSundial": "Alters enemy spawn rate based on real-world daytime vs nighttime hours.",
    f"{PKG}items.trinkets.ThirteenLeafClover": "At level L, a 25% * (L + 1) chance to alter the hero's damage roll. When triggered, choose maximum with 60% probability and minimum with 40%.",
    f"{PKG}items.trinkets.TrapMechanism": "At level L, the default floor feeling roll can become TRAPS or CHASM with probability 25% * (L + 1). The hidden trap reveal chance is 10% * (L + 1).",
    f"{PKG}items.trinkets.MimicTooth": "Makes mimics (including ebony mimics) much more common and hidden, with richer loot.",
    f"{PKG}items.trinkets.WondrousResin": "At level L, hero cursed wand effects have a 25% * (L + 1) chance of positive filtering. Extra cursed effects from normal zaps roll at 12.5% * (L + 1) and force that filter.",
    f"{PKG}items.trinkets.EyeOfNewt": "Reduces hero torch/view distance while granting short-range mind vision through walls.",
    f"{PKG}items.trinkets.SaltCube": "Slows natural HP regeneration while greatly reducing hero hunger drain.",
    f"{PKG}items.trinkets.VialOfBlood": "Increases total healing from Healing/Waterskin/Wells while spreading healing over turns.",
    f"{PKG}items.trinkets.ShardOfOblivion": (
        "Suppresses passive equipment identification. Its loot factor is 1 + 0.2 * min(count, level + 1). "
        "Mob.lootChance adds the excess over 1 to the other drop bonuses. "
        "Count unidentified equipped weapons (both slots), armor, ring and misc, plus one each for "
        "WandUseTracker and ThrownUseTracker."
    ),
    f"{PKG}items.trinkets.ChaoticCenser": "Periodically targets an active non-passive enemy and releases gas on a visible cell at path distance 2-6. Possible effects include Regrowth.",
    f"{PKG}items.trinkets.FerretTuft": "Increases evasion of all characters (both hero and enemies) multiplicatively.",
    f"{PKG}items.trinkets.CrackedSpyglass": "RegularLevel hides floor(Random.Float() + 0.375 * (L + 1)) extra items at trinket level L, possibly zero.",
    # Potions
    f"{PKG}items.potions.PotionOfStrength": "Permanently increases hero STR by +1.",
    f"{PKG}items.potions.PotionOfHealing": (
        "Cures Poison, Cripple, Weakness, Vulnerable, Bleeding, Blindness, Drowsy, Slow and Vertigo. "
        "Base Healing is int(0.8*HT + 14) over time, subject to VialOfBlood. NO_HEALING replaces "
        "healing with Poison for 4 + lvl/2."
    ),
    f"{PKG}items.potions.PotionOfMindVision": "MindVision for 20 turns reveals mobs across the floor.",
    f"{PKG}items.potions.PotionOfFrost": (
        "Shattering seeds 10 Freezing on each non-solid cell in the 3x3 area. Chill can build to Frost."
    ),
    f"{PKG}items.potions.PotionOfLiquidFlame": (
        "Shattering seeds 2 Fire on each non-solid cell in the 3x3 area. Fire can spread and cook meat."
    ),
    f"{PKG}items.potions.PotionOfToxicGas": (
        "Shattering seeds 1000 ToxicGas at the center. Gas deals 1 + scalingDepth()/5 damage per tick."
    ),
    f"{PKG}items.potions.PotionOfHaste": "Haste for 20 turns gives movement speed x3.",
    f"{PKG}items.potions.PotionOfInvisibility": "Grants Invisibility for 20 turns.",
    f"{PKG}items.potions.PotionOfLevitation": "Drink for Levitation for 20 turns or shatter for 1000 ConfusionGas.",
    f"{PKG}items.potions.PotionOfParalyticGas": (
        "Shattering seeds 1000 ParalyticGas at the center, prolonging Paralysis on susceptible targets."
    ),
    f"{PKG}items.potions.PotionOfPurity": (
        "Drink for BlobImmunity for 20 turns or shatter to clear its listed blobs within path distance 3."
    ),
    f"{PKG}items.potions.PotionOfExperience": (
        "Grants maxExp() experience. At level 30 this grants Bless and resets experience to zero."
    ),
    # Exotic Potions
    f"{PKG}items.potions.exotic.PotionOfMastery": (
        "Reduce required Strength by 2 for a weapon except SpiritBow, or for armor. "
        "Items with masteryPotionBonus are ineligible."
    ),
    f"{PKG}items.potions.exotic.PotionOfShielding": (
        "Barrier.setShield(int(0.6*HT + 10)). NO_HEALING substitutes Poison for 4 + lvl/2."
    ),
    f"{PKG}items.potions.exotic.PotionOfMagicalSight": "MagicalSight for 50 turns raises sensing range to at least 12.",
    f"{PKG}items.potions.exotic.PotionOfSnapFreeze": (
        "Freezing.affect on each non-solid cell in the 3x3 area applies Frost (triple duration in water) "
        "and clears fire. Characters also receive Roots for twice its base duration."
    ),
    f"{PKG}items.potions.exotic.PotionOfDragonsBreath": (
        "Aim a cone of 60 degrees up to 6 cells. Opens doors, seeds 5 Fire except on adjacent "
        "nonflammable cells, reignites Burning and applies Cripple for 5 turns."
    ),
    f"{PKG}items.potions.exotic.PotionOfCorrosiveGas": (
        "Seed 25 CorrosiveGas per cell in a 3x3 area at strength 2 + scalingDepth()/5. "
        "The center receives each solid neighbor's share."
    ),
    f"{PKG}items.potions.exotic.PotionOfStamina": "Stamina for 100 turns gives movement speed x1.5.",
    f"{PKG}items.potions.exotic.PotionOfShroudingFog": (
        "Seed 180 SmokeScreen per cell in a 3x3 area to block sight. The center receives each solid neighbor's share."
    ),
    f"{PKG}items.potions.exotic.PotionOfStormClouds": (
        "Seed 120 StormCloud per cell in a 3x3 area. The center receives each solid neighbor's share. "
        "Flood eligible terrain, clear fire and damage FIERY characters."
    ),
    f"{PKG}items.potions.exotic.PotionOfEarthenArmor": "Calls Barkskin.conditionallyAppend(hero, 2 + lvl/3, 50).",
    f"{PKG}items.potions.exotic.PotionOfCleansing": (
        "Drink or shatter on a character to remove negative buffs except AllyBuff and LostInventory. "
        "Satisfy Hunger by STARVING and grant Cleanse 5 turns."
    ),
    f"{PKG}items.potions.exotic.PotionOfDivineInspiration": (
        "Boost a tier from 1 to 4 once for +2 talent points. Level requirements apply, plus a subclass "
        "at tier 3 and an armor ability at tier 4."
    ),
    # Seeds (Rotberry$Seed is in SPECIFIC_ITEM_NOTES). Potion mappings are possible outputs.
    f"{PKG}plants.Sungrass$Seed": (
        "Sungrass adds max HP to a stationary healing pool, accruing (40 + max HP) / 150 HP per tick. "
        "The Warden gets mobile Healing instead (max HP pool, base 1 HP per tick). "
        "SeedToPotion maps to PotionOfHealing, subject to the COOKING_HP reroll."
    ),
    f"{PKG}plants.Fadeleaf$Seed": (
        "Fadeleaf tries to teleport the hero or a movable mob on this floor. If interfloor teleport "
        "is allowed, the Warden instead returns to branch 0 at max(1, depth - 1). "
        "SeedToPotion maps to PotionOfMindVision."
    ),
    f"{PKG}plants.Icecap$Seed": (
        "Icecap freezes non-solid cells in a 3x3 area, including heaps, and clears fire. "
        "Frost lasts three times as long in water. The Warden first gains FrostImbue for 15 turns. "
        "SeedToPotion maps to PotionOfFrost."
    ),
    f"{PKG}plants.Firebloom$Seed": (
        "Firebloom seeds 2 units of Fire on its cell. The Warden first gains FireImbue for 15 turns. "
        "SeedToPotion maps to PotionOfLiquidFlame."
    ),
    f"{PKG}plants.Sorrowmoss$Seed": (
        "Sorrowmoss applies Poison for 6 + round(2 * scalingDepth / 3) turns. The Warden first gains "
        "ToxicImbue for 15 turns, granting Poison immunity. SeedToPotion maps to PotionOfToxicGas."
    ),
    f"{PKG}plants.Swiftthistle$Seed": (
        "Swiftthistle resets TimeBubble to 6 turns plus the triggering action. The Warden also gains "
        "Haste for 1 turn. SeedToPotion maps to PotionOfHaste."
    ),
    f"{PKG}plants.Blindweed$Seed": (
        "Blindweed inflicts Blindness and Cripple for 10 turns each and distracts hunting mobs. "
        "The Warden gains Invisibility for 10 turns instead. SeedToPotion maps to PotionOfInvisibility."
    ),
    f"{PKG}plants.Stormvine$Seed": (
        "Stormvine inflicts Vertigo for 10 turns. The Warden gains Levitation for 10 turns instead. "
        "SeedToPotion maps to PotionOfLevitation."
    ),
    f"{PKG}plants.Earthroot$Seed": (
        "Earthroot grants stationary armor with a max HP pool, blocking up to (scalingDepth + 5) / 2 "
        "damage per hit. The Warden gets Barkskin instead (hero level + 5, 5-turn decay interval). "
        "SeedToPotion maps to PotionOfParalyticGas."
    ),
    f"{PKG}plants.Mageroyal$Seed": (
        "Mageroyal calls PotionOfHealing.cure to clear specific debuffs. The Warden also gains "
        "BlobImmunity for 10 turns. SeedToPotion maps to PotionOfPurity."
    ),
    f"{PKG}plants.Starflower$Seed": (
        "Starflower grants Bless for 30 turns. The Warden also gains Recharging for 30 turns. "
        "SeedToPotion maps to PotionOfExperience."
    ),
    # Scrolls
    f"{PKG}items.scrolls.ScrollOfUpgrade": (
        "Confirm an upgradable item in WndUpgrade to upgrade it and remove Degrade. "
        "Curses, enchantments, glyphs and hardening can change."
    ),
    f"{PKG}items.scrolls.ScrollOfIdentify": (
        "Identify one unidentified item. With passive identification disabled by ShardOfOblivion, "
        "weapons, armor, rings and wands only get setIDReady."
    ),
    f"{PKG}items.scrolls.ScrollOfRemoveCurse": (
        "Cleanse an adjacent TormentedSpirit if present, otherwise uncurse one eligible item "
        "including any curse enchantment or glyph. Both paths remove Degrade."
    ),
    f"{PKG}items.scrolls.ScrollOfMirrorImage": "Spawn up to 2 MirrorImages on free adjacent passable cells.",
    f"{PKG}items.scrolls.ScrollOfRecharging": "Grant Recharging for 30 turns to accelerate wand charging.",
    f"{PKG}items.scrolls.ScrollOfTeleportation": (
        "Prefer unvisited valid cells on this floor, falling back to random placement. "
        "Locked or non-regular floors use a separate pathable-cell search."
    ),
    f"{PKG}items.scrolls.ScrollOfLullaby": (
        "Apply Drowsy for 5 turns to visible mobs and the hero, leading to MagicalSleep if uninterrupted."
    ),
    f"{PKG}items.scrolls.ScrollOfMagicMapping": "Map discoverable tiles across the floor and reveal their secrets.",
    f"{PKG}items.scrolls.ScrollOfRage": "Beckon all mobs to the hero and prolong Amok for 5 turns on visible non-allies.",
    f"{PKG}items.scrolls.ScrollOfRetribution": (
        "Visible mobs take round(HT/10 + HP*0.225*power), with power = min(4, 4.45*hero missing HP fraction). "
        "Survivors and hero get Blindness. Hero also gets Weakness."
    ),
    f"{PKG}items.scrolls.ScrollOfTerror": "Apply Terror for 20 turns to visible non-allies with the hero as source.",
    f"{PKG}items.scrolls.ScrollOfTransmutation": (
        "Transform an eligible item by type. Potions and scrolls switch between regular and exotic forms. "
        "An exhausted artifact pool yields a ring."
    ),
    # Exotic Scrolls
    f"{PKG}items.scrolls.exotic.ScrollOfEnchantment": (
        "Choose from 3 enchantments or glyphs for an upgradable weapon or armor, or SpiritBow."
    ),
    f"{PKG}items.scrolls.exotic.ScrollOfDivination": (
        "Reveal up to 4 unknown potion, scroll or ring types. Rings use setKnown."
    ),
    f"{PKG}items.scrolls.exotic.ScrollOfAntiMagic": (
        "Grant MagicImmune for 20 turns using AntiMagic.RESISTS and suppress magic use."
    ),
    f"{PKG}items.scrolls.exotic.ScrollOfPrismaticImage": (
        "Fully heal an existing PrismaticImage on the floor or in Stasis. Otherwise grant full PrismaticGuard."
    ),
    f"{PKG}items.scrolls.exotic.ScrollOfMysticalEnergy": (
        "Set ArtifactRecharge to at least 30 turns for uncursed artifact buffs including HornOfPlenty."
    ),
    f"{PKG}items.scrolls.exotic.ScrollOfPassage": "Return to branch 0 at depth max(1, depth - 1 - (depth - 2)%5).",
    f"{PKG}items.scrolls.exotic.ScrollOfSirensSong": (
        "Apply Enthralled to a selected non-allied mob or Charm if immune. Charm other visible non-allies for 10 turns."
    ),
    f"{PKG}items.scrolls.exotic.ScrollOfForesight": (
        "Foresight for 400 turns maps cells and reveals secrets within search radius 8."
    ),
    f"{PKG}items.scrolls.exotic.ScrollOfChallenge": (
        "Beckon all mobs and set a 100-turn arena. Incoming attack damage is multiplied by 0.67. "
        "The buff ends on leaving the arena."
    ),
    f"{PKG}items.scrolls.exotic.ScrollOfPsionicBlast": (
        "Visible mobs take round((HT + HP)/2). Hero takes round(0.5*HT*0.9^targetCount). "
        "Survivors get Blindness and a surviving hero also gets Weakness for five times its duration."
    ),
    f"{PKG}items.scrolls.exotic.ScrollOfDread": (
        "Visible non-allies receive Dread for 20 turns or Terror if immune to Dread. "
        "Dread removes a mob out of sight at distance 6 or more, halving its XP."
    ),
    f"{PKG}items.scrolls.exotic.ScrollOfMetamorphosis": (
        "Replace one class talent in the same tier, retaining points. Choose from one random option per eligible class."
    ),
    # Runestones
    f"{PKG}items.stones.StoneOfEnchantment": (
        "Enchants an upgradable weapon or inscribes an upgradable armor piece at random. SpiritBow is "
        "also eligible."
    ),
    f"{PKG}items.stones.StoneOfIntuition": (
        "Guess an unknown potion, scroll or Ring type. A match calls setKnown for a Ring and identify "
        "otherwise. Right or wrong, the first guess adds IntuitionUseTracker and keeps the stone. The "
        "second removes the tracker and consumes the stone."
    ),
    f"{PKG}items.stones.StoneOfDetectMagic": (
        "Select equipment or a wand if unidentified or its curse status is unknown. Sets cursedKnown. "
        "Reports curses or cursed enchantments/glyphs as negative, trueLevel above zero or good "
        "enchantments/glyphs as positive. Can report both."
    ),
    f"{PKG}items.stones.StoneOfFlock": (
        "Creates Sheep with initialize(8) on unoccupied, non-pit map cells within path distance 2 of "
        "impact."
    ),
    f"{PKG}items.stones.StoneOfShock": (
        "Prolongs Paralysis for 1 turn on each character within path distance 2 of impact. With any "
        "hits, charges each Wand.Charger by 1 + hits."
    ),
    f"{PKG}items.stones.StoneOfBlink": (
        "If the projectile hits a character after travelling at least one cell, step back one cell "
        "along the path. Teleport only to a reachable passable or avoid tile not occupied by another "
        "character."
    ),
    f"{PKG}items.stones.StoneOfDeepSleep": "Applies MagicalSleep only to the Mob at the impact cell.",
    f"{PKG}items.stones.StoneOfClairvoyance": (
        "Maps terrain and discovers secrets within a rounded radius of 20 from impact."
    ),
    f"{PKG}items.stones.StoneOfAggression": (
        "Prolongs Aggression for 20 turns on the character hit, excluding BOSS and MINIBOSS."
    ),
    f"{PKG}items.stones.StoneOfBlast": "Detonates a ConjuredBomb at the impact cell.",
    f"{PKG}items.stones.StoneOfFear": (
        "Applies 20 turns of Terror only to a non-ally at the impact cell, with the user as the source."
    ),
    f"{PKG}items.stones.StoneOfAugmentation": (
        "After confirming, adjust an upgradable weapon or SpiritBow for speed/damage or armor for "
        "evasion/defense. An existing augment can be reset to NONE."
    ),
    # Foods (remaining)
    f"{PKG}items.food.Food": "Standard ration of food restoring 300 hunger (Hunger.HUNGRY).",
    f"{PKG}items.food.MysteryMeat": "Raw monster meat (150 hunger) with a 4/5 chance to inflict Burning, Roots, Poison, or Slow.",
    f"{PKG}items.food.SmallRation": "Half-sized ration sold in shops restoring 150 hunger (half of Hunger.HUNGRY).",
    # Bombs (11 Catalog bombs)
    f"{PKG}items.bombs.Bomb": "Destructive blast at range 1. Roll 4 + depth to 12 + 3 * depth using scaling depth, then subtract drRoll.",
    f"{PKG}items.bombs.FrostBomb": "Destructive range 2 blast with Freezing and 2 turns of Frost on affected characters.",
    f"{PKG}items.bombs.Firebomb": "Destructive range 2 blast that also seeds Fire.",
    f"{PKG}items.bombs.SmokeBomb": "Destructive range 2 blast that also seeds SmokeScreen.",
    f"{PKG}items.bombs.RegrowthBomb": "Non-destructive range 3 Regrowth. Cures and heals allied characters and attempts to plant special seeds.",
    f"{PKG}items.bombs.WoollyBomb": "Destructive range 2 blast. Sheep up to range 4 initialize with 200, or 20 on boss floors.",
    f"{PKG}items.bombs.Noisemaker": "Arms first, then alerts mobs every 6 ticks and explodes at range 2 when a character occupies the same cell.",
    f"{PKG}items.bombs.FlashBangBomb": "Destructive range 2 blast plus a quarter bomb roll as electricity and Paralysis on survivors.",
    f"{PKG}items.bombs.HolyBomb": "Destructive range 2 blast plus 50% of a separate bomb roll against undead or demonic targets.",
    f"{PKG}items.bombs.ArcaneBomb": "Non-destructive range 2 blast. Damage bypasses armor and uses the regular bomb roll.",
    f"{PKG}items.bombs.ShrapnelBomb": "Non-destructive range 8 sight-based blast. Applies the regular damage roll minus drRoll.",
    # Brews & Elixirs
    f"{PKG}items.potions.brews.UnstableBrew": (
        "DRINK rolls a potion outside mustThrowPots and excludes healing under NO_HEALING. "
        "Shattering rolls from mustThrowPots or Levitation."
    ),
    f"{PKG}items.potions.brews.InfernalBrew": "Seeds 120 Inferno on each non-solid neighbor and 120 plus each blocked share at the center.",
    f"{PKG}items.potions.brews.BlizzardBrew": "Seeds 120 Blizzard on each non-solid neighbor and 120 plus each blocked share at the center.",
    f"{PKG}items.potions.brews.ShockingBrew": "Seeds 20 Electricity on each reachable cell within path distance 3.",
    f"{PKG}items.potions.brews.CausticBrew": "Applies Ooze to characters on reachable cells within path distance 3.",
    f"{PKG}items.potions.brews.AquaBrew": (
        "Activates a GeyserTrap that can flood cells, disarm traps, extinguish fire, "
        "damage fiery targets and push characters including the hero."
    ),
    f"{PKG}items.potions.elixirs.ElixirOfHoneyedHealing": (
        "Cures ailments and heals int(0.8*HT+14) over time. Under NO_HEALING the hero gets poison instead of healing. "
        "DRINK also satisfies HUNGRY/2. Shattering treats the character on impact and can turn a Bee into an ally."
    ),
    f"{PKG}items.potions.elixirs.ElixirOfAquaticRejuvenation": (
        "AquaHealing reserves round(1.5*HT) healing for missing HP while in water and not flying. "
        "NO_HEALING triggers pharmacophobia instead."
    ),
    f"{PKG}items.potions.elixirs.ElixirOfArcaneArmor": "Applies ArcaneArmor.set(5 + lvl/2, 80) for magic damage reduction.",
    f"{PKG}items.potions.elixirs.ElixirOfDragonsBlood": "FireImbue for 50 turns grants Burning immunity and a 1/2 chance to ignite on proc.",
    f"{PKG}items.potions.elixirs.ElixirOfIcyTouch": "FrostImbue for 50 turns grants Frost and Chill immunity and applies 3 turns of Chill on proc.",
    f"{PKG}items.potions.elixirs.ElixirOfToxicEssence": "ToxicImbue for 50 turns emits gas and grants ToxicGas and Poison immunity.",
    f"{PKG}items.potions.elixirs.ElixirOfMight": "Adds 1 permanent Strength and resets HTBoost, which decays over 5 level-ups.",
    f"{PKG}items.potions.elixirs.ElixirOfFeatherFall": "FeatherBuff lasts 50 turns. A protected landing avoids fall damage and spends 10 turns of the buff.",
    # Spells (state-specific summaries are in BEHAVIOR_VARIANTS_8)
    f"{PKG}items.spells.UnstableSpell": (
        "Consumes one spell before rolling an anonymous scroll for combat or non-combat "
        "according to visible enemies, then calls doRead."
    ),
    f"{PKG}items.spells.WildEnergy": (
        "Triggers a random cursedZap. Immediately charges wands by 1 and uncursed artifacts by 4, "
        "then applies Recharging and extends ArtifactRecharge by 8 turns."
    ),
    f"{PKG}items.spells.TelekineticGrab": (
        "Retrieves PinCushion weapons first, otherwise items from a plain heap at the collision cell. "
        "Consumes a charge even on an empty cell or a non-heap container."
    ),
    f"{PKG}items.spells.PhaseShift": (
        "Attempts to teleport the character at the collision cell. Success paralyzes targets other than bosses "
        "and minibosses. An empty cell or failed teleport still consumes a charge."
    ),
    f"{PKG}items.spells.Alchemize": "Sell or energize an eligible inventory item, excluding Alchemize itself. Each completed trade uses 1 charge.",
    f"{PKG}items.spells.CurseInfusion": (
        "Curses upgradable equipment, a wand or Spirit Bow. Weapons, armor and wands gain 1 + level/6 "
        "using integer division. Rings receive the curse without an infusion bonus."
    ),
    f"{PKG}items.spells.MagicalInfusion": (
        "Confirm an upgradable item in WndUpgrade for +1. Retains the enchantment or glyph, "
        "and preserves curses and wand curse infusion."
    ),
    f"{PKG}items.spells.Recycle": (
        "Rerolls one potion (excluding Elixir and Brew), scroll, seed, runestone or tipped dart. "
        "Preserves exotic groups and rejects the same class and challenge-blocked results."
    ),
    # Remains
    f"{PKG}items.remains.SealShard": "Warrior remains increase Barrier shielding by round(HT/5).",
    f"{PKG}items.remains.BrokenStaff": "Mage remains immediately give each Wand.Charger 1 charge.",
    f"{PKG}items.remains.CloakScrap": "Rogue remains immediately apply 4 turns of charging to uncursed artifacts.",
    f"{PKG}items.remains.BowFragment": (
        "Huntress remains grow grass on eligible tiles in the surrounding 3x3 area. Among five randomly "
        "chosen cells there, eligible terrain with no plant becomes high grass."
    ),
    f"{PKG}items.remains.BrokenHilt": (
        "Duelist remains grant PhysicalEmpower for two hits at max(2, lvl/3) extra damage each (integer "
        "division). Replaces an existing boost only if total remaining bonus damage increases."
    ),
    f"{PKG}items.remains.TornPage": "Cleric remains heal round(HT/10) HP, capped at HT.",
}


def camel_to_snake(name: str) -> str:
    out: list[str] = []
    for idx, ch in enumerate(name):
        if ch.isupper() and idx > 0:
            prev = name[idx - 1]
            nxt = name[idx + 1] if idx + 1 < len(name) else ""
            if prev.islower() or (prev.isupper() and nxt.islower()):
                out.append("_")
        out.append(ch.lower())
    return "".join(out)


def base_id_for_class(class_name: str, csharp_by_class: dict[str, str]) -> str:
    if class_name in csharp_by_class:
        return csharp_by_class[class_name]
    if class_name in OUTSIDE_CATALOG_PLAYABLE_17:
        return str(OUTSIDE_CATALOG_PLAYABLE_17[class_name]["id"])
    short = class_name.split(".")[-1]
    if short.endswith("$Seed"):
        return "seed_" + camel_to_snake(short[:-5])
    return camel_to_snake(short.replace("$", "_"))


def category_and_p3_for_class(class_name: str, catalog_group: str | None) -> tuple[str, str, list[str]]:
    if class_name in OUTSIDE_CATALOG_PLAYABLE_17:
        meta = OUTSIDE_CATALOG_PLAYABLE_17[class_name]
        return str(meta["category"]), str(meta["p3_owner"]), list(meta["secondary_p3_owners"])  # type: ignore[arg-type]
    if class_name in CLASS_P3_AND_CATEGORY_OVERRIDES:
        cat, p3, sec = CLASS_P3_AND_CATEGORY_OVERRIDES[class_name]
        return cat, p3, list(sec)
    assert catalog_group is not None and catalog_group in CATALOG_GROUP_DEFAULTS, f"Unknown group {catalog_group} for {class_name}"
    cat, p3, sec = CATALOG_GROUP_DEFAULTS[catalog_group]
    return cat, p3, list(sec)


def build_entry_acquisition(
    class_name: str,
    category: str,
    gen_cats: list[str],
    positive_gen_cats: list[str],
    recipes_producing: list[str],
    tx_producing: list[str],
    random_tipped_darts: set[str],
) -> dict[str, object]:
    if class_name in OUTSIDE_CATALOG_PLAYABLE_17:
        meta = OUTSIDE_CATALOG_PLAYABLE_17[class_name]
        return {
            "sources": list(meta["sources"]),  # type: ignore[arg-type]
            "generator_categories": list(gen_cats),
            "recipes_producing": list(recipes_producing),
            "transformations_producing": list(tx_producing),
            "hero_classes": list(meta["hero_classes"]),  # type: ignore[arg-type]
            "preconditions": str(meta["preconditions"]),
            "availability": str(meta["availability"]),
        }

    note = SPECIFIC_ITEM_NOTES.get(class_name, {})
    hero_classes = list(STARTING_HERO_CLASSES.get(class_name, []))
    if "sources" in note:
        sources = list(note["sources"])  # type: ignore[arg-type]
        preconditions = str(note["preconditions"])
        availability = str(note["availability"])
    else:
        sources = []
        if hero_classes:
            sources.append(f"starting_inventory:{','.join(hero_classes)}")
        for gc in positive_gen_cats:
            sources.append(f"generator:{gc}")
        if recipes_producing:
            sources.append("alchemy_recipe")
        if tx_producing:
            sources.append("item_transformation")
        if category == "remains":
            sources = [f"bones_remains:{','.join(hero_classes)}"]
            preconditions = (
                "Bones uses the fallen hero's saved class regardless of the current hero's class. "
                "No remains in daily runs."
            )
            availability = "bones_remains"
        elif class_name == f"{PKG}items.armor.ClothArmor":
            preconditions = (
                "All classes start with identified cloth armor unless blocked. UNENCUMBERED_SPIRIT at 3 points "
                "grants another identified suit (dropped if the backpack is full). ARMOR lists tier 1 with "
                "zero weight on ordinary floors. Shops stock higher tiers."
            )
            availability = "universal"
        elif category == "thrown_weapon" and "MIS_T1" in positive_gen_cats:
            preconditions = (
                "Starting weapon or same-tier transmutation via MIS_T1, not rolled by ordinary floors or shops."
            )
            availability = "universal"
        elif category == "melee_weapon" and "WEP_T1" in positive_gen_cats:
            preconditions = (
                "Starting weapon or same-tier transmutation via WEP_T1, not rolled by ordinary floors or shops."
            )
            if class_name == f"{PKG}items.weapon.melee.Gloves":
                preconditions += " The third point in UNENCUMBERED_SPIRIT also grants identified gloves."
            availability = "universal"
        elif category == "tipped_dart":
            if class_name in random_tipped_darts:
                sources = ["tip_dart:Dart+Seed", "shop:2_random_tipped_darts", *sources]
                preconditions = "Crafted by tipping untipped Dart with matching Seed (Dart.AC_TIP -> TippedDart.getTipped) or rolled via TippedDart.randomTipped() in ShopRoom, Recycle, and ScrollOfTransmutation."
                availability = "universal"
            else:
                sources = ["tip_dart:Dart+Rotberry$Seed", *sources]
                preconditions = "Crafted only by tipping untipped Dart with Rotberry$Seed (Dart.AC_TIP -> TippedDart.getTipped); Rotberry$Seed has default_probs=0 in Generator.Category.SEED so RotDart never appears in ShopRoom, Recycle, or ScrollOfTransmutation."
                availability = "quest_gated"
        elif category == "bomb":
            sources = sources or ["dungeon_loot"]
            if class_name == f"{PKG}items.bombs.Bomb":
                preconditions = (
                    "ShopRoom, RingOfWealth, Bomb.random in ArmoryRoom or SecretHoneypotRoom, "
                    "or a successful DoubleBomb pickup."
                )
            else:
                preconditions = (
                    "EnhanceBomb requires all inputs identified, a bomb of the exact Bomb class "
                    "and the matching recipe ingredient."
                )
            availability = "universal"
        elif category == "wand":
            preconditions = (
                "WAND pool and rare shop slot. Wandmaker offers two distinct wand types, each uncursed and upgraded."
            )
            if class_name == f"{PKG}items.wands.WandOfMagicMissile":
                preconditions += " The Mage starts with one imbued in the staff."
            availability = "universal"
        elif category in ("brew_elixir", "spell"):
            preconditions = "Crafted in an alchemy pot."
            availability = "alchemy_only"
            if class_name == f"{PKG}items.spells.Alchemize":
                preconditions += " ShopRoom also stocks 2-3."
                availability = "alchemy_or_shop"
            elif class_name in (f"{PKG}items.potions.brews.UnstableBrew", f"{PKG}items.spells.UnstableSpell"):
                preconditions += " Also available as a RingOfWealth drop."
                availability = "alchemy_or_wealth"
        elif category == "trinket":
            preconditions = "Selected from 4 random options when brewing TrinketCatalyst (or transmuted/upgraded)."
            availability = "trinket_catalyst"
        elif category == "potion":
            preconditions = (
                "POTION pool, ShopRoom random rolls, RingOfWealth, Recycle or transmutation of the exotic form. "
                "SeedToPotion uses 3 seeds at 0 energy. Mixed seeds may roll a random potion."
            )
            if class_name.endswith(".PotionOfHealing"):
                preconditions += " ShopRoom also stocks one fixed bottle. COOKING_HP can force a brewing reroll."
            elif class_name.endswith(".PotionOfExperience"):
                preconditions += " Only the first POTION deck has positive weight."
            availability = "universal"
        elif category == "exotic_potion":
            base = {
                "Shielding": "Healing", "MagicalSight": "MindVision", "SnapFreeze": "Frost",
                "DragonsBreath": "LiquidFlame", "CorrosiveGas": "ToxicGas", "Stamina": "Haste",
                "ShroudingFog": "Invisibility", "StormClouds": "Levitation", "EarthenArmor": "ParalyticGas",
                "Cleansing": "Purity", "DivineInspiration": "Experience",
            }[class_name.removeprefix(f"{PKG}items.potions.exotic.PotionOf")]
            preconditions = (
                f"Brew PotionOf{base} with 4 energy or transmute it. Other sources include ExoticCrystals "
                "on a matching POTION roll, RingOfWealth and Recycle of a different exotic potion."
            )
            availability = "alchemy_or_random"
        elif category == "scroll":
            preconditions = (
                "SCROLL pool, ShopRoom random rolls, RingOfWealth, Recycle or transmutation of the exotic form."
            )
            if class_name.endswith((".ScrollOfIdentify", ".ScrollOfRemoveCurse", ".ScrollOfMagicMapping")):
                preconditions += " ShopRoom also stocks one fixed copy."
            elif class_name.endswith(".ScrollOfTransmutation"):
                preconditions += " Only the first SCROLL deck has positive weight."
            availability = "universal"
        elif category == "exotic_scroll":
            base = {
                "Divination": "Identify", "AntiMagic": "RemoveCurse", "PrismaticImage": "MirrorImage",
                "MysticalEnergy": "Recharging", "Passage": "Teleportation", "SirensSong": "Lullaby",
                "Foresight": "MagicMapping", "Challenge": "Rage", "PsionicBlast": "Retribution",
                "Dread": "Terror", "Metamorphosis": "Transmutation",
            }[class_name.removeprefix(f"{PKG}items.scrolls.exotic.ScrollOf")]
            preconditions = (
                f"Brew ScrollOf{base} with 6 energy or transmute it. Other sources include ExoticCrystals "
                "on a matching SCROLL roll, RingOfWealth and Recycle of a different exotic scroll."
            )
            availability = "alchemy_or_random"
        elif category == "seed":
            weight = 1 if class_name == f"{PKG}plants.Starflower$Seed" else 2
            preconditions = (
                f"SEED default weight {weight}. Sources include trampled high grass, Snake and RotLasher "
                "drops and the WandOfRegrowth Seedpod. Recycle and ScrollOfTransmutation can roll "
                "this seed from a different seed using the default weights."
            )
            availability = "universal"
        elif category == "stone":
            preconditions = "Brewed from matching Scroll (2 stones, 0 energy) or spawned via Generator.Category.STONE."
            availability = "universal"
        elif category == "artifact":
            preconditions = "Spawns at most once per run via Generator.Category.ARTIFACT, chests, or transmutation."
            availability = "unique_pool_drop"
        elif category == "food":
            sources = sources or ["dungeon_loot", "shop"]
            if class_name == f"{PKG}items.food.Blandfruit":
                preconditions = (
                    "BlandfruitBush supplies the raw fruit. Cooking one raw fruit with one seed costs 2 energy "
                    "and gives the corresponding anonymous potion effect."
                )
            elif class_name == f"{PKG}items.food.SmallRation":
                preconditions = "ShopRoom only, two per shop."
            elif class_name == f"{PKG}items.food.Pasty":
                preconditions = "FOOD weight 1 or SecretLarderRoom. The current holiday determines the effect."
            else:
                preconditions = "All heroes start with a ration unless blocked. FOOD weight 4."
            availability = "universal"
        else:
            sources = sources or ["dungeon_loot"]
            preconditions = "Spawns via Generator pools, dungeon rooms, chests, mob drops, or shops."
            availability = "universal"

    return {
        "sources": sources,
        "generator_categories": list(gen_cats),
        "recipes_producing": list(recipes_producing),
        "transformations_producing": list(tx_producing),
        "hero_classes": hero_classes,
        "preconditions": preconditions,
        "availability": availability,
    }


# Successful action timing and execution checks. Menu visibility stays in _ACTION_RULES.
_ARTIFACT_USE = {
    "AlchemistsToolkit": (
        "0 turns to open BREW or confirm ENERGIZE",
        "BREW must finish warm-up. ENERGIZE costs 6 alchemical energy per level. Neither needs artifact charge.",
    ),
    "ChaliceOfBlood": (
        "PRICK 1 turn on confirmation",
        "PRICK needs no charge. Decline to avoid damage. A confirmed prick can kill the hero.",
    ),
    "CloakOfShadows": (
        "STEALTH 1 turn to start, 0 to stop",
        "Starting requires positive charge and either the equipped cloak or Light Cloak. Stopping an active buff needs no remaining charge.",
    ),
    "DriedRose": (
        "SUMMON 1 turn, DIRECT and opening OUTFIT 0 turns",
        "SUMMON needs a free adjacent passable or avoid tile and drains a full charge. DIRECT requires a ghost outside "
        "stasis. DIRECT and OUTFIT have no charge or equipment requirement.",
    ),
    "EtherealChains": (
        "CAST 1 turn on a successful pull",
        "Select a visited or mapped tile. Charge must cover pull distance. A rooted hero cannot pull themselves "
        "and immovable targets cannot be pulled.",
    ),
    "HolyTome": (
        "CAST 0 turns to open, then spell-specific",
        "Opening needs no charge. Casting requires the equipped tome or a carried tome with Light Reading, no MagicImmune, "
        "enough charge for spell.chargeUse and a successful spell.canCast check.",
    ),
    "HornOfPlenty": (
        "SNACK/EAT 3 turns (1 with Iron Stomach, Energizing, Mystical, Invigorating, Focused or Enlightening Meal), STORE 3 turns",
        "SNACK and EAT need positive charge even when cursed. STORE works at zero charge below the cap "
        "on an equipped uncursed horn and rejects uncooked Blandfruit.",
    ),
    "MasterThievesArmband": (
        "STEAL 0 turns (successful collection offsets pickup delay)",
        "Target an adjacent enemy mob or neutral Mimic. Shopkeepers are invalid. A valid attempt consumes "
        "one charge even without loot.",
    ),
    "SandalsOfNature": (
        "FEED or ROOT 1 turn on success",
        "FEED needs no charge and rejects repeated seed types in the current growth stage or the active type at cap. "
        "ROOT needs the active seed's charge cost and a visible tile within 3 cells.",
    ),
    "SkeletonKey": (
        "INSERT 1 turn on success",
        "Reopening an adjacent self-locked door (HERO_LKD_DR) costs 0 charge. Iron doors cost 1, "
        "locking a door, creating a wall or opening a locked chest costs 2, and crystal locks cost 5.",
    ),
    "TalismanOfForesight": (
        "SCRY 1 turn on a completed scan",
        "SCRY execution needs at least 5 charge. Cancel or self-target skips the scan. Charge spent depends on distance.",
    ),
    "TimekeepersHourglass": (
        "ACTIVATE starts a freeze instantly (2 turns per charge) or applies a stasis buff for 5 turns per charge",
        "Starting needs positive charge. Stasis spends min(2, charge). Reactivating can end a freeze but cannot interrupt stasis.",
    ),
    "UnstableSpellbook": (
        "READ follows the scroll (normally 1 turn), ADD 2 turns on success",
        "Blindness blocks READ. READ spends one charge before the scroll effect. ADD needs no charge. It allows "
        "selecting any identified scroll in the remaining list but only consumes one of the first two entries.",
    ),
}


# Conditions govern menu visibility. Execution (including curse rejection) can still fail.
_EQUIPPED_MAGIC = "equipped, uncursed, no MagicImmune"
_DUELIST = "equipped by a Duelist"
_ACTION_RULES = {
    # The probe sees Bomb's defaults, but DoubleBomb.doPickUp collects two ordinary bombs instead.
    "items.bombs.Bomb$DoubleBomb": {
        action: "Inherited from Bomb, unreachable in the backpack because pickup converts the pair."
        for action in ("DROP", "THROW", "LIGHTTHROW")
    },
    "plants.Plant$Seed": {"PLANT": "at the hero's cell, detach one seed and invoke onThrow, 1 turn"},
    "items.EquipableItem": {"EQUIP": "not equipped", "UNEQUIP": "equipped, cursed removal can fail"},
    "items.armor.Armor": {"DETACH": "Broken Seal attached"},
    "items.armor.ClassArmor": {"ABILITY": "equipped", "TRANSFER": "always offered"},
    "items.weapon.melee.MeleeWeapon": {"ABILITY": _DUELIST},
    "items.wands.Wand": {"ZAP": "positive charge or charge unknown"},
    "items.weapon.melee.MagesStaff": {"IMBUE": "always offered", "ZAP": "imbued wand with charges"},
    "items.quest.Pickaxe": {"DROP": "outside MiningLevel", "THROW": "outside MiningLevel"},
    "items.rings.RingOfForce": {"ABILITY": _DUELIST},
    "items.spells.SummonElemental": {
        "IMBUE": "select identified Liquid Flame, Frost, Recharging or Transmutation, consume one for fire, frost, shock or chaos respectively, cancel consumes nothing, no turn"},
    "items.trinkets.ShardOfOblivion": {
        "IDENTIFY": "select unidentified upgradable equipment, identify only if ready, cancel or not ready leaves it unchanged, no turn"},
    "items.artifacts.AlchemistsToolkit": {"BREW": _EQUIPPED_MAGIC, "ENERGIZE": _EQUIPPED_MAGIC + ", below level cap"},
    "items.artifacts.ChaliceOfBlood": {"PRICK": _EQUIPPED_MAGIC + ", below level cap, not invulnerable to chalice"},
    "items.artifacts.HornOfPlenty": {
        "SNACK": "equipped, no MagicImmune, positive charge",
        "EAT": "equipped, no MagicImmune, positive charge",
        "STORE": _EQUIPPED_MAGIC + ", below level cap"},
    "items.artifacts.UnstableSpellbook": {
        "READ": _EQUIPPED_MAGIC + ", positive charge", "ADD": _EQUIPPED_MAGIC + ", below level cap"},
    "items.artifacts.DriedRose": {
        "SUMMON": "Ghost quest complete, " + _EQUIPPED_MAGIC + ", full charge, ghostID == 0",
        "DIRECT": "Ghost quest complete, ghostID != 0",
        "OUTFIT": "Ghost quest complete, identified, uncursed, outside VaultLevel"},
    "items.artifacts.SandalsOfNature": {
        "FEED": _EQUIPPED_MAGIC, "ROOT": _EQUIPPED_MAGIC + ", active seed effect with sufficient charge"},
    "items.artifacts.EtherealChains": {"CAST": _EQUIPPED_MAGIC + ", positive charge"},
    "items.artifacts.MasterThievesArmband": {"STEAL": _EQUIPPED_MAGIC + ", positive charge"},
    "items.artifacts.TalismanOfForesight": {"SCRY": _EQUIPPED_MAGIC},
    "items.artifacts.SkeletonKey": {"INSERT": _EQUIPPED_MAGIC},
    "items.artifacts.TimekeepersHourglass": {"ACTIVATE": _EQUIPPED_MAGIC + ", positive charge or active buff"},
    "items.artifacts.CloakOfShadows": {"STEALTH": "equipped or Light Cloak, uncursed, no MagicImmune, positive charge or active buff"},
    "items.artifacts.HolyTome": {"CAST": "equipped or Light Reading, uncursed, no MagicImmune"},
}


def action_conditions(class_name: str, classes: dict[str, dict[str, object]]) -> dict[str, str]:
    """Follow the pinned JVM hierarchy, including anonymous and nested classes by binary name."""
    lineage = []
    while class_name in classes:
        if class_name in lineage:
            raise ValueError(f"Cyclic Item hierarchy at {class_name}")
        lineage.append(class_name)
        class_name = str(classes[class_name]["super"])
    conditions: dict[str, str] = {}
    for name in reversed(lineage):
        relative = name.removeprefix(PKG)
        if relative in ("items.weapon.SpiritBow", "items.weapon.missiles.MissileWeapon"):
            # Both remove AC_EQUIP, so the equipped branch is unreachable.
            conditions.pop("EQUIP", None)
            conditions.pop("UNEQUIP", None)
        conditions.update(_ACTION_RULES.get(relative, {}))
    return conditions


# ClassArmor.execute delegates ABILITY to the selected ArmorAbility.
_CLASS_ARMOR_TIMING = {
    "WarriorArmor": "Endure 3 turns.",
    "MageArmor": "Warp Beacon can teleport without spending a turn.",
    "RogueArmor": "Death Mark 0 turns.",
    "HuntressArmor": "Spectral Blades uses attackDelay.",
    "DuelistArmor": "Challenge 0 turns. Elemental Strike uses attackDelay.",
    "ClericArmor": "Trinity Spirit Form takes 1 turn for rings or Chalice and delegates timing to the active artifact otherwise.",
}


# EquipableItem.doUnequip is shared by weapons, armor and rings.
_CURSED_UNEQUIP = (
    "A curse prevents unequipping only without MagicImmune and if (inventory is not lost "
    "or keptThroughLostInventory is true)."
)


# MissileWeapon.castDelay sets the base throw delay, before effects such as Lethal Momentum.
_MISSILE_DELAY = "THROW normally uses delayFactor against another character and 1 turn on empty/self cells."
_MISSILE_WEAR = "A hit spends durability unless unlimited. A miss or an empty/self throw costs no durability."


def build_entry_behavior(
    classes: dict[str, dict[str, object]],
    class_name: str,
    category: str,
    snap_item: dict[str, object],
    variant_spec: dict[str, object] | None = None,
) -> dict[str, object]:
    default_action = snap_item.get("default_action")
    uses_targeting = snap_item.get("uses_targeting")

    if class_name in OUTSIDE_CATALOG_PLAYABLE_17:
        meta = OUTSIDE_CATALOG_PLAYABLE_17[class_name]
        actions = list(meta["actions"])  # type: ignore[arg-type]
        passive_effects = list(meta["passive_effects"])  # type: ignore[arg-type]
        turn_cost = str(meta["turn_cost"])
        environment_effects = list(meta["environment_effects"])  # type: ignore[arg-type]
        failure_or_cancel = str(meta["failure_or_cancel"])
        summary = str(meta["summary"])
    else:
        note = SPECIFIC_ITEM_NOTES.get(class_name, {})
        summary = str(note.get("summary") or CATALOG_ITEM_SUMMARIES.get(class_name) or f"SPD item {class_name.split('.')[-1]}.")
        passive_effects: list[str] = []
        environment_effects: list[str] = []
        failure_or_cancel = "Cancelled target/item selection consumes neither the item nor a turn."
        turn_cost = "1.0 turn"

        if "actions" in note:
            turn_cost = str(note.get("turn_cost", turn_cost))
            actions = list(note["actions"])  # type: ignore[arg-type]
            if "failure_or_cancel" in note:
                failure_or_cancel = str(note["failure_or_cancel"])
        elif category == "melee_weapon":
            actions = ["DROP", "THROW", "EQUIP"]
            passive_effects = ["Grants melee attack damage, accuracy/reach/delay modifiers, and weapon enchantment procs while equipped."]
            failure_or_cancel = _CURSED_UNEQUIP + " Insufficient STR incurs speed/accuracy penalty."
        elif category == "armor":
            actions = ["DROP", "THROW", "EQUIP"]
            passive_effects = ["Provides physical damage reduction and Armor.Glyph procs while equipped."]
            failure_or_cancel = _CURSED_UNEQUIP + (
                " Each point of missing STR divides base speed by 1.2 and evasion by 1.5."
            )
        elif category == "thrown_weapon":
            actions = ["DROP", "THROW"]
            turn_cost = _MISSILE_DELAY
            failure_or_cancel = _MISSILE_WEAR
            if class_name == f"{PKG}items.weapon.missiles.Shuriken":
                turn_cost = "Without ShurikenInstantTracker, THROW is instant. While tracked, " + _MISSILE_DELAY
            elif class_name == f"{PKG}items.weapon.missiles.HeavyBoomerang":
                failure_or_cancel += " A return hit can spend durability again."
            elif class_name == f"{PKG}items.weapon.missiles.ForceCube":
                turn_cost = "THROW normally takes 1 turn on self or an empty pit and uses delayFactor otherwise."
                failure_or_cancel = (
                    "An empty pit bypasses the blast. Otherwise rangedHit checks durability once per blast, "
                    "even on empty ground or if every attack misses."
                )
        elif category == "tipped_dart":
            actions = ["DROP", "THROW", "CLEAN"]
            if class_name == f"{PKG}items.weapon.missiles.darts.HolyDart":
                environment_effects = [
                    "Ally hit (same alignment): deals 0 damage, applies Bless (30 turns), and skips on-hit FX/enchants (HolyDart.java:44,59-62).",
                    "UNDEAD/DEMONIC enemy hit: deals bonus NormalIntRange(10+scalingDepth/3, 20+scalingDepth/3) damage with ShadowParticle and burning SFX (HolyDart.java:64-67).",
                    "Non-undead/non-demonic enemy hit: applies Bless (30 turns) on normal shots; suppressed when processingChargedShot is true, which also skips self-proc when defender == attacker (HolyDart.java:55-57,69-71).",
                ]
            elif class_name == f"{PKG}items.weapon.missiles.darts.HealingDart":
                environment_effects = [
                    "Ally hit (same alignment): deals 0 damage (skipping on-hit enchants), cures debuffs via PotionOfHealing.cure(), and applies Healing (floor(0.5*HT+30), healing 25% of the remaining pool per tick rounded to nearest, minimum 1) (HealingDart.java:41,57-63).",
                    "Enemy hit: normal shot also cures and applies Healing; Crossbow processingChargedShot skips both self (defender == attacker) and enemies (HealingDart.java:52-54).",
                ]
            elif class_name == f"{PKG}items.weapon.missiles.darts.RotDart":
                environment_effects = [
                    "Fixed 5 uses (durabilityPerUse = MAX_DURABILITY/5f); inflicts Corrosion (5t at scalingDepth/3 vs BOSS/MINIBOSS, 10t at scalingDepth vs normal targets; skips allies under Crossbow ChargedShot) (RotDart.java:41-55).",
                ]
            else:
                environment_effects = ["Applies seed-specific status or elemental effect on hit (respecting Crossbow ChargedShot alignment guards) before reverting to Dart."]
            turn_cost = "CLEAN 1 turn on success. " + _MISSILE_DELAY
            failure_or_cancel = "CLEAN or tip exhaustion restores a Dart. Hits can wear the tip, misses do not. "
            if class_name == f"{PKG}items.weapon.missiles.darts.RotDart":
                failure_or_cancel += "Fixed 5 uses."
            else:
                failure_or_cancel += "DURABLE_TIPS, Lotus and Crossbow ChargedShot can extend tip life."
            if class_name == f"{PKG}items.weapon.missiles.darts.IncendiaryDart":
                failure_or_cancel += " A flammable empty/self throw also consumes tip durability."
        elif category == "wand":
            actions = ["DROP", "THROW", "ZAP"]
            passive_effects = ["Recharges passively over turns while carried in inventory."]
            failure_or_cancel = (
                "Wand.tryToZap rejects MagicImmune or charge below chargesPerCast unless WildMagicTracker is active. "
                "Cursed casts use CursedWand. Self-targeting with SHIELD_BATTERY requires positive charge and no "
                "MagicImmune, consuming all charges for a shield in one turn."
            )
        elif category == "ring":
            actions = ["DROP", "THROW", "EQUIP"]
            passive_effects = [summary]
            failure_or_cancel = _CURSED_UNEQUIP + " A cursed ring's solo bonus is min(0, level - 2)."
        elif category == "artifact":
            actions = ["DROP", "THROW", "EQUIP"]
            if default_action:
                actions.append(str(default_action))
            passive_effects = ["Uniquely spawns once per run; upgrades through artifact-specific conditions instead of ScrollOfUpgrade."]
        elif category == "trinket":
            actions = ["DROP", "THROW"]
            passive_effects = [summary]
            turn_cost = "0 turns (passive while carried)"
            failure_or_cancel = "Only one Trinket is obtained per run via TrinketCatalyst."
        elif category in ("potion", "exotic_potion"):
            # Potion.defaultAction() when known differs from the DRINK field read by the probe.
            potion = class_name.rsplit(".", 1)[-1].removeprefix("PotionOf")
            actions = ["DROP", "THROW", "DRINK"]
            turn_cost = "DROP or THROW 1 turn. "
            if potion == "Mastery":
                turn_cost += "DRINK 0 turns on success (operate without spend)."
            else:
                turn_cost += "DRINK 1 turn on success."
            if potion in ("ToxicGas", "LiquidFlame", "ParalyticGas", "Frost",
                          "CorrosiveGas", "SnapFreeze", "ShroudingFog", "StormClouds"):
                default_action = "THROW"
                prompt = "confirm DRINK"
            elif potion in ("Levitation", "Purity", "Cleansing"):
                default_action = "CHOOSE"
                actions.append("CHOOSE")
                turn_cost += " CHOOSE opens the DROP, THROW, DRINK menu from the quickslot (0 turns)."
                prompt = "no confirmation for either action"
            else:
                default_action = "DRINK"
                prompt = "confirm THROW"
            failure_or_cancel = (
                f"Unknown defaults to DRINK without a warning. Known defaults to {default_action}, {prompt}. "
                "Declining a warning or cancelling a throw costs nothing."
            )
            if potion in ("Mastery", "DragonsBreath", "DivineInspiration"):
                failure_or_cancel += " On DRINK selection, known cancellation is free. Unknown consumes first."
                if potion == "DivineInspiration":
                    failure_or_cancel += " Back disabled if unknown. With all tiers boosted, return without spending time."
                else:
                    failure_or_cancel += " If unknown, reselect or confirm abandonment for 1 turn."
            impact = ("Shatters without pressing the cell." if potion == "StormClouds"
                      else "Presses the cell before shattering.")
            environment_effects = [
                impact + " Throws into wells and pits use ordinary item handling. Splash clears Fire "
                "at impact and removes Burning and Ooze from allies there."
            ]
            if not snap_item.get("unique"):
                environment_effects.append(
                    "Frost can shatter a potion in the main backpack outside VaultLevel with inventory access."
                )
        elif category == "brew_elixir":
            # The JVM probe reads Item.defaultAction. Potion and Brew override the method.
            actions = ["DROP", "THROW"]
            if class_name.endswith(("UnstableBrew", "ElixirOfHoneyedHealing")):
                default_action = "CHOOSE"
                actions.extend(["DRINK", "CHOOSE"])
            elif ".brews." in class_name:
                default_action = "THROW"
            else:
                actions.append("DRINK")
            turn_cost = "DROP or THROW 1 turn."
            if "DRINK" in actions:
                turn_cost += " DRINK 1 turn."
            if default_action == "CHOOSE":
                turn_cost += " CHOOSE is the quickslot shortcut to the menu (0 turns)."
            failure_or_cancel = "Cancelling before throwing consumes neither a dose nor a turn."
            impact = ("Shatters without pressing the cell." if class_name.endswith(".AquaBrew")
                      else "Presses the impact cell before shattering.")
            environment_effects = [impact + " Wells and pits use ordinary item throw handling instead."]
        elif category == "seed":
            actions = ["DROP", "THROW"]
            turn_cost = (
                "DROP or PLANT 1 turn. THROW 1 turn unless a character is targeted "
                "and LethalMomentumTracker waives the delay."
            )
            environment_effects = [
                "DROP leaves the stack. PLANT uses one seed on the hero cell. THROW uses one on the "
                "landing cell. Both planting actions wither any existing plant before placing the new one.",
                "The planted cell changes from HIGH_GRASS, FURROWED_GRASS, EMPTY, EMBERS or EMPTY_DECO "
                "to GRASS. The Warden furrows EMPTY, EMPTY_DECO, EMBERS and GRASS tiles in the eight "
                "neighboring cells after planting.",
                "A Lotus in range triggers the new plant immediately on an occupied cell. "
                "Plants wither before activation. A Lotus can preserve a seed on withering, "
                "except Rotberry which always returns its seed.",
            ]
            failure_or_cancel = (
                "Cancelling THROW costs no seed or time. On alchemy tiles, pits, any trap or under "
                "NO_HERBALISM, PLANT and THROW still detach one seed and use ordinary item throw "
                "handling without planting or furrowing."
            )
        elif category in ("scroll", "exotic_scroll"):
            actions = ["DROP", "THROW", "READ"]
            scroll = class_name.rsplit(".", 1)[-1].removeprefix("ScrollOf")
            turn_cost = "DROP or THROW 1 turn. READ 1 turn via readAnimation, which will dispel invisibility."
            if snap_item.get("unique"):
                environment_effects = ["Burning and heap fires skip this unique scroll."]
            else:
                environment_effects = [
                    "Burning can destroy a scroll in the accessible main backpack outside VaultLevel. "
                    "A ScrollHolder protects its contents. A loose heap scroll can also burn."
                ]
            book = "does not block" if scroll in ("RemoveCurse", "AntiMagic") else "also blocks"
            failure_or_cancel = (
                f"MagicImmune or Blindness blocks READ. A cursed UnstableSpellbook recharge {book} it. "
                "Blocked attempts cost no scroll or time."
            )
            if scroll in ("Identify", "Upgrade", "RemoveCurse", "Transmutation", "Enchantment", "Metamorphosis"):
                failure_or_cancel += (
                    " At initial selection, known cancellation is free. Unknown identifies and consumes first, "
                    "then allows reselecting or choosing to confirm abandonment for 1 turn."
                )
            if scroll == "Upgrade":
                failure_or_cancel += " Back in WndUpgrade returns to selection. A known scroll is spent on confirmation."
            elif scroll == "Transmutation":
                failure_or_cancel += (
                    " Excludes the MiningLevel pickaxe, plain Dart, Elixir, Brew, unique artifacts and a single "
                    "known copy targeting itself. A null result attempts to recover the scroll but still costs 1 turn."
                )
            elif scroll == "Enchantment":
                failure_or_cancel += " After item selection the scroll is already consumed. Confirming a late cancel costs 0 turns."
            elif scroll == "Metamorphosis":
                failure_or_cancel += " In the second window the scroll is already consumed. Confirming a late cancel costs 1 turn."
            elif scroll == "SirensSong":
                failure_or_cancel += (
                    " Unknown identifies and consumes first. A null cell costs 0 turns either way. "
                    "An invalid non-null cell is free if known, otherwise it still charms bystanders for 1 turn of reading."
                )
            elif scroll == "MirrorImage":
                failure_or_cancel += " With no space the scroll is still spent for 1 turn."
            elif scroll == "Passage":
                failure_or_cancel += (
                    " The scroll and 1 turn are spent even if travel is blocked by a locked floor, "
                    "MiningLevel, VaultLevel or carrying the Amulet."
                )
            elif scroll == "Teleportation":
                failure_or_cancel += " Failure consumes and identifies the scroll but skips readAnimation (0 turns)."
            elif scroll == "PsionicBlast":
                failure_or_cancel += " A fatal blast consumes the scroll but skips readAnimation."
            elif scroll == "Divination":
                failure_or_cancel += " With no unknown types left, the scroll and turn are still spent."
        elif category == "stone":
            if default_action == "USE":
                actions = ["DROP", "THROW", "USE"]
                environment_effects = ["THROW handles an inventory stone as an ordinary item."]
                failure_or_cancel = (
                    "MagicImmune blocks USE. Cancelling selection before confirmation costs no stone or turn."
                )
            else:
                actions = ["DROP", "THROW"]
                environment_effects = [
                    "After activation, press the cell if unoccupied and dispel invisibility."
                ]
                failure_or_cancel = (
                    "MagicImmune or an empty pit causes an ordinary throw without activation. "
                    "Cancelling aim costs no stone or turn."
                )
        elif category == "food":
            actions = ["DROP", "THROW", "EAT"]
            quick_meal = class_name in {f"{PKG}items.food.Berry", f"{PKG}items.food.SupplyRation"}
            turn_cost = "1.0 turn (0.0 with meal talent)" if quick_meal else "3.0 turns (1.0 with meal talent)"
            failure_or_cancel = "Eating beyond full satiety wastes the excess."
            if class_name == f"{PKG}items.food.Blandfruit" and variant_spec and variant_spec["is_variant"]:
                turn_cost = "EAT 3 turns (1 with meal talent). DROP or THROW 1 turn."
                if variant_spec["default_action"] in ("THROW", "CHOOSE"):
                    failure_or_cancel = (
                        "Only throws outside wells and pits shatter the potion and drop chunks. "
                        "EAT applies the potion to the hero."
                    )
                    if variant_spec["default_action"] == "CHOOSE":
                        failure_or_cancel += " CHOOSE opens the item window at no cost."
        elif category == "bomb":
            actions = ["DROP", "THROW", "LIGHTTHROW"]
            environment_effects = [
                "THROW leaves the bomb unlit. LIGHTTHROW starts a fuse delayed by 2 turns unless it lands in a pit."
            ]
            failure_or_cancel = (
                "Cancel before throwing to spend nothing. A pickup attempt snuffs the fuse before collection. "
                "Fuse.freeze also snuffs it, but a prior freeze in the same ordinary heap skips that call."
            )
            if class_name == f"{PKG}items.bombs.Noisemaker":
                failure_or_cancel = (
                    "Cancel before throwing to spend nothing. Once armed, the bomb cannot be picked up "
                    "or defused by freezing."
                )
        elif category == "spell":
            actions = ["DROP", "THROW", "CAST"]
            failure_or_cancel = "Blocked by MagicImmune; cancelled target/item selection does not consume spell."
            if class_name.endswith(".Alchemize"):
                turn_cost = "No extra CAST time. Trade uses the sale or energize path with cooldown adjustment and pickup delay."
                failure_or_cancel = "MagicImmune, cancellation or an ineligible item prevents a trade without spending a turn or charge."
            elif class_name.endswith(".UnstableSpell"):
                turn_cost = "CAST uses the selected scroll's doRead timing."
                failure_or_cancel = "MagicImmune prevents CAST. A later scroll prompt opens after the spell was already consumed."
            elif class_name.endswith(".TelekineticGrab"):
                turn_cost = "CAST adds 0 turns. Successful pickup delays total at most 1 turn. Empty or non-heap targets cost 1 turn."
                failure_or_cancel = "MagicImmune or cancelling before firing costs nothing. A fired spell is spent even if pickup fails."
            elif class_name.endswith((".PhaseShift", ".WildEnergy")):
                turn_cost = "CAST 1 turn and 1 charge after firing."
                failure_or_cancel = "MagicImmune or cancellation before firing costs nothing."
            elif class_name.endswith((".CurseInfusion", ".MagicalInfusion", ".Recycle")):
                turn_cost = "CAST 1 turn and 1 charge on item selection."
                failure_or_cancel = "MagicImmune, an invalid item or cancelled selection costs nothing."
                if class_name.endswith(".MagicalInfusion"):
                    turn_cost = "CAST 1 turn and 1 charge only on WndUpgrade confirmation."
                    failure_or_cancel += " Cancelling the upgrade reopens selection."
        elif category == "bag":
            actions = ["DROP", "THROW", "OPEN"]
            turn_cost = "Default OPEN 0 turns, DROP or THROW 1 turn"
            failure_or_cancel = (
                "An empty bag opens no quick window. Cancelling a throw costs no turn. "
                "Items of the wrong type are rejected. A full bag accepts only a matching stack."
            )
        elif category == "remains":
            actions = ["DROP", "THROW", "USE"]
            failure_or_cancel = "Consumed immediately on USE."
        else:
            actions = ["DROP", "THROW"]
            if default_action and default_action not in actions:
                actions.append(str(default_action))

    if class_name == f"{PKG}items.trinkets.TrinketCatalyst":
        turn_cost = (
            "DROP or THROW 1 turn. Choosing a trinket in alchemy costs no turn. "
            "After reload, successful pickup costs 1 turn, with no pickup cost if dropped instead."
        )
    elif class_name == f"{PKG}items.EnergyCrystal":
        turn_cost = "PICKUP 1 turn (pickupDelay)."
    elif class_name == f"{PKG}items.LiquidMetal":
        turn_cost = "APPLY 0 turns, including a successful repair. DROP or THROW 1 turn."
        environment_effects = ["THROW presses the cell and shatters. Wells and pits use ordinary item throw handling instead."]
    elif class_name == f"{PKG}items.ArcaneResin":
        turn_cost = "APPLY 1 turn on success. DROP or THROW 1 turn."
    elif class_name == f"{PKG}items.weapon.missiles.darts.Dart":
        turn_cost = "TIP 1 turn on success. " + _MISSILE_DELAY
    elif class_name == f"{PKG}items.BrokenSeal":
        turn_cost = "AFFIX 0 turns. INFO_WINDOW is the quickslot default (0 turns), not a menu action."
    elif class_name == f"{PKG}items.spells.SummonElemental":
        turn_cost = (
            "IMBUE 0 turns. CAST takes 1 turn without consuming a copy to recall an existing InvisAlly elemental, "
            "or 1 turn and 1 copy to summon a new one."
        )
        failure_or_cancel = (
            "MagicImmune blocks CAST only. A blocked CAST or lack of an empty passable neighbor costs nothing. "
            "IMBUE consumes one selected reagent on success and nothing on cancellation."
        )
    elif category == "armor" and "ABILITY" in actions:
        turn_cost = (
            "EQUIP and UNEQUIP 1 turn each, DETACH 0 turns, TRANSFER 1 turn on success. "
            "Replacing equipped armor takes 2 turns. With no skill set, confirming a skill costs 1 turn. "
            "ABILITY follows the selected skill. " + _CLASS_ARMOR_TIMING[class_name.rsplit(".", 1)[-1]]
        )
        failure_or_cancel = (
            "Opening or cancelling skill selection, attempting a chosen skill while unequipped or at low charge, "
            "cancelling TRANSFER or selecting the armor itself costs no turn. "
            + _CURSED_UNEQUIP
        )
    elif category == "artifact":
        turn_cost, failure_or_cancel = _ARTIFACT_USE[class_name.removeprefix(f"{PKG}items.artifacts.")]

    if variant_spec is not None:
        if "actions" in variant_spec:
            actions = list(variant_spec["actions"])  # type: ignore[arg-type]
        if "default_action" in variant_spec:
            default_action = variant_spec["default_action"]
        if "uses_targeting" in variant_spec:
            uses_targeting = variant_spec["uses_targeting"]
        if "turn_cost" in variant_spec:
            turn_cost = str(variant_spec["turn_cost"])
        if "failure_or_cancel" in variant_spec:
            failure_or_cancel = str(variant_spec["failure_or_cancel"])
        if "summary" in variant_spec:
            summary = str(variant_spec["summary"])

    if category == "food" and default_action is not None:
        environment_effects.append(
            "NO_FOOD divides satiety by 3. A cursed Horn of Plenty then multiplies it by 0.67."
        )

    conditions = action_conditions(class_name, classes)
    actions = list(dict.fromkeys([*actions, *conditions]))
    return {
        "default_action": default_action,
        "actions": actions,
        **({"action_conditions": conditions} if conditions else {}),
        "uses_targeting": uses_targeting,
        "passive_effects": passive_effects,
        "turn_cost": turn_cost,
        "environment_effects": environment_effects,
        "failure_or_cancel": failure_or_cancel,
        "summary": summary,
    }


def build_entry_lifecycle(
    class_name: str,
    snap_item: dict[str, object],
    variant_spec: dict[str, object] | None = None,
) -> dict[str, object]:
    if class_name in OUTSIDE_CATALOG_PLAYABLE_17:
        pnotes = str(OUTSIDE_CATALOG_PLAYABLE_17[class_name]["persistence_notes"])
    elif class_name == f"{PKG}items.EnergyCrystal":
        pnotes = "Dungeon.energy persists in the run bundle after pickup."
    elif class_name == f"{PKG}items.Waterskin":
        pnotes = "The Waterskin stores volume, from 0 to 20, in the item bundle."
    elif class_name.startswith(f"{PKG}items.bombs."):
        pnotes = "Bomb saves its fuse and adds the reignited fuse actor on restore if present."
        if class_name == f"{PKG}items.bombs.Noisemaker":
            pnotes += " The alarm also saves left and triggered."
    elif class_name == f"{PKG}items.spells.BeaconOfReturning":
        pnotes = "BeaconTracker saves depth, branch and cell on the hero. Legacy saves can store them on the item."
    elif class_name == f"{PKG}items.spells.ReclaimTrap":
        pnotes = "ReclaimedTrap saves the captured trap class on the hero and persists through revival."
    elif variant_spec is not None:
        pnotes = f"State variant ({variant_spec['variant_key']}) persisted in Item/Hero buff bundle."
    elif class_name == f"{PKG}items.trinkets.TrinketCatalyst":
        pnotes = "The replacement catalyst persists rolled_trinkets until the reward is selected."
    elif class_name.startswith(f"{PKG}items.keys."):
        pnotes = "On pickup Notes stores the key by depth instead of adding an inventory stack."
    elif "persistence_notes" in SPECIFIC_ITEM_NOTES.get(class_name, {}):
        pnotes = str(SPECIFIC_ITEM_NOTES[class_name]["persistence_notes"])
    elif class_name.startswith(f"{PKG}items.bags."):
        pnotes = (
            "Contents persist in the bag bundle. A bag cannot be selected for retention on unblessed "
            "Ankh revival. LostInventory restricts access until recovery."
        )
    elif snap_item.get("unique"):
        pnotes = "Unique item persisted in hero Belongings bundle; survives unblessed Ankh loss if marked kept."
    elif snap_item.get("stackable"):
        pnotes = "Stackable item persisted with quantity in bundle; eligible for bones if bones=true."
    else:
        pnotes = "Standard Item instance persisted with level/curse/ID state in Dungeon bundle."

    return {
        "stackable": snap_item.get("stackable"),
        "unique": snap_item.get("unique"),
        "bones": snap_item.get("bones"),
        "upgradable": snap_item.get("upgradable"),
        "identified_by_default": snap_item.get("identified_by_default"),
        "value": snap_item.get("value"),
        "energy_val": snap_item.get("energy_val"),
        "tier": snap_item.get("tier"),
        "artifact_level_cap": snap_item.get("artifact_level_cap"),
        "food_energy": snap_item.get("food_energy"),
        "persistence_notes": pnotes,
    }
