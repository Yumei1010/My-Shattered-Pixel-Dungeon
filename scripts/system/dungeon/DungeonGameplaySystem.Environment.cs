/*
 * Fall, Heap, Fire, Foliage, Shadows, SewerLevel and MagicalFireRoom.EternalFire rules adapted from Shattered Pixel Dungeon, 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    // SacrificialFire 在怪物移动后标记祭坛中心及其八邻格。入圈时闪光，英雄死亡时检查标记。
    private static void MarkSacrifices(FloorRuntimeState floor, HeroState hero, List<DungeonFeedbackEvent> feedback)
    {
        if (floor.SacrificePrize is not { } altar || floor.SacrificeRemaining <= 0) return;
        HashSet<ActorId> current = [];
        void Mark(ActorId id, int cell)
        {
            if (floor.Size.ChebyshevDistance(altar.Cell, cell) > 1) return;
            current.Add(id);
            if (floor.SacrificeMarks?.Contains(id) != true && floor.Visibility.IsVisible(cell))
                feedback.Add(new(DungeonFeedbackKind.SacrificeMarked, altar.Cell, cell));
        }
        Mark(hero.ActorId, hero.Cell);
        foreach (var mob in floor.Mobs.Values)
            if (mob.IsAlive) Mark(mob.ActorId, mob.Cell);
        floor.SacrificeMarks = current;
    }

    private static bool TouchesNonAlly(FloorRuntimeState floor, HeroState hero) =>
        floor.Mobs.Values.Any(m => m.IsAlive && !m.IsHeroAlly && floor.Size.AreAdjacent(hero.Cell, m.Cell));

    // Foliage 在同刻英雄行动之后、怪物感知之前生效。Shadows 在怪物行动后再扣一拍。
    private static void TickFoliage(FloorRuntimeState floor, HeroState hero, List<DungeonFeedbackEvent> feedback,
        ref float nextTick)
    {
        nextTick += 1f;
        bool inside = false;
        foreach (int cell in floor.Foliage)
        {
            inside |= cell == hero.Cell;
            if (floor.Terrain[cell] != TerrainType.Embers) continue;
            if (floor.LiquidFire.ContainsKey(cell) || Neighbors(floor.Size, cell).Any(floor.LiquidFire.ContainsKey)) continue;
            floor.SetTerrain(cell, TerrainType.Grass);
        }
        if (!inside || TouchesNonAlly(floor, hero)) return;
        bool attaching = !BuffRules.HasBuff(hero.Buffs, BuffKind.Shadows);
        BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Shadows, 2);
        if (!attaching) return;
        RecomputeHeroFov(floor, hero);
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, hero.Cell, hero.Cell)
            { EffectBuff = BuffKind.Shadows });
    }

    // 结算会移除物品或触发连锁。只遍历本次开始时的堆，从最后放下的一件开始。
    private static GroundItemState[] SnapshotHeapTopFirst(FloorRuntimeState floor, int cell)
    {
        var heap = floor.Items.Where(i => i.Cell == cell).ToArray();
        Array.Reverse(heap);
        return heap;
    }

    // 普通地面堆才受火冻影响。未开的箱、墓和遗骸内容由 floor.Heaps 另行持有。
    private void BurnGroundItems(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, int cell, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        if (floor.Terrain[cell] == TerrainType.Water) return;
        WitherPlant(runId, dungeon, floor, cell, rng, feedback);
        BurnGroundHeap(runId, dungeon, floor, cell, rng, feedback);
    }

    private void BurnGroundHeap(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, int cell,
        IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        foreach (var item in SnapshotHeapTopFirst(floor, cell))
        {
            if (ItemCatalog.Get(item.DefinitionId).Category == ItemCategory.Bomb && floor.Items.Remove(item))
            {
                ExplodeAt(runId, dungeon, floor, dungeon.Hero!, actorModel, cell, rng, feedback, item.DefinitionId);
                if (ConsumableRules.Destructive(item.DefinitionId)) break;
            }
            else if (item.DefinitionId is ItemDefinitionId.MysteryMeat or ItemDefinitionId.FrozenCarpaccio)
                ReplaceMeat(runId, dungeon, floor, item, ItemDefinitionId.ChargrilledMeat);
            else if (item.DefinitionId == ItemDefinitionId.Dewdrop ||
                ItemCatalog.Get(item.DefinitionId).Category == ItemCategory.Scroll && item.DefinitionId != ItemDefinitionId.ScrollUpgrade)
                floor.Items.Remove(item);
        }
    }

    // 原版从左到右、从上到下检查火线。检测到冰水时，左邻和上邻已经受热，
    // 右邻和下邻不再由该格引燃。扫完后才整段熄灭，不改变墙外普通火。
    private static HashSet<int> UpdateFireBarrier(FloorRuntimeState floor)
    {
        var exposed = new HashSet<int>();
        int width = floor.Size.Width;
        bool clear = false;
        foreach (int cell in floor.EternalFire)
        {
            exposed.Add(cell - 1);
            exposed.Add(cell - width);
            if (floor.Terrain[cell] == TerrainType.Water ||
                floor.Freezing.Keys.Any(n => floor.Size.ChebyshevDistance(cell, n) <= 1))
            {
                floor.Freezing.Remove(cell);
                clear = true;
                continue;
            }
            floor.LiquidFire[cell] = 4;
            exposed.Add(cell);
            exposed.Add(cell + 1);
            exposed.Add(cell + width);
        }
        if (clear) floor.ExtinguishBarrier();
        return exposed;
    }

    private void ApplyEternalFire(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        HashSet<int> exposed, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        const int duration = 4;
        foreach (int cell in exposed.Order())
        {
            if (!floor.Size.IsInteriorCell(cell)) continue;
            if ((floor.GetCachedFlags()[cell] & TerrainFlags.Flammable) != 0)
                floor.LiquidFire.TryAdd(cell, 4);
            if (FindAliveMobAt(floor, cell) is { } mob) WakeAndLockIfBoss(runId, dungeon, floor, hero, mob, feedback);
            IgniteOccupants(runId, dungeon, floor, hero, cell, cell, rng, feedback, duration, duration);
            if (floor.Terrain[cell] is not (TerrainType.EmptySp or TerrainType.Water) && floor.Items.Any(i => i.Cell == cell))
                BurnGroundHeap(runId, dungeon, floor, cell, rng, feedback);
        }
    }

    // Fire.evolve 按列扫描。蔓延格立即点燃角色和物堆，从下回合才开始递减和向外蔓延。
    private void EvolveFire(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        HashSet<int>? exposed, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        var fire = floor.LiquidFire;
        var burning = fire.Keys.ToHashSet();
        burning.ExceptWith(floor.EternalFire);
        if (burning.Count == 0) return;

        int width = floor.Size.Width;
        bool Flammable(int cell) => (floor.GetCachedFlags()[cell] & TerrainFlags.Flammable) != 0;
        var cells = new HashSet<int>(burning);
        foreach (int cell in burning)
            foreach (int next in new[] { cell - 1, cell + 1, cell - width, cell + width })
                if (floor.Size.IsInteriorCell(next) && Flammable(next)) cells.Add(next);

        float duration = MathF.Max(2f, BuffRules.BurningDuration * WandAndRingRules.ComputeElementsPowerMultiplier(hero.Belongings));
        foreach (int cell in cells.OrderBy(n => n % width).ThenBy(n => n))
        {
            bool spread = !burning.Contains(cell);
            if (spread)
            {
                if (floor.Freezing.ContainsKey(cell) || !Flammable(cell)
                    || !(burning.Contains(cell - 1) || burning.Contains(cell + 1)
                         || burning.Contains(cell - width) || burning.Contains(cell + width))) continue;
                fire.TryAdd(cell, 4);
            }
            else if (floor.Freezing.Remove(cell))
            {
                burning.Remove(cell);
                fire.Remove(cell);
                continue;
            }

            exposed?.Remove(cell);
            if (FindAliveMobAt(floor, cell) is { } mob)
                WakeAndLockIfBoss(runId, dungeon, floor, hero, mob, feedback);
            IgniteOccupants(runId, dungeon, floor, hero, cell, cell, rng, feedback, duration, (int)BuffRules.BurningDuration);
            // 水会洗掉身上的燃烧，但不能抹掉液火本身。水中的地面堆仍受热。
            BurnGroundHeap(runId, dungeon, floor, cell, rng, feedback);
            WitherPlant(runId, dungeon, floor, cell, rng, feedback);
            if (spread || !fire.ContainsKey(cell) || --fire[cell] > 0) continue;
            fire.Remove(cell);
            if (Flammable(cell))
                floor.SetTerrain(cell, floor.Terrain[cell] switch
                {
                    TerrainType.RegionDeco => TerrainType.Water,
                    TerrainType.RegionDecoAlt => TerrainType.EmptySp,
                    _ => TerrainType.Embers
                });
        }
    }

    private void TickHeatAndCold(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        IRandomStream rng, List<DungeonFeedbackEvent> feedback, bool tickCold)
    {
        var exposed = floor.EternalFire.IsEmpty ? null : UpdateFireBarrier(floor);
        if (floor.LiquidFire.Count > 0)
            EvolveFire(runId, dungeon, floor, hero, exposed, rng, feedback);
        if (tickCold && floor.Freezing.Count > 0)
            TickFreezing(runId, dungeon, floor, hero, rng, feedback);
        if (exposed != null)
            ApplyEternalFire(runId, dungeon, floor, hero, exposed, rng, feedback);
    }

    private void TickFreezing(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        var cold = floor.Freezing;
        var chain = new Queue<(string Id, int Cell)>();
        foreach (int n in cold.Keys.ToArray())
        {
            // 首冻可能打碎背包里的净化药剂，清掉本轮尚未访问的格子。
            if (!cold.TryGetValue(n, out int turns)) continue;
            if (turns == 1) cold.Remove(n);
            else cold[n] = turns - 1;
            var target = FindAliveMobAt(floor, n);
            var buffs = n == hero.Cell ? hero.Buffs : target?.Kind == MobKind.RatKing ? null : target?.Buffs;
            if (buffs != null && !BuffRules.IsImmuneToElementalHazard(buffs, BuffKind.Frost))
            {
                if (!BuffRules.HasBuff(buffs, BuffKind.Chill) && !BuffRules.HasBuff(buffs, BuffKind.Frost)
                    && target != null)
                    WakeAndLockIfBoss(runId, dungeon, floor, hero, target, feedback);
                if (BuffRules.HasBuff(buffs, BuffKind.Frost))
                    BuffRules.AffectDuration(buffs, BuffKind.Frost, 2);
                else
                {
                    BuffRules.RemoveBuff(buffs, BuffKind.Burning);
                    var chill = BuffRules.AffectDuration(buffs, BuffKind.Chill, floor.Terrain[n] == TerrainType.Water ? 5 : 3);
                    if (chill?.Remaining >= 10)
                    {
                        BuffRules.RemoveBuff(buffs, BuffKind.Chill);
                        BuffRules.ApplyDurationBuff(buffs, BuffKind.Frost, BuffRules.FrostDuration);
                        if (n == hero.Cell) FreezeBackpackItem(runId, dungeon, floor, hero, rng, feedback);
                    }
                }
            }
            FreezeGroundItems(runId, dungeon, floor, n, chain);
        }
        ResolveBrokenPotions(runId, dungeon, floor, hero, rng, feedback, chain);
    }

    // 首次冻结只抽主背包中非唯一药瓶和生肉。
    private void FreezeBackpackItem(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        var bag = hero.Belongings;
        var candidates = bag.Backpack.Where(i => i.ContainerId == 0 && (i.DefinitionId == ItemDefinitionId.MysteryMeat
            || i.Definition.Category == ItemCategory.Potion && !PotionRules.Unique(i.DefinitionId))).ToArray();
        if (candidates.Length == 0) return;
        var item = candidates[rng.NextInt(candidates.Length)];
        if (!bag.TryConsumeOneFromBackpack(item.ItemId, out _))
            throw new InvalidOperationException("Frozen item is missing from the backpack.");
        if (item.DefinitionId == ItemDefinitionId.MysteryMeat)
        {
            var meat = ItemInstance.Create(dungeon.AllocateItemId(runId), ItemDefinitionId.FrozenCarpaccio, 1, 0, true, false);
            if (!bag.TryCollect(meat)) PlaceLooseItem(floor, meat, hero.Cell);
        }
        else ShatterPotionAtCell(runId, dungeon, floor, hero, item.DefinitionId, hero.Cell, rng, feedback);
    }

    private static void ReplaceMeat(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, GroundItemState original, string product)
    {
        var cooked = ItemInstance.Create(dungeon.AllocateItemId(runId), product, original.Quantity, 0, true, false);
        floor.Items.Remove(original);
        AddToGroundHeap(floor, cooked, original.Cell);
    }

    // 每堆药瓶先离开地面，再入队一次。相邻冰霜药剂互相覆盖时也不会重复碎裂。
    private static void FreezeGroundItems(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, int cell,
        Queue<(string Id, int Cell)> chain)
    {
        foreach (var item in SnapshotHeapTopFirst(floor, cell))
        {
            item.FuseTurns = 0;
            if (item.DefinitionId == ItemDefinitionId.MysteryMeat)
                ReplaceMeat(runId, dungeon, floor, item, ItemDefinitionId.FrozenCarpaccio);
            else if (!PotionRules.Unique(item.DefinitionId) && ItemCatalog.Get(item.DefinitionId).Category == ItemCategory.Potion)
            {
                floor.Items.Remove(item);
                chain.Enqueue((item.DefinitionId, cell));
            }
        }
    }

    private void FreezeGroundItems(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        int cell, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        if (!floor.Items.Any(i => i.Cell == cell)) return;
        var chain = new Queue<(string Id, int Cell)>();
        FreezeGroundItems(runId, dungeon, floor, cell, chain);
        ResolveBrokenPotions(runId, dungeon, floor, hero, rng, feedback, chain);
    }

    private static bool IsFalling(FloorRuntimeState floor, HeroState hero) =>
        floor.PitTriggered || floor.Terrain[hero.Cell] == TerrainType.Chasm && !BuffRules.HasBuff(hero.Buffs, BuffKind.Levitation);

    private static void PlaceLooseItem(FloorRuntimeState floor, ItemInstance item, int cell)
    {
        if (floor.Terrain[cell] == TerrainType.Chasm && floor.Depth < 5)
            floor.FallingItems.Add(GroundItemState.FromItemInstance(item, cell));
        else
            AddToGroundHeap(floor, item, cell);
    }

    private static void AddToGroundHeap(FloorRuntimeState floor, ItemInstance item, int cell)
    {
        if (item.Definition.Stackable)
        {
            var stack = floor.Items.FirstOrDefault(i => !i.IsLit && i.Cell == cell && i.DefinitionId == item.DefinitionId &&
                i.Quantity <= int.MaxValue - item.Quantity && i.ToItemInstance().CanStackWith(item));
            if (stack != null)
            {
                var merged = stack.ToItemInstance();
                int plain = merged.MergeStack(item);
                stack.Quantity = item.DefinitionId == ItemDefinitionId.Dewdrop ? 1 : merged.Quantity;
                stack.Durability = merged.Durability;
                stack.Modifier = merged.Modifier;
                stack.Bonuses = merged.Bonuses;
                stack.Cursed = merged.Cursed;
                stack.CopyKnowledge(merged);
                floor.Items.Remove(stack);
                if (stack.Quantity > 0) Place(stack);
                // Heap.drop 在涂药堆之后放回普通镖，继续在原格合堆，不能覆盖母堆 ID。
                if (plain > 0)
                    AddToGroundHeap(floor, ItemInstance.Create(item.ItemId, ItemDefinitionId.Dart, plain, 0, true, false), cell);
                return;
            }
        }
        Place(GroundItemState.FromItemInstance(item, cell));

        // Heap.drop 的露珠与花瓣即使是合并后重新落地，也沉到同格物品下方。
        void Place(GroundItemState entry)
        {
            int bottom = entry.DefinitionId is ItemDefinitionId.Dewdrop or ItemDefinitionId.RosePetal
                ? floor.Items.FindIndex(i => i.Cell == cell) : -1;
            if (bottom < 0) floor.Items.Add(entry);
            else floor.Items.Insert(bottom, entry);
        }
    }

    private static void CleanseInWater(FloorRuntimeState floor, HeroState hero)
    {
        if (floor.Terrain[hero.Cell] != TerrainType.Water) return;
        BuffRules.RemoveBuff(hero.Buffs, BuffKind.Burning);
        BuffRules.RemoveBuff(hero.Buffs, BuffKind.Ooze);
    }

    private void PressGround(RunId runId, DungeonModel dungeon, FloorRuntimeState floor,
        HeroState hero, ActorModel actors, SimulationModel simulation, int cell,
        IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        if (!BuffRules.HasBuff(hero.Buffs, BuffKind.Levitation))
            TrampleGrass(runId, dungeon, floor, hero, cell, rng, feedback);
        CleanseInWater(floor, hero);
        TryTriggerWellForHero(runId, dungeon, floor, hero, cell, feedback);
        TryTriggerPlantAtCell(runId, dungeon, floor, hero, actors, simulation, cell, rng, feedback);
        if (hero.IsAlive)
            TryTriggerTrapAtCell(runId, dungeon, floor, hero, actors, cell, rng, feedback);
    }

    private static List<int> LandingCells(FloorRuntimeState floor)
    {
        var occupied = BuildOccupiedMobMask(floor);
        var flags = floor.GetCachedFlags();
        var cells = new List<int>();
        for (int cell = 0; cell < flags.Length; cell++)
        {
            if (floor.Size.IsInteriorCell(cell) && cell != floor.EntranceCell && cell != floor.ExitCell
                && (flags[cell] & (TerrainFlags.Passable | TerrainFlags.Solid)) == TerrainFlags.Passable
                && !occupied[cell]
                && !floor.Traps.ContainsKey(cell) && !floor.Plants.ContainsKey(cell)
                && !floor.Heaps.ContainsKey(cell))
                cells.Add(cell);
        }
        return cells;
    }

    private static int PickLanding(FloorRuntimeState floor, List<int> cells, DungeonRoom? pit, IRandomStream rng)
    {
        if (pit is { } room)
        {
            var interior = cells.FindAll(cell =>
            {
                var p = floor.Size.CellToPoint(cell);
                return room.ContainsInterior(p.X, p.Y);
            });
            if (interior.Count > 0) cells = interior;
        }
        return cells[rng.NextInt(cells.Count)];
    }

    private void ApplyFall(RunId runId, DungeonModel dungeon, HeroState hero, ActorModel actors,
        SimulationModel simulation, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        if (BuffRules.GetBuff(hero.Buffs, BuffKind.FeatherFall) is { } feather)
        {
            feather.Remaining -= 10f;
            if (feather.IsExpired) hero.Buffs.Remove(feather);
            return;
        }
        // Chasm.heroLand 在落地时立即占格，不能等下一次按键才踩草。
        PressGround(runId, dungeon, dungeon.CurrentFloor, hero, actors, simulation, hero.Cell, rng, feedback);
        if (!hero.IsAlive) return;
        var bleed = MathF.Round(hero.MaxHp / (6f + 6f * hero.Hp / hero.MaxHp), MidpointRounding.AwayFromZero);
        BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Cripple, 10f);
        BuffRules.ApplyBleeding(hero.Buffs, bleed, rng);
        var half = hero.Hp / 2;
        var damage = ApplyHeroDamage(hero, rng.NormalIntRange(half, Math.Max(half, hero.MaxHp / 4)), out var damageBeat);
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffDamage, hero.Cell, hero.Cell, damage, $"坠落 -{damage}") { HeroDamage = damageBeat, DamageSource = DungeonDamageSource.Fall });
        if (hero.IsAlive) return;
        FatalDamage(runId, dungeon, "你在坠落中丧生。", hero.Cell, feedback);
        if (!hero.IsAlive) simulation.MarkTerminated(runId, SimulationPhase.Stopped);
    }
}
