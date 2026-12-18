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
    private (bool, float, bool, string?, string?) EscapeVault(RunId runId, DungeonModel dungeon, HeroState hero,
        FloorRuntimeState floor, ActorModel actors, SimulationModel simulation, HeroIntent intent, List<DungeonFeedbackEvent> feedback)
    {
        var temporary = hero.Belongings;
        if (hero.Deposit is not { } deposit || hero.Quests.VaultScore != null ||
            temporary.FindInBackpack(intent.ItemId)?.DefinitionId != EscapeCrystal ||
            floor.Vault is not { } site || !site.Valid(floor.FloorId, floor.Size) ||
            !dungeon.TryGetFloor(floor.Depth, out var city) || !city.Size.IsInteriorCell(site.ReturnCell) ||
            (city.GetCachedFlags()[site.ReturnCell] & TerrainFlags.Passable) == 0 || FindAliveMobAt(city, site.ReturnCell) != null)
            return (false, 0, false, RunReasonCodes.InvalidTarget, "没有可用的金库出口。");

        int score = site.Score(temporary);
        if (score < 50) return (false, 0, false, RunReasonCodes.InvalidTarget, "尚未离开金库入口。");
        ItemInstance? loot = null;
        if (intent.TargetItemId != 0)
        {
            var selected = temporary.FindOwnedAnywhere(intent.TargetItemId);
            if (selected == null || !VaultSite.CanKeep(score, selected) ||
                selected.Artifact != null && !deposit.Gear.CanClaimArtifact(selected.DefinitionId, selected.ItemId))
                return (false, 0, false, RunReasonCodes.InvalidTarget, "当前得分不足以带出这件物品。");
            loot = selected.DefinitionId == MagesStaff
                ? ItemInstance.Create(selected.ItemId, selected.ImbuedWandId!, 1, Math.Max(0, selected.Level - 1), true, false)
                : selected.CloneWithNewId(selected.ItemId, selected.Definition.Category == ItemCategory.MissileWeapon ? selected.Quantity : 1);
            loot.ContainerId = 0;
            if (loot.Seal != null) SealRules.Detach(loot, 0);
            if (loot.Artifact is { } state)
                loot.Artifact = state with { Timer = 0, Active = false, Warning = false, DelayedPresses = default, Awareness = default };
        }
        hero.SwitchEquipment(deposit.Gear);
        hero.Deposit = null;
        hero.Gold = deposit.Gold;
        hero.AlchemyEnergy = deposit.Energy;
        hero.Quests = hero.Quests with { VaultScore = score };
        hero.Buffs.Clear();
        hero.Hunger.Level = hero.Hunger.PartialDamage = hero.Hunger.PartialRegen = 0;
        hero.Trinkets.Pending = null;
        hero.UpdateMaxHpForRingsAndLevel(false);
        hero.Hp = hero.MaxHp;
        hero.Cell = site.ReturnCell;
        hero.JustMovedThroughDoor = false;
        dungeon.SetCurrentFloor(runId, city.FloorId);
        if (loot != null && !hero.Belongings.TryCollect(loot)) PlaceLooseItem(city, loot, hero.Cell);
        RebuildActorScheduleForCurrentFloor(runId, simulation, actors, dungeon);
        RecomputeHeroFov(city, hero);
        dungeon.AppendLog(runId, $"你离开了金库，获得 _{score}_ 分。");
        feedback.Add(new(DungeonFeedbackKind.FloorChanged, hero.Cell, hero.Cell, city.Depth, "离开金库"));
        return (true, 0, true, null, null);
    }
}
