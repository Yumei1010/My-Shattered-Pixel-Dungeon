// GPL-3.0-or-later. Shattered Pixel Dungeon 4.0.3, actors/mobs and variants.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    private static IEnumerable<string> AllocatedArtifacts(HeroState hero, IEnumerable<FloorRuntimeState> floors) =>
        hero.Belongings.ArtifactIds.Keys.Concat(floors.SelectMany(f => f.EnumerateArtifacts()).Select(a => a.Id));

    private static void DropSewerRewards(RunId runId, DungeonModel dungeon, FloorRuntimeState floor,
        HeroState hero, MobState mob, float multiplier, IRandomStream rng)
    {
        if (mob.Kind is not (MobKind.Snake or MobKind.Gnoll or MobKind.Swarm or MobKind.Crab or MobKind.Slime or MobKind.Thief))
            return;
        var floors = dungeon.CaptureFloors();
        var total = new SewerDropCounts(floors.Sum(f => f.Drops.Healing),
            floors.Sum(f => f.Drops.Weapons), floors.Sum(f => f.Drops.Misc));
        var variant = mob.Variant;
        bool success = variant != MobVariant.GnollExile &&
            rng.NextFloat() < SewerDropRules.Chance(mob.Kind, variant, mob.SplitGeneration, total) * multiplier;
        if (!success && variant is not (MobVariant.GnollExile or MobVariant.HermitCrab or MobVariant.CausticSlime)) return;
        var ranks = FloorTrinkets.Capture(hero.Belongings);
        var loot = new SewerLoot(floor.FloorSeed, floor.Depth, ranks, rng);
        var allocated = AllocatedArtifacts(hero, floors).ToHashSet(StringComparer.Ordinal);
        void Drop(GroundItemSpec spec, int cell) =>
            PlaceLooseItem(floor, spec.CreateInstance(dungeon.AllocateItemId(runId)), cell);

        int Nearby(bool includeCenter)
        {
            int w = floor.Size.Width;
            ReadOnlySpan<int> offsets = [-w - 1, -w, -w + 1, -1, 1, w - 1, w, w + 1, 0];
            for (int n = 0; n < 128; n++)
            {
                int cell = mob.Cell + offsets[rng.NextInt(includeCenter ? 9 : 8)];
                if (!floor.Size.IsInteriorCell(cell)) continue;
                var flags = TerrainRules.GetBaseFlags(floor.Terrain[cell]);
                if ((flags & (TerrainFlags.Solid | TerrainFlags.Passable)) != TerrainFlags.Solid) return cell;
            }
            return mob.Cell;
        }

        if (success && SewerDropRules.Roll(mob.Kind, mob.ThiefArtifact, ranks, loot, allocated, rng) is { } item)
        {
            Drop(item, mob.Cell);
            var counts = floor.Drops;
            floor.Drops = mob.Kind switch
            {
                MobKind.Swarm => counts with { Healing = counts.Healing + 1 },
                MobKind.Slime => counts with { Weapons = counts.Weapons + 1 },
                MobKind.Thief => counts with { Misc = counts.Misc + 1 },
                _ => counts
            };
        }
        switch (variant)
        {
            case MobVariant.HermitCrab:
                Drop(loot.Roll(ItemCategory.Armor), mob.Cell);
                break;
            case MobVariant.CausticSlime:
                Drop(SewerLoot.Item(ItemDefinitionId.GooBlob), Nearby(false));
                break;
            case MobVariant.GnollExile:
                var prizes = new List<GroundItemSpec> { loot.DefaultDrop(allocated: allocated), loot.DefaultDrop(allocated: allocated) };
                if (rng.NextInt(2) == 0) prizes.Add(loot.DefaultDrop(allocated: allocated));
                foreach (var prize in prizes) Drop(prize, Nearby(true));
                break;
        }
    }
}
