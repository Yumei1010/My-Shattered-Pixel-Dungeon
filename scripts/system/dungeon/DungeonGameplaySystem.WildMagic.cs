using MyShatteredPixelDungeon.scripts.world.visibility;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.mechanics;
using MyShatteredPixelDungeon.scripts.world.random;

using MyShatteredPixelDungeon.scripts.simulation.combat;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    private void TickWildMagic(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ActorModel actors, SimulationModel simulation, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        if (BuffRules.GetBuff(hero.Buffs, BuffKind.GravityChaos) is { } gravity && --gravity.Remaining <= 0)
        {
            if (--gravity.FlatPerTick <= 0) hero.Buffs.Remove(gravity);
            else gravity.Remaining = rng.IntRange(1, 3);
            ShiftGravity(runId, dungeon, floor, hero, actors, simulation, rng, feedback, gravity.SpareAllies);
            if (IsFalling(floor, hero) || !hero.IsAlive || hero.PendingResurrection) return;
        }

        for (int index = floor.Novas.Count - 1; index >= 0; index--)
        {
            var nova = floor.Novas[index];
            if (nova.Remaining > 1)
            {
                floor.Novas[index] = nova with { Remaining = nova.Remaining - 1 };
                feedback.Add(new(DungeonFeedbackKind.WandZapped, nova.Cell, nova.Cell, nova.Remaining - 1, "超新星"));
                continue;
            }

            floor.Novas.RemoveAt(index);
            dungeon.AppendLog(runId, "超新星爆发了！");
            var walls = floor.GetCachedFlags().ToArray().Select(f => (f & TerrainFlags.Solid) != 0).ToArray();
            var visible = ShadowCaster.CastShadow(floor.Size, nova.Cell, walls, 8);
            for (int cell = 0; cell < visible.Length; cell++)
            {
                if (!visible[cell] || walls[cell] || !floor.Size.IsInteriorCell(cell)) continue;
                ExplodeAt(runId, dungeon, floor, hero, actors, cell, rng, feedback, conjured: true, spareAllies: nova.SpareAllies);
                if (!hero.IsAlive || hero.PendingResurrection) return;
            }
        }

        if (floor.Sinkhole is not { } pit) return;
        if (pit.Remaining > 1)
        {
            floor.Sinkhole = pit with { Remaining = pit.Remaining - 1 };
            return;
        }
        floor.Sinkhole = null;
        var cells = StoneArea(floor, pit.Cell, 5).ToHashSet();
        foreach (var mob in floor.Mobs.Values.ToArray())
        {
            if (!mob.IsAlive || pit.SpareAllies && mob.IsHeroAlly || !cells.Contains(mob.Cell) || mob.Flying || mob.StationarySummon ||
                mob.Kind is MobKind.Sheep or MobKind.RatKing) continue;
            mob.Hp = 0;
            HandleMobDeath(runId, dungeon, floor, hero, mob, actors, rng, feedback);
        }
        foreach (int cell in cells)
        {
            if (!floor.Heaps.TryGetValue(cell, out var heap) ||
                heap.Kind is GroundHeapKind.LockedChest or GroundHeapKind.CrystalChest or GroundHeapKind.LostBackpack) continue;
            floor.Heaps.Remove(cell);
            foreach (var stored in heap.Items) Drop(GroundItemState.FromItemInstance(stored, cell));
        }
        foreach (var item in floor.Items.Where(i => cells.Contains(i.Cell)).ToArray())
        {
            floor.Items.Remove(item);
            Drop(item);
        }
        floor.PitTriggered = !pit.SpareAllies && cells.Contains(hero.Cell) && !BuffRules.HasBuff(hero.Buffs, BuffKind.Levitation);

        void Drop(GroundItemState item)
        {
            // 和投进深渊的炸弹相同，跨层期间不保留本层引信与蜜蜂锚点。
            item.FuseTurns = 0;
            item.NoiseCountdown = null;
            if (item.DefinitionId == ItemDefinitionId.ShatteredPot) MoveBees(floor, item.Cell, null, item.Quantity);
            item.FellThroughPit = true;
            floor.FallingItems.Add(item);
        }
    }

    private void ShiftGravity(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ActorModel actors, SimulationModel simulation, IRandomStream rng, List<DungeonFeedbackEvent> feedback, bool spareAllies)
    {
        // 从最靠近移动方向的一端开始，先腾空前排，再移动原本被挡住的角色。
        int direction = rng.NextInt(8);
        if (direction >= 4) direction++;
        int dx = direction % 3 - 1, dy = direction / 3 - 1;
        int delta = dx + dy * floor.Size.Width;
        int Order(int cell) => cell % floor.Size.Width * dx + cell / floor.Size.Width * dy;
        var movers = floor.Mobs.Values.Where(m => m.IsAlive && !m.StationarySummon && m.Kind is not (MobKind.Sheep or MobKind.RatKing))
            .Select(m => (m.Cell, Mob: (MobState?)m)).Append((Cell: hero.Cell, Mob: (MobState?)null))
            .Where(pair => !spareAllies || pair.Mob is { IsHeroAlly: false })
            .OrderByDescending(pair => Order(pair.Cell)).ToArray();
        foreach (var (cell, mob) in movers)
        {
            if (!hero.IsAlive || hero.PendingResurrection) break;
            if (!floor.Size.IsInteriorCell(cell)) continue;
            if (mob != null)
            {
                if (!mob.IsAlive || mob.Cell != cell) continue;
                if (mob.AiState == MobAiState.Sleeping) mob.AiState = MobAiState.Wandering;
                PushMob(runId, dungeon, floor, hero, mob, actors, simulation, 3, rng, feedback, cell + delta, false, false);
            }
            else if (hero.Cell == cell && !BuffRules.HasBuff(hero.Buffs, BuffKind.Roots))
            {
                var (landing, distance, _) = Knockback(floor, hero, cell, cell + delta, 3);
                if (distance <= 0) continue;
                hero.Cell = landing;
                if (floor.Terrain[landing] == TerrainType.Door) floor.SetTerrain(landing, TerrainType.OpenDoor);
                if (!BuffRules.HasBuff(hero.Buffs, BuffKind.Levitation))
                    PressGround(runId, dungeon, floor, hero, actors, simulation, landing, rng, feedback);
            }
        }
    }
}
