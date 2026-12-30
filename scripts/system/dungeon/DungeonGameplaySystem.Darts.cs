/*
 * Shattered Pixel Dungeon 4.0.3, items/weapon/missiles/darts, 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    private static void DropReturnedDarts(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero, int count) =>
        PlaceLooseItem(floor, ItemInstance.Create(dungeon.AllocateItemId(runId), ItemDefinitionId.Dart, count, 0, true, false), hero.Cell);

    private static (bool, float, bool, string?, string?) ConvertDarts(
        RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero, HeroIntent intent)
    {
        var bag = hero.Belongings;
        var darts = bag.FindInBackpack(intent.ItemId);
        if (darts == null || intent.Quantity is not (0 or 1))
            return (false, 0f, false, RunReasonCodes.InvalidTarget, "请选择背包中的飞镖。");

        bool all = intent.Quantity == 0;
        int count;
        string output;
        if (intent.Kind == HeroIntentKind.TipDarts)
        {
            var seed = bag.FindInBackpack(intent.TargetItemId);
            if (darts.DefinitionId != ItemDefinitionId.Dart || seed == null ||
                DartRules.TipForSeed(seed.DefinitionId) is not { } tip)
                return (false, 0f, false, RunReasonCodes.InvalidTarget, "请选择普通飞镖和种子。");
            count = (int)Math.Min(darts.Quantity, all ? 2L * seed.Quantity : 2L);
            output = tip;
            bag.ConsumeForConversion(seed, count / 2 + count % 2);
        }
        else
        {
            if (!DartRules.IsTipped(darts.DefinitionId) || intent.TargetItemId != 0)
                return (false, 0f, false, RunReasonCodes.InvalidTarget, "只有涂药飞镖可以清洗。");
            count = all ? darts.Quantity : 1;
            output = ItemDefinitionId.Dart;
            darts.Durability = EquipmentRules.MaxMissileDurability;
        }

        bag.ConsumeForConversion(darts, count);
        var product = ItemInstance.Create(dungeon.AllocateItemId(runId), output, count, 0, true, false);
        var collected = bag.TryCollect(product, out _, n => DropReturnedDarts(runId, dungeon, floor, hero, n));
        if (!collected) PlaceLooseItem(floor, product, hero.Cell);
        var location = collected ? "已收入背包" : "已落在脚下";
        dungeon.AppendLog(runId, $"_{product.Definition.NameZh}_ ×{count} {location}。");
        dungeon.TouchMutation(runId);
        return (true, 1f, false, null, null);
    }

    private int ApplyDartHit(string id, HeroState hero, MobState mob, FloorRuntimeState floor, IRandomStream rng)
    {
        int depth = floor.Depth;
        var buffs = mob.Buffs;
        switch (id)
        {
            case ItemDefinitionId.AdrenalineDart:
                BuffRules.ApplyDurationBuff(buffs, BuffKind.Cripple, 5f);
                break;
            case ItemDefinitionId.BlindingDart:
                BuffRules.AffectDuration(buffs, BuffKind.Blindness, 10f);
                break;
            case ItemDefinitionId.ChillingDart:
                BuffRules.ApplyDurationBuff(buffs, BuffKind.Chill, floor.Terrain[mob.Cell] == TerrainType.Water ? 10f : 6f);
                break;
            case ItemDefinitionId.CleansingDart:
                buffs.RemoveAll(b => b.Kind is BuffKind.Healing or BuffKind.Bless or BuffKind.Haste
                    or BuffKind.Invisibility or BuffKind.BlobImmunity or BuffKind.Levitation
                    or BuffKind.MindVision or BuffKind.Recharging or BuffKind.MagicCharge);
                mob.AiState = MobAiState.Wandering;
                mob.SawHeroLastTurn = false;
                mob.TargetCell = -1;
                break;
            case ItemDefinitionId.DisplacingDart:
                DisplaceWithDart(floor, hero, mob);
                break;
            case ItemDefinitionId.HealingDart:
                BuffRules.CureByHealingPotion(buffs);
                buffs.RemoveAll(b => b.Kind is BuffKind.Cripple or BuffKind.Blindness);
                BuffRules.ApplyHealing(buffs, mob.MaxHp / 2 + 30, 0.25f);
                break;
            case ItemDefinitionId.HolyDart:
                if (mob.Kind is MobKind.Goo or MobKind.Mimic or MobKind.GoldenMimic or MobKind.Wraith)
                    return rng.NormalIntRange(10 + depth / 3, 20 + depth / 3);
                BuffRules.AffectDuration(buffs, BuffKind.Bless, 30f);
                break;
            case ItemDefinitionId.IncendiaryDart:
                BuffRules.ApplyBurning(buffs);
                break;
            case ItemDefinitionId.ParalyticDart:
                BuffRules.ApplyDurationBuff(buffs, BuffKind.Paralysis, 5f);
                break;
            case ItemDefinitionId.PoisonDart:
                BuffRules.ApplyPoison(buffs, 4 + depth / 2);
                break;
            case ItemDefinitionId.RotDart:
                int initial = mob.IsBoss ? Math.Max(1, depth / 3) : depth;
                BuffRules.ApplyDurationBuff(buffs, BuffKind.Corrosion, mob.IsBoss ? 5 : 10, 2 * initial);
                break;
            case ItemDefinitionId.ShockingDart:
                return rng.NormalIntRange(5 + depth / 4, 10 + depth / 4);
            default:
                throw new InvalidOperationException($"Unknown dart effect '{id}'.");
        }
        return 0;
    }

    private void DisplaceWithDart(FloorRuntimeState floor, HeroState hero, MobState mob)
    {
        if (mob.Immovable) return;
        var flags = floor.GetCachedFlags();
        var passable = new bool[floor.Size.Length];
        for (int i = 0; i < passable.Length; i++)
            passable[i] = (flags[i] & (TerrainFlags.Passable | TerrainFlags.Avoid)) != 0;
        var distances = _pathfinder.BuildDistanceMap(floor.Size, hero.Cell, passable, 10);
        int best = -1, nearest = int.MaxValue;
        bool visible = false;
        for (int i = 0; i < passable.Length; i++)
        {
            if (distances[i] is < 8 or > 10 || (flags[i] & TerrainFlags.Passable) == 0 ||
                FindAliveMobAt(floor, i) != null) continue;
            bool seen = floor.Visibility.IsVisible(i);
            int distance = floor.Size.EuclideanDistanceSquared(mob.Cell, i);
            if (visible && !seen || visible == seen && distance >= nearest) continue;
            best = i;
            nearest = distance;
            visible = seen;
        }
        if (best < 0) return;
        mob.Cell = best;
        BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.DartAwareness, 5f);
    }
}
