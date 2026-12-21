/*
 * Shattered Pixel Dungeon 4.0.3, items/remains, items/quest, items/journal, items/TengusMask,
 * items/Amulet, journal/Document, sprites/ItemSpriteSheet, 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.simulation;
using MyShatteredPixelDungeon.scripts.simulation;
using MyShatteredPixelDungeon.scripts.world.generation;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    private static (bool, float, bool, string?, string?) QuestAction(RunId runId, DungeonModel dungeon,
        HeroState hero, FloorRuntimeState floor, ActorModel actors, HeroIntent intent)
    {
        var bag = hero.Belongings;
        var quest = hero.Quests;
        int cell = intent.TargetCell;
        if (!floor.Size.IsInteriorCell(cell) || floor.Size.ChebyshevDistance(hero.Cell, cell) != 1)
            return (false, 0, false, RunReasonCodes.InvalidTarget, "请先靠近目标。");
        var item = bag.FindOwnedAnywhere(intent.ItemId);
        var invalid = (false, 0f, false, RunReasonCodes.InvalidTarget, "任务条件不满足。");
        if (item == null) return invalid;
        switch (intent.Kind)
        {
            case HeroIntentKind.GiveWandmaker:
                if (quest.WandDelivered || floor.Wandmaker is not { } maker || !maker.Valid(floor.FloorId, floor.Size) ||
                    maker.Cell != cell || maker.Request != item.DefinitionId || intent.SlotIndex is not (0 or 1) ||
                    !bag.TryConsumeOneFromBackpack(item.ItemId, out _)) return invalid;
                if (item.DefinitionId == CorpseDust)
                {
                    foreach (var ghost in floor.Mobs.Values.Where(m => m.DustAttacks != null).ToArray())
                    {
                        actors.RemoveActor(runId, ghost.ActorId);
                        floor.Mobs.Remove(ghost.ActorId);
                        foreach (var missile in ghost.StuckMissiles) PlaceLooseItem(floor, missile, ghost.Cell);
                    }
                }
                hero.Quests = quest with { WandDelivered = true, DustPower = 0 };
                var reward = ItemInstance.Create(dungeon.AllocateItemId(runId),
                    intent.SlotIndex == 0 ? maker.FirstWand : maker.SecondWand, 1,
                    intent.SlotIndex == 0 ? maker.FirstLevel : maker.SecondLevel, true, false);
                if (!bag.TryCollect(reward)) PlaceLooseItem(floor, reward, hero.Cell);
                dungeon.AppendLog(runId, $"老杖匠送给你 _{reward.Definition.NameZh}_。");
                break;
            case HeroIntentKind.Mine:
                if (quest.SmithFavor != null || item.DefinitionId != Pickaxe ||
                    floor.FloorId is not { Branch: 1, Depth: >= 11 and <= 14 } ||
                    floor.Terrain[cell] is not (TerrainType.Wall or TerrainType.WallDeco or TerrainType.MineBoulder or TerrainType.MineCrystal))
                    return invalid;
                var terrain = floor.Terrain[cell];
                if (terrain == TerrainType.WallDeco)
                {
                    var ore = ItemInstance.Create(dungeon.AllocateItemId(runId), DarkGold, 1, 0, true, false);
                    if (!bag.TryCollect(ore)) PlaceLooseItem(floor, ore, hero.Cell);
                    dungeon.AppendLog(runId, "你挖出了一块暗金矿。");
                }
                else
                    foreach (int n in Neighbors(floor.Size, cell))
                        if (floor.Terrain[n] == TerrainType.MineCrystal) floor.SetTerrain(n, TerrainType.Empty);
                floor.SetTerrain(cell, terrain == TerrainType.MineCrystal ? TerrainType.Empty : TerrainType.EmptyDeco);
                break;
            case HeroIntentKind.GiveSmith:
                if (quest.SmithFavor != null || floor.Smith is not { } smith || smith.Cell != cell ||
                    !smith.Valid(floor.FloorId, floor.Size) || item.DefinitionId != Pickaxe) return invalid;
                bool cursed = item.Cursed;
                item.Cursed = false;
                if (!bag.TryDetachForGround(item.ItemId, 1, () => dungeon.AllocateItemId(runId), out var pick))
                {
                    item.Cursed = cursed;
                    return invalid;
                }
                pick!.Cursed = cursed;
                floor.SmithPickaxe = pick;
                int favor = smith.BossBeaten ? 1000 : 0;
                foreach (var gold in bag.Backpack.Where(i => i.DefinitionId == DarkGold).ToArray())
                {
                    favor += Math.Min(40, gold.Quantity) * 50;
                    bag.TrySplitOrRemoveFromBackpack(gold.ItemId, gold.Quantity, () => dungeon.AllocateItemId(runId), out _);
                }
                hero.Quests = quest with { SmithFavor = Math.Min(smith.BossBeaten ? 3000 : 2000, favor) };
                dungeon.AppendLog(runId, $"铁匠人情 +{hero.Quests.SmithFavor}。");
                break;
            case HeroIntentKind.OpenTokenDoor:
                if (hero.Deposit == null || quest.VaultScore != null || floor.Vault is not { Open: false } vault || vault.Door != cell ||
                    !vault.Valid(floor.FloorId, floor.Size) || item.DefinitionId != DwarfToken || item.Quantity < 10 ||
                    !bag.TrySplitOrRemoveFromBackpack(item.ItemId, item.Quantity, () => dungeon.AllocateItemId(runId), out _)) return invalid;
                floor.Vault = vault with { Open = true };
                floor.SetTerrain(cell, TerrainType.Empty);
                dungeon.AppendLog(runId, "徽记门打开了。");
                break;
            default: return invalid;
        }
        dungeon.TouchMutation(runId);
        return (true, intent.Kind == HeroIntentKind.Mine ? 1 : 0, false, null, null);
    }

    private static void CheckCandles(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ActorModel actors, SimulationModel simulation, IRandomStream rng)
    {
        if (hero.Quests.WandDelivered || floor.Wandmaker is not { Ritual: int center, Summoned: false } maker
            || !maker.Valid(floor.FloorId, floor.Size)) return;
        var candles = floor.Items.Where(i => i.DefinitionId == CeremonialCandle && maker.IsCandleCell(floor.Size, i.Cell)
            && !i.Hidden && !floor.Heaps.ContainsKey(i.Cell)).ToArray();
        foreach (var candle in candles) candle.Aflame = true;
        if (candles.Select(i => i.Cell).Distinct().Count() != 4) return;
        int spawn = center;
        if (hero.Cell == center || FindAliveMobAt(floor, center) != null)
        {
            var free = Neighbors(floor.Size, center).Where(c => hero.Cell != c && FindAliveMobAt(floor, c) == null
                && (floor.GetCachedFlags()[c] & (TerrainFlags.Passable | TerrainFlags.Avoid)) != 0).ToArray();
            if (free.Length == 0) return;
            spawn = free[rng.NextInt(free.Length)];
        }
        foreach (var candle in candles) floor.Items.Remove(candle);
        floor.Wandmaker = maker with { Summoned = true };
        SpawnQuestMob(runId, dungeon, floor, hero, actors, simulation, spawn, MobKind.NewbornFireElemental);
        dungeon.AppendLog(runId, "四支蜡烛燃尽了，新生火元素现身！");
    }

    private static void TickDust(RunId runId, DungeonModel dungeon, FloorRuntimeState floor,
        HeroState hero, ActorModel actors, SimulationModel simulation, IRandomStream rng)
    {
        if (hero.Belongings.CountByDefinition(CorpseDust) == 0)
        {
            if (hero.Quests.DustPower != 0) hero.Quests = hero.Quests with { DustPower = 0 };
            return;
        }
        int power = hero.Quests.DustPower + 1;
        int count = floor.Mobs.Values.Count(m => m.IsAlive && m.DustAttacks != null) + 1;
        int cost = Math.Min(49, count * count);
        if (power >= cost)
        {
            // CorpseDust 使用照明后的基础距离。魔眼和失明只影响可选格，不缩短召唤间距。
            int radius = (int)(HeroBaseSightDistance(floor, hero) / 3f + .5f);
            var visible = ComputeHeroFov(floor, hero, hero.Cell);
            var cells = Enumerable.Range(0, floor.Size.Length).Where(c => visible[c] &&
                (floor.GetCachedFlags()[c] & TerrainFlags.Solid) == 0 &&
                floor.Size.ChebyshevDistance(c, hero.Cell) > radius && FindAliveMobAt(floor, c) == null).ToArray();
            if (cells.Length == 0) power = Math.Min(power, 2 * count);
            else
            {
                SpawnQuestMob(runId, dungeon, floor, hero, actors, simulation, cells[rng.NextInt(cells.Length)], MobKind.Wraith);
                power -= cost;
            }
        }
        hero.Quests = hero.Quests with { DustPower = power };
    }

    private static void SpawnQuestMob(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ActorModel actors, SimulationModel simulation, int cell, MobKind kind)
    {
        var id = actors.AllocateActorId(runId);
        var mob = MobState.Create(id, kind, cell, floor.Depth);
        if (kind == MobKind.Wraith) mob.DustAttacks = 0;
        mob.TargetCell = hero.Cell;
        mob.SawHeroLastTurn = true;
        mob.NextBuffTickTime = MathF.Floor(simulation.Now) + 1;
        floor.Mobs[id] = mob;
        actors.RegisterActor(runId, id, simulation.Now, kind == MobKind.Wraith ? 2 : 1,
            ActorPriorities.Mob, dungeon.AllocateRegistrationOrder(runId));
    }
}
