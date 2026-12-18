/*
 * Shattered Pixel Dungeon 4.0.3, items/stones, items/Generator, items/bombs/Bomb, items/Heap,
 * actors/mobs/npcs/Sheep, 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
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
using MyShatteredPixelDungeon.scripts.simulation;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    private static void FinishInventoryStone(HeroState hero)
    {
        hero.JustMovedThroughDoor = false;
        BuffRules.RemoveBuff(hero.Buffs, BuffKind.Invisibility);
    }

    private static (bool, float, bool, string?, string?) UseInventoryStone(RunId runId, DungeonModel dungeon,
        HeroState hero, ItemInstance stone, HeroIntent intent, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        var bag = hero.Belongings;
        var id = stone.DefinitionId;
        var invalid = (false, 0f, false, RunReasonCodes.InvalidTarget, "请选择有效的符石目标。");
        if (hero.MagicImmune || intent.TargetCell != -1 || id == StoneOfAugmentation
            || bag.FindOwnedAnywhere(intent.TargetItemId) is not { } target
            || !RunestoneRules.Selectable(id, target.Definition,
                RunestoneRules.CanDetectMagic(target.Definition, target.Identified, target.CursedKnown),
                bag.IsTypeIdentified(target.DefinitionId))) return invalid;

        if (id == StoneOfIntuition
            ? intent.Guess == null || !RunestoneRules.Guesses(target.Definition, bag.IsTypeIdentified).Contains(intent.Guess)
            : intent.Guess != null) return invalid;

        // 感知次数跟随英雄，换堆、丢弃或读档都不能重置。
        if ((id != StoneOfIntuition || hero.IntuitionUsed) && !bag.TryConsumeOneFromBackpack(stone.ItemId, out _))
            return invalid;
        switch (id)
        {
            case StoneOfIntuition:
                hero.IntuitionUsed = !hero.IntuitionUsed;
                if (intent.Guess == target.DefinitionId)
                {
                    bag.MarkTypeIdentified(target.DefinitionId);
                    feedback.Add(new(DungeonFeedbackKind.ItemIdentified, hero.Cell, hero.Cell, 0, target.Definition.NameZh));
                    dungeon.AppendLog(runId, $"猜对了！这是 _{target.Definition.NameZh}_。");
                }
                else dungeon.AppendLog(runId, $"猜错了，它不是 _{ItemCatalog.Get(intent.Guess!).NameZh}_。");
                break;
            case StoneOfDetectMagic:
                target.CursedKnown = true;
                bool curse = WeaponModifierRules.IsCurse(target.Modifier);
                bool negative = target.Cursed || curse || target.Glyph?.Grade == GlyphGrade.Curse;
                bool positive = target.Level > 0 || target.Modifier != null && !curse
                    || target.Glyph is { Grade: not GlyphGrade.Curse };
                string result = (positive, negative) switch
                {
                    (true, true) => "同时存在正面和负面魔力",
                    (true, false) => "存在正面魔力",
                    (false, true) => "存在负面魔力",
                    _ => "没有探测到魔力"
                };
                dungeon.AppendLog(runId, $"_探魔符石_ 显示，{result}。");
                break;
            case StoneOfEnchantment:
                if (target.Definition.Category == ItemCategory.Armor)
                    target.Glyph = ArmorGlyphRules.RollInscription(rng, target.Glyph);
                else
                {
                    target.Modifier = WeaponModifierRules.Roll(rng, target.Modifier);
                    ClearPreviousMissileModifiers(dungeon, target);
                }
                dungeon.AppendLog(runId, $"符石为 _{target.FormatDisplayNameZh()}_ 注入了魔力。");
                break;
        }
        FinishInventoryStone(hero);
        dungeon.TouchMutation(runId);
        return (true, 1f, false, null, null);
    }

    private IEnumerable<int> StoneArea(FloorRuntimeState floor, int cell, int radius, bool blast = false)
    {
        var flags = floor.GetCachedFlags();
        var open = new bool[flags.Length];
        for (int i = 0; i < open.Length; i++)
            open[i] = (flags[i] & TerrainFlags.Solid) == 0 || blast && (flags[i] & TerrainFlags.Flammable) != 0;
        var distances = _pathfinder.BuildDistanceMap(floor.Size, cell, open, limit: radius);
        return Enumerable.Range(0, distances.Length).Where(i => distances[i] <= radius && floor.Size.IsInteriorCell(i));
    }

    private void ActivateStone(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ActorModel actors, SimulationModel simulation, string id, int cell, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        var target = FindAliveMobAt(floor, cell);
        dungeon.AppendLog(runId, $"_{ItemCatalog.Get(id).NameZh}_ 碎裂了。");
        switch (id)
        {
            case StoneOfFear:
                if (target != null && IsEnemy(target) && !BuffRules.HasBuff(target.Buffs, BuffKind.Dread))
                    BuffRules.ApplyDurationBuff(target.Buffs, BuffKind.Terror, BuffRules.TerrorDuration);
                break;
            case StoneOfAggression:
                if (cell == hero.Cell) BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Aggression, 20);
                else if (target is { IsBoss: false, Kind: not (MobKind.RatKing or MobKind.Sheep) })
                    BuffRules.ApplyDurationBuff(target.Buffs, BuffKind.Aggression, 20);
                break;
            case StoneOfDeepSleep:
                if (target != null && (IsEnemy(target) || target.IsHeroAlly && target.Hp < target.MaxHp))
                {
                    target.AiState = MobAiState.Sleeping;
                    target.TargetCell = -1;
                    BuffRules.ApplyDurationBuff(target.Buffs, BuffKind.MagicalSleep, 1);
                }
                break;
            case StoneOfBlink:
                var passable = TerrainRules.BuildPassableMask(floor.GetCachedFlags(), allowAvoid: true);
                if (passable[cell] && _pathfinder.BuildDistanceMap(floor.Size, cell, passable)[hero.Cell] != int.MaxValue)
                {
                    BuffRules.RemoveBuff(hero.Buffs, BuffKind.Roots);
                    hero.Cell = cell;
                    PressGround(runId, dungeon, floor, hero, actors, simulation, cell, rng, feedback);
                    RecomputeHeroFov(floor, hero);
                }
                break;
            case StoneOfClairvoyance:
                RevealNearby(floor, cell, 20);
                break;
            case StoneOfShock:
                int hits = 0;
                foreach (int n in StoneArea(floor, cell, 2))
                {
                    var buffs = hero.Cell == n ? hero.Buffs : FindAliveMobAt(floor, n)?.Buffs;
                    if (buffs == null) continue;
                    BuffRules.ApplyDurationBuff(buffs, BuffKind.Paralysis, 1);
                    hits++;
                }
                if (hits > 0)
                    foreach (var wand in hero.Belongings.EnumerateAllOwned().Where(i => i.Definition.Category == ItemCategory.Wand))
                        WandAndRingRules.AddWandCharge(wand, 1 + hits);
                break;
            case StoneOfFlock:
                SpawnSheep(runId, dungeon, floor, hero, actors, simulation, cell, 2, 8, rng, feedback);
                break;
            case StoneOfBlast:
                ExplodeAt(runId, dungeon, floor, hero, actors, cell, rng, feedback);
                break;
            default:
                throw new InvalidOperationException($"Unknown thrown runestone {id}.");
        }
        if (hero.Cell != cell && FindAliveMobAt(floor, cell) == null)
        {
            TryTriggerPlantAtCell(runId, dungeon, floor, hero, actors, simulation, cell, rng, feedback);
            TryTriggerTrapAtCell(runId, dungeon, floor, hero, actors, cell, rng, feedback);
        }
        BuffRules.RemoveBuff(hero.Buffs, BuffKind.Invisibility);
        dungeon.TouchMutation(runId);
    }

    private void SpawnSheep(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ActorModel actors, SimulationModel simulation, int cell, int radius, int life, IRandomStream rng,
        List<DungeonFeedbackEvent> feedback)
    {
        foreach (int n in StoneArea(floor, cell, radius))
        {
            if (n == hero.Cell || FindAliveMobAt(floor, n) != null || floor.Terrain[n] == TerrainType.Chasm) continue;
            var actor = actors.AllocateActorId(runId);
            var sheep = MobState.Create(actor, MobKind.Sheep, n);
            sheep.NextBuffTickTime = MathF.Floor(simulation.Now) + 1;
            BuffRules.ApplyDurationBuff(sheep.Buffs, BuffKind.SheepLife, life + rng.NextFloat(-2, 2));
            floor.Mobs.Add(actor, sheep);
            actors.RegisterActor(runId, actor, simulation.Now, 1f, ActorPriorities.Mob, dungeon.AllocateRegistrationOrder(runId));
            TryTriggerPlantAtCell(runId, dungeon, floor, hero, actors, simulation, n, rng, feedback);
            TryTriggerTrapAtCell(runId, dungeon, floor, hero, actors, n, rng, feedback);
        }
    }

    // 怪物按自身视野选择被标记目标，不能借用英雄视野穿墙寻敌。
    private static MobState? AggressionTarget(MobState[] markedMobs, HeroState hero, MobState mob,
        Func<MobState, int, bool> sees)
    {
        if (mob.AiState == MobAiState.Sleeping || !IsEnemy(mob)
            || BuffRules.HasBuff(mob.Buffs, BuffKind.Terror) || BuffRules.HasBuff(mob.Buffs, BuffKind.Dread)
            || BuffRules.HasBuff(hero.Buffs, BuffKind.Aggression) && sees(mob, hero.Cell)) return null;
        foreach (var other in markedMobs)
            if (other != mob && other.IsAlive && BuffRules.HasBuff(other.Buffs, BuffKind.Aggression)
                && sees(mob, other.Cell)) return other;
        return null;
    }
}
