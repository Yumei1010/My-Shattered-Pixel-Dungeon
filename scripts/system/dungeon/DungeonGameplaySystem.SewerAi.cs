// GPL-3.0-or-later. Shattered Pixel Dungeon 4.0.3, Mob.Wandering, Mob.Fleeing and Thief.escaped.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.pathfinding;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    private static bool IsSewerHunter(MobState mob) => mob.IsGhostTarget || mob.Kind is MobKind.Rat or MobKind.Snake
        or MobKind.Gnoll or MobKind.Swarm or MobKind.Crab or MobKind.Slime or MobKind.Thief or MobKind.Goo;

    private static bool CanEnter(FloorRuntimeState floor, HeroState hero, MobState mob, int cell)
    {
        if (cell == hero.Cell || FindAliveMobAt(floor, cell) != null) return false;
        if (mob.Kind == MobKind.Piranha) return floor.Terrain[cell] == TerrainType.Water;
        var flags = floor.GetCachedFlags()[cell];
        return (flags & TerrainFlags.Passable) != 0 || mob.Flying && (flags & TerrainFlags.Avoid) != 0;
    }

    // 巡游按当前地形抽取，失败时下一拍再试。
    private static int PatrolDestination(FloorRuntimeState floor, MobState mob, IRandomStream rng)
    {
        var flags = floor.GetCachedFlags();
        for (int attempt = 0; attempt < 30; attempt++)
        {
            int cell = rng.NextInt(flags.Length);
            if (cell != mob.Cell && floor.Size.IsInteriorCell(cell) && (flags[cell] & TerrainFlags.Passable) != 0)
                return cell;
        }
        return -1;
    }

    private int RetreatStep(FloorRuntimeState floor, HeroState hero, MobState mob)
    {
        var mask = BuildMobPassableMask(floor, hero.Cell, mob.Cell, mob.TargetCell);
        var distance = _pathfinder.BuildDistanceMap(floor.Size, mob.TargetCell, mask);
        int best = mob.Cell;
        int w = floor.Size.Width;
        ReadOnlySpan<int> offsets = [-w, -1, 1, w, -w-1, -w+1, w-1, w+1];
        foreach (int offset in offsets)
        {
            int cell = mob.Cell + offset;
            if (floor.Size.IsInteriorCell(cell) && distance[cell] != GridPathfinder.UnreachableDistance
                && distance[cell] > distance[best] && CanEnter(floor, hero, mob, cell))
                best = cell;
        }
        return best == mob.Cell ? -1 : best;
    }

    private float FleeWithLoot(FloorRuntimeState floor, HeroState hero, MobState mob,
        bool seesHero, IRandomStream rng, Func<int, float> move)
    {
        var size = floor.Size;
        mob.SawHeroLastTurn = seesHero;
        if (seesHero) mob.TargetCell = hero.Cell;
        else if (mob.TargetCell < 0 || rng.NextInt(Math.Max(1, size.ChebyshevDistance(mob.Cell, mob.TargetCell))) >= 5)
        {
            if (!floor.Visibility.IsVisible(mob.Cell) && size.ChebyshevDistance(hero.Cell, mob.Cell) >= 6)
            {
                for (int tries = 32; tries >= 0; tries--)
                {
                    int cell = PatrolDestination(floor, mob, rng);
                    if (cell < 0 || floor.Visibility.IsVisible(cell) || !CanEnter(floor, hero, mob, cell)
                        || size.ChebyshevDistance(mob.Cell, cell) < tries / 3) continue;
                    mob.Cell = cell;
                    break;
                }
                ReleaseStolenPot(floor, mob, null);
                mob.LootItems.Clear();
            }
            mob.AiState = MobAiState.Wandering;
            mob.TargetCell = -1;
            return 1;
        }

        int step = RetreatStep(floor, hero, mob);
        if (step >= 0) return move(step);
        mob.AiState = seesHero ? MobAiState.Hunting : MobAiState.Wandering;
        return 1;
    }
}
