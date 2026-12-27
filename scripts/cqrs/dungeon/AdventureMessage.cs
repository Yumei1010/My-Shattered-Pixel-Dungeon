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
    TalentPoint, Inscribe, IntuitionCorrect, IntuitionIncorrect, PotionEffect, HistoryOnly, BuffDeath
}

public sealed record AdventureMessage(AdventureAction Action, string? Subject = null, int Amount = 0, int Extra = 0);
