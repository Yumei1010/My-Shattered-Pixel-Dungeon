/*
 * Shattered Pixel Dungeon 4.0.3, items/potions and items/potions/exotic,
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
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
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    // 未鉴定时先扣一瓶再选取。续选只接受 ResolvePotion，重复提交不能消耗同一栈的下一瓶。
    private (bool, float, bool, string?, string?) ChoosePotion(RunId runId, DungeonModel dungeon,
        FloorRuntimeState floor, HeroState hero, IRandomStream rng, string id,
        HeroIntent intent, List<DungeonFeedbackEvent> feedback)
    {
        var bag = hero.Belongings;
        bool pending = hero.PendingPotion != null;
        bool noTarget = intent.TargetItemId == 0 && intent.TargetCell == -1 && intent.TalentTier == 0;
        bool reveal = !pending && !bag.IsTypeIdentified(id) && noTarget && !intent.DiscardPotion
            && (id != PotionDivineInspiration || hero.Warrior.InspiredTiers != 15);
        var item = bag.FindOwnedAnywhere(intent.TargetItemId);
        bool valid = id switch
        {
            PotionMastery => intent.TargetCell == -1 && intent.TalentTier == 0 && item != null
                && EquipmentBonuses.CanApplyMastery(item),
            PotionDragonsBreath => intent.TargetItemId == 0 && intent.TalentTier == 0 &&
                (uint)intent.TargetCell < floor.Size.Length && intent.TargetCell != hero.Cell,
            PotionDivineInspiration => intent.TargetCell == -1 && intent.TargetItemId == 0 &&
                hero.Warrior.CanInspire(intent.TalentTier),
            _ => false
        };
        bool discard = intent.DiscardPotion && pending && noTarget && id != PotionDivineInspiration;
        if (!reveal && !discard && (!valid || intent.DiscardPotion))
            return (false, 0, false, RunReasonCodes.InvalidTarget, "请为合剂选择有效目标。");

        if (!pending && !bag.TryConsumeOneFromBackpack(intent.ItemId, out _))
            return (false, 0, false, RunReasonCodes.InvalidTarget, "背包中找不到合剂。");
        var name = ItemCatalog.Get(id).NameZh;
        if (bag.MarkTypeIdentified(id))
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.ItemIdentified, hero.Cell, hero.Cell, 0, name));
        hero.PendingPotion = reveal ? new PendingPotion(intent.ItemId, id) : null;
        hero.JustMovedThroughDoor = false;
        dungeon.TouchMutation(runId);
        if (reveal) return (true, 0, false, null, null);
        if (intent.DiscardPotion)
        {
            dungeon.AppendLog(runId, $"你放弃了 _{name}_ 的效果。");
            return (true, EquipmentRules.PotionDrinkTime, false, null, null);
        }

        feedback.Add(new(DungeonFeedbackKind.PotionDrunk, hero.Cell, hero.Cell, Label: id));
        switch (id)
        {
            case PotionMastery:
                if (!EquipmentBonuses.TryApplyMastery(item!))
                    throw new InvalidOperationException("Mastery target changed during use.");
                break;
            case PotionDivineInspiration:
                hero.Warrior = hero.Warrior with { InspiredTiers = hero.Warrior.InspiredTiers | (1 << (intent.TalentTier - 1)) };
                break;
            case PotionDragonsBreath:
                BreatheFire(floor, hero, intent.TargetCell);
                break;
        }
        dungeon.AppendLog(runId, $"你饮下了 _{name}_。", new(AdventureAction.HistoryOnly));
        ApplyPotionTalent(hero, id, rng);
        return (true, EquipmentRules.PotionDrinkTime, false, null, null);
    }

    private static void CleanseAt(HeroState hero, FloorRuntimeState floor, int cell)
    {
        if (hero.Cell == cell)
        {
            BuffRules.Cleanse(hero.Buffs);
            BuffRules.AffectHunger(hero.Hunger, HeroHungerState.StarvingThreshold, hero.MaxHp);
        }
        else if (FindAliveMobAt(floor, cell) is { } mob)
            BuffRules.Cleanse(mob.Buffs);
    }

    private static void BreatheFire(FloorRuntimeState floor, HeroState hero, int target)
    {
        var size = floor.Size;
        int dx = target % size.Width - hero.Cell % size.Width;
        if (dx != 0) hero.FacingLeft = dx < 0;

        var cells = WandCone.DragonsBreath(size, floor.Terrain, hero.Cell, target, out _);
        var adjacent = new List<int>();
        bool Flammable(int cell) => (floor.GetCachedFlags()[cell] & TerrainFlags.Flammable) != 0;
        foreach (int cell in cells)
        {
            if (cell == hero.Cell || !size.IsInteriorCell(cell)) continue;
            if (floor.Terrain[cell] == TerrainType.Door) floor.SetTerrain(cell, TerrainType.OpenDoor);
            if (size.AreAdjacent(hero.Cell, cell) && !Flammable(cell)) adjacent.Add(cell);
            else SeedGas(floor.LiquidFire, cell, 5);

            var mob = FindAliveMobAt(floor, cell);
            if (mob != null && mob.Kind != MobKind.RatKing)
                BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Cripple, 5);
            if (mob != null && mob.Kind is not (MobKind.RatKing or MobKind.Piranha))
                BuffRules.ApplyBurning(mob.Buffs);
        }

        // 射线停在书架或路障前一格时，补点比近身空格更远的四邻可燃格。
        ReadOnlySpan<int> offsets = [-size.Width, -1, 1, size.Width];
        foreach (int cell in adjacent)
        foreach (int offset in offsets)
        {
            int next = cell + offset;
            if (size.IsInteriorCell(next) && Flammable(next) &&
                size.EuclideanDistanceSquared(next, hero.Cell) > size.EuclideanDistanceSquared(cell, hero.Cell))
                floor.LiquidFire.TryAdd(next, 5);
        }
    }
}
