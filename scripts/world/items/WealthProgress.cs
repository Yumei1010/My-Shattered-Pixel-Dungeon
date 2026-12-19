/*
 * Shattered Pixel Dungeon 4.0.3, items/rings/RingOfWealth.java and actors/mobs/Mob.java,
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.world.items;

// 两个计数都属于持有者。换戒、驱魔、暂时卸下只暂停计数。
public sealed record WealthProgress(int Tries, int UntilEquipment)
{
    public static WealthProgress? Advance(WealthProgress? prior, HeroBelongingsState bag, int depth, int tries,
        IRandomStream rng, Func<int> allocate, Action<ItemInstance> drop, IEnumerable<string>? floorArtifacts = null)
    {
        int bonus = WandAndRingRules.ComputeCombinedRingBonus(bag, RingWealth);
        if (bonus <= 0) return prior;
        int remaining = (prior?.Tries ?? rng.NormalIntRange(0, 20)) - tries;
        int equipment = prior?.UntilEquipment ?? rng.NormalIntRange(5, 10);
        HashSet<string>? allocated = null;
        while (remaining <= 0)
        {
            if (equipment == 0)
            {
                allocated ??= bag.ArtifactIds.Keys.Concat(floorArtifacts ?? []).ToHashSet(StringComparer.Ordinal);
                drop(Equipment(allocate(), depth, EquipmentBonus(bag) - 1, rng, allocated));
                equipment = rng.NormalIntRange(5, 10);
            }
            else
            {
                var (id, count) = Consumable(depth, bonus - 1, rng);
                drop(ItemInstance.Create(allocate(), id, count, 0, !ItemCatalog.Get(id).UsesAppearanceTable ||
                    bag.IsTypeIdentified(id), false));
                equipment--;
            }
            remaining += rng.NormalIntRange(0, 20);
        }
        return new(remaining, equipment);
    }

    public static int EquipmentBonus(HeroBelongingsState bag)
    {
        int Bonus(ItemInstance? item) => item?.DefinitionId == RingWealth ? WandAndRingRules.ComputeRingSoloBonus(item) : 0;
        int first = Bonus(bag.EquippedRing1), second = Bonus(bag.EquippedRing2);
        return Math.Max(first, second) + Math.Min(Math.Min(first, second), 2);
    }

    // 仅使用默认权重，不读取或推进楼层的装备牌堆。
    private static readonly EquipmentGenerator DefaultEquipment = new(new JavaRandomStream(0));

    private static ItemInstance Equipment(int id, int depth, int level, IRandomStream rng, HashSet<string> allocated)
    {
        int roll = rng.NextInt(5);
        int minimum = (level + 1) / 2;
        if (roll >= 3)
        {
            if (roll == 4 && ItemLoot.DrawArtifact(allocated, rng) is { } artifact)
            {
                var relic = ItemInstance.Create(id, artifact, 1, 0, false, false, rng);
                relic.CursedKnown = true;
                return relic;
            }
            var ring = ItemCatalog.AllRingIds[(int)rng.NextFloat(ItemCatalog.AllRingIds.Count)];
            var rolled = rng.NextInt(3) == 0 ? rng.NextInt(5) == 0 ? 2 : 1 : 0;
            var result = ItemInstance.Create(id, ring, 1, Math.Max(minimum, rolled), false, false);
            result.CursedKnown = true;
            return result;
        }
        var category = roll == 2 ? ItemCategory.Armor : ItemCategory.Weapon;
        var original = DefaultEquipment.Roll(category, (depth + level) / 5, rng, useDefaults: true);
        var item = ItemInstance.Create(id, original.DefinitionId, 1, Math.Max(minimum, original.Level), false, false);
        item.CursedKnown = true;
        if (category == ItemCategory.Armor)
            item.Glyph = original.Glyph is { Grade: not GlyphGrade.Curse } glyph ? glyph :
                rng.NextInt(10) < level ? ArmorGlyphRules.RollInscription(rng, null) : null;
        else
            item.Modifier = original.Modifier != null && !WeaponModifierRules.IsCurse(original.Modifier) ? original.Modifier :
                rng.NextInt(10) < level ? WeaponModifierRules.Roll(rng, null) : null;
        return item;
    }

    private static (string Id, int Count) Consumable(int depth, int level, IRandomStream rng)
    {
        float roll = rng.NextFloat();
        if (roll < .6f - .04f * level) return Low();
        if (roll < .9f - .02f * level) return Mid();
        return rng.NextInt(4) switch
        {
            0 => Twice(Mid()),
            1 => (StoneOfEnchantment, 1),
            2 => (PotionExperience, 1),
            _ => (ScrollTransmutation, 1)
        };

        static (string, int) Twice((string Id, int Count) item) =>
            item.Id == Bomb ? (DoubleBomb, 1) : (item.Id, item.Count * 2);

        string Default(IReadOnlyList<string> pool) => ItemLoot.DefaultConsumable(pool, rng);

        (string, int) Low() => rng.NextInt(4) switch
        {
            0 => (Gold, rng.IntRange(30 + 10 * depth, 60 + 20 * depth) / 2),
            1 => (RunestoneRules.Different(string.Empty, rng), 1),
            2 => (Default(ItemCatalog.AllPotionIds), 1),
            _ => (Default(ItemCatalog.AllScrollIds), 1)
        };

        // 不稳定魔药与法术由炼金包接入，当前仅从可用结果抽取。
        (string, int) Mid() => rng.NextInt(5) switch
        {
            0 => Twice(Low()),
            1 => (PotionRules.Counterpart(Default(ItemCatalog.AllPotionIds)), 1),
            2 => (ScrollRules.Counterpart(Default(ItemCatalog.AllScrollIds)), 1),
            3 => (Bomb, 1),
            _ => (Honeypot, 1)
        };
    }
}
