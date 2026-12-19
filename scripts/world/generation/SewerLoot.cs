// GPL-3.0-or-later. SPD 4.0.3 (0fbf411d), Generator, Level, RegularLevel, SewerLevel and rooms.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using System.Collections.Immutable;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.world.generation;

// 总牌堆使用楼层流，需要记录各类别余量。类别子流只需抽取次数，可从局种子恢复。
public sealed record SewerLootState(bool First, ImmutableArray<int> Remaining, ImmutableArray<int> Draws, int GhostDepth)
{
    internal bool IsValid(int depth) => !Remaining.IsDefault && Remaining.Length == 11
        && Remaining.All(n => n is >= 0 and <= 10) && !Draws.IsDefault && Draws.Length == 18
        && Draws.All(n => n is >= 0 and <= 512)
        && (GhostDepth == 0 && depth < 4 || GhostDepth is >= 2 and <= 4 && GhostDepth <= depth);

    internal bool Matches(SewerLootState other) => First == other.First && GhostDepth == other.GhostDepth
        && Remaining.SequenceEqual(other.Remaining) && Draws.SequenceEqual(other.Draws);
}

internal sealed class SewerLoot
{
    private sealed class Deck
    {
        private readonly JavaRandomStream _stream;
        private readonly IReadOnlyList<string> _ids;
        private readonly int[][] _packs;
        private readonly int[] _left;
        private int _pack;
        public int Draws { get; private set; }

        public Deck(IRandomStream initialization, IReadOnlyList<string> ids, int[] weights, int[]? alternate = null)
        {
            _ids = ids;
            _packs = alternate == null ? [weights] : [weights, alternate];
            _pack = alternate == null ? 0 : initialization.NextInt(2);
            _stream = new(initialization.NextLong());
            _left = [.. _packs[_pack]];
        }

        public string Draw()
        {
            if (_left.Sum() == 0)
            {
                _pack = (_pack + 1) % _packs.Length;
                _packs[_pack].CopyTo(_left, 0);
            }
            int index = Choose(_left, _stream);
            _stream.NextInt(); // 下次从第 n 个 Long 后开始
            Draws++;
            _left[index]--;
            return _ids[index];
        }
    }

    private static readonly ItemCategory[] Categories = [ItemCategory.Weapon, ItemCategory.Armor,
        ItemCategory.MissileWeapon, ItemCategory.Wand, ItemCategory.Ring, ItemCategory.Artifact,
        ItemCategory.Potion, ItemCategory.Seed, ItemCategory.Scroll, ItemCategory.Runestone, ItemCategory.Currency];
    private static readonly int[] First = [2, 2, 1, 1, 1, 0, 8, 1, 8, 1, 10];
    private static readonly int[] Second = [2, 1, 2, 1, 0, 1, 8, 1, 8, 1, 10];
    private static readonly string[] Artifacts = [AlchemistsToolkit, ChaliceOfBlood, DriedRose, EtherealChains,
        HornOfPlenty, MasterThievesArmband, SandalsOfNature, SkeletonKey, TalismanOfForesight,
        TimekeepersHourglass, UnstableSpellbook];
    private static readonly string[] Seeds = [SeedSungrass, SeedFadeleaf, SeedIcecap, SeedFirebloom, SeedSorrowmoss,
        SeedSwiftthistle, SeedBlindweed, SeedStormvine, SeedEarthroot, SeedMageroyal, SeedStarflower];
    private static readonly string[] Stones = [StoneOfIntuition, StoneOfDetectMagic, StoneOfFlock, StoneOfShock,
        StoneOfBlink, StoneOfDeepSleep, StoneOfClairvoyance, StoneOfAggression, StoneOfBlast, StoneOfFear];
    private static readonly int[] SeedWeights = [2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 1];
    private static readonly int[] PackA = [0, 3, 2, 1, 2, 1, 1, 1, 1, 1, 1, 1];
    private static readonly int[] PackB = [0, 3, 2, 2, 1, 2, 1, 1, 1, 1, 1, 0];

    private readonly Dictionary<ItemCategory, Deck> _decks;
    private readonly int[] _remaining;
    private bool _first;
    private readonly IRandomStream _random;
    private readonly int _depth;
    private readonly FloorTrinkets _trinkets;
    internal int GhostDepth { get; set; }
    internal EquipmentGenerator Equipment { get; }
    internal List<GroundItemSpec> Pending { get; } = [];

    internal List<(int Room, long Next)> PaintTrace { get; } = [];

    private static readonly ItemCategory[] SaveOrder =
        [ItemCategory.Wand, ItemCategory.Ring, ItemCategory.Artifact, ItemCategory.Food,
         ItemCategory.Potion, ItemCategory.Seed, ItemCategory.Scroll, ItemCategory.Runestone];

    internal SewerLoot(long seed, SewerFloorPlan plan, IRandomStream random)
        : this(seed, plan.State.Depth, plan.State.Trinkets, random, plan.PreviousLoot)
    {
        Pending.Add(Roll(ItemCategory.Food));
        if (plan.SpawnStrength) Pending.Add(new(GroundItemKind.StrengthPotion, 1, 0, PotionStrength, Identified: false));
        if (plan.SpawnUpgrade) Pending.Add(new(GroundItemKind.UpgradeScroll, 1, 0, ScrollUpgrade, Identified: false));
        if (plan.SpawnStylus) Pending.Add(Item(Stylus));
        if (plan.SpawnIntuition) Pending.Add(Item(StoneOfIntuition));
        if (plan.SpawnCatalyst) Pending.Add(Item(TrinketCatalyst));
        if (plan.State.Feeling == SewerFeeling.Large) Pending.Add(Roll(ItemCategory.Food));
    }

    internal SewerLoot(long seed, int depth, FloorTrinkets trinkets, IRandomStream random,
        SewerLootState? previous = null)
    {
        _random = random;
        _depth = depth;
        _trinkets = trinkets;
        SewerFloorPlan.InitializeRun(seed, new RunIdentificationTable(), "warrior", out var init);
        Equipment = new(init) { ParchmentRank = _trinkets.Scrap };
        _first = Equipment.FirstDeck;
        _remaining = [.. _first ? First : Second];
        _decks = new()
        {
            [ItemCategory.Wand] = new(init, ItemCatalog.AllWandIds, [.. Enumerable.Repeat(3, 13)]),
            [ItemCategory.Ring] = new(init, ItemCatalog.AllRingIds, [.. Enumerable.Repeat(3, 12)]),
            [ItemCategory.Artifact] = new(init, Artifacts, [.. Enumerable.Repeat(1, Artifacts.Length)]),
            [ItemCategory.Food] = new(init, [Ration, Pasty], [4, 1]),
            [ItemCategory.Potion] = new(init, ItemCatalog.AllPotionIds, PackA, PackB),
            [ItemCategory.Seed] = new(init, Seeds, SeedWeights),
            [ItemCategory.Scroll] = new(init, ItemCatalog.AllScrollIds, PackA, PackB),
            [ItemCategory.Runestone] = new(init, Stones, [.. Enumerable.Repeat(2, Stones.Length)])
        };
        if (previous is { } saved)
        {
            GhostDepth = saved.GhostDepth;
            _first = saved.First;
            saved.Remaining.CopyTo(_remaining);
            Equipment.Resume(saved.Draws.AsSpan(0, 10));
            int i = 10;
            foreach (var category in SaveOrder)
            {
                var deck = _decks[category];
                int count = saved.Draws[i++];
                for (int n = 0; n < count; n++) deck.Draw();
            }
        }
    }

    internal SewerLootState Capture() =>
        new(_first, [.. _remaining], [.. Equipment.Counts, .. SaveOrder.Select(category => _decks[category].Draws)], GhostDepth);

    internal static int Choose(int[] weights, IRandomStream rng)
    {
        float pick = rng.NextFloat(weights.Sum());
        for (int i = 0; i < weights.Length; i++)
            if ((pick -= weights[i]) < 0) return i;
        throw new InvalidOperationException("Empty loot deck.");
    }

    internal GroundItemSpec? Take(ItemCategory? category = null, string? definition = null)
    {
        if (Pending.Count == 0) return null;
        int index = Pending.FindIndex(i => (definition == null || i.ResolvedDefinitionId == definition)
            && ItemCatalog.Get(i.ResolvedDefinitionId).Category == (category ?? ItemCategory.Catalyst));
        if (index == -1 && category != null) return null;
        if (index == -1) index = _random.NextInt(Pending.Count);
        var item = Pending[index];
        Pending.RemoveAt(index);
        return item;
    }

    internal (GroundItemSpec[], GroundItemSpec[]) CrystalPath()
    {
        var potions = new List<GroundItemSpec>();
        var scrolls = new List<GroundItemSpec>();
        static string Base(GroundItemSpec spec) => RunIdentificationTable.KnowledgeKey(spec.DefinitionId);
        void Add(List<GroundItemSpec> choices, ItemCategory category)
        {
            for (int n = 0; n < 32; n++)
            {
                var spec = Roll(category);
                if (choices.Any(old => Base(old) == Base(spec))) continue;
                choices.Add(spec);
                return;
            }
            throw new InvalidOperationException("Crystal path exhausted unique consumables.");
        }
        GroundItemSpec Special(string id, string exotic) =>
            Item(_random.NextFloat() < .2f * _trinkets.Crystals ? exotic : id) with { Identified = false };
        if (_random.NextInt(2) == 0)
        {
            Add(potions, ItemCategory.Potion);
            scrolls.Add(Special(ScrollTransmutation, ScrollRules.Counterpart(ScrollTransmutation)));
        }
        else
        {
            potions.Add(Special(PotionExperience, PotionRules.Counterpart(PotionExperience)));
            Add(scrolls, ItemCategory.Scroll);
        }
        for (int n = 0; n < 2; n++)
        {
            Add(potions, ItemCategory.Potion);
            Add(scrolls, ItemCategory.Scroll);
        }
        static GroundItemSpec[] Sort(List<GroundItemSpec> choices, IReadOnlyList<string> pool) =>
            choices.OrderByDescending(spec =>
            {
                int i = Enumerable.Range(0, pool.Count).First(idx => pool[idx] == Base(spec));
                return PackA[i] + PackB[i];
            }).ToArray();
        return (Sort(potions, ItemCatalog.AllPotionIds), Sort(scrolls, ItemCatalog.AllScrollIds));
    }

    internal GroundItemSpec DefaultDrop(ItemCategory? requested = null, HashSet<string>? allocated = null)
    {
        var category = requested ?? Categories[Choose([4, 3, 3, 2, 1, 1, 16, 2, 16, 2, 20], _random)];
        return category switch
        {
            ItemCategory.Weapon or ItemCategory.MissileWeapon =>
                GroundItemSpec.FromEquipment(Equipment.Roll(category, 0, _random, true), 0),
            ItemCategory.Potion or ItemCategory.Scroll => Item(ItemLoot.DefaultConsumable(category == ItemCategory.Potion
                ? ItemCatalog.AllPotionIds : ItemCatalog.AllScrollIds, _random)) with { Identified = false },
            ItemCategory.Wand => Magic(ItemCatalog.AllWandIds[(int)_random.NextFloat(13)], false),
            ItemCategory.Ring => Magic(ItemCatalog.AllRingIds[(int)_random.NextFloat(12)], false),
            ItemCategory.Runestone => DefaultStone(),
            ItemCategory.Artifact when allocated != null => ItemLoot.DrawArtifact(allocated, _random) is { } artifact
                ? Magic(artifact, true) : DefaultDrop(ItemCategory.Ring),
            _ => Roll(category)
        };
    }

    internal GroundItemSpec DefaultStone() => Item(Stones[(int)_random.NextFloat(Stones.Length)]);

    internal GroundItemSpec Guarded(bool defaults)
    {
        var roll = Equipment.Roll(_random.NextInt(2) == 0 ? ItemCategory.Weapon : ItemCategory.Armor, 1, _random, defaults);
        if (roll.Cursed) roll = roll with { Cursed = false, Glyph = null, Modifier = null };
        return GroundItemSpec.FromEquipment(roll with
            { CursedKnown = true, Level = roll.Level + (_random.NextInt(3) == 0 ? 1 : 0) }, 0);
    }

    internal GroundItemSpec Draw()
    {
        if (_remaining.Sum() == 0)
        {
            _first = !_first;
            (_first ? First : Second).CopyTo(_remaining, 0);
        }
        int index = Choose(_remaining, _random);
        _remaining[index]--;
        return Roll(Categories[index]);
    }

    internal static GroundItemSpec Item(string id) => new(GroundItemKind.Equipment, 1, 0, id);

    internal GroundItemSpec GoldPile() =>
        new(GroundItemKind.Gold, _random.IntRange(30 + 10 * _depth, 60 + 20 * _depth), 0, Gold);

    internal GroundItemSpec Roll(ItemCategory category)
    {
        switch (category)
        {
            case ItemCategory.Currency:
                _random.NextFloat(); // GOLD 只有一种类型，仍抽一次
                return GoldPile();
            case ItemCategory.Armor or ItemCategory.MissileWeapon or ItemCategory.Weapon:
                return GroundItemSpec.FromEquipment(Equipment.Roll(category, 0, _random), 0);
            case ItemCategory.Seed:
                return Item(Seeds[Choose(SeedWeights, _random)]);
            case ItemCategory.Food:
                return new(GroundItemKind.Ration, 1, 0, _decks[category].Draw());
            case ItemCategory.Artifact when _decks[category].Draws >= Artifacts.Length:
                return Magic(ItemCatalog.AllRingIds[(int)_random.NextFloat(12)], false);
        }

        var id = _decks[category].Draw();
        if (category is ItemCategory.Wand or ItemCategory.Ring or ItemCategory.Artifact)
            return Magic(id, category == ItemCategory.Artifact);
        if (category is ItemCategory.Potion or ItemCategory.Scroll)
        {
            if (_random.NextFloat() < .2f * _trinkets.Crystals)
                id = category == ItemCategory.Potion ? PotionRules.Counterpart(id) : ScrollRules.Counterpart(id);
            return Item(id) with { Identified = false };
        }
        return Item(id);
    }

    private GroundItemSpec Magic(string id, bool artifact)
    {
        // UnstableSpellbook.setupScrolls 按权重无放回抽完整个非零卷轴池。
        if (id == UnstableSpellbook)
            for (int i = 1; i < PackA.Length; i++) _random.NextFloat();
        int level = !artifact && _random.NextInt(3) == 0 ? _random.NextInt(5) == 0 ? 2 : 1 : 0;
        return new(GroundItemKind.Equipment, 1, 0, id, level, false, _random.NextFloat() < .3f);
    }

    internal GroundItemSpec MimicPrize() => _random.NextInt(5) switch
    {
        0 => GoldPile(), 1 => Roll(ItemCategory.MissileWeapon), 2 => Roll(ItemCategory.Armor),
        3 => Roll(ItemCategory.Weapon), _ => Roll(ItemCategory.Ring)
    };
}
