/*
 * Shattered Pixel Dungeon 4.0.3, Dungeon, levels/{RegularLevel,HallsLevel}, rooms, features/HighGrass and Bones.
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.world.items;

public static class RegionalLoot
{
    private static readonly string[] Lore =
        [RegionLorePageSewers, RegionLorePagePrison, RegionLorePageCaves, RegionLorePageCity, RegionLorePageHalls];

    private static bool Regular(int depth) => depth is >= 1 and <= 24 && depth % 5 != 0;

    private static int[] Missing(ulong pages, string id, int count) =>
        Enumerable.Range(0, count).Where(i => (pages & JournalPages.Unlock(id, i)) == 0).ToArray();

    public static LootDrop? Entrance(int depth, ulong pages, bool intro) => depth switch
    {
        1 when intro || (pages & 1) == 0 => new(Guidebook),
        2 when (pages & JournalPages.Unlock(GuidePage, 0)) == 0 => new(GuidePage),
        _ => null
    };

    public static LootDrop? Guide(int depth, ulong pages, IRandomStream rng)
    {
        if (!Regular(depth)) return null;
        int next = Missing(pages, GuidePage, 7).FirstOrDefault(i => i > 0);
        return next != 0 && rng.NextFloat() < .25f * (depth - 1) ? new(GuidePage, Page: next) : null;
    }

    public static LootDrop? History(int depth, ulong pages, bool alreadySpawned)
    {
        const ulong completeGuide = (1UL << 14) - 1;
        if (!Regular(depth) || alreadySpawned || (pages & completeGuide) != completeGuide) return null;
        int region = depth / 5;
        var missing = Missing(pages, Lore[region], 6);
        int target = 5 * region + 1 + (7 - missing.Length) / 2;
        return missing.Length > 0 && depth >= target ? new(Lore[region], Page: missing[0]) : null;
    }

    // 下水道实验室只出现于第三、四层。前四张已收齐后留待监狱再投放。
    internal static int? SewerLaboratoryPage(int depth, ulong pages) => depth is 3 or 4
        ? Laboratory(depth, pages).Where(drop => drop.Id == AlchemyPage).Select(drop => (int?)drop.Page).SingleOrDefault()
        : null;

    public static IEnumerable<LootDrop> Laboratory(int depth, ulong pages)
    {
        if (!Regular(depth)) yield break;
        yield return new(EnergyCrystal, 5);
        var missing = Missing(pages, AlchemyPage, 9);
        int target = missing.Length <= 5 ? 2 : 1;
        foreach (int page in missing.Take(2 + depth / 5 - target)) yield return new(AlchemyPage, Page: page);
    }

    public static LootDrop? Enchantment(int depth, bool spawned, IRandomStream rng)
    {
        if (spawned || depth is < 6 or > 14 || depth == 10) return null;
        return rng.NextInt((depth < 10 ? 14 : 15) - depth) == 0 ? new(StoneOfEnchantment) : null;
    }

    public static LootDrop? Torches(int depth, bool darkness, bool large)
    {
        if (!Regular(depth)) return null;
        int count = (depth >= 21 ? 2 : 0) + (darkness ? large ? 2 : 1 : 0);
        return count == 0 ? null : new(Torch, count);
    }

    public static LootDrop? Petals(int depth, HeroBelongingsState bag, bool ghostCompleted, int dropped)
    {
        var rose = bag.Artifact(DriedRose) ?? bag.FindFirstInBackpackByDefinition(DriedRose);
        if (!Regular(depth) || !ghostCompleted || rose is not { Identified: true, Cursed: false }) return null;
        dropped = Math.Max(rose.Level, dropped);
        int count = Math.Min(11 - dropped, (depth / 2 - dropped + 2) / 3);
        return count > 0 ? new(RosePetal, count) : null;
    }

    public static LootDrop? Grass(int depth, int bounty, int dropped, IRandomStream rng)
    {
        if (bounty is not (1 or 2) || dropped < 0 || dropped >= 2 + 2 * bounty) return null;
        int target = dropped + (dropped >= 5 ? 3 : 2);
        return rng.NextInt(depth > target ? 10 : depth == target ? 30 : 90) == 0 ? new(Berry) : null;
    }

    public static LootDrop? Cache(int depth, int rank, int dropped, bool nonSecretSpecial) =>
        Regular(depth) && nonSecretSpecial && rank is 1 or 2 && dropped >= 0 && dropped < 1 + rank &&
        depth >= 2 + 2 * dropped ? new(SupplyRation) : null;

    public static LootDrop? Remains(string holder, bool daily, int depth, int bonesDepth) =>
        daily || depth != bonesDepth || depth < 1 ? null : holder switch
        {
            "warrior" => new(SealShard), "mage" => new(BrokenStaff), "rogue" => new(CloakScrap),
            "huntress" => new(BowFragment), "duelist" => new(BrokenHilt), "cleric" => new(TornPage),
            _ => null
        };
}
