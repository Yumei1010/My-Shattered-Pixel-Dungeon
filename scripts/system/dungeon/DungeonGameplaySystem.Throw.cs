/*
 * Shattered Pixel Dungeon 4.0.3, Level.drop/pressCell, MissileWeapon.java, HeavyBoomerang.java and ForceCube.java, 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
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
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.mechanics;
using MyShatteredPixelDungeon.scripts.world.plants;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    private static BallisticaResult TraceProjectile(FloorRuntimeState floor, ReadOnlySpan<bool> occupied,
        int from, int to, BallisticaFlags flags) =>
        Ballistica.Cast(floor.Size, floor.Terrain, occupied, from, to, flags, floor.EternalFire.AsSpan());

    // Level.pressCell 作用于实际落点。只有触地的物品才压格，不能在弹道经过时提前开门。
    private void PressThrownCell(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ActorModel actors, SimulationModel simulation, int cell, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        EnterDoor(floor, hero, cell, feedback);
        TryTriggerPlantAtCell(runId, dungeon, floor, hero, actors, simulation, cell, rng, feedback);
        TryTriggerTrapAtCell(runId, dungeon, floor, hero, actors, cell, rng, feedback);
    }

    private (bool Accepted, float TimeCost, bool FloorChanged, string? RejectReason, string? RejectMessage) ExecuteProjectile(
        RunId runId,
        DungeonModel dungeon,
        FloorRuntimeState floor,
        HeroState hero,
        ActorModel actors,
        SimulationModel simulation,
        IRandomStream rng,
        HeroIntent intent,
        List<DungeonFeedbackEvent> feedback)
    {
        var shooting = intent.Kind == HeroIntentKind.Shoot;
        int itemId = intent.ItemId, targetCell = intent.TargetCell;
        if (!floor.Size.ContainsCell(targetCell))
            return (false, 0f, false, RunReasonCodes.InvalidTarget, "请选择有效目标。");

        var sourceStack = shooting ? hero.Belongings.FindInBackpack(itemId)
            : itemId == HeroIntent.WaterskinQuickSlotItemId && hero.HasWaterskin
                ? new ItemInstance { ItemId = itemId, DefinitionId = ItemDefinitionId.Waterskin }
                : hero.Belongings.FindOwnedAnywhere(itemId);
        if (shooting && (sourceStack?.DefinitionId != ItemDefinitionId.SpiritBow || targetCell == hero.Cell))
            return (false, 0f, false, RunReasonCodes.InvalidTarget, "请选择背包中的灵能弓和有效射击目标。");
        if (sourceStack is null)
            return (false, 0f, false, RunReasonCodes.InvalidTarget, "未找到指定的投掷物品。");

        bool light = intent.Kind == HeroIntentKind.LightThrow;
        if (light && (sourceStack.Definition.Category != ItemCategory.Bomb || sourceStack.DefinitionId == ItemDefinitionId.DoubleBomb))
            return (false, 0f, false, RunReasonCodes.InvalidTarget, "请选择可点燃的炸弹。");

        if (targetCell == hero.Cell && sourceStack.DefinitionId != ItemDefinitionId.ForceCube)
            return (false, 0f, false, RunReasonCodes.InvalidTarget, "无法向自己投掷此物品。");

        var isMissile = sourceStack.Definition.Category == ItemCategory.MissileWeapon;
        var isPotion = sourceStack.Definition.Category == ItemCategory.Potion;
        var occupied = BuildOccupiedMobMask(floor);
        var range = isMissile || shooting
            ? WeaponModifierRules.ProjectingRange(WeaponEffects.Source(hero, sourceStack), hero.Belongings) : 0;
        var flags = range == 0 ? BallisticaFlags.Projectile : WeaponModifierRules.ProjectileFlags(range,
            floor.Size.ChebyshevDistance(hero.Cell, targetCell), occupied[targetCell], floor.GetCachedFlags()[targetCell]);
        var path = TraceProjectile(floor, occupied, hero.Cell, targetCell, flags);
        var hitCell = path.CollisionPos;
        if (sourceStack.DefinitionId == ItemDefinitionId.StoneOfBlink && path.Distance > 0 && occupied[hitCell])
            hitCell = path.Path[path.Distance - 1];

        void Launch(string projectileId)
        {
            int dx = hitCell % floor.Size.Width - hero.Cell % floor.Size.Width;
            if (dx != 0) hero.FacingLeft = dx < 0;
            hero.JustMovedThroughDoor = false;
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.ProjectileThrown, hero.Cell, hitCell, 0, projectileId));
        }

        // Item.cast 按实际落点计时。空投只受角色状态影响，不吃力量、增幅或狂怒戒指的攻速修正。
        float emptyThrowTime = EquipmentRules.ThrowTime;
        // 箭只存在于这一击。弓始终由背包持有，空射也不触发地面交互。
        if (shooting)
        {
            Launch(SpiritBowRules.Arrow);
            float cost = emptyThrowTime;
            if (FindAliveMobAt(floor, hitCell) is { } target)
            {
                var delay = EquipmentRules.ComputeWeaponDelayFactor(sourceStack.Definition,
                    sourceStack.EffectiveLevel(hero.Level), hero.EffectiveStrength, sourceStack.Augment);
                cost = HeroAttackTime(hero, delay);
                if (RollMissileHit(runId, dungeon, floor, hero, target, sourceStack, actors, simulation,
                        null, rng, feedback, false, 0, out _))
                {
                    FinishMissileHit(runId, dungeon, floor, hero, target, actors, rng, feedback);
                    if (!target.IsAlive && WarriorRules.Momentum(hero, rng)) cost = 0;
                }
            }
            dungeon.TouchMutation(runId);
            return (true, cost, false, null, null);
        }

        if (floor.Depth >= 5 && floor.Terrain[hitCell] == TerrainType.Chasm && FindAliveMobAt(floor, hitCell) is null)
            return (false, 0f, false, RunReasonCodes.InvalidTarget, "下方区域尚未开放。");
        var holstered = sourceStack.ContainerId != 0;
        var isStackedThrow = sourceStack.Quantity > 1;
        if (DetachForGround(runId, dungeon, hero, itemId, 1, throwing: true) is not { } thrown)
            return (false, 0f, false, RunReasonCodes.InvalidTarget, "无法取出投掷物品。");

        if (thrown.DefinitionId == ItemDefinitionId.RingMight)
            hero.UpdateMaxHpForRingsAndLevel(boostHp: false);

        var parentStack = isStackedThrow ? sourceStack : null;
        var def = thrown.Definition;
        bool lotusApplies = DartRules.IsTipped(def.Id) && def.Id != ItemDefinitionId.RotDart;
        float atSource = lotusApplies ? floor.LotusPreservation(hero.Cell) : 0;
        float protection = lotusApplies ? Math.Max(atSource, floor.LotusPreservation(hitCell)) : 0;
        float Wear(float preserved) => EquipmentRules.MissileWear(def, thrown.EquipmentLevel, hero.Belongings,
            holstered, thrown.Augment, thrown.Modifier, preserved);
        var wear = isMissile ? Wear(protection) : 0;
        var throwDelay = emptyThrowTime;
        if (def.Id == ItemDefinitionId.Shuriken && !BuffRules.HasBuff(hero.Buffs, BuffKind.ShurikenCooldown))
        {
            throwDelay = 0f;
            BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.ShurikenCooldown, 19f);
        }
        // ForceCube.castDelay 在空地也会触发攻击，投向自己或空深渊仍按普通投掷计时。
        else if (isMissile && hitCell != hero.Cell && (occupied[hitCell] ||
                 def.Id == ItemDefinitionId.ForceCube && floor.Terrain[hitCell] != TerrainType.Chasm))
        {
            var delay = EquipmentRules.ComputeMissileDelayFactor(def, thrown.EquipmentLevel, hero.EffectiveStrength, thrown.Augment);
            throwDelay = HeroAttackTime(hero, delay);
        }
        // Item.cast 在物品落地前记住目标。击杀、移位、召唤或井水弹开都不能换人。
        var targetMob = FindAliveMobAt(floor, hitCell);
        void ApplyImprovisedProjectile()
        {
            if (!isMissile && WarriorRules.Throw(hero, targetMob) && targetMob is { IsHiddenMimic: true })
                RevealHiddenMimic(runId, dungeon, floor, hero, targetMob, feedback);
        }

        int projectileIndex = feedback.Count;
        Launch(def.Id);
        if (def.Id == ItemDefinitionId.BeaconOfReturning && hero.Belongings.CountByDefinition(def.Id) == 0)
            hero.Alchemy = hero.Alchemy with { Beacon = null };

        if (def.Id == ItemDefinitionId.ShatteredPot)
            MoveBees(floor, -1, floor.Terrain[hitCell] == TerrainType.Chasm ? null : hitCell, 1);
        if (def.Id == ItemDefinitionId.Honeypot && floor.Terrain[hitCell] != TerrainType.Chasm)
            ShatterHoney(runId, dungeon, floor, hero, actors, simulation, thrown, hitCell, false, rng);
        if (floor.Terrain[hitCell] == TerrainType.Chasm && FindAliveMobAt(floor, hitCell) is null)
        {
            PlaceLooseItem(floor, thrown, hitCell);
            dungeon.AppendLog(runId, "投掷物落入了深渊。");
            dungeon.TouchMutation(runId);
            return (true, throwDelay, false, null, null);
        }

        if (RunestoneRules.Thrown(def) && !hero.MagicImmune)
        {
            ActivateStone(runId, dungeon, floor, hero, actors, simulation, def.Id, hitCell, rng, feedback);
            ApplyImprovisedProjectile();
            return (true, throwDelay, false, null, null);
        }

        // 坠落和井水交互保留药瓶，其余落点执行碎裂效果。
        if ((isPotion || def.Id == ItemDefinitionId.LiquidMetal || def.Category is ItemCategory.Brew or ItemCategory.Elixir)
            && floor.Terrain[hitCell] is not (TerrainType.Well or TerrainType.Chasm))
        {
            if (def.HarmfulPotion)
            {
                DispelStealth(hero);
                EndTimeBubble(runId, dungeon, floor, hero, actors, simulation, rng, feedback);
            }
            if (def.Id is not (ItemDefinitionId.PotionStormClouds or ItemDefinitionId.AquaBrew))
                PressThrownCell(runId, dungeon, floor, hero, actors, simulation, hitCell, rng, feedback);
            if (def.Category is ItemCategory.Brew or ItemCategory.Elixir)
                SplashBrew(runId, dungeon, hero, floor, actors, simulation, rng, def.Id, hitCell, feedback);
            else if (isPotion)
            {
                ShatterPotionAtCell(runId, dungeon, floor, hero, def.Id, hitCell, rng, feedback);
                if (PotionRules.CanThrow(def)) ApplyPotionTalent(hero, def.Id, rng);
            }
            ApplyImprovisedProjectile();
            dungeon.TouchMutation(runId);
            return (true, throwDelay, false, null, null);
        }

        // 井和深渊保留整果。碎果只释放匿名药效，果块有独立的实例身份。
        if (FoodRules.Shatters(def.Id) && floor.Terrain[hitCell] is not (TerrainType.Well or TerrainType.Chasm))
        {
            var potion = SeedRules.PotionInFruit(def.Id)!;
            ShatterPotionAtCell(runId, dungeon, floor, hero, potion, hitCell, rng, feedback, fruitId: def.Id);
            var chunks = ItemInstance.Create(dungeon.AllocateItemId(runId), ItemDefinitionId.BlandfruitChunks, 1, 0, true, false);
            PlaceLooseItem(floor, chunks, hitCell);
            PressThrownCell(runId, dungeon, floor, hero, actors, simulation, hitCell, rng, feedback);
            ApplyImprovisedProjectile();
            dungeon.TouchMutation(runId);
            return (true, throwDelay, false, null, null);
        }

        // 可生根时不压格，避免先触发待替换的旧株。
        if (def.Category == ItemCategory.Seed && PlantCatalog.TryFromSeedDefinitionId(def.Id, out var thrownPlantKind))
        {
            LandSeed(runId, dungeon, floor, hero, actors, simulation, thrown, thrownPlantKind, hitCell, rng, feedback);
            ApplyImprovisedProjectile();
            dungeon.TouchMutation(runId);
            return (true, throwDelay, false, null, null);
        }

        // 一次投掷只结算一次归属与耐久。方石先落地，再按距离逐个攻击。
        if (def.Id == ItemDefinitionId.ForceCube)
        {
            SettleHit(null);
            var targets = new List<MobState>();
            foreach (var cell in CubeCells(floor.Size, hitCell))
            {
                PressThrownCell(runId, dungeon, floor, hero, actors, simulation, cell, rng, feedback);
                if (FindAliveMobAt(floor, cell) is { Kind: not MobKind.RatKing } mob && !targets.Contains(mob))
                    targets.Add(mob);
            }
            foreach (var mob in targets.OrderByDescending(m => floor.Size.EuclideanDistanceSquared(m.Cell, hero.Cell)))
            {
                if (!hero.IsAlive) break;
                if (mob.IsAlive && FindAliveMobAt(floor, mob.Cell) == mob && Attack(mob))
                    FinishHit(mob);
            }
            if (hero.IsAlive && floor.Size.ChebyshevDistance(hitCell, hero.Cell) <= 1)
                HitSelfWithCube(runId, dungeon, hero, thrown, hitCell, actors, simulation, rng, feedback);
            dungeon.TouchMutation(runId);
            return (true, throwDelay, false, null, null);
        }

        if (def.Id == ItemDefinitionId.IncendiaryDart && targetMob == null &&
            (TerrainRules.GetBaseFlags(floor.Terrain[hitCell]) & TerrainFlags.Flammable) != 0)
        {
            IgniteCellAndNeighbors(runId, dungeon, floor, hero, actors, hitCell, rng, feedback, radius: 0);
            SettleHit(null);
            dungeon.TouchMutation(runId);
            return (true, throwDelay, false, null, null);
        }

        if (def.Id == ItemDefinitionId.HeavyBoomerang && targetMob is not null)
        {
            var hit = targetMob.Kind != MobKind.RatKing && Attack(targetMob);
            if (!hit || thrown.ApplyMissileWear(parentStack, wear))
                floor.ReturningBoomerangs.Add(new(thrown, hitCell, hero.Cell, ReturningBoomerang.FlightTicks));
            else
                dungeon.AppendLog(runId, $"你投出的 _{def.NameZh}_ 因耐久耗尽而碎裂了。", new(AdventureAction.Shatter, def.NameZh));
            if (hit) FinishHit(targetMob);
            dungeon.TouchMutation(runId);
            return (true, throwDelay, false, null, null);
        }

        if (!isMissile || targetMob is null)
        {
            // WellWater.affect 只弹开未生效的投物。先筛出可落点，避免封闭测试房里反复取样。
            if (targetMob is null && floor.Wells.ContainsKey(hitCell) &&
                !TryTriggerWellForItem(runId, dungeon, floor, hero, hitCell, thrown, feedback))
            {
                var choices = Neighbors(floor.Size, hitCell)
                    .Where(c => (floor.GetCachedFlags()[c] & (TerrainFlags.Passable | TerrainFlags.Avoid)) != 0).ToArray();
                if (choices.Length > 0)
                {
                    hitCell = choices[rng.NextInt(choices.Length)];
                    feedback[projectileIndex] = feedback[projectileIndex] with { ReboundCell = hitCell };
                }
            }
            if (light && floor.Terrain[hitCell] != TerrainType.Chasm)
            {
                var armed = GroundItemState.FromItemInstance(thrown, hitCell);
                armed.FuseTurns = 2;
                floor.Items.Add(armed);
                dungeon.AppendLog(runId, $"你点燃并投出了 _{def.NameZh}_。");
            }
            else AddToGroundHeap(floor, thrown, hitCell);
            if (def.Id == ItemDefinitionId.CeremonialCandle) CheckCandles(runId, dungeon, floor, hero, actors, simulation, rng);
            PressThrownCell(runId, dungeon, floor, hero, actors, simulation, hitCell, rng, feedback);
            ApplyImprovisedProjectile();
            dungeon.TouchMutation(runId);
            return (true, throwDelay, false, null, null);
        }

        if (targetMob.Kind is MobKind.RatKing or MobKind.Sheep or MobKind.Lotus)
        {
            AddToGroundHeap(floor, thrown, hitCell);
            EnterDoor(floor, hero, hitCell, feedback);
            dungeon.AppendLog(runId, targetMob.Kind == MobKind.RatKing
                ? "鼠王敏捷地侧身避开了投掷物，没有受伤。" : $"投掷物落在了{targetMob.NameZh}旁边。");
            dungeon.TouchMutation(runId);
            return (true, throwDelay, false, null, null);
        }

        if (Attack(targetMob))
        {
            // MissileWeapon.onThrow 先完成命中和死亡掉落。可回收的投掷物最后落到堆顶。
            FinishHit(targetMob);
            SettleHit(targetMob);
            if (def.Id == ItemDefinitionId.DisplacingDart && targetMob.IsAlive && targetMob.Cell != hitCell && !targetMob.Flying)
            {
                int destination = targetMob.Cell;
                TryTriggerPlantAtCell(runId, dungeon, floor, hero, actors, simulation, destination, rng, feedback);
                TryTriggerTrapAtCell(runId, dungeon, floor, hero, actors, destination, rng, feedback);
            }
        }
        else
        {
            AddToGroundHeap(floor, thrown, hitCell);
            PressThrownCell(runId, dungeon, floor, hero, actors, simulation, hitCell, rng, feedback);
        }
        dungeon.TouchMutation(runId);
        return (true, throwDelay, false, null, null);

        bool Attack(MobState mob)
        {
            var hit = RollMissileHit(runId, dungeon, floor, hero, mob, thrown, actors, simulation, parentStack,
                rng, feedback, false, wear, out bool exploded);
            if (exploded) thrown.DamageFromExplosion(wear);
            // 方石在攻击前已落地，须回写命中后变化的热量和额外磨损。
            if (def.Id == ItemDefinitionId.ForceCube && hit)
            {
                var landed = floor.Items.FirstOrDefault(i => i.Cell == hitCell && i.DefinitionId == def.Id
                    && (i.ItemId == thrown.ItemId || i.MissileSetId != 0 && i.MissileSetId == thrown.MissileSetId));
                if (landed != null)
                {
                    if (exploded) landed.Durability = Math.Max(1, landed.Durability - 9 * wear);
                    if (parentStack == null && landed.Modifier?.Id == thrown.Modifier?.Id)
                        landed.Modifier = thrown.Modifier;
                    var combined = landed.ToItemInstance();
                    combined.MergeMissileKnowledge(thrown);
                    landed.CopyKnowledge(combined);
                }
            }
            return hit;
        }

        void SettleHit(MobState? targetMob)
        {
            // TippedDart 首次判定耗尽时就清除了落点，母堆实际扣损只计起点。
            float? stackWear = parentStack != null && protection > atSource ? Wear(atSource) : null;
            var survived = thrown.ApplyMissileWear(parentStack, wear, stackWear);
            if (!survived && DartRules.IsTipped(def.Id))
            {
                thrown.DefinitionId = ItemDefinitionId.Dart;
                thrown.Durability = EquipmentRules.MaxMissileDurability;
            }
            else if (!survived)
            {
                dungeon.AppendLog(runId, $"你投出的 _{def.NameZh}_ 因耐久耗尽而碎裂了。", new(AdventureAction.Shatter, def.NameZh));
                return;
            }
            if (def.Sticky && targetMob is { IsAlive: true, IsHeroAlly: false })
            {
                targetMob.StuckMissiles.Add(thrown);
            }
            else
            {
                int landing = targetMob?.Cell ?? hitCell;
                AddToGroundHeap(floor, thrown, landing);
                EnterDoor(floor, hero, landing, feedback);
                if (targetMob != null) TryTriggerTrapAtCell(runId, dungeon, floor, hero, actors, landing, rng, feedback);
            }
        }

        void FinishHit(MobState mob)
        {
            FinishMissileHit(runId, dungeon, floor, hero, mob, actors, rng, feedback);
            if (!mob.IsAlive && WarriorRules.Momentum(hero, rng)) throwDelay = 0f;
        }
    }

    private bool RollMissileHit(RunId runId, DungeonModel dungeon, FloorRuntimeState floor,
        HeroState hero, MobState targetMob, ItemInstance thrown, ActorModel actors, SimulationModel simulation,
        ItemInstance? parent, IRandomStream rng, List<DungeonFeedbackEvent> feedback, bool returning, float wear, out bool exploded)
    {
        exploded = false;
        var def = thrown.Definition;
        if (targetMob.IsHiddenMimic)
            RevealHiddenMimic(runId, dungeon, floor, hero, targetMob, feedback);
        if (targetMob.Kind is MobKind.Sheep or MobKind.Lotus or MobKind.SadGhost or MobKind.Sentry) return false;
        if (targetMob.Kind == MobKind.Statue && targetMob.IsPassiveNpc)
        {
            targetMob.IsPassiveNpc = false;
            targetMob.AiState = MobAiState.Hunting;
            targetMob.TargetCell = hero.Cell;
            dungeon.AppendLog(runId, "_活体雕像_ 受到远程攻击惊动而苏醒了！");
        }

        // 命中判定（距离 1 为 0.5x，距离 >= 2 为 1.5x；融合精准/神射/狂怒之戒与隐形突袭）
        var wasInvisible = DispelStealth(hero);
        EndTimeBubble(runId, dungeon, floor, hero, actors, simulation, rng, feedback);
        var (attack, effectiveMissileLvl) = MissileAttack(hero, thrown, !returning && floor.Size.AreAdjacent(hero.Cell, targetMob.Cell));
        var canSurprise = EquipmentRules.CanMissileSurpriseAttack(def, thrown.EffectiveLevel(hero.Level), hero.EffectiveStrength);
        var isSurprise = canSurprise && (wasInvisible || targetMob.AiState == MobAiState.Sleeping || !targetMob.SawHeroLastTurn);
        var effectiveMobDef = MobDefense(hero, targetMob,
            EquipmentRules.ComputeMissileEncumbrance(def, thrown.EffectiveLevel(hero.Level), hero.EffectiveStrength) == 0);

        bool parried = CrabBlocks(hero, targetMob, wasInvisible || isSurprise);
        if (parried) effectiveMobDef = CombatRules.InfiniteSkill;

        int OnMissileHit(int damage)
        {
            switch (def.Id)
            {
                case ItemDefinitionId.FishingSpear when targetMob.Kind == MobKind.Piranha:
                    damage = Math.Max(damage, targetMob.Hp / 2);
                    break;
                case ItemDefinitionId.Bolas:
                    BuffRules.ApplyDurationBuff(targetMob.Buffs, BuffKind.Cripple, 5f);
                    break;
                case ItemDefinitionId.Tomahawk:
                    var bleed = rng.NormalFloat(3 + effectiveMissileLvl / 2f, 6 + effectiveMissileLvl);
                    BuffRules.SetBleeding(targetMob.Buffs, MathF.Floor(bleed * EquipmentRules.DamageFactor(thrown.Augment) + 0.5f));
                    break;
            }
            if (DartRules.IsTipped(def.Id))
                damage += ApplyDartHit(def.Id, hero, targetMob, floor, rng);
            if (def.Id == ItemDefinitionId.ForceCube && targetMob.IsHeroAlly) damage /= 2;
            return WarriorRules.Attack(hero, damage);
        }

        var outcome = CombatRules.RollAttack(rng,
            attack with { Surprise = isSurprise, Invisible = wasInvisible },
            MobDefenseRoll(hero, targetMob, effectiveMobDef),
            defenseProc: damage => DefendMob(runId, dungeon, floor, targetMob, actors, simulation.Now,
                    damage, rng, feedback),
            attackProc: OnMissileHit);

        if (outcome.Hit) targetMob.AlertToHero(hero.Cell);

        if (!outcome.Hit)
        {
            dungeon.AppendLog(runId, def.Category == ItemCategory.SpiritBow
                ? $"{targetMob.NameZh} 闪开了灵能箭。"
                : $"{targetMob.NameZh} 闪开了你投出的 _{def.NameZh}_。", new(AdventureAction.ThrowMiss, LogSubject(targetMob)));
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.HeroAttackMiss, hero.Cell, targetMob.Cell, 0, "闪避")
                { IsParried = parried });
            return false;
        }

        BuffRules.RemoveBuff(targetMob.Buffs, BuffKind.Frost);
        BuffRules.RemoveBuff(targetMob.Buffs, BuffKind.Terror);
        BuffRules.RecoverCharm(targetMob.Buffs);
        hero.Milestones = hero.Milestones.Hit(outcome.Surprise, def.Category == ItemCategory.MissileWeapon);
        var stack = parent ?? thrown;
        stack.CursedKnown = true;
        // 方石攻击前已经扣过耐久；其余无母堆投掷物的最后一击不推进鉴定。
        if (parent != null || thrown.Durability > (def.Id == ItemDefinitionId.ForceCube ? 0 : wear))
            WarriorRules.Identify(hero, stack, true);
        if (parent != null) thrown.MergeMissileKnowledge(parent);
        if (def.Category == ItemCategory.MissileWeapon && !thrown.Identified &&
            hero.Belongings.Rank(ItemDefinitionId.ShardOfOblivion) > 0)
            hero.Trinkets.Thrown = 50;
        var source = WeaponEffects.Source(hero, stack);
        int dealt = ResolveWeaponHit(runId, dungeon, floor, hero, targetMob, actors, simulation, source,
            outcome.Damage, rng, feedback, out exploded);
        outcome = outcome with { Damage = dealt };
        if (outcome.Surprise)
        {
            dungeon.AppendLog(runId, $"_远程突袭！_ 你的 _{def.NameZh}_ 击中 {targetMob.NameZh}，造成 _{outcome.Damage}_ 点伤害。",
                new(AdventureAction.Throw, LogSubject(targetMob), outcome.Damage, 1));
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.HeroSurpriseHit, hero.Cell, targetMob.Cell, outcome.Damage, $"突袭 -{outcome.Damage}!"));
        }
        else
        {
            dungeon.AppendLog(runId, $"你的 _{def.NameZh}_ 击中了 {targetMob.NameZh}，造成 {outcome.Damage} 点伤害。",
                new(AdventureAction.Throw, LogSubject(targetMob), outcome.Damage));
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.HeroAttackHit, hero.Cell, targetMob.Cell, outcome.Damage, $"-{outcome.Damage}"));
        }

        return true;
    }

    private void FinishMissileHit(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        MobState mob, ActorModel actors, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        if (!mob.IsAlive)
            HandleMobDeath(runId, dungeon, floor, hero, mob, actors, rng, feedback, heroAttack: true);
    }

    private void AdvanceBoomerangs(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ActorModel actors, SimulationModel simulation, float tick, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        // 只推进当前楼层。到期时重新查出手格，不能沿用出手时的目标。
        var flights = floor.ReturningBoomerangs;
        for (int i = 0; i < flights.Count;)
        {
            var flight = flights[i];
            if (flight.Remaining > 1)
            {
                flights[i++] = flight with { Remaining = flight.Remaining - 1 };
                continue;
            }
            flights.RemoveAt(i);
            var item = flight.Item;
            var cell = flight.Destination;
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.ProjectileThrown, flight.From, cell, 0, item.DefinitionId)
                { IsBoomerangReturn = true });
            if (hero.Cell == cell)
            {
                if (hero.Belongings.IsObsoleteMissile(item))
                {
                    dungeon.AppendLog(runId, "旧的回旋镖化为了尘埃。");
                    continue;
                }
                if (hero.Belongings.TryCollect(item))
                {
                    feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.ItemPickedUp, cell, cell, 1, item.Definition.NameZh));
                    continue;
                }
            }
            else if (FindAliveMobAt(floor, cell) is { Kind: not MobKind.RatKing } mob)
            {
                var wear = EquipmentRules.MissileWear(item.Definition, item.EquipmentLevel, hero.Belongings,
                    augment: item.Augment, modifier: item.Modifier);
                if (RollMissileHit(runId, dungeon, floor, hero, mob, item, actors, simulation, null, rng, feedback,
                        true, wear, out var exploded))
                {
                    if (exploded) item.DamageFromExplosion(wear);
                    var survived = item.ApplyMissileWear(null, wear);
                    FinishMissileHit(runId, dungeon, floor, hero, mob, actors, rng, feedback);
                    if (!survived) continue;
                }
            }
            PlaceLooseItem(floor, item, cell);
            EnterDoor(floor, hero, cell, feedback);
        }
    }

    private static IEnumerable<int> CubeCells(GridSize size, int center)
    {
        yield return center;
        var point = size.CellToPoint(center);
        for (int y = point.Y - 1; y <= point.Y + 1; y++)
        for (int x = point.X - 1; x <= point.X + 1; x++)
            if (size.ContainsPoint(x, y) && (x != point.X || y != point.Y))
                yield return size.PointToCell(x, y);
    }

    private static (AttackRoll Roll, int Level) MissileAttack(HeroState hero, ItemInstance missile, bool adjacent)
    {
        var def = missile.Definition;
        var baseLevel = missile.EffectiveLevel(hero.Level);
        var sharp = WandAndRingRules.ComputeSharpshootingLevelBonus(hero.Belongings);
        var level = Math.Max(0, baseLevel + sharp);
        var (min, max) = def.Category == ItemCategory.SpiritBow
            ? SpiritBowRules.Damage(hero.Level, sharp, missile.Bonuses.CurseInfused)
            : EquipmentRules.MissileDamage(def, level, hero.EquippedWeapon);
        float accuracy = hero.AttackSkill * WandAndRingRules.ComputeAccuracyMultiplier(hero.Belongings);
        accuracy *= EquipmentRules.ComputeMissileAccuracyFactor(def, baseLevel, hero.EffectiveStrength, adjacent);
        accuracy *= WeaponEffects.Accuracy(hero, missile);
        var attack = new AttackRoll(Math.Max(1, MathF.Floor(accuracy + 0.5f)), min, max,
            CombatMultiplier(hero.Buffs), Hero: true, CloverRank: hero.Belongings.Rank(ItemDefinitionId.ThirteenLeafClover), SurpriseFloor: def.SurpriseDamageFloorRatio,
            ExcessStrength: EquipmentRules.ComputeMissileExcessStrBonusMax(def, baseLevel, hero.EffectiveStrength),
            DamageFactor: EquipmentRules.DamageFactor(missile.Augment) * WeaknessFactor(hero),
            Force: WandAndRingRules.ComputeForceArmedBonusRange(hero.Belongings, def.Tier));
        return (attack, level);
    }

    private void HitSelfWithCube(RunId runId, DungeonModel dungeon, HeroState hero,
        ItemInstance cube, int cell, ActorModel actors, SimulationModel simulation, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        DispelStealth(hero);
        var (attack, _) = MissileAttack(hero, cube, adjacent: false);
        var result = ArmorGlyphEffects.RollAgainstHero(rng, hero, null, attack, HeroDefense(hero),
            attackProc: damage => damage / 2, depth: dungeon.CurrentDepth, now: simulation.Now,
            curse: id => TriggerArmorCurse(id, runId, dungeon, dungeon.CurrentFloor, hero, null, actors, simulation, rng, feedback));
        if (!result.Hit) return;
        var tenacity = WandAndRingRules.ComputeTenacityDamageMultiplier(hero.Belongings, hero.Hp, hero.MaxHp);
        var damage = ApplyHeroDamage(hero, (int)MathF.Ceiling(result.Damage * tenacity), out var damageBeat);
        BuffRules.RemoveBuff(hero.Buffs, BuffKind.Frost);
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.MobAttackHit, cell, hero.Cell, damage, $"-{damage}") { HeroDamage = damageBeat });
        dungeon.AppendLog(runId, $"震爆方石对你造成了 {damage} 点伤害。");
        if (hero.IsAlive) return;
        FatalDamage(runId, dungeon, "你被自己的震爆方石击倒了。", hero.Cell, feedback);
    }
}
