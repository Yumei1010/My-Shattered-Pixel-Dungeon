/*
 * Shattered Pixel Dungeon 4.0.3, levels/rooms/special/ShopRoom and windows/WndTradeItem.
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.world.items;

public sealed record ShopOffers(IReadOnlyList<ItemInstance> Items, int SandBagsOffered);

public static class ShopRules
{
    private static readonly string[] Bags = [VelvetPouch, ScrollHolder, PotionBandolier, MagicalHolster];

    public static ShopOffers Stock(int depth, HeroBelongingsState pack, IReadOnlySet<string> offeredBags,
        int priorSandBags, IEnumerable<string> otherArtifacts, EquipmentGenerator equipment, IRandomStream rng,
        Func<int> allocate)
    {
        int tier = depth switch
        {
            6 => 2, 11 => 3, 16 => 4, 20 or 21 => 5,
            _ => throw new ArgumentOutOfRangeException(nameof(depth))
        };
        if (priorSandBags is < 0 or > 5) throw new ArgumentOutOfRangeException(nameof(priorSandBags));
        List<ItemInstance> stock = [];
        void Add(string id, int quantity = 1, bool known = true)
        {
            var item = ItemInstance.Create(allocate(), id, quantity, 0, known, false, rng);
            item.CursedKnown = true;
            stock.Add(item);
        }
        foreach (var category in new[] { ItemCategory.Weapon, ItemCategory.MissileWeapon, ItemCategory.Armor })
        {
            var roll = equipment.RollTier(category, tier, rng);
            Add(roll.DefinitionId, roll.Quantity);
        }
        if (tier == 5) for (int i = 0; i < 3; i++) Add(Torch);
        Add(DartRules.RollDifferentTip("", rng), 2);
        Add(Alchemize, rng.IntRange(2, 3));

        string? bag = Bags.Where(id => !offeredBags.Contains(id) && pack.FindFirstInBackpackByDefinition(id) == null)
            .MaxBy(id => (id == VelvetPouch ? 1 : 0) + pack.Backpack.Count(i =>
                i.ContainerId == 0 && HeroBelongingsState.Fits(id, i.Definition.Category)));
        if (bag != null) Add(bag);

        void Consumable(string id) => Add(id, known: pack.IsTypeIdentified(id));
        Consumable(PotionHealing);
        for (int i = 0; i < 2; i++) Consumable(ItemLoot.DefaultConsumable(ItemCatalog.AllPotionIds, rng));
        Consumable(ScrollIdentify);
        Consumable(ScrollRemoveCurse);
        Consumable(ScrollMagicMapping);
        for (int i = 0; i < 2; i++)
            Consumable(ItemLoot.DefaultConsumable(rng.NextInt(2) == 0 ? ItemCatalog.AllPotionIds : ItemCatalog.AllScrollIds, rng));
        Add(SmallRation);
        Add(SmallRation);
        Add(rng.NextInt(4) switch { 0 => Bomb, 3 => Honeypot, _ => DoubleBomb });
        Add(Ankh);
        Add(StoneOfAugmentation);

        var glass = pack.Artifact(TimekeepersHourglass) ?? pack.FindFirstInBackpackByDefinition(TimekeepersHourglass);
        if (glass is { Identified: true, Cursed: false })
        {
            int percent = tier switch { 2 => 20, 3 => 25, 4 => 50, _ => 80 };
            int count = ((5 - priorSandBags) * percent + 99) / 100;
            for (int i = 0; i < count; i++) Add(HourglassSandBag);
            priorSandBags += count;
        }
        string Ring() => ItemCatalog.AllRingIds[rng.NextInt(ItemCatalog.AllRingIds.Count)];
        string rare = rng.NextInt(10) switch
        {
            0 => ItemCatalog.AllWandIds[rng.NextInt(ItemCatalog.AllWandIds.Count)],
            1 => Ring(),
            2 => ItemLoot.DrawArtifact(pack.ArtifactIds.Keys.Concat(otherArtifacts).ToHashSet(), rng) ?? Ring(),
            _ => Stylus
        };
        Add(rare, known: rare == Stylus);
        var shuffle = new JavaRandomStream(rng.NextLong());
        for (int i = stock.Count - 1; i > 0; i--)
        {
            int j = shuffle.NextInt(i + 1);
            (stock[i], stock[j]) = (stock[j], stock[i]);
        }
        return new(stock, priorSandBags);
    }

    public static bool TrySell(HeroBelongingsState pack, int itemId, int count, Func<int> allocate, ref int gold)
    {
        if (pack.FindOwnedAnywhere(itemId) is not { } item) return false;
        int price = AlchemySale.Price(item, count);
        if (price <= 0 || gold > int.MaxValue - price ||
            !pack.TryDetachForGround(itemId, count, allocate, out _)) return false;
        gold += price;
        return true;
    }
}
