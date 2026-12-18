/*
 * Shattered Pixel Dungeon 4.0.3, items/weapon, actors/Char.java,
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.mechanics;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.world.items;

// 投掷魔晶使用物品自身耐久。易爆的热量由整堆共享，拆出的一枚不复制积热。
public sealed record WeaponModifier(string Id, float Durability = 100, float Visual = 100);

public static class WeaponModifierRules
{
    public const string Blazing = "ench_blazing";
    public const string Chilling = "ench_chilling";
    public const string Kinetic = "ench_kinetic";
    public const string Shocking = "ench_shocking";
    public const string Venomous = "ench_venomous";
    public const string Blocking = "ench_blocking";
    public const string Blooming = "ench_blooming";
    public const string Eldritch = "ench_eldritch";
    public const string Elastic = "ench_elastic";
    public const string Lucky = "ench_lucky";
    public const string Projecting = "ench_projecting";
    public const string Unstable = "ench_unstable";
    public const string Vorpal = "ench_vorpal";
    public const string Corrupting = "ench_corrupting";
    public const string Crystal = "ench_crystal";
    public const string Grim = "ench_grim";
    public const string Vampiric = "ench_vampiric";
    public const string Annoying = "curse_wep_annoying";
    public const string Displacing = "curse_wep_displacing";
    public const string Dazzling = "curse_wep_dazzling";
    public const string Explosive = "curse_wep_explosive";
    public const string Friendly = "curse_wep_friendly";
    public const string Polarized = "curse_wep_polarized";
    public const string Pressurized = "curse_wep_pressurized";
    public const string Sacrificial = "curse_wep_sacrificial";
    public const string Wayward = "curse_wep_wayward";
    public const string Wondrous = "curse_wep_wondrous";

    private static readonly (string Id, GlyphGrade Grade, string Prefix)[] Entries =
    [
        (Blazing, GlyphGrade.Common, "烈焰"),
        (Chilling, GlyphGrade.Common, "寒霜"),
        (Kinetic, GlyphGrade.Common, "恒动"),
        (Shocking, GlyphGrade.Common, "电击"),
        (Venomous, GlyphGrade.Common, "猛毒"),
        (Blocking, GlyphGrade.Uncommon, "招架"),
        (Blooming, GlyphGrade.Uncommon, "繁茂"),
        (Eldritch, GlyphGrade.Uncommon, "异质"),
        (Elastic, GlyphGrade.Uncommon, "弹性"),
        (Lucky, GlyphGrade.Uncommon, "幸运"),
        (Projecting, GlyphGrade.Uncommon, "索敌"),
        (Unstable, GlyphGrade.Uncommon, "紊乱"),
        (Vorpal, GlyphGrade.Uncommon, "锋锐"),
        (Corrupting, GlyphGrade.Rare, "腐化"),
        (Crystal, GlyphGrade.Rare, "魔晶"),
        (Grim, GlyphGrade.Rare, "死神"),
        (Vampiric, GlyphGrade.Rare, "血饮"),
        (Annoying, GlyphGrade.Curse, "喧闹"),
        (Displacing, GlyphGrade.Curse, "转移"),
        (Dazzling, GlyphGrade.Curse, "炫目"),
        (Explosive, GlyphGrade.Curse, "易爆"),
        (Friendly, GlyphGrade.Curse, "友善"),
        (Polarized, GlyphGrade.Curse, "极化"),
        (Pressurized, GlyphGrade.Curse, "激流"),
        (Sacrificial, GlyphGrade.Curse, "血祭"),
        (Wayward, GlyphGrade.Curse, "妄为"),
        (Wondrous, GlyphGrade.Curse, "奇迹"),
    ];

    private static readonly string[] UnstablePool =
    [
        Blazing, Blocking, Blooming, Chilling, Corrupting, Crystal, Elastic, Eldritch,
        Grim, Kinetic, Lucky, Shocking, Vampiric, Venomous, Vorpal
    ];

    public static string RollUnstable(IRandomStream rng) => UnstablePool[rng.NextInt(UnstablePool.Length)];
    public static bool IsCurse(WeaponModifier? mod) => mod != null && Entries.Any(e => e.Id == mod.Id && e.Grade == GlyphGrade.Curse);
    public static string Prefix(WeaponModifier mod) => Entries.First(e => e.Id == mod.Id).Prefix;
    public static int ProjectingRange(ItemInstance? source, HeroBelongingsState bag) =>
        source?.Modifier?.Id == Projecting
            ? (int)MathF.Floor(4 * WandAndRingRules.ComputeArcanaPowerMultiplier(bag) + 0.5f) : 0;

    // 瞄准预览和实射使用同一穿墙条件，预览只传入可见目标。
    public static BallisticaFlags ProjectileFlags(int range, int distance, bool occupied, TerrainFlags terrain) =>
        range > 0 && distance <= range && (occupied || (terrain & (TerrainFlags.Passable | TerrainFlags.Avoid)) != 0)
            ? BallisticaFlags.StopTarget : BallisticaFlags.Projectile;

    public static bool CanEnchant(ItemDefinition def) =>
        def.Category == ItemCategory.SpiritBow ||
        def.Upgradable && def.Category is ItemCategory.Weapon or ItemCategory.MissileWeapon;

    public static bool Valid(ItemDefinition def, WeaponModifier? mod)
    {
        if (mod == null) return true;
        if (!CanEnchant(def) || !Entries.Any(e => e.Id == mod.Id)) return false;
        return mod.Id switch
        {
            Crystal when def.Category is ItemCategory.Weapon or ItemCategory.SpiritBow => mod.Durability is > 0 and <= 100
                && mod.Visual is > 0 && mod.Visual <= mod.Durability && mod.Durability - mod.Visual <= 10.001f,
            Explosive => mod.Visual == 100 && mod.Durability <= 100 && float.IsFinite(mod.Durability)
                && mod.Durability == MathF.Truncate(mod.Durability),
            _ => mod.Visual == 100 && mod.Durability == 100
        };
    }

    public static WeaponModifier Roll(IRandomStream rng, WeaponModifier? previous, bool curse = false)
    {
        var grade = curse ? GlyphGrade.Curse : rng.NextFloat(100f) switch
        {
            < 50 => GlyphGrade.Common,
            < 90 => GlyphGrade.Uncommon,
            _ => GlyphGrade.Rare
        };
        var pool = Entries.Where(e => e.Grade == grade && e.Id != previous?.Id).ToArray();
        return new(pool[rng.NextInt(pool.Length)].Id);
    }

    public static void BeforeUpgrade(ItemInstance item, IRandomStream rng)
    {
        if (item.Modifier == null) return;
        if (IsCurse(item.Modifier) ? rng.NextInt(3) == 0
            : item.Level >= 4 && rng.NextFloat(10) < Math.Pow(2, item.Level - 4))
            item.Modifier = null;
        else if (item.Modifier.Id == Crystal)
            item.Modifier = new(Crystal);
    }

    public static void RepairCrystals(HeroBelongingsState bag)
    {
        foreach (var item in bag.EnumerateAllOwned())
        {
            if (item.Modifier is not { Id: Crystal } mod) continue;
            if (item.Definition.Category == ItemCategory.MissileWeapon)
                item.Durability = Math.Min(100, item.Durability + 0.1f);
            else if (mod.Durability < 100)
            {
                float next = Math.Min(100, mod.Durability + 0.2f);
                item.Modifier = new(Crystal, next, next == 100 ? 100 : Math.Max(mod.Visual, next - 10));
            }
        }
    }
}
