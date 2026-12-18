/*
 * Shattered Pixel Dungeon 4.0.3, items/armor/Armor.java and items/Stylus.java,
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.world.items;

public static class ArmorGlyphRules
{
    public const string Obfuscation = "glyph_obfuscation";
    public const string Entanglement = "glyph_entanglement";
    public const string Viscosity = "glyph_viscosity";
    public const string AntiMagic = "glyph_anti_magic";
    public const string Repulsion = "glyph_repulsion";
    public const string Potential = "glyph_potential";
    public const string Affection = "glyph_affection";
    public const string Thorns = "glyph_thorns";
    public const string Stone = "glyph_stone";
    public const string Camouflage = "glyph_camouflage";
    public const string Brimstone = "glyph_brimstone";
    public const string Swiftness = "glyph_swiftness";
    public const string Flow = "glyph_flow";
    public const string AntiEntropy = "curse_arm_anti_entropy";
    public const string Corrosion = "curse_arm_corrosion";
    public const string Displacement = "curse_arm_displacement";
    public const string Metabolism = "curse_arm_metabolism";
    public const string Multiplicity = "curse_arm_multiplicity";
    public const string Overgrowth = "curse_arm_overgrowth";
    public const string Stench = "curse_arm_stench";
    public const string Bulk = "curse_arm_bulk";

    // 同品级顺序与 Armor.Glyph 一致，刻笔先抽品级，再排除原刻印。
    private static readonly (string Id, GlyphGrade Grade, string Name)[] Entries =
    [
        (Obfuscation, GlyphGrade.Common, "晦暗"),
        (Swiftness, GlyphGrade.Common, "迅捷"),
        (Viscosity, GlyphGrade.Common, "粘稠"),
        (Potential, GlyphGrade.Common, "电势"),
        (Brimstone, GlyphGrade.Uncommon, "狱火"),
        (Stone, GlyphGrade.Uncommon, "磐岩"),
        (Entanglement, GlyphGrade.Uncommon, "缠绕"),
        (Repulsion, GlyphGrade.Uncommon, "反斥"),
        (Camouflage, GlyphGrade.Uncommon, "迷彩"),
        (Flow, GlyphGrade.Uncommon, "涌流"),
        (Affection, GlyphGrade.Rare, "魅惑"),
        (AntiMagic, GlyphGrade.Rare, "敌法"),
        (Thorns, GlyphGrade.Rare, "荆棘"),
        (AntiEntropy, GlyphGrade.Curse, "反熵"),
        (Corrosion, GlyphGrade.Curse, "腐蚀"),
        (Displacement, GlyphGrade.Curse, "定相"),
        (Metabolism, GlyphGrade.Curse, "代谢"),
        (Multiplicity, GlyphGrade.Curse, "分身"),
        (Stench, GlyphGrade.Curse, "恶臭"),
        (Overgrowth, GlyphGrade.Curse, "丛生"),
        (Bulk, GlyphGrade.Curse, "臃肿")
    ];

    public static bool IsValid(ArmorGlyph glyph) =>
        Entries.Any(e => e.Id == glyph.Id && e.Grade == glyph.Grade);

    public static string Prefix(ArmorGlyph glyph) =>
        Entries.FirstOrDefault(e => e.Id == glyph.Id).Name ?? string.Empty;

    public static ArmorGlyph RollInscription(IRandomStream rng, ArmorGlyph? previous)
    {
        var grade = rng.NextFloat(100f) switch
        {
            < 50f => GlyphGrade.Common,
            < 90f => GlyphGrade.Uncommon,
            _ => GlyphGrade.Rare
        };
        var pool = Entries.Where(e => e.Grade == grade && e.Id != previous?.Id).ToArray();
        return new ArmorGlyph(pool[rng.NextInt(pool.Length)].Id, grade);
    }

    public static bool TriggersCurse(string id, float power, IRandomStream rng)
    {
        var denominator = id switch
        {
            AntiEntropy or Stench => 8,
            Corrosion => 10,
            Metabolism => 6,
            Displacement or Multiplicity or Overgrowth => 20,
            _ => 0
        };
        return denominator != 0 && rng.NextFloat() < (1f / denominator) * power;
    }

    public static bool LostOnUpgrade(ItemInstance armor, IRandomStream rng)
    {
        if (armor.Glyph == null) return false;
        if (armor.Glyph.Grade == GlyphGrade.Curse) return rng.NextInt(3) == 0;
        return armor.Level >= 4 && rng.NextFloat(10f) < Math.Pow(2, armor.Level - 4);
    }

    public static bool Cleanse(ItemInstance item)
    {
        var curseGlyph = item.Glyph?.Grade == GlyphGrade.Curse && item.Definition.Category == ItemCategory.Armor;
        if (!item.Cursed && !curseGlyph) return false;
        if (curseGlyph) item.Glyph = null;
        item.Cursed = false;
        return true;
    }
}
