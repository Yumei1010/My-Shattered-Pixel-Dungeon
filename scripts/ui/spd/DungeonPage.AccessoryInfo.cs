// SPD 4.0.3 (0fbf411d), Ring.info、Artifact.desc、Trinket.statsDesc。GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using System.Globalization;
using System.Numerics;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.plants;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private static string AccessoryMarkup(HeroSnapshot hero, ItemSnapshot item) => item.Category switch
    {
        ItemCategory.Ring => RingMarkup(hero, item),
        ItemCategory.Artifact => ArtifactMarkup(hero, item),
        ItemCategory.Trinket => TrinketMarkup(hero, item),
        _ => throw new ArgumentException("Not an accessory.", nameof(item))
    };

    private static string AccessoryNumber(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    // 戒指种类与等级分别鉴定。已知种类但等级未知时只展示普通 +0 戒指的示例值。
    private static int RingBonus(int level, bool cursed) => cursed ? Math.Min(0, level - 2) : level + 1;

    private static string RingPercent(string id, int bonus)
    {
        float multiplier = WandAndRingRules.Multiplier(id, bonus);
        return AccessoryNumber(100 * (id is RingElements or RingTenacity ? 1 - multiplier : multiplier - 1));
    }

    private static (int Min, int Max, int Boost) ForceStats(int strength, int bonus, bool preview = false)
    {
        static int Round(float value) => (int)MathF.Floor(value + .5f);
        float tier = Math.Max(1, (strength - 8) / 2f);
        if (tier > 6) tier = 6 + (tier - 6) / 2;
        int boost = Round(3 + tier + (preview ? bonus - 1 : bonus) * (4 + 2 * tier) / 8);
        if (bonus <= 0) tier = 1;
        return (Math.Max(0, Round(tier + bonus)), Math.Max(0, Round((5 + bonus) * (tier + 1))), boost);
    }

    private static string[] RingUpgradeStats(HeroSnapshot hero, ItemSnapshot item, int level)
    {
        int bonus = RingBonus(level, item.Cursed);
        if (item.DefinitionId == RingForce)
        {
            var (min, max, boost) = ForceStats(hero.EffectiveStrength, bonus, preview: true);
            string armed = UpgradeRange(bonus, Math.Abs(bonus)) + "/" + UpgradeRange(bonus, Math.Abs(3 * bonus));
            return hero.HeroClassId == "duelist"
                ? [UpgradeRange(min, max), armed, UpgradeRange(min + boost, max + boost)]
                : [UpgradeRange(min, max), armed];
        }
        string percent = RingPercent(item.DefinitionId, bonus) + "%";
        return item.DefinitionId is RingMight or RingSharpshooting ? [bonus.ToString(), percent] : [percent];
    }

    private static string RingMarkup(HeroSnapshot hero, ItemSnapshot item)
    {
        const string ring = "items.rings.ring.";
        string key = MenuLibrary.CatalogItemKey(item.DefinitionId) + ".";
        string info = T(item.TypeIdentified ? key + "desc" : ring + "unknown_desc");
        bool worn = hero.EquippedRing1?.ItemId == item.ItemId || hero.EquippedRing2?.ItemId == item.ItemId;
        if (item.Cursed) info += "\n\n" + T(ring + (worn ? "cursed_worn" : "curse_known"));
        else if (!item.Identified && item.CursedKnown) info += "\n\n" + T(ring + "not_cursed");

        string Stats(string suffix, int bonus)
        {
            string template = T(key + suffix);
            if (item.DefinitionId == RingForce)
            {
                var (min, max, _) = ForceStats(hero.EffectiveStrength, bonus);
                return HeroEffectText.Format(template, min, max, bonus, Math.Abs(bonus), bonus, Math.Abs(3 * bonus));
            }
            string percent = RingPercent(item.DefinitionId, bonus);
            return item.DefinitionId is RingMight or RingSharpshooting
                ? HeroEffectText.Format(template, bonus.ToString(), percent)
                : HeroEffectText.Format(template, percent);
        }

        int solo = item.Identified ? RingBonus(item.Level, item.Cursed) : 1;
        int total = solo;
        var other = hero.EquippedRing1?.ItemId == item.ItemId ? hero.EquippedRing2 : hero.EquippedRing1;
        if (worn && item.Identified && other is { Identified: true } && other.DefinitionId == item.DefinitionId)
            total += RingBonus(other.Level, other.Cursed);
        if (item.TypeIdentified)
        {
            info += "\n\n" + Stats(item.Identified ? "stats" : "typical_stats", solo);
            if (total != solo) info += "\n\n" + Stats("combined_stats", total);
        }
        if (item.DefinitionId == RingForce && hero.HeroClassId == "duelist" && (item.Identified || worn))
        {
            var (min, max, boost) = ForceStats(hero.EffectiveStrength, item.Identified ? total : 0);
            info += "\n\n" + HeroEffectText.Format(T(key + (item.Identified ? "ability_desc" : "typical_ability_desc")),
                min + boost, max + boost);
        }
        return info;
    }

    private static string ArtifactTitle(ItemSnapshot item, bool includeLevel)
    {
        string suffix = item.DefinitionId == SandalsOfNature && item.Level > 0 ? ".name_" + item.Level : ".name";
        string title = T(MenuLibrary.CatalogItemKey(item.DefinitionId) + suffix);
        int level = ArtifactRules.DisplayLevel(item.DefinitionId, item.Level);
        return includeLevel && item.Identified && level > 0 ? $"{title} +{level}" : title;
    }

    private static string ArtifactMarkup(HeroSnapshot hero, ItemSnapshot item)
    {
        string id = item.DefinitionId;
        string key = MenuLibrary.CatalogItemKey(id) + ".";
        bool worn = IsWornArtifact(hero, item);
        bool roseLocked = id == DriedRose && !hero.GhostQuestCompleted;
        string info = T(key + (id == SandalsOfNature ? $"desc_{item.Level + 1}" : roseLocked ? "desc_no_quest" : "desc"));
        if (worn && !roseLocked)
        {
            bool growing = item.Level < ArtifactRules.LevelCap(id);
            string? suffix = id switch
            {
                CloakOfShadows or HolyTome => null,
                _ when item.Cursed => "cursed",
                AlchemistsToolkit => item.Artifact is { Timer: > 0 } ? "warming" : "hint",
                ChaliceOfBlood => item.Level == 0 ? "1" : growing ? "2" : "3",
                DriedRose or HornOfPlenty or TimekeepersHourglass when growing => "hint",
                SandalsOfNature => "hint",
                EtherealChains => "equipped",
                MasterThievesArmband or SkeletonKey or TalismanOfForesight => "worn",
                _ => null
            };
            if (suffix != null) info += "\n\n" + T(key + "desc_" + suffix);
            if (id == UnstableSpellbook && growing && item.Artifact?.Pages is { Length: > 0 } pages)
            {
                info += "\n\n" + T(key + "desc_index");
                foreach (string page in pages.Split(',', StringSplitOptions.RemoveEmptyEntries).Take(2))
                    info += "\n_" + T(MenuLibrary.CatalogItemKey(page) + ".name") + "_";
            }
        }
        if (id == UnstableSpellbook && item.Level > 0) info += "\n\n" + T(key + "desc_empowered");
        if (id == SandalsOfNature && item.Artifact is { } state)
        {
            if (state.Seed is { } seed && PlantCatalog.TryFromSeedDefinitionId(seed, out var plant))
                info += "\n\n" + HeroEffectText.Format(T(key + "desc_ability"),
                    TitleCase(T($"plants.{PlantCatalog.ToKindId(plant)}$seed.name")), ArtifactRules.RootCost(seed).ToString());
            if (state.FedSeeds != 0)
                info += "\n\n" + HeroEffectText.Format(T(key + "desc_seeds"), BitOperations.PopCount((uint)state.FedSeeds));
        }
        if (id == DriedRose && !roseLocked && (item.GhostWeapon != null || item.GhostArmor != null))
        {
            info += "\n";
            if (item.GhostWeapon != null) info += "\n" + HeroEffectText.Format(T(key + "desc_weapon"), TitleCase(AdventureText.Item(item.GhostWeapon)));
            if (item.GhostArmor != null) info += "\n" + HeroEffectText.Format(T(key + "desc_armor"), TitleCase(AdventureText.Item(item.GhostArmor)));
            info += "\n" + HeroEffectText.Format(T(key + "desc_strength"), GhostEquipmentRules.Strength(item.Level));
        }
        if (!worn && item.CursedKnown && (item.Cursed || !item.Identified))
            info += "\n\n" + T("items.artifacts.artifact." + (item.Cursed ? "curse_known" : "not_cursed"));
        return info;
    }

    private static string TrinketMarkup(HeroSnapshot hero, ItemSnapshot item)
    {
        string key = MenuLibrary.CatalogItemKey(item.DefinitionId) + ".";
        int level = item.Level;
        int rank = level + 1;
        string suffix = item.DefinitionId == CrackedSpyglass && level >= 2 ? "stats_desc_upgraded" : "stats_desc";
        string template = T(key + suffix);
        string Stats(params float[] numbers) => HeroEffectText.Format(template, Array.ConvertAll(numbers, AccessoryNumber));
        string stats = item.DefinitionId switch
        {
            ChaoticCenser => Stats(300 / rank),
            CrackedSpyglass => Stats(37.5f * rank - (level >= 2 ? 100 : 0)),
            DimensionalSundial => Stats((int)(100 * (1 - TrinketRules.SpawnFactor(rank, 12))), 25 * rank),
            ExoticCrystals => Stats(20 * rank, 100 * level / 3f),
            EyeOfNewt => Stats(12.5f * rank, 2 + level),
            FerretTuft => Stats(12.5f * rank),
            MimicTooth => Stats(1.5f + level * .5f, 12.5f * rank),
            MossyClump => Stats(25 * rank),
            ParchmentScrap => Stats(TrinketRules.EnchantFactor(rank), TrinketRules.CurseFactor(rank)),
            PetrifiedSeed => Stats(100 * TrinketRules.StoneChance(rank), 25 * level / 3f),
            RatSkull => Stats(2 + level),
            SaltCube => Stats(25 * rank, 100 * (1 - TrinketRules.RegenFactor(rank))),
            ShardOfOblivion => Stats(rank),
            ThirteenLeafClover => Stats(15 * rank, 10 * rank),
            TrapMechanism => Stats(25 * rank, 10 * rank),
            VialOfBlood => Stats(12.5f * rank, TrinketRules.HealCap(rank, hero.MaxHp)),
            WondrousResin => Stats(25 * rank, 12.5f * rank),
            _ => throw new ArgumentException("Unknown trinket.", nameof(item))
        };
        return T(key + "desc") + "\n\n" + stats;
    }
}
