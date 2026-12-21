/*
 * Shattered Pixel Dungeon 4.0.3, items/stones, items/Generator, items/bombs, items/Heap,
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
using MyShatteredPixelDungeon.scripts.world.visibility;
using MyShatteredPixelDungeon.scripts.model.simulation;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    private void TickBombs(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ActorModel actors, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        foreach (var bomb in floor.Items.Where(i => i.IsLit).OrderBy(i => i.ItemId).ToArray())
        {
            if (!floor.Items.Contains(bomb) || !bomb.IsLit) continue;
            if (bomb.NoiseCountdown is { } alert)
            {
                if (hero.Cell != bomb.Cell && FindAliveMobAt(floor, bomb.Cell) == null)
                {
                    if (alert <= 1)
                    {
                        foreach (var mob in floor.Mobs.Values.Where(IsEnemy))
                        {
                            mob.AiState = MobAiState.Wandering;
                            mob.TargetCell = bomb.Cell;
                        }
                        dungeon.AppendLog(runId, "噪音地雷发出响声，吸引附近的敌人。");
                        bomb.NoiseCountdown = 6;
                    }
                    else bomb.NoiseCountdown = alert - 1;
                    continue;
                }
            }
            else if (--bomb.FuseTurns > 0) continue;
            else if (bomb.DefinitionId == Noisemaker)
            {
                bomb.NoiseCountdown = 0;
                continue;
            }
            floor.Items.Remove(bomb);
            ExplodeAt(runId, dungeon, floor, hero, actors, bomb.Cell, rng, feedback, bomb.DefinitionId);
        }
    }

    // 先从地面摘除引爆物，再压入待处理栈。连锁先于外层伤害结算，避免深递归和重复触发。
    private void ExplodeAt(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ActorModel actors, int cell, IRandomStream rng, List<DungeonFeedbackEvent> feedback, string id = Bomb, bool conjured = false, bool spareAllies = false)
    {
        var pending = new Stack<(string Id, int Cell, (int Cell, MobState? Mob, bool Hero)[]? Targets)>();
        pending.Push((id, cell, null));
        while (pending.TryPop(out var blast))
        {
            if (blast.Targets != null)
            {
                ResolveBlast(runId, dungeon, floor, hero, actors, blast.Cell, rng, feedback, blast.Id, blast.Targets);
                continue;
            }
            int radius = ConsumableRules.Radius(blast.Id);
            bool destructive = ConsumableRules.Destructive(blast.Id);
            var area = blast.Id == ShrapnelBomb
                ? ShadowCaster.CastShadow(floor.Size, blast.Cell, TerrainRules.BuildLosBlockingMask(floor.GetCachedFlags()), radius)
                    .Select((visible, n) => visible ? n : -1).Where(n => n >= 0).ToArray()
                : StoneArea(floor, blast.Cell, radius, destructive).ToArray();
            if (!conjured) dungeon.AppendLog(runId, $"_{ItemCatalog.Get(blast.Id).NameZh}_ 爆炸了！");
            conjured = false;
            var targets = blast.Id == RegrowthBomb ? [] : area.Select(n =>
                (Cell: n, Mob: FindAliveMobAt(floor, n), Hero: n == hero.Cell)).Where(t => spareAllies ? t.Mob is { IsHeroAlly: false } : t.Hero || t.Mob != null).ToArray();
            pending.Push((blast.Id, blast.Cell, targets));
            if (!destructive) continue;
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
                foreach (var item in SnapshotHeapTopFirst(floor, n))
                {
                    var def = ItemCatalog.Get(item.DefinitionId);
                    if (def.Upgradable || def.Category is ItemCategory.MissileWeapon or ItemCategory.SpiritBow
                        or ItemCategory.Trinket or ItemCategory.Catalyst
                        or ItemCategory.Bag or ItemCategory.Waterskin or ItemCategory.Key or ItemCategory.Crown
                        || def.Category == ItemCategory.Quest && def.Id is not (GooBlob or MetalShard)
                        || def.Id is StoneOfEnchantment or ScrollUpgrade or ScrollEnchantment or SeedRotberry
                        || PotionRules.Unique(def.Id)) continue;
                    floor.Items.Remove(item);
                    if (def.Id == ShatteredPot) MoveBees(floor, n, null, item.Quantity);
                    if (def.Category == ItemCategory.Bomb) pending.Push((def.Id, n, null));
                    if (def.Category == ItemCategory.Potion) chain.Enqueue((def.Id, n));
                }
            }
            ResolveBrokenPotions(runId, dungeon, floor, hero, rng, feedback, chain);
        }
    }

    private void ResolveBlast(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ActorModel actors, int cell, IRandomStream rng, List<DungeonFeedbackEvent> feedback, string id,
        (int Cell, MobState? Mob, bool Hero)[] targets)
    {
        var source = id == ArcaneBomb ? DungeonDamageSource.Magic : DungeonDamageSource.Blast;
        foreach (var (position, mob, player) in targets)
        {
            if (player ? !hero.IsAlive : mob is not { IsAlive: true }) continue;
            int raw = rng.NormalIntRange(4 + floor.Depth, 12 + 3 * floor.Depth);
            int dr = id == ArcaneBomb ? 0 : player ? RollHeroArmorDr(hero, rng) : mob!.DrMax > 0 ? rng.NormalIntRange(0, mob.DrMax) : 0;
            int damage = Math.Max(0, raw - dr);
            if (id == FlashBangBomb || id == HolyBomb && mob?.Kind == MobKind.Wraith)
            {
                int extra = rng.NormalIntRange(4 + floor.Depth, 12 + 3 * floor.Depth);
                damage += id == HolyBomb ? (extra + 1) / 2 : (extra + 2) / 4;
                if (id == FlashBangBomb)
                    BuffRules.ApplyDurationBuff(player ? hero.Buffs : mob!.Buffs, BuffKind.Paralysis, BuffRules.ParalysisDuration);
            }
            if (damage == 0) continue;
            if (player)
            {
                int taken = ApplyHeroDamage(hero, damage, out var damageBeat);
                feedback.Add(new(DungeonFeedbackKind.BuffDamage, cell, position, taken, "爆炸") { HeroDamage = damageBeat, DamageSource = source });
                if (!hero.IsAlive)
                {
                    FatalDamage(runId, dungeon, "你被爆炸波及而死。", cell, feedback);
                }
            }
            else if (mob!.Kind is not (MobKind.Sheep or MobKind.RatKing))
            {
                if (mob.IsHiddenMimic) RevealHiddenMimic(runId, dungeon, floor, hero, mob, feedback);
                WakeAndLockIfBoss(runId, dungeon, floor, hero, mob, feedback);
                DamageMob(runId, dungeon, floor, mob, damage, feedback);
                feedback.Add(new(DungeonFeedbackKind.HeroAttackHit, cell, position, damage, "爆炸") { DamageSource = source });
                if (!mob.IsAlive) HandleMobDeath(runId, dungeon, floor, hero, mob, actors, rng, feedback);
            }
        }
        if (id is Bomb or DoubleBomb or ArcaneBomb or HolyBomb or FlashBangBomb or Noisemaker or ShrapnelBomb) return;
        if (id == WoollyBomb)
        {
            SpawnSheep(runId, dungeon, floor, hero, actors, RequireModel<SimulationModel>(), cell, 4,
                floor.IsBossFloor ? 20 : 200, rng, feedback);
            return;
        }
        var cells = StoneArea(floor, cell, ConsumableRules.Radius(id)).ToArray();
        if (id == RegrowthBomb)
        {
            Regrow(floor, hero, cells, rng);
            return;
        }
        foreach (int n in cells)
        {
            switch (id)
            {
                case Firebomb:
                    floor.LiquidFire[n] = Math.Max(floor.LiquidFire.GetValueOrDefault(n), floor.Terrain[n] == TerrainType.Chasm ? 2 : 10);
                    break;
                case FrostBomb:
                    floor.Freezing[n] = Math.Max(floor.Freezing.GetValueOrDefault(n), 10);
                    var buffs = n == hero.Cell ? hero.Buffs : FindAliveMobAt(floor, n)?.Buffs;
                    if (buffs != null && !BuffRules.IsImmuneToElementalHazard(buffs, BuffKind.Frost))
                    {
                        BuffRules.RemoveBuff(buffs, BuffKind.Burning);
                        BuffRules.AffectDuration(buffs, BuffKind.Frost, 2);
                    }
                    break;
                case SmokeBombItem:
                    floor.SmokeScreen[n] = floor.SmokeScreen.GetValueOrDefault(n) + 40;
                    break;
            }
        }
        if (id == SmokeBombItem)
            floor.SmokeScreen[cell] = floor.SmokeScreen.GetValueOrDefault(cell) + 1000 - 40 * cells.Length;
    }
}
