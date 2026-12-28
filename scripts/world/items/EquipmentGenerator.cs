/*
 * Shattered Pixel Dungeon 4.0.3, items/Generator, armor/Armor, weapon/{Weapon,missiles/MissileWeapon},
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.world.items;

public readonly record struct EquipmentRoll(string DefinitionId, int Level, bool Cursed, bool CursedKnown = false,
    ArmorGlyph? Glyph = null, WeaponModifier? Modifier = null)
{
    public int Quantity => ItemCatalog.Get(DefinitionId).Category == ItemCategory.MissileWeapon
        ? ItemInstance.MissileSetSize : 1;
}

public sealed class EquipmentGenerator
{
    // 保持 Generator.Category 顺序。零权重的职业、任务武器和普通飞镖不参与抽取。
    private static readonly string[][] Weapons =
    [
        [WornShortsword, Dagger, Gloves, Rapier, Cudgel],
        [Shortsword, HandAxe, Spear, Quarterstaff, Dirk, Sickle],
        [Sword, Mace, Scimitar, RoundShield, Sai, Whip],
        [Longsword, BattleAxe, Flail, RunicBlade, AssassinsBlade, Crossbow, Katana],
        [Greatsword, WarHammer, Glaive, Greataxe, Greatshield, Gauntlet, WarScythe]
    ];
    private static readonly string[][] Missiles =
    [
        [ThrowingStone, ThrowingKnife, ThrowingSpike],
        [FishingSpear, ThrowingClub, Shuriken],
        [ThrowingSpear, Kunai, Bolas],
        [Javelin, Tomahawk, HeavyBoomerang],
        [Trident, ThrowingHammer, ForceCube]
    ];
    private static readonly string[] Armors = [ArmorCloth, ArmorLeather, ArmorMail, ArmorScale, ArmorPlate];
    private static readonly int[][] TierWeights =
    [
        [0, 75, 20, 4, 1],
        [0, 25, 50, 20, 5],
        [0, 0, 40, 50, 10],
        [0, 0, 20, 40, 40],
        [0, 0, 0, 20, 80]
    ];

    // Generator.random(cat) 的第 n 次选型从类别种子跳过 n 次 Long。
    // 同一类别依次取 Float 并丢弃一个 32 位数，游标与重建后跳过 n 次 Long 相同。
    private sealed class TierDeck(string[] pool, int copies, long seed)
    {
        private readonly JavaRandomStream _random = new(seed);
        private readonly int[] _remaining = new int[pool.Length];

        public int Draws { get; private set; }

        public string Draw(IRandomStream? defaults)
        {
            if (defaults != null)
                return pool[(int)defaults.NextFloat(pool.Length * copies) / copies];
            if (_remaining.Sum() == 0) Array.Fill(_remaining, copies);
            int index = Choose(_remaining, _random);
            _random.NextInt();
            Draws++;
            _remaining[index]--;
            return pool[index];
        }
    }

    internal IEnumerable<int> Counts => _weapons.Concat(_missiles).Select(d => d.Draws);

    internal void Resume(ReadOnlySpan<int> counts)
    {
        int index = 0;
        foreach (var deck in _weapons.Concat(_missiles))
        {
            int draws = counts[index++];
            for (int n = 0; n < draws; n++) deck.Draw(null);
        }
    }

    internal int ParchmentRank { get; set; }
    internal bool FirstDeck { get; }
    private readonly TierDeck[] _weapons;
    private readonly TierDeck[] _missiles;

    // 调用者已完成 Dungeon.init 的标签与房间池初始化。只消费到最后一个装备类别。
    public EquipmentGenerator(IRandomStream initialization)
    {
        FirstDeck = initialization.NextInt(2) == 0;
        initialization.NextLong(); // TRINKET
        _weapons = Weapons.Select(pool => new TierDeck(pool, 2, initialization.NextLong())).ToArray();
        _missiles = Missiles.Select(pool => new TierDeck(pool, 3, initialization.NextLong())).ToArray();
    }

    private static int Choose(int[] weights, IRandomStream rng)
    {
        float value = rng.NextFloat(weights.Sum());
        for (int i = 0; i < weights.Length; i++)
        {
            if (value < weights[i]) return i;
            value -= weights[i];
        }
        throw new InvalidOperationException("Empty equipment pool.");
    }

    internal static ItemInstance TricksterDrop(int id, IRandomStream rng)
    {
        var pool = Missiles[Choose(TierWeights[0], rng)];
        return ItemInstance.Create(id, pool[rng.NextInt(pool.Length)], (ItemInstance.MissileSetSize + 1) / 2, 0, true, false);
    }

    public EquipmentRoll Roll(ItemCategory category, int floorSet, IRandomStream rng, bool useDefaults = false)
    {
        var tier = Choose(TierWeights[Math.Clamp(floorSet, 0, TierWeights.Length - 1)], rng);
        return RollTier(category, tier + 1, rng, useDefaults);
    }

    public EquipmentRoll RollTier(ItemCategory category, int equipmentTier, IRandomStream rng, bool useDefaults = false)
    {
        if (equipmentTier is < 1 or > 5) throw new ArgumentOutOfRangeException(nameof(equipmentTier));
        int tier = equipmentTier - 1;
        var id = category switch
        {
            ItemCategory.Weapon => _weapons[tier].Draw(useDefaults ? rng : null),
            ItemCategory.MissileWeapon => _missiles[tier].Draw(useDefaults ? rng : null),
            ItemCategory.Armor => Armors[tier],
            _ => throw new ArgumentOutOfRangeException(nameof(category))
        };
        int level = rng.NextInt(4) == 0 ? rng.NextInt(5) == 0 ? 2 : 1 : 0;
        var effects = new JavaRandomStream(rng.NextLong());
        float roll = effects.NextFloat();
        var result = new EquipmentRoll(id, level, roll < 0.3f * TrinketRules.CurseFactor(ParchmentRank));
        if (category == ItemCategory.Armor)
        {
            var glyph = result.Cursed ? ArmorGlyphRules.RollCurse(effects)
                : roll >= 1f - .15f * TrinketRules.EnchantFactor(ParchmentRank) ? ArmorGlyphRules.RollInscription(effects, null) : null;
            return result with { Glyph = glyph };
        }
        return result.Cursed || roll >= 1f - .1f * TrinketRules.EnchantFactor(ParchmentRank)
            ? result with { Modifier = WeaponModifierRules.Roll(effects, null, result.Cursed) }
            : result;
    }

    public EquipmentRoll StatueWeapon(int floorSet, IRandomStream rng) =>
        Roll(ItemCategory.Weapon, floorSet, rng) with
        {
            Cursed = false, Modifier = WeaponModifierRules.Roll(rng, null)
        };

    public EquipmentRoll StatueArmor(int floorSet, IRandomStream rng) =>
        Roll(ItemCategory.Armor, floorSet, rng) with
        {
            Cursed = false, Glyph = ArmorGlyphRules.RollInscription(rng, null)
        };

    public EquipmentRoll CryptArmor(int floorSet, IRandomStream rng)
    {
        var armor = Roll(ItemCategory.Armor, floorSet + 1, rng);
        var curse = ArmorGlyphRules.RollCurse(rng);
        return armor with { CursedKnown = true, Cursed = true, Glyph = armor.Glyph ?? curse,
            Level = armor.Cursed ? armor.Level : armor.Level + 1 };
    }

    public EquipmentRoll GuardedPrize(int floorSet, IRandomStream rng, bool useDefaults = true)
    {
        var category = rng.NextInt(5) switch
        {
            < 2 => ItemCategory.Weapon,
            2 => ItemCategory.MissileWeapon,
            _ => ItemCategory.Armor
        };
        var prize = Roll(category, floorSet + 1, rng, useDefaults);
        if (prize.Cursed) prize = prize with { Cursed = false, Glyph = null, Modifier = null };
        return prize with { CursedKnown = true, Level = prize.Level + (rng.NextInt(3) == 0 ? 1 : 0) };
    }
}
