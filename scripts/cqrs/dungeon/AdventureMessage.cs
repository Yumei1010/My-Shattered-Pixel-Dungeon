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
    MaskUsed, UpgradeWeakenedCurse, UpgradeLostHardening, UpgradeLostModifier
}

// 拒绝施法不产生新快照。保留命令诊断原文，由界面选择当前语言与提示色。
public static class WandRefusal
{
    public const string Self = "你不能瞄准你自己！";
    public const string NoMagic = "你的法杖滋滋作响；你不能在魔法免疫时使用法杖。";
    public const string Empty = "你的法杖滋滋作响；一定是没能量了。";
    public const string WardLimit = "你的法杖无法维持更多的哨卫。";
}

public sealed record AdventureMessage(AdventureAction Action, string? Subject = null, int Amount = 0, int Extra = 0);
