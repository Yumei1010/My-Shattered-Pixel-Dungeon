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
    MissileWeapon = 8
}

/// <summary>
/// 稳定的业务物品定义 ID（不依赖 C# 类名或 Godot UID，供规则、快照与存档共用）。
/// </summary>
public static class ItemDefinitionId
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
    public const string PotionHealing = "potion_healing";
    public const string PotionStrength = "potion_strength";
    public const string ScrollUpgrade = "scroll_upgrade";
    public const string ScrollIdentify = "scroll_identify";
    public const string Ration = "ration";
    public const string Gold = "gold";
    public const string Dewdrop = "dewdrop";
}
