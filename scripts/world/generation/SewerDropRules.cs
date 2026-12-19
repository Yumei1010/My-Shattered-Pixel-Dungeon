// GPL-3.0-or-later. SPD 4.0.3 (0fbf411d), Generator, Level, RegularLevel, SewerLevel and rooms.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.world.generation;

// 每层只记录本层贡献。往返或从旧层继续战斗时按已访问楼层求和。
public readonly record struct SewerDropCounts(int Healing, int Weapons, int Misc)
{
    public bool IsValid() => Healing is >= 0 and <= 5 && Weapons is >= 0 and <= 64 && Misc is >= 0 and <= 64;
}

public static class SewerDropRules
{
    public static int SacrificeValue(MobKind kind, int experience, int depth) => kind switch
    {
        MobKind.Statue or MobKind.Mimic or MobKind.GoldenMimic => 1 + depth,
        MobKind.Piranha or MobKind.Bee => 1 + depth / 2,
        MobKind.Wraith => 1 + depth / 3,
        MobKind.Swarm when experience == 0 => 1,
        _ => experience > 0 ? 1 + experience : 0
    };

    public static float Chance(MobKind kind, MobVariant variant, int generation, SewerDropCounts total) => kind switch
    {
        MobKind.Snake => .25f,
        MobKind.Gnoll when variant != MobVariant.GnollExile => .5f,
        MobKind.Crab => variant == MobVariant.HermitCrab ? .5f : .167f,
        MobKind.Swarm => Math.Max(0, 5 - total.Healing) / (30f * (generation + 1f)),
        MobKind.Slime => .2f * MathF.Pow(.25f, total.Weapons),
        MobKind.Thief => (variant == MobVariant.Bandit ? 1 : .03f) * MathF.Pow(1f / 3, total.Misc),
        _ => 0
    };

    internal static GroundItemSpec? Roll(MobKind kind, bool artifact, FloorTrinkets trinkets,
        SewerLoot loot, HashSet<string> allocated, IRandomStream rng) => kind switch
    {
        MobKind.Snake => loot.Roll(ItemCategory.Seed),
        MobKind.Gnoll => loot.GoldPile(),
        MobKind.Crab => SewerLoot.Item(MysteryMeat),
        MobKind.Swarm => SewerLoot.Item(trinkets.Crystals > 0 && rng.NextFloat() < .2f * trinkets.Crystals
            ? PotionRules.Counterpart(PotionHealing) : PotionHealing) with { Identified = false },
        MobKind.Slime => GroundItemSpec.FromEquipment(
            loot.Equipment.RollTier(ItemCategory.Weapon, 2, rng, true) with { Level = 0 }, 0),
        MobKind.Thief => loot.DefaultDrop(artifact ? ItemCategory.Artifact : ItemCategory.Ring, allocated),
        _ => null
    };
}
