/*
 * Shattered Pixel Dungeon 4.0.3, items/remains, items/quest, items/journal, items/TengusMask,
 * items/Amulet, journal/Document, sprites/ItemSpriteSheet, 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using System.Collections.Immutable;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.world.items;

public sealed record SubclassChoice(string Holder, string Id, string NameZh, ImmutableArray<string> Talents);

public enum AmuletStage { Unseen, Choosing, Staying, Ascending, Won }

public sealed record GhostHunt(int Depth, int ActorId, int Score = 0, bool Processed = false);

public sealed record QuestProgress
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public GhostHunt? Hunt { get; init; }
    public ulong Pages { get; init; }
    public string? Subclass { get; init; }
    public AmuletStage Amulet { get; init; }
    public float WeaponCharge { get; init; } = 2;
    public int WeaponCap(int level) => Math.Min(6, (level - 1) / 3) + (Subclass == "champion" ? 4 : 2);

    public int DustPower { get; init; }
    public int DustPenalty { get; init; }
    public bool WandDelivered { get; init; }
    public int? SmithFavor { get; init; }
    public int? VaultScore { get; init; }
    public bool MirrorUsed { get; init; }

    public bool Valid(string holder, int level) =>
        (holder == "duelist" ? WeaponCharge >= 0 && WeaponCharge <= WeaponCap(level) : WeaponCharge == 2) &&
        (Hunt == null || Hunt.Depth is >= 2 and <= 4 && Hunt.ActorId > 0 && Hunt.Score % 50 == 0
            && Hunt.Score <= (Hunt.Processed ? 1000 : 0)) &&
        Pages < (1UL << 53) && Enum.IsDefined(Amulet) && DustPower is >= 0 and <= 48 &&
        DustPenalty >= 0 && DustPenalty % 100 == 0 &&
        (SmithFavor == null || SmithFavor is >= 0 and <= 3000 && SmithFavor % 50 == 0) &&
        (VaultScore == null || VaultScore is >= 50 and <= 3000 or 4000 && VaultScore % 50 == 0) &&
        (Subclass == null || Choices.Any(c => c.Holder == holder && c.Id == Subclass));

    public static readonly ImmutableArray<SubclassChoice> Choices =
    [
        new("warrior", "berserker", "狂战士", ["endless_rage","deathless_fury","enraged_catalyst"]),
        new("warrior", "gladiator", "角斗士", ["cleave","lethal_defense","enhanced_combo"]),
        new("mage", "battlemage", "战斗法师", ["empowered_strike","mystical_charge","excess_charge"]),
        new("mage", "warlock", "咒术师", ["soul_eater","soul_siphon","necromancers_minions"]),
        new("rogue", "assassin", "刺客", ["enhanced_lethality","assassins_reach","bounty_hunter"]),
        new("rogue", "freerunner", "疾行者", ["evasive_armor","projectile_momentum","speedy_stealth"]),
        new("huntress", "sniper", "狙击手", ["farsight","shared_enchantment","shared_upgrades"]),
        new("huntress", "warden", "守望者", ["durable_tips","barkskin","shielding_dew"]),
        new("duelist", "champion", "武器大师", ["varied_charge","twin_upgrades","combined_lethality"]),
        new("duelist", "monk", "武道宗师", ["unencumbered_spirit","monastic_vigor","combined_energy"]),
        new("cleric", "priest", "祭司", ["holy_lance","hallowed_ground","mnemonic_prayer"]),
        new("cleric", "paladin", "圣骑士", ["lay_on_hands","aura_of_protection","wall_of_light"]),
    ];
}

public static class JournalPages
{
    // 位号随存档固定。指南前七页随整书获得，散页编号从 Searching 开始。
    private static readonly Dictionary<string, (int Offset, string[] Names)> Books = new()
    {
        [Guidebook] = (0, ["Intro","Examining","Surprise_Attacks","Identifying","Food","Alchemy","Dieing"]),
        [GuidePage] = (7, ["Searching","Strength","Upgrades","Looting","Levelling","Positioning","Magic"]),
        [AlchemyPage] = (14, ["Potions","Stones","Energy_Food","Exotic_Potions","Exotic_Scrolls","Bombs","Weapons","Brews_Elixirs","Spells"]),
        [RegionLorePageSewers] = (23, ["new_position","dangerous","crabs","guild","lost","not_worth"]),
        [RegionLorePagePrison] = (29, ["journal","recruits","mines","rotberry","no_support","letter"]),
        [RegionLorePageCaves] = (35, ["expedition","gold","troll","city","alive","report"]),
        [RegionLorePageCity] = (41, ["old_king","resistance","failure","more_powerful","new_power","seen_it"]),
        [RegionLorePageHalls] = (47, ["Rejection","amulet","ritual","new_king","thing","attrition"])
    };

    public static bool Valid(string id, int page) => page == 0 ||
        page > 0 && id != Guidebook && Books.TryGetValue(id, out var book) && page < book.Names.Length;

    public static ulong Unlock(string id, int page) => id == Guidebook ? 127UL : 1UL << (Books[id].Offset + page);
    public static IEnumerable<(string Key, string Title)> Unlocked(ulong pages)
    {
        foreach (var (id, (offset, names)) in Books)
        {
            string book = id switch
            {
                Guidebook or GuidePage => "adventurers_guide",
                AlchemyPage => "alchemy_guide",
                RegionLorePageSewers => "sewers_guard",
                RegionLorePagePrison => "prison_warden",
                RegionLorePageCaves => "caves_explorer",
                RegionLorePageCity => "city_warlock",
                RegionLorePageHalls => "halls_king",
                _ => throw new InvalidOperationException($"Unknown journal: {id}.")
            };
            for (int i = 0; i < names.Length; i++)
                if ((pages & (1UL << (offset + i))) != 0)
                    yield return ($"journal.document.{book}.{names[i].ToLowerInvariant()}", ItemCatalog.Get(id).NameZh);
        }
    }
}
