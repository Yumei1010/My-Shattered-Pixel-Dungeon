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
    private (bool, float, bool, string?, string?) ExecuteArtifact(RunId runId, DungeonModel dungeon, HeroState hero,
        FloorRuntimeState floor, ActorModel actors, SimulationModel simulation, IRandomStream rng,
        HeroIntent intent, List<DungeonFeedbackEvent> feedback)
    {
        var bag = hero.Belongings;
        var item = bag.FindOwnedAnywhere(intent.ItemId);
        if (item?.Artifact == null)
            return (false, 0, false, RunReasonCodes.InvalidTarget, "找不到指定神器。");

        if (intent.Kind == HeroIntentKind.UnequipArtifact)
        {
            if (!bag.TryUnequipArtifact(item.ItemId))
                return (false, 0, false, RunReasonCodes.InvalidTarget, "无法卸下神器。");
            feedback.Add(new(DungeonFeedbackKind.EquipmentChanged, hero.Cell, hero.Cell, 0, item.Definition.NameZh));
            dungeon.TouchMutation(runId);
            return (true, EquipmentRules.EquipTime, false, null, null);
        }

        bool manageGhost = item.DefinitionId == DriedRose && intent.Action is ArtifactAction.Outfit or ArtifactAction.Direct;
        bool eat = item.DefinitionId == HornOfPlenty && intent.Action is ArtifactAction.Snack or ArtifactAction.Eat;
        if (!manageGhost && (bag.Artifact(item.DefinitionId) != item || hero.MagicImmune) ||
            item.Cursed && !eat && intent.Action != ArtifactAction.Direct ||
            intent.ScrollOption != 0 && intent.Action is not (ArtifactAction.Outfit or ArtifactAction.Energize or ArtifactAction.Prick or ArtifactAction.BindQuickSpell))
            return (false, 0, false, RunReasonCodes.InvalidTarget, "神器目前无法使用。");

        if (intent.Action == ArtifactAction.BindQuickSpell)
        {
            var spell = (ArtifactAction)intent.ScrollOption;
            if (item.DefinitionId != HolyTome || !ArtifactState.IsTomeSpell(spell) ||
                intent.TargetCell != -1 || intent.TargetItemId != 0)
                return (false, 0, false, RunReasonCodes.InvalidTarget, "无效的快捷法术。");
            var state = item.Artifact;
            item.Artifact = state with { QuickSpell = state.QuickSpell == spell ? ArtifactAction.None : spell };
            dungeon.TouchMutation(runId);
            return (true, 0, false, null, null);
        }

        float? time = item.DefinitionId switch
        {
            CloakOfShadows or TimekeepersHourglass or TalismanOfForesight or MasterThievesArmband or EtherealChains =>
                UseTimeArtifact(runId, dungeon, hero, floor, actors, simulation, rng, item, intent, feedback),
            HolyTome or SkeletonKey or DriedRose or UnstableSpellbook =>
                UseSpecialArtifact(runId, dungeon, hero, floor, actors, simulation, rng, item, intent, feedback),
            _ => UsePersonalArtifact(runId, dungeon, hero, floor, actors, simulation, rng, item, intent, feedback)
        };
        if (!time.HasValue)
            return (false, 0, false, RunReasonCodes.InvalidTarget, "神器资源不足或目标不可用。");
        hero.JustMovedThroughDoor = false;
        dungeon.TouchMutation(runId);
        return (true, time.Value, false, null, null);
    }

    private float? UsePersonalArtifact(RunId runId, DungeonModel dungeon, HeroState hero, FloorRuntimeState floor,
        ActorModel actors, SimulationModel simulation, IRandomStream rng, ItemInstance item,
        HeroIntent intent, List<DungeonFeedbackEvent> feedback)
    {
        var state = item.Artifact!;
        var bag = hero.Belongings;
        int cell = intent.TargetCell;
        if (intent.Action != ArtifactAction.Root && cell != -1 ||
            intent.Action is not (ArtifactAction.Feed or ArtifactAction.Store) && intent.TargetItemId != 0)
            return null;
        switch (item.DefinitionId, intent.Action)
        {
            case (ChaliceOfBlood, ArtifactAction.Prick) when item.Level < 10 && intent.ScrollOption == 1 &&
                    !BuffRules.HasBuff(hero.Buffs, BuffKind.Invulnerability):
                var (min, max) = ArtifactRules.PrickRange(item.Level);
                int raw = ArmorGlyphEffects.AbsorbArmor(hero, rng.NormalIntRange(min, max), floor.Depth);
                int damage = Math.Max(1, raw - CombatRules.RollDefense(rng, HeroDefense(hero)));
                damage = ApplyHeroDamage(hero, (int)MathF.Ceiling(damage *
                    WandAndRingRules.ComputeTenacityDamageMultiplier(bag, hero.Hp, hero.MaxHp)), out var damageBeat);
                feedback.Add(new(DungeonFeedbackKind.BuffDamage, hero.Cell, hero.Cell, damage, $"献祭 -{damage}")
                    { HeroDamage = damageBeat, DamageSource = DungeonDamageSource.Magic });
                if (!hero.IsAlive) FatalDamage(runId, dungeon, "你在鲜血圣杯的献祭中失去了生命。", hero.Cell, feedback);
                else ArtifactRules.Upgrade(item);
                return 1;

            case (AlchemistsToolkit, ArtifactAction.Brew) when state.Timer == 0 && hero.ToolkitId == 0:
                hero.ToolkitId = item.ItemId;
                return 0;
            case (AlchemistsToolkit, ArtifactAction.CloseBrew) when hero.ToolkitId == item.ItemId:
                hero.ToolkitId = 0;
                hero.Alchemy = hero.Alchemy with { Sequence = hero.Alchemy.Sequence + 1 };
                return 0;
            case (AlchemistsToolkit, ArtifactAction.Energize):
                int levels = intent.ScrollOption;
                int limit = Math.Min(10 - item.Level, hero.AlchemyEnergy / 6);
                if (limit < 1 || levels != 1 && levels != limit) return null;
                hero.AlchemyEnergy -= levels * 6;
                for (int i = 0; i < levels; i++) ArtifactRules.Upgrade(item);
                return 0;

            case (HornOfPlenty, ArtifactAction.Store) when item.Level < 10:
                if (bag.FindInBackpack(intent.TargetItemId) is not { } food || !ArtifactRules.CanStore(food.DefinitionId) ||
                    !bag.TryConsumeOneFromBackpack(food.ItemId, out _)) return null;
                int stored = state.Exp + ArtifactRules.FoodValue(food.DefinitionId);
                while (item.Level < 10 && stored >= 300)
                {
                    stored -= 300;
                    ArtifactRules.Upgrade(item);
                }
                item.Artifact = state with { Exp = item.Level == 10 ? 0 : stored };
                return 3;
            case (HornOfPlenty, ArtifactAction.Snack or ArtifactAction.Eat) when item.CurCharges > 0:
                int portions = intent.Action == ArtifactAction.Snack ? 1 :
                    Math.Clamp((int)MathF.Ceiling(hero.Hunger.Level) / 90, 1, item.CurCharges);
                BuffRules.AffectHunger(hero.Hunger, portions * 90, hero.MaxHp);
                item.CurCharges -= portions;
                hero.Milestones = hero.Milestones.Eat();
                return WarriorRules.Eat(hero);

            case (SandalsOfNature, ArtifactAction.Feed):
                if (bag.FindInBackpack(intent.TargetItemId) is not { } seed ||
                    !ArtifactRules.CanFeed(state, item.Level, seed.DefinitionId) ||
                    !bag.TryConsumeOneFromBackpack(seed.ItemId, out _)) return null;
                int mask = item.Level == 3 ? 0 : state.FedSeeds | ArtifactRules.SeedBit(seed.DefinitionId);
                if (System.Numerics.BitOperations.PopCount((uint)mask) >= 3 + 2 * item.Level)
                {
                    mask = 0;
                    ArtifactRules.Upgrade(item);
                }
                item.Artifact = state with { Seed = seed.DefinitionId, FedSeeds = mask };
                return 1;
            case (SandalsOfNature, ArtifactAction.Root):
                if (!PlantCatalog.TryFromSeedDefinitionId(state.Seed, out var kind) ||
                    item.CurCharges < ArtifactRules.RootCost(state.Seed) || !floor.Size.IsInteriorCell(cell) ||
                    !floor.Visibility.IsVisible(cell) || ChebyshevDistance(floor.Size, cell, hero.Cell) > 3) return null;
                DispelStealth(hero);
                item.CurCharges -= ArtifactRules.RootCost(state.Seed);
                ActivatePlant(runId, dungeon, floor, hero, actors, simulation, cell, kind, rng, feedback);
                return 1;
            default:
                return null;
        }
    }

    private static bool CollectArtifactMaterial(HeroState hero, FloorRuntimeState floor, string id)
    {
        bool sand = id == HourglassSandBag;
        string parentId = sand ? TimekeepersHourglass : DriedRose;
        var item = hero.Belongings.Artifact(parentId) ?? hero.Belongings.FindFirstInBackpackByDefinition(parentId);
        if (item == null || sand && item.Cursed) return false;
        if (item.Level == ArtifactRules.LevelCap(parentId)) return true;
        ArtifactRules.Upgrade(item);
        if (!sand && floor.Mobs.Values.FirstOrDefault(m => m.Kind == MobKind.GhostHero && m.IsAlive) is { } ghost)
        {
            SyncGhostEquipment(hero, ghost, item);
            ghost.Hp = Math.Min(ghost.MaxHp, ghost.Hp + 8);
        }
        return true;
    }
}
