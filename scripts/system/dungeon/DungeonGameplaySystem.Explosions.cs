/*
 * Shattered Pixel Dungeon 4.0.3, items/stones, items/Generator, items/bombs/Bomb, items/Heap,
 * actors/mobs/npcs/Sheep, 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    // 在地形和药瓶改变占格前固定受击者。只处理爆炸前就在地面上的物品。
    private void ExplodeAt(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ActorModel actors, int cell, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        var area = StoneArea(floor, cell, 1, blast: true).ToArray();
        var targets = area.Select(n => (Cell: n, Mob: FindAliveMobAt(floor, n), Hero: n == hero.Cell)).ToArray();
        var chain = new Queue<(string Id, int Cell)>();
        foreach (int n in area)
        {
            if ((floor.GetCachedFlags()[n] & TerrainFlags.Flammable) != 0)
            {
                WitherPlant(runId, dungeon, floor, n, rng);
                floor.SetTerrain(n, TerrainType.Embers);
            }
            if (floor.Heaps.TryGetValue(n, out var heap))
            {
                if (heap.Kind is GroundHeapKind.Chest or GroundHeapKind.Skeleton)
                {
                    floor.Heaps.Remove(n);
                    foreach (var stored in heap.Items) AddToGroundHeap(floor, stored, n);
                }
                continue;
            }
            foreach (var item in floor.Items.Where(i => i.Cell == n).ToArray())
            {
                var def = ItemCatalog.Get(item.DefinitionId);
                if (def.Upgradable || def.Category is ItemCategory.MissileWeapon or ItemCategory.SpiritBow
                    or ItemCategory.Bag or ItemCategory.Waterskin or ItemCategory.Key or ItemCategory.Crown
                    || def.Id is StoneOfEnchantment or ScrollUpgrade or ScrollEnchantment or SeedRotberry
                    || PotionRules.Unique(def.Id)) continue;
                floor.Items.Remove(item);
                if (def.Category == ItemCategory.Potion) chain.Enqueue((def.Id, n));
            }
        }
        ResolveBrokenPotions(runId, dungeon, floor, hero, rng, feedback, chain);
        foreach (var (position, mob, player) in targets)
        {
            if (player ? !hero.IsAlive : mob is not { IsAlive: true }) continue;
            int raw = rng.NormalIntRange(4 + floor.Depth, 12 + 3 * floor.Depth);
            int dr = player ? RollHeroArmorDr(hero, rng) : mob!.DrMax > 0 ? rng.NormalIntRange(0, mob.DrMax) : 0;
            if (raw <= dr) continue;
            if (player)
            {
                int taken = WarriorRules.Absorb(hero, raw - dr);
                hero.Hp = Math.Max(0, hero.Hp - taken);
                feedback.Add(new(DungeonFeedbackKind.BuffDamage, cell, position, taken, "爆炸"));
                if (!hero.IsAlive)
                {
                    dungeon.MarkGameOver(runId, "你被爆炸波及而死。");
                    feedback.Add(new(DungeonFeedbackKind.HeroDied, cell, position, 0, "阵亡"));
                }
            }
            else if (mob!.Kind is not (MobKind.Sheep or MobKind.RatKing))
            {
                if (mob.IsHiddenMimic) RevealHiddenMimic(runId, dungeon, floor, hero, mob, feedback);
                WakeAndLockIfBoss(runId, dungeon, floor, hero, mob, feedback);
                mob.Hp = Math.Max(0, mob.Hp - (raw - dr));
                feedback.Add(new(DungeonFeedbackKind.HeroAttackHit, cell, position, raw - dr, "爆炸"));
                if (!mob.IsAlive) HandleMobDeath(runId, dungeon, floor, hero, mob, actors, rng, feedback);
            }
        }
    }
}
