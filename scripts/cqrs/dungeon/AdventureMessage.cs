using System.Text.Json.Serialization;

namespace MyShatteredPixelDungeon.scripts.cqrs.dungeon;

// 存档只记动作、当时可见的名称与数值，切换语言后在展示层排版。
[JsonConverter(typeof(JsonStringEnumConverter<AdventureAction>))]
public enum AdventureAction
{
    Descend, Return, Search, Discover, PickUp, Gold, Dew, Drink, Journal, Key,
    Hit, Surprise, Miss, Dodge, Wounded, Defeat, LevelUp, Hungry, Starving,
    RatAwake, RatBusy, GooNotice, GooCharge, GooEnraged, GooSlain, GooSlam,
    GooMiss, Throw, ThrowMiss, Shatter, GhostReward, Revive, Ankh, Exit, Resurrected, Starved, Eat, Badge,
    TalentPoint, Inscribe, IntuitionCorrect, IntuitionIncorrect, PotionEffect, HistoryOnly, BuffDeath,
    WandIdentified, WandCurse, Alarm, DistantDeath, CrabBlock, WardBadLocation, ScrollIdentifiedItem, UpgradeRemovedCurse, BeaconSet,
    MaskUsed, UpgradeWeakenedCurse, UpgradeLostHardening, UpgradeLostModifier, LungeNoTarget, DrinkHealthWell, DrinkAwarenessWell,
    SacrificeWorthy, SacrificeUnworthy, SacrificeReward, LockedChest,
    ChainsStronger, CloakStronger, TalismanStronger, KeyStronger, TomeStronger, ArmbandStronger,
    HornStronger, HornMax, HornStored, HornEat, SandalsStronger, SandalsFed, SpellbookInfused,
    ChalicePrick, StoleItem, StealFailed, NothingToSteal, RingIdentified, ShardIdentified,
    ChaliceDeath, RoseMissing, RoseFull, RoseStronger, RoseMax, HourglassMissing, HourglassStronger, HourglassMax
}

// 拒绝施法不产生新快照。保留命令诊断原文，由界面选择当前语言与提示色。
public static class WandRefusal
{
    public const string Self = "你不能瞄准你自己！";
    public const string NoMagic = "你的法杖滋滋作响；你不能在魔法免疫时使用法杖。";
    public const string Empty = "你的法杖滋滋作响；一定是没能量了。";
    public const string WardLimit = "你的法杖无法维持更多的哨卫。";
}

public static class ConsumableRefusal
{
    public const string EmptyWaterskin = "水袋目前是空的。";
}

public static class DoorRefusal
{
    public const string NoKey = "你没有对应的钥匙。";
}

public static class WeaponRefusal
{
    public const string NoTarget = "那里没有任何目标。";
    public const string Range = "那个目标不在范围内。";
    public const string NeedEquip = "你必须装备那把武器才能使用它的武技。";
    public const string LowStrength = "你的力量不足以使用这把武器的武技。";
    public const string NoCharge = "你没有足够的能量来发动那个武技。";
}

public sealed record AdventureMessage(AdventureAction Action, string? Subject = null, int Amount = 0, int Extra = 0);
