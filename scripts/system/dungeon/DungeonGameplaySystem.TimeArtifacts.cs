/*
 * Shattered Pixel Dungeon 4.0.3, items/artifacts, actors/hero/Hero and actors/buffs/Invisibility,
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using System.Collections.Immutable;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    private float? UseTimeArtifact(RunId runId, DungeonModel dungeon, HeroState hero, FloorRuntimeState floor,
        ActorModel actors, SimulationModel simulation, IRandomStream rng, ItemInstance item, HeroIntent intent,
        List<DungeonFeedbackEvent> feedback)
    {
        if (intent.TargetItemId != 0 || intent.ScrollOption != 0) return null;
        int cell = intent.TargetCell;
        var state = item.Artifact!;
        if (cell == -1)
        {
            if (item.DefinitionId == CloakOfShadows && intent.Action == ArtifactAction.Stealth)
            {
                if (item.CurCharges == 0 && !state.Active) return null;
                item.Artifact = state with { Active = !state.Active, Timer = 0 };
                return state.Active ? 0f : 1f;
            }

            if (item.DefinitionId != TimekeepersHourglass) return null;
            if (state.Active)
            {
                if (intent.Action != ArtifactAction.Freeze) return null;
                item.Artifact = state with { Active = false, Timer = 0 };
                return 0;
            }
            if (item.CurCharges < 1 || intent.Action is not (ArtifactAction.Freeze or ArtifactAction.Stasis))
                return null;
            DispelStealth(hero);
            EndTimeBubble(runId, dungeon, floor, hero, actors, simulation, rng, feedback);
            if (intent.Action == ArtifactAction.Stasis)
            {
                int charges = Math.Min(2, item.CurCharges);
                item.CurCharges -= charges;
                BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.TimeStasis, 5 * charges);
            }
            else
            {
                item.CurCharges--;
                item.Artifact = state with { Active = true, Timer = 2 };
            }
            return 0;
        }

        if (item.CurCharges < 1 || !floor.Size.ContainsCell(cell) || cell == hero.Cell) return null;
        float? time = (item.DefinitionId, intent.Action) switch
        {
            (TalismanOfForesight, ArtifactAction.Scry) => Scry(floor, hero, item, cell, feedback),
            (MasterThievesArmband, ArtifactAction.Steal) => Steal(runId, dungeon, floor, hero, item, cell, rng, feedback),
            _ => null
        };
        if (time != null)
        {
            DispelStealth(hero);
            EndTimeBubble(runId, dungeon, floor, hero, actors, simulation, rng, feedback);
        }
        return time;
    }

    private static bool HeroInvisible(HeroState hero) =>
        BuffRules.HasBuff(hero.Buffs, BuffKind.Invisibility)
        || BuffRules.HasBuff(hero.Buffs, BuffKind.Shadows)
        || hero.Belongings.Artifact(CloakOfShadows)?.Artifact?.Active == true;

    // 关闭披风只撤销自身的隐身。攻击、施法则同步解除其他隐身来源及沙漏冻结。
    private static bool DispelStealth(HeroState hero)
    {
        bool invisible = BuffRules.RemoveBuff(hero.Buffs, BuffKind.Invisibility);
        invisible |= BuffRules.RemoveBuff(hero.Buffs, BuffKind.Shadows);
        if (hero.Belongings.Artifact(CloakOfShadows) is { Artifact.Active: true } cloak)
        {
            if (cloak.Artifact.Timer <= 0 && cloak.CurCharges > 0) cloak.CurCharges--;
            cloak.Artifact = cloak.Artifact with { Active = false, Timer = 0 };
            invisible = true;
        }
        if (ActiveHourglass(hero) is { } glass)
            glass.Artifact = glass.Artifact! with { Active = false, Timer = 0 };
        return invisible;
    }

    private static void TickTimeArtifacts(RunId runId, DungeonModel dungeon, HeroState hero)
    {
        if (hero.Belongings.Artifact(TalismanOfForesight) is { Artifact: { } state } talisman &&
            !state.Awareness.IsDefaultOrEmpty)
        {
            talisman.Artifact = state with
            {
                Awareness = [.. state.Awareness.Where(a => a.Turns > 1).Select(a => a with { Turns = a.Turns - 1 })]
            };
        }
        if (hero.Belongings.Artifact(CloakOfShadows) is not { Artifact.Active: true } cloak) return;
        if (cloak.Artifact.Timer > 1)
            cloak.Artifact = cloak.Artifact with { Timer = cloak.Artifact.Timer - 1 };
        else if (cloak.CurCharges == 0)
            cloak.Artifact = cloak.Artifact with { Active = false, Timer = 0 };
        else
        {
            cloak.CurCharges--;
            cloak.Artifact = cloak.Artifact with { Timer = 4 };
            int level = cloak.Level;
            ArtifactRules.GainCastExperience(cloak, hero.Level, 1);
            if (cloak.Level > level)
                dungeon.AppendLog(runId, "你的斗篷变得更强大了！", new(AdventureAction.CloakStronger));
        }
    }

    private static ItemInstance? ActiveHourglass(HeroState hero) =>
        hero.Belongings.Artifact(TimekeepersHourglass) is { Artifact.Active: true } glass ? glass : null;

    // 脱下、丢弃会清空实例的激活状态，事先保留待处理格，不让延迟踩踏流入地面副本。
    private static (ItemInstance Item, ImmutableArray<int> Presses)? FrozenHourglass(HeroState hero) =>
        ActiveHourglass(hero) is { } item ? (item, item.Artifact!.DelayedPresses) : null;

    // 只结算输入前已激活的沙漏。耗时跨过零点才支付下一格，允许恰好用完两回合后主动结束。
    private void SettleFreeze(RunId runId, DungeonModel dungeon, HeroState hero, ActorModel actors,
        SimulationModel simulation, IRandomStream rng, List<DungeonFeedbackEvent> feedback,
        (ItemInstance Item, ImmutableArray<int> Presses)? frozen, ref float timeCost)
    {
        if (frozen is not { } snapshot) return;
        var (item, presses) = snapshot;
        var state = item.Artifact!;
        if (state.Active && item == ActiveHourglass(hero))
        {
            float remaining = state.Timer - timeCost;
            timeCost = 0;
            while (remaining < -.001f && item.CurCharges > 0)
            {
                remaining += 2;
                item.CurCharges--;
            }
            if (remaining > 0 || item.CurCharges > 0)
            {
                item.Artifact = state with { Timer = Math.Max(0, remaining) };
                return;
            }
        }

        if (!state.DelayedPresses.IsDefaultOrEmpty) presses = state.DelayedPresses;
        item.Artifact = state with { Active = false, Timer = 0, DelayedPresses = [] };
        if (!presses.IsDefaultOrEmpty)
            TriggerDelayedPresses(runId, dungeon, dungeon.CurrentFloor, hero, actors, simulation, rng, feedback, presses);
    }
}
