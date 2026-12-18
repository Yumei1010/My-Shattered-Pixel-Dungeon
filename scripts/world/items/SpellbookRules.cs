/*
 * Shattered Pixel Dungeon 4.0.3, items/artifacts, actors/hero/spells and actors/mobs/npcs,
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.world.items;

public static class SpellbookRules
{
    // Generator.Category.SCROLL 两副牌的合并权重。升级权重为零，嬗变仍参与抽样。
    private static readonly (string Id, int Weight)[] Scrolls =
    [
        (ScrollIdentify, 6), (ScrollRemoveCurse, 4), (ScrollMirrorImage, 3), (ScrollRecharging, 3),
        (ScrollTeleportation, 3), (ScrollLullaby, 2), (ScrollMagicMapping, 2), (ScrollRage, 2),
        (ScrollRetribution, 2), (ScrollTerror, 2), (ScrollTransmutation, 1)
    ];

    private static string Draw(IRandomStream rng, IReadOnlyList<(string Id, int Weight)> pool)
    {
        float roll = rng.NextFloat() * pool.Sum(entry => entry.Weight);
        foreach (var entry in pool)
            if ((roll -= entry.Weight) < 0) return entry.Id;
        return pool[^1].Id;
    }

    public static string Pages(IRandomStream rng, int level = 0)
    {
        if (level is < 0 or > 10) throw new ArgumentOutOfRangeException(nameof(level));
        var remaining = Scrolls.ToList();
        List<string> requests = [];
        while (remaining.Count != 0)
        {
            string id = Draw(rng, remaining);
            remaining.RemoveAll(entry => entry.Id == id);
            if (id != ScrollTransmutation) requests.Add(id);
        }
        return string.Join(',', requests.Skip(level));
    }

    public static bool ValidPages(string? pages, int level)
    {
        if (pages == null || level is < 0 or > 10) return false;
        if (level == 10) return pages.Length == 0;
        var ids = pages.Split(',');
        return ids.Length == 10 - level && ids.Distinct().Count() == ids.Length && ids.All(CanDraw);
    }

    public static bool CanDraw(string id) =>
        id != ScrollTransmutation && Scrolls.Any(entry => entry.Id == id);

    internal static string Roll(IRandomStream rng)
    {
        while (true)
        {
            string id = Draw(rng, Scrolls);
            if (id == ScrollTransmutation) continue;
            if (id is ScrollIdentify or ScrollRemoveCurse or ScrollMagicMapping && rng.NextInt(2) == 0) continue;
            return id;
        }
    }

    public static bool Infused(ItemInstance book, string regularId) =>
        book.DefinitionId == UnstableSpellbook && book.Artifact?.Pages is { } pages &&
        CanDraw(regularId) && !pages.Split(',').Contains(regularId);

    internal static bool TryInfuse(HeroBelongingsState bag, ItemInstance book, int scrollId)
    {
        var scroll = bag.FindInBackpack(scrollId);
        if (scroll == null || !bag.IsTypeIdentified(scroll.DefinitionId)
            || book.Level >= 10 || book.Artifact?.Pages is not { } pages) return false;
        var ids = pages.Split(',').ToList();
        int index = ids.IndexOf(scroll.DefinitionId);
        if (index is not (0 or 1) || !bag.TryConsumeOneFromBackpack(scrollId, out _)) return false;
        ids.RemoveAt(index);
        book.Artifact = book.Artifact with { Pages = string.Join(',', ids) };
        ArtifactRules.Upgrade(book);
        return true;
    }
}
