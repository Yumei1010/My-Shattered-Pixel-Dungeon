// GPL-3.0-or-later. SPD 4.0.3 (0fbf411d), Ghost, WndSadGhost, FetidRat, GnollTrickster, GreatCrab.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;
using MyShatteredPixelDungeon.scripts.simulation;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.simulation.combat;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    private static void TalkToGhost(RunId runId, DungeonModel dungeon, FloorRuntimeState floor,
        HeroState hero, ActorModel actors, SimulationModel simulation, IRandomStream rng)
    {
        if (hero.Quests.Hunt is { } hunt)
        {
            dungeon.AppendLog(runId, hunt.Processed ? "悲伤幽灵：请选择一件装备作为答谢。" :
                $"悲伤幽灵：请消灭本层的{floor.Mobs[new ActorId(hunt.ActorId)].NameZh}。");
            return;
        }

        var position = GhostPlacement.FindTargetCell(floor.Size, floor.ExitCell, floor.Rooms,
            floor.Terrain, floor.Visibility.CaptureVisible().AsSpan(), c => c == hero.Cell || FindAliveMobAt(floor, c) != null, rng);
        if (position is not int cell)
        {
            dungeon.AppendLog(runId, "悲伤幽灵暂时找不到目标，请稍后再来。");
            return;
        }

        var id = actors.AllocateActorId(runId);
        var target = MobState.Create(id, GhostPlacement.KindForDepth(floor.Depth), cell);
        target.NextBuffTickTime = MathF.Floor(simulation.Now) + 1;
        floor.Mobs.Add(id, target);
        actors.RegisterActor(runId, id, simulation.Now, 1f, ActorPriorities.Mob, dungeon.AllocateRegistrationOrder(runId));
        hero.Quests = hero.Quests with { Hunt = new GhostHunt(floor.Depth, id.Value) };
        dungeon.AppendLog(runId, $"悲伤幽灵：请帮我消灭本层的{target.NameZh}，然后回来找我。");
        dungeon.TouchMutation(runId);
    }

    private static (bool, float, bool, string?, string?) ClaimGhostReward(RunId runId,
        DungeonModel dungeon, FloorRuntimeState floor, HeroState hero, ActorModel actors, HeroIntent intent)
    {
        if (hero.GhostQuestCompleted || hero.Quests.Hunt is not { Processed: true } hunt ||
            hunt.Depth != floor.Depth || floor.FloorId.Branch != 0 ||
            floor.Mobs.GetValueOrDefault(intent.TargetActor) is not { Kind: MobKind.SadGhost, IsAlive: true } ghost ||
            ghost.Cell != intent.TargetCell || !floor.Size.AreAdjacent(hero.Cell, ghost.Cell) ||
            ghost.LootItems.SingleOrDefault(i => i.ItemId == intent.TargetItemId) is not { } prize)
            return (false, 0, false, RunReasonCodes.InvalidTarget, null);

        if (!actors.RemoveActor(runId, ghost.ActorId))
            throw new InvalidOperationException("The sad ghost is missing from the schedule.");
        floor.Mobs.Remove(ghost.ActorId);
        ghost.LootItems.Clear();
        prize.Identified = prize.CursedKnown = prize.CurChargeKnown = true;
        bool picked = hero.Belongings.TryCollect(prize);
        if (!picked) PlaceLooseItem(floor, prize, ghost.Cell);
        hero.GhostQuestCompleted = true;
        dungeon.AppendLog(runId, picked ? $"悲伤幽灵把{prize.Definition.NameZh}交给了你。" :
            $"背包已满，悲伤幽灵将{prize.Definition.NameZh}留在了地上。");
        dungeon.TouchMutation(runId);
        return (true, picked ? 1 : 0, false, null, null);
    }

    private static void PenalizeHunt(HeroState hero, MobState target)
    {
        if (hero.Quests.Hunt is { Processed: false } hunt && target.ActorId.Value == hunt.ActorId)
            hero.Quests = hero.Quests with { Hunt = hunt with { Score = hunt.Score - 50 } };
    }

    private static bool CrabBlocks(HeroState hero, MobState crab, bool surprise)
    {
        if (crab.Kind != MobKind.GreatCrab || surprise || !crab.SawHeroLastTurn ||
            crab.AiState != MobAiState.Hunting || BuffRules.IsParalyzed(crab.Buffs))
            return false;
        if (crab.IsHeroAlly) return false;
        PenalizeHunt(hero, crab);
        return true;
    }

    private static void QuestAttack(FloorRuntimeState floor, HeroState hero, MobState mob, IRandomStream rng)
    {
        if (mob.Kind == MobKind.FetidRat && rng.NextInt(3) == 0)
        {
            BuffRules.ApplyOoze(hero.Buffs);
            if (floor.Terrain[hero.Cell] != TerrainType.Water) PenalizeHunt(hero, mob);
        }
        if (mob.Kind != MobKind.GnollTrickster) return;
        if (mob.TricksterCombo > 0) PenalizeHunt(hero, mob);
        int effect = ++mob.TricksterCombo + rng.NextInt(4);
        if (effect >= 6 && !BuffRules.HasBuff(hero.Buffs, BuffKind.Burning))
        {
            if (floor.GetCachedFlags()[hero.Cell].HasFlag(TerrainFlags.Flammable))
                SeedGas(floor.LiquidFire, hero.Cell, 4);
            BuffRules.ApplyBurning(hero.Buffs);
        }
        else if (effect > 2) BuffRules.ApplyPoison(hero.Buffs, effect - 1);
    }

    private int HuntDestination(FloorRuntimeState floor, HeroState hero, MobState mob, IRandomStream rng)
    {
        int first = PatrolDestination(floor, mob, rng);
        if (!mob.IsGhostTarget) return first;
        int other = PatrolDestination(floor, mob, rng);
        if (first < 0 || other < 0) return Math.Max(first, other);
        var distance = _pathfinder.BuildDistanceMap(floor.Size, hero.Cell, TerrainRules.BuildPassableMask(floor.GetCachedFlags()));
        return distance[first] <= distance[other] ? first : other;
    }
}
