/*
 * Shattered Pixel Dungeon 4.0.3, Multiplicity.java, MirrorImage.java and MobSpawner.java,
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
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
using MyShatteredPixelDungeon.scripts.simulation.combat;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.plants;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    private static void SpawnDuplicate(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        MobState? attacker, ActorModel actors, SimulationModel simulation, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        var cells = Neighbors(floor.Size, hero.Cell).Where(cell => FindAliveMobAt(floor, cell) == null
            && (TerrainRules.GetBaseFlags(floor.Terrain[cell]) & (TerrainFlags.Passable | TerrainFlags.Avoid)) != 0).ToArray();
        if (cells.Length == 0) return;

        bool mirror = rng.NextInt(2) == 0;
        var source = !mirror && attacker is { IsBossOrMiniboss: false, IsPassiveNpc: false,
            Kind: not (MobKind.Mimic or MobKind.GoldenMimic or MobKind.Statue or MobKind.RatKing or MobKind.MirrorImage) } ? attacker : null;
        var kind = mirror ? MobKind.MirrorImage : source?.Kind ?? ReplacementMob(floor.Depth, rng);
        int cell = cells[rng.NextInt(cells.Length)];
        var id = actors.AllocateActorId(runId);
        var copy = MobState.Create(id, kind, cell, floor.Depth);
        if (mirror)
        {
            BuffRules.ApplyDurationBuff(copy.Buffs, BuffKind.Invisibility, short.MaxValue);
        }
        else if (source != null)
        {
            // 只复制战斗状态。黏附投掷物、掉落物及调度身份仍归原角色。
            copy.InitializeVariant(source.Variant);
            copy.Hp = copy.MaxHp = source.MaxHp;
            copy.AttackSkill = source.AttackSkill;
            copy.DefenseSkill = source.DefenseSkill;
            copy.DamageMin = source.DamageMin;
            copy.DamageMax = source.DamageMax;
            copy.DrMax = source.DrMax;
            copy.ExpReward = source.ExpReward;
            copy.MaxExpLevel = source.MaxExpLevel;
            copy.MoveSpeed = source.MoveSpeed;
            copy.Flying = source.NaturallyFlying;
            copy.SplitGeneration = source.SplitGeneration;
            copy.AiState = source.AiState == MobAiState.Fleeing ? MobAiState.Hunting : source.AiState;
            copy.TargetCell = source.TargetCell;
            copy.SawHeroLastTurn = source.SawHeroLastTurn;
            foreach (var buff in source.Buffs)
                copy.Buffs.Add(new ActorBuffState { Kind = buff.Kind, Remaining = buff.Remaining,
                    PercentPerTick = buff.PercentPerTick, FlatPerTick = buff.FlatPerTick, Acted = buff.Acted });
        }
        copy.NextBuffTickTime = MathF.Floor(simulation.Now) + 1f;
        floor.Mobs.Add(id, copy);
        actors.RegisterActor(runId, id, simulation.Now, 1f, SummonPriority(kind),
            dungeon.AllocateRegistrationOrder(runId));
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.MobSplit, hero.Cell, cell, 0, copy.NameZh));
    }

    // MobSpawner 的一区常规池，仅选当前已支持的种类。
    private static MobKind ReplacementMob(int depth, IRandomStream rng) => depth switch
    {
        1 => rng.NextInt(4) < 3 ? MobKind.Rat : MobKind.Snake,
        2 => rng.NextInt(5) switch { < 2 => MobKind.Rat, 2 => MobKind.Snake, _ => MobKind.Gnoll },
        3 => rng.NextInt(7) switch { 0 => MobKind.Rat, 1 => MobKind.Snake, < 5 => MobKind.Gnoll,
            5 => MobKind.Swarm, _ => MobKind.Crab },
        _ => rng.NextInt(4) switch { 0 => MobKind.Gnoll, 1 => MobKind.Swarm, _ => MobKind.Crab }
    };

    private float RunAllyTurn(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        MobState image, ActorModel actors, SimulationModel simulation, IRandomStream rng, List<DungeonFeedbackEvent> feedback,
        MobState? forcedTarget = null)
    {
        var enemy = forcedTarget ?? floor.Mobs.Values.Where(m => m != image && m.IsAlive && !m.IsHeroAlly && !m.IsPassiveNpc && !m.IsHiddenMimic
                && floor.Visibility.IsVisible(m.Cell) && !BuffRules.HasBuff(m.Buffs, BuffKind.Invisibility))
            .OrderBy(m => floor.Size.ChebyshevDistance(image.Cell, m.Cell)).ThenBy(m => m.ActorId.Value).FirstOrDefault();
        int target = enemy?.Cell ?? hero.Cell;
        var weapon = hero.EquippedWeapon;
        var def = weapon?.Definition;
        bool mirror = image.Kind == MobKind.MirrorImage;
        var rose = image.Kind == MobKind.GhostHero ? hero.Belongings.EnumerateAllOwned()
            .FirstOrDefault(i => i.DefinitionId == ItemDefinitionId.DriedRose) : null;
        var arm = rose?.GhostWeapon;
        var range = mirror ? hero.WeaponReach : arm == null ? MobMeleeReach(image)
            : arm.Definition.Reach + (arm.Modifier?.Id == WeaponModifierRules.Projecting ? 1 : 0);
        if (enemy != null && (image.Kind == MobKind.Goo
            ? CanGooAttack(floor, image, target) : CanReach(floor, image.Cell, target, range, hero.Cell)))
        {
            if (image.Kind == MobKind.Goo && ChargeGoo(runId, dungeon, image, target, rng, feedback)) return 1f;
            bool slam = image.Kind == MobKind.Goo && image.PumpedUp == 2;
            var accuracy = (9 + hero.Level) * WandAndRingRules.ComputeAccuracyMultiplier(hero.Belongings)
                * (def?.AccuracyFactor ?? 1f);
            var invisible = BuffRules.HasBuff(image.Buffs, BuffKind.Invisibility);
            var attack = new AttackRoll((int)accuracy, hero.WeaponMin, hero.WeaponMax, CombatMultiplier(image.Buffs),
                Surprise: invisible, Invisible: invisible,
                DamageFactor: EquipmentRules.DamageFactor(weapon?.Augment ?? EquipmentAugment.None));
            if (image.Kind == MobKind.Goo) attack = GooStrike(floor, image, againstHero: false);
            else if (!mirror) attack = new AttackRoll(image.AttackSkill, image.DamageMin, image.DamageMax, CombatMultiplier(image.Buffs),
                ExcessStrength: arm == null ? 0 : EquipmentRules.ComputeWeaponExcessStrBonusMax(
                    arm.Definition, arm.EquipmentLevel, GhostEquipmentRules.Strength(rose!.Level)),
                DamageFactor: EquipmentRules.DamageFactor(arm?.Augment ?? EquipmentAugment.None));
            var result = CombatRules.RollAttack(rng, attack,
                MobDefenseRoll(hero, enemy, MobDefense(hero, enemy, canWield: true)),
                defenseProc: raw => DefendMob(runId, dungeon, floor, enemy, actors, simulation.Now,
                    mirror ? (raw + 1) / 2 : raw, rng, feedback));
            if (result.Hit)
            {
                BuffRules.RemoveBuff(image.Buffs, BuffKind.Invisibility);
                BuffRules.RemoveBuff(enemy.Buffs, BuffKind.Frost);
                BuffRules.RecoverCharm(enemy.Buffs);
                if (image.Kind == MobKind.Goo && rng.NextInt(3) == 0 && !enemy.OozeImmune) BuffRules.ApplyOoze(enemy.Buffs);
                int dealt = arm == null ? DamageMob(runId, dungeon, floor, enemy, result.Damage, feedback, attack: true)
                    : ResolveWeaponHit(runId, dungeon, floor, hero, enemy, actors, simulation, arm, result.Damage, rng, feedback, out _, image);
                if (enemy.IsAlive && image.ElementalSpell != null)
                {
                    switch (image.ElementalSpell)
                    {
                        case ItemDefinitionId.SummonElementalFire: BuffRules.ApplyBurning(enemy.Buffs); break;
                        case ItemDefinitionId.SummonElementalFrost: BuffRules.ApplyDurationBuff(enemy.Buffs, BuffKind.Chill, 3); break;
                        case ItemDefinitionId.SummonElementalShock: BuffRules.ApplyDurationBuff(enemy.Buffs, BuffKind.Paralysis, 2); break;
                        case ItemDefinitionId.SummonElementalChaos: BuffRules.ApplyDurationBuff(enemy.Buffs, BuffKind.Vertigo, 3); break;
                    }
                }
                BuffRules.RemoveBuff(enemy.Buffs, BuffKind.Illuminated);
                if (enemy.AiState != MobAiState.Fleeing)
                {
                    enemy.AiState = MobAiState.Hunting;
                    enemy.TargetCell = image.Cell;
                }
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.MobAttackHit, image.Cell, enemy.Cell,
                    dealt, $"{image.NameZh} -{dealt}") { IsGooSlam = slam });
                if (!enemy.IsAlive) HandleMobDeath(runId, dungeon, floor, hero, enemy, actors, rng, feedback);
            }
            else if (slam || image.Kind == MobKind.Bee)
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.MobAttackMiss, image.Cell, enemy.Cell)
                    { IsGooSlam = slam });
            if (!mirror)
            {
                float speed = BuffRules.HasBuff(image.Buffs, BuffKind.Adrenaline) ? 2f / 3 : 1;
                return arm == null ? speed * MobAttackDelay(image) : speed * EquipmentRules.ComputeWeaponDelayFactor(
                    arm.Definition, arm.EquipmentLevel, GhostEquipmentRules.Strength(rose!.Level), arm.Augment);
            }
            var delay = EquipmentRules.ComputeWeaponDelayFactor(def, weapon?.EquipmentLevel ?? 0, hero.EffectiveStrength,
                weapon?.Augment ?? EquipmentAugment.None);
            return Math.Max(0.2f, delay / WandAndRingRules.ComputeFurorAttackSpeedMultiplier(hero.Belongings));
        }

        if (image.Kind == MobKind.Goo) image.PumpedUp = 0;
        if (!floor.Size.AreAdjacent(image.Cell, target))
        {
            var mask = BuildMobPassableMask(floor, hero.Cell, image.Cell, target, image.Kind == MobKind.GhostHero);
            mask[hero.Cell] = target == hero.Cell;
            if (_pathfinder.GetStep(floor.Size, image.Cell, target, mask) is { } step
                && step != hero.Cell && FindAliveMobAt(floor, step) == null
                && TryRedirectStep(floor, hero, image, rng, ref step))
            {
                MoveMobThroughDoor(floor, hero, image, step, feedback);
                if (!image.Flying)
                {
                    TrampleGrass(runId, dungeon, floor, hero, step, rng, feedback);
                    TryTriggerPlantAtCell(runId, dungeon, floor, hero, actors, simulation, step, rng, feedback);
                }
            }
        }
        return 1f;
    }

    private MobState? RetaliationTarget(FloorRuntimeState floor, MobState attacker, int heroCell)
    {
        var image = FindAliveMobAt(floor, attacker.TargetCell);
        // Bee.attackProc 令被蜇的怪物反击守罐蜂。不能把同格路过的其他敌人当作攻击者。
        if (image == null || BuffRules.HasBuff(image.Buffs, BuffKind.Invisibility)) return null;
        bool guardingBee = image.Kind == MobKind.Bee && image.PotCell >= 0 && image.TargetCell == attacker.Cell;
        if (!image.IsHeroAlly && !guardingBee) return null;
        return attacker.Kind switch
        {
            MobKind.GnollTrickster => image,
            MobKind.Goo => CanGooAttack(floor, attacker, image.Cell) ? image : null,
            _ => CanMobMelee(floor, attacker, image.Cell, heroCell) ? image : null
        };
    }

    private static void AttackRetaliationTarget(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        MobState attacker, MobState image, ActorModel actors, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        bool goo = attacker.Kind == MobKind.Goo;
        if (goo && ChargeGoo(runId, dungeon, attacker, image.Cell, rng, feedback)) return;
        bool slam = goo && attacker.PumpedUp == 2;
        int baseEvasion = 4 + hero.Level;
        int ringEvasion = (int)(baseEvasion * WandAndRingRules.ComputeEvasionMultiplier(hero.Belongings));
        int evasion = (baseEvasion + ringEvasion) / 2;
        var defense = image.Kind == MobKind.GhostHero ? GhostDefense(hero, image) :
            image.Kind == MobKind.MirrorImage ? new DefenseRoll(evasion, image.IsPrismatic ? hero.ArmorDrMax : 0)
                : new DefenseRoll(image.DefenseSkill, image.DrMax, CombatMultiplier(image.Buffs),
                    DrMin: image.Kind == MobKind.EarthGuardian ? image.Summon!.Level : 0);
        var result = CombatRules.RollAttack(rng,
            goo ? GooStrike(floor, attacker, againstHero: false) : new AttackRoll(attacker.AttackSkill, attacker.DamageMin, attacker.DamageMax, CombatMultiplier(attacker.Buffs)),
            IgnoresEvasionFromLight(hero, image) ? defense with { Evasion = 0 }
                : defense with { Multiplier = defense.Multiplier * EvasionFactor(hero) });
        if (result.Hit)
        {
            BuffRules.RemoveBuff(image.Buffs, BuffKind.Illuminated);
            if (goo && rng.NextInt(3) == 0) BuffRules.ApplyOoze(image.Buffs);
            if (attacker.Kind == MobKind.GnollTrickster)
                TricksterHit(floor, hero, attacker, image.Cell, image.Buffs, rng);
            image.TakeDamage(result.Damage, attack: true);
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.MobAttackHit, attacker.Cell, image.Cell,
                result.Damage, $"-{result.Damage}") { IsGooSlam = slam });
            if (!image.IsAlive) HandleMobDeath(runId, dungeon, floor, hero, image, actors, rng, feedback);
        }
        else if (slam || image.Kind == MobKind.Bee || attacker.Kind == MobKind.GnollTrickster)
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.MobAttackMiss, attacker.Cell, image.Cell)
                { IsGooSlam = slam });
    }
}
