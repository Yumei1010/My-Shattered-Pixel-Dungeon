namespace MyShatteredPixelDungeon.scripts.world.items;

public enum ItemCategory
{
    Weapon = 0,
    Armor = 1,
    Potion = 2,
    Scroll = 3,
    Food = 4,
    Waterskin = 5,
    Currency = 6,
    Dewdrop = 7,
    MissileWeapon = 8,
    Wand = 9,
    Ring = 10,
    Seed = 11,
    Key = 12,
    Seal = 13,
    Bag = 14,
    Runestone = 15,
    Stylus = 16,
    Crown = 17,
    SpiritBow = 18,
    Bomb = 19,
    Utility = 20,
    Artifact = 21,
    ArtifactMaterial = 22,
    Trinket = 23,
    Catalyst = 24,
    Remains = 25,
    Document = 26,
    Quest = 27, Spell, Brew, Elixir, AlchemyMaterial
}

/// <summary>
/// 稳定的业务物品定义 ID（不依赖 C# 类名或 Godot UID，供规则、快照与存档共用）。
/// </summary>
public static partial class ItemDefinitionId
{
    // Tier 1 初始武器
    public const string WornShortsword = "worn_shortsword";
    public const string MagesStaff = "mages_staff";
    public const string Dagger = "dagger";
    public const string Gloves = "gloves";
    public const string Rapier = "rapier";
    public const string Cudgel = "cudgel";

    // Tier 2 下水道近战武器
    public const string Shortsword = "shortsword";
    public const string HandAxe = "hand_axe";
    public const string Spear = "spear";
    public const string Quarterstaff = "quarterstaff";
    public const string Dirk = "dirk";

    // Tier 3 进阶近战武器
    public const string Sword = "sword";
    public const string Mace = "mace";

    public const string BrokenSeal = "broken_seal";
    public const string PotionBandolier = "potion_bandolier";
    public const string ScrollHolder = "scroll_holder";
    public const string MagicalHolster = "magical_holster";
    public const string VelvetPouch = "velvet_pouch";

    // Tier 1–5 护甲
    public const string ArmorCloth = "armor_cloth";
    public const string ArmorLeather = "armor_leather";
    public const string ArmorMail = "armor_mail";
    public const string ArmorScale = "armor_scale";
    public const string ArmorPlate = "armor_plate";

    // 投掷 / 远程武器
    public const string ThrowingStone = "throwing_stone";
    public const string ThrowingKnife = "throwing_knife";
    public const string ThrowingSpike = "throwing_spike";
    public const string FishingSpear = "fishing_spear";
    public const string ThrowingClub = "throwing_club";
    public const string Dart = "dart";

    // 消耗品、容器与拾取物
    public const string Waterskin = "waterskin";
    public const string Ration = "ration";
    public const string MysteryMeat = "mystery_meat";
    public const string Gold = "gold";
    public const string Dewdrop = "dewdrop";

    // 按层钥匙（铁/金/水晶/磨损钥匙，对应原版 ItemSpriteSheet.MISC_CONSUMABLE+7..10）
    public const string IronKey = "iron_key";
    public const string GoldenKey = "golden_key";
    public const string CrystalKey = "crystal_key";
    public const string WornKey = "worn_key";

    // 12 种原版植物种子（对应 Generator.Category.SEED / ItemSpriteSheet.SEEDS）
    public const string SeedRotberry = "seed_rotberry";
    public const string SeedFirebloom = "seed_firebloom";
    public const string SeedSwiftthistle = "seed_swiftthistle";
    public const string SeedSungrass = "seed_sungrass";
    public const string SeedIcecap = "seed_icecap";
    public const string SeedStormvine = "seed_stormvine";
    public const string SeedSorrowmoss = "seed_sorrowmoss";
    public const string SeedMageroyal = "seed_mageroyal";
    public const string SeedEarthroot = "seed_earthroot";
    public const string SeedStarflower = "seed_starflower";
    public const string SeedFadeleaf = "seed_fadeleaf";
    public const string SeedBlindweed = "seed_blindweed";

    // 12 种完整药剂（对应原版 Generator.Category.POTION.classes 顺序）
    public const string PotionStrength = "potion_strength";
    public const string PotionHealing = "potion_healing";
    public const string PotionMindVision = "potion_mind_vision";
    public const string PotionFrost = "potion_frost";
    public const string PotionLiquidFlame = "potion_liquid_flame";
    public const string PotionToxicGas = "potion_toxic_gas";
    public const string PotionHaste = "potion_haste";
    public const string PotionInvisibility = "potion_invisibility";
    public const string PotionLevitation = "potion_levitation";
    public const string PotionParalyticGas = "potion_paralytic_gas";
    public const string PotionPurity = "potion_purity";
    public const string PotionExperience = "potion_experience";

    // 12 种完整卷轴（对应原版 Generator.Category.SCROLL.classes 顺序）
    public const string ScrollUpgrade = "scroll_upgrade";
    public const string ScrollIdentify = "scroll_identify";
    public const string ScrollRemoveCurse = "scroll_remove_curse";
    public const string ScrollMirrorImage = "scroll_mirror_image";
    public const string ScrollRecharging = "scroll_recharging";
    public const string ScrollTeleportation = "scroll_teleportation";
    public const string ScrollLullaby = "scroll_lullaby";
    public const string ScrollMagicMapping = "scroll_magic_mapping";
    public const string ScrollRage = "scroll_rage";
    public const string ScrollRetribution = "scroll_retribution";
    public const string ScrollTerror = "scroll_terror";
    public const string ScrollTransmutation = "scroll_transmutation";

    // 核心法杖（对应原版 ItemSpriteSheet.WANDS）
    public const string WandMagicMissile = "wand_magic_missile";
    public const string WandFireblast = "wand_fireblast";
    public const string WandLivingEarth = "wand_of_living_earth";
    public const string WandWarding = "wand_of_warding";
    public const string WandRegrowth = "wand_of_regrowth";
    public const string WandCorruption = "wand_of_corruption";
    public const string WandTransfusion = "wand_of_transfusion";
    public const string WandCorrosion = "wand_of_corrosion";
    public const string WandFrost = "wand_frost";
    public const string WandLightning = "wand_lightning";
    public const string WandDisintegration = "wand_disintegration";
    public const string WandBlastWave = "wand_blast_wave";
    public const string WandPrismaticLight = "wand_prismatic_light";

    // 12 种完整戒指（对应原版 Generator.Category.RING.classes 顺序）
    public const string RingAccuracy = "ring_accuracy";
    public const string RingArcana = "ring_arcana";
    public const string RingElements = "ring_elements";
    public const string RingEnergy = "ring_energy";
    public const string RingEvasion = "ring_evasion";
    public const string RingForce = "ring_force";
    public const string RingFuror = "ring_furor";
    public const string RingHaste = "ring_haste";
    public const string RingMight = "ring_might";
    public const string RingSharpshooting = "ring_sharpshooting";
    public const string RingTenacity = "ring_tenacity";
    public const string RingWealth = "ring_wealth";
}
