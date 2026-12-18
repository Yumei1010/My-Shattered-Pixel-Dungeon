/*
 * Shattered Pixel Dungeon 4.0.3, items/artifacts, 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.simulation.combat;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.plants;
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    // 只从当前装备栏驱动，换层和恢复不注册额外计时器。
    private void TickArtifacts(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ActorModel actors, SimulationModel simulation, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        var bag = hero.Belongings;
        if (bag.EquippedArtifact1 == null) return;
        bool magic = BuffRules.HasBuff(hero.Buffs, BuffKind.ArtifactRecharge);
        float speed = WandAndRingRules.ComputeEnergyRechargeMultiplier(bag);
        foreach (var item in bag.EquippedArtifacts)
        {
            if (item.DefinitionId == AlchemistsToolkit) ArtifactRules.WarmUp(item, hero.MagicImmune);
            if (item.Cursed)
            {
                switch (item.DefinitionId)
                {
                    case EtherealChains when rng.NextInt(100) == 0:
                        BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Cripple, 10);
                        break;
                    case MasterThievesArmband when hero.Gold > 0 && rng.NextInt(5) == 0:
                        hero.Gold--;
                        break;
                    case DriedRose when rng.NextInt(100) == 0:
                        SpawnWraithsAround(runId, dungeon, floor, hero, actors, simulation, hero.Cell, 1, rng, feedback);
                        break;
                }
                continue;
            }
            if (hero.MagicImmune) continue;
            if (item.DefinitionId == DriedRose && floor.Mobs.Values.FirstOrDefault(m => m.IsAlive && m.Kind == MobKind.GhostHero) is { } ghost)
            {
                if (!floor.IsLocked && ghost.Hp < ghost.MaxHp)
                {
                    item.PartialCharge += ghost.MaxHp / 500f * speed;
                    while (item.PartialCharge > 1 && ghost.Hp < ghost.MaxHp)
                    {
                        ghost.Hp++;
                        item.PartialCharge--;
                    }
                }
                else item.PartialCharge = 0;
                if (magic) ghost.Hp = Math.Min(ghost.MaxHp, ghost.Hp + (int)(1.5f + item.Level / 3f));
                if (ghost.Hp == ghost.MaxHp) item.PartialCharge = 0;
                continue;
            }
            if (item.DefinitionId == ChaliceOfBlood && magic && !hero.Hunger.IsStarving)
            {
                float heal = 5 / ArtifactRules.ChaliceDelay(item);
                hero.Hp = Math.Min(hero.MaxHp, hero.Hp + (int)heal + (rng.NextFloat() < heal % 1 ? 1 : 0));
            }
            ArtifactRules.Recharge(item, !floor.IsLocked, speed, magic);
        }
    }

    private static void RollGrassLoot(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ItemInstance? sandals, int cell, IRandomStream rng)
    {
        if (sandals?.Cursed == true) return;
        int level = sandals?.Level + 1 ?? 0;
        int rank = hero.Belongings.Rank(PetrifiedSeed);
        if (sandals != null && !hero.MagicImmune)
            ArtifactRules.Trample(sandals, WandAndRingRules.ComputeEnergyRechargeMultiplier(hero.Belongings));
        if (rng.NextFloat() < 1 / (25f - level * 4) * (1 + .25f * Math.Max(0, rank - 1) / 3))
            AddToGroundHeap(floor, ItemInstance.Create(dungeon.AllocateItemId(runId),
                rank > 0 && rng.NextFloat() < TrinketRules.StoneChance(rank)
                    ? RunestoneRules.RollDefault(rng) : SeedRules.RollStandard(rng), 1, 0, true, false), cell);
        if (rng.NextFloat() < 1 / (6f - level / 2f) * (floor.Generation?.Feeling == SewerFeeling.Grass ? .5f : 1f))
            AddToGroundHeap(floor, ItemInstance.Create(dungeon.AllocateItemId(runId), Dewdrop, 1, 0, true, false), cell);
    }

    private static bool ChestInterference(HeroState hero, FloorRuntimeState floor, int cell, IRandomStream rng) =>
        floor.Heaps.TryGetValue(cell, out var heap) && heap.Kind switch
        {
            GroundHeapKind.LockedChest => KeyInterference(hero, floor, KeyKind.Golden, rng),
            GroundHeapKind.CrystalChest => KeyInterference(hero, floor, KeyKind.Crystal, rng),
            _ => false
        };

    private static bool KeyInterference(HeroState hero, FloorRuntimeState floor, KeyKind key, IRandomStream rng)
    {
        if (hero.Belongings.Artifact(SkeletonKey) is not { Cursed: true } || hero.KeyRing.GetCount(floor.Depth, key) <= 0 ||
            rng.NextInt(6) == 0) return false;
        BuffRules.AffectHunger(hero.Hunger, -4, hero.MaxHp, hero.Buffs);
        return true;
    }
}
