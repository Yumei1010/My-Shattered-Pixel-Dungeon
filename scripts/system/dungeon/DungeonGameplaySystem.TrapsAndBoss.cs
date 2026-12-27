// SPD 4.0.3 (0fbf411d), levels/traps/{ExplosiveTrap,FlockTrap,ChillingTrap}.java. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.simulation.combat;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.mechanics;
using MyShatteredPixelDungeon.scripts.world.random;
using MyShatteredPixelDungeon.scripts.world.traps;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

/// <summary>
/// M3-03 下水道陷阱触发、Boss 粘咕（Goo）封层与蓄力视线校验（无 Godot 依赖）。
/// </summary>
public sealed partial class DungeonGameplaySystem
{
    private static void EnsureBossFloorLocked(
        RunId runId,
        DungeonModel dungeon,
        FloorRuntimeState floor,
        MobState boss,
        List<DungeonFeedbackEvent> feedback)
    {
        if (!boss.IsBoss || floor.IsLocked || floor.BossDefeated)
            return;

        floor.IsLocked = true;
        floor.Battle = GooBattle.Start;
        // 与原版 SewerBossLevel.seal() 一致：开战时入口楼梯被积水淹没。
        if (floor.IsBossFloor && floor.Depth == 5 && floor.Terrain[floor.EntranceCell] == TerrainType.Entrance)
            floor.SetTerrain(floor.EntranceCell, TerrainType.Water);
        dungeon.AppendLog(runId, "_粘咕发现了你！_ 楼梯已被神秘力量封锁，必须击败下水道之王才能脱身！", new(AdventureAction.GooNotice));
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BossLocked, boss.Cell, floor.EntranceCell, 0, "区域封锁!"));
        dungeon.TouchMutation(runId);
    }

    // 所有伤害来源在吸收和扣血前按传入量补时，死亡仍由原调用方统一结算。
    private static int DamageMob(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, MobState mob,
        int amount, List<DungeonFeedbackEvent> feedback, bool attack = false, BuffKind? source = null)
    {
        if (mob.Kind != MobKind.Goo || !mob.IsAlive) return mob.TakeDamage(amount, attack);
        if (source == BuffKind.Ooze) return 0;
        EnsureBossFloorLocked(runId, dungeon, floor, mob, feedback);
        if (amount > 0 && !BuffRules.HasBuff(mob.Buffs, BuffKind.Invulnerability))
            floor.Battle = floor.Battle?.Hit(amount);
        bool enraged = mob.IsEnraged;
        int damage = mob.TakeDamage(source == BuffKind.Corrosion ? amount / 2 : amount, attack);
        if (!enraged && mob.IsAlive && mob.IsEnraged)
        {
            dungeon.AppendLog(runId, "_粘咕进入了狂暴状态！_", new(AdventureAction.GooEnraged));
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BossEnraged, mob.Cell, mob.Cell, mob.Hp, "狂暴！"));
        }
        return damage;
    }

    private static bool CanGooAttack(FloorRuntimeState floor, MobState goo, int target) =>
        goo.PumpedUp == 0 ? floor.Size.AreAdjacent(goo.Cell, target) : CanGooPumpedAttack(floor, goo.Cell, target);

    // 预告只占用一次行动，第二拍与出手不再抽取攻击分支。
    private static bool ChargeGoo(RunId runId, DungeonModel dungeon, MobState goo, int target,
        IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        if (goo.PumpedUp == 2 || goo.PumpedUp == 0 && rng.NextInt(goo.IsEnraged ? 2 : 5) != 0) return false;
        bool first = ++goo.PumpedUp == 1;
        if (first && dungeon.CurrentFloor.Visibility.IsVisible(goo.Cell))
            dungeon.AppendLog(runId, "粘咕正在不断地抽动！", new(AdventureAction.GooCharge));
        feedback.Add(new(DungeonFeedbackKind.BossPumpUp, goo.Cell, target, goo.PumpedUp));
        dungeon.TouchMutation(runId);
        return true;
    }

    private static AttackRoll GooStrike(FloorRuntimeState floor, MobState goo, bool againstHero)
    {
        bool slam = goo.PumpedUp == 2;
        // 按实际出手对象扣分，命中与落空都算一次，绕柱取消不计。
        if (slam && againstHero) floor.Battle = floor.Battle?.Slam();
        goo.PumpedUp = 0;
        int scale = slam ? 3 : 1;
        return new AttackRoll((goo.IsEnraged ? 15 : 10) * (slam ? 2 : 1), scale, scale * (goo.IsEnraged ? 12 : 8),
            CombatMultiplier(goo.Buffs), DamageFactor: BuffRules.HasBuff(goo.Buffs, BuffKind.Weakness) ? .67f : 1);
    }

    /// <summary>
    /// 按原版 Goo.canAttack 规则校验蓄力猛击条件：
    /// 距离 <= 2 且双向 Ballistica(StopTarget | StopSolid | IgnoreSoftSolid) 均不被实体墙/石柱阻挡。
    /// </summary>
    private static bool CanGooPumpedAttack(FloorRuntimeState floor, int gooCell, int heroCell)
    {
        if (ChebyshevDistance(floor.Size, gooCell, heroCell) > 2)
            return false;

        const BallisticaFlags flags = BallisticaFlags.StopTarget | BallisticaFlags.StopSolid | BallisticaFlags.IgnoreSoftSolid;
        var forward = TraceProjectile(floor, [], gooCell, heroCell, flags);
        if (forward.CollisionPos != heroCell)
            return false;

        var backward = TraceProjectile(floor, [], heroCell, gooCell, flags);
        return backward.CollisionPos == gooCell;
    }

    /// <summary>
    /// 在指定格尝试触发激活状态的陷阱（踩踏或投掷物落地均可触发）。
    /// </summary>
    private bool TryTriggerTrapAtCell(
        RunId runId,
        DungeonModel dungeon,
        FloorRuntimeState floor,
        HeroState hero,
        ActorModel actors,
        int cell,
        IRandomStream rng,
        List<DungeonFeedbackEvent> feedback, bool delayed = false)
    {
        if (!floor.Traps.TryGetValue(cell, out var trap) || !trap.Active)
            return false;
        if (!delayed && DelayPress(hero, cell))
        {
            trap.Visible = true;
            floor.SetTerrain(cell, TerrainType.Trap);
            return false;
        }

        trap.Active = false;
        trap.Visible = true;
        floor.SetTerrain(cell, TerrainType.InactiveTrap);

        ActivateTrapEffect(runId, dungeon, floor, hero, actors, cell, trap.Kind, rng, feedback);
        dungeon.TouchMutation(runId);
        return true;
    }

    private void ActivateTrapEffect(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ActorModel actors, int cell, TrapKind kind, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        var def = TrapCatalog.Get(kind);
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.TrapTriggered, cell, cell, 0, def.NameZh)
            { TriggeredTrap = kind });

        switch (kind)
        {
            case TrapKind.WornDart:
            case TrapKind.PoisonDart:
                ActivateDartTrap(runId, dungeon, floor, hero, actors, cell, kind, def, rng, feedback);
                break;

            case TrapKind.Ooze:
                ActivateOozeTrap(runId, dungeon, floor, hero, cell, feedback);
                break;

            case TrapKind.Chilling:
                // ChillingTrap.activate 在触发格及周围非实体格形成十回合寒雾。关闭的门会挡住寒雾。
                foreach (int n in CubeCells(floor.Size, cell))
                    if (floor.Size.IsInteriorCell(n) && (floor.GetCachedFlags()[n] & TerrainFlags.Solid) == 0)
                        SeedGas(floor.Freezing, n, 10);
                break;

            case TrapKind.Burning:
                ActivateBurningTrap(runId, dungeon, floor, hero, cell, rng, feedback);
                break;

            case TrapKind.Alarm:
                ActivateAlarmTrap(runId, dungeon, floor, cell, feedback);
                break;
            case TrapKind.Explosive:
                // 地雷复用炸弹的伤害和地形变化，但没有物品炸弹被点燃。连锁引爆的实物仍照常记录。
                ExplodeAt(runId, dungeon, floor, hero, actors, cell, rng, feedback, conjured: true);
                break;
            case TrapKind.Flock:
                SpawnSheep(runId, dungeon, floor, hero, actors, simModel, cell, 2, 6, rng, feedback);
                break;
            case TrapKind.Summoning:
                SummonEnemies(runId, dungeon, floor, hero, actors, simModel, cell, rng, feedback);
                break;
            case TrapKind.Teleportation or TrapKind.Gateway:
                if (hero.Cell == cell) TryTeleportHeroOnCurrentFloor(runId, dungeon, floor, hero, rng, feedback);
                else if (floor.Mobs.Values.FirstOrDefault(m => m.IsAlive && m.Cell == cell && !m.Immovable) is { } subject)
                {
                    int dest = FindRandomTeleportDestination(floor, hero.Cell, rng, cell);
                    if (dest >= 0) subject.Cell = dest;
                }
                break;
            default:
                var victim = floor.Mobs.Values.FirstOrDefault(m => m.IsAlive && m.Cell == cell);
                var buffs = hero.Cell == cell ? hero.Buffs : victim?.Buffs;
                if (buffs == null) break;
                switch (kind)
                {
                    case TrapKind.Shocking: BuffRules.ApplyDurationBuff(buffs, BuffKind.Paralysis, 3); break;
                    case TrapKind.Toxic: BuffRules.ApplyPoison(buffs, 3 + floor.Depth); break;
                    case TrapKind.Confusion: BuffRules.ApplyDurationBuff(buffs, BuffKind.Vertigo, 5); break;
                    case TrapKind.Gripping:
                        int dr = victim == null ? RollHeroArmorDr(hero, rng) : rng.NormalIntRange(0, victim.DrMax);
                        BuffRules.SetBleeding(buffs, Math.Max(0, 2 + floor.Depth / 2 - dr / 2));
                        BuffRules.ApplyDurationBuff(buffs, BuffKind.Cripple, 10);
                        break;
                    case TrapKind.Rockfall:
                        int damage = rng.NormalIntRange(3 + floor.Depth, 6 + 2 * floor.Depth);
                        if (victim == null)
                        {
                            ApplyIndirectDamage(hero, damage, cell, feedback, DungeonDamageSource.Rockfall);
                            if (!hero.IsAlive) FatalDamage(runId, dungeon, def.NameZh, cell, feedback);
                        }
                        else
                        {
                            DamageMob(runId, dungeon, floor, victim, damage, feedback);
                            if (!victim.IsAlive) HandleMobDeath(runId, dungeon, floor, hero, victim, actors, rng, feedback);
                        }
                        break;
                    default: throw new ArgumentOutOfRangeException(nameof(kind));
                }
                break;
        }

    }

    private static void ActivateDartTrap(
        RunId runId,
        DungeonModel dungeon,
        FloorRuntimeState floor,
        HeroState hero,
        ActorModel actors,
        int trapCell,
        TrapKind kind,
        TrapDefinition def,
        IRandomStream rng,
        List<DungeonFeedbackEvent> feedback)
    {
        var hitHero = false;
        MobState? hitMob = null;

        if (hero.IsAlive && hero.Cell == trapCell)
        {
            hitHero = true;
        }
        else if (FindAliveMobAt(floor, trapCell) is { } standingMob)
        {
            hitMob = standingMob;
        }
        else
        {
            var occupiedAll = BuildAllCharOccupiedMask(floor, hero);
            var range = MathF.Max(6f, CombatRules.DefaultHeroViewDistance) + 0.5f;
            var bestDist = float.MaxValue;

            if (hero.IsAlive)
            {
                var d = EuclideanDistance(floor.Size, trapCell, hero.Cell);
                if (d <= range)
                {
                    var trace = TraceProjectile(floor, occupiedAll, trapCell, hero.Cell, BallisticaFlags.Projectile);
                    if (trace.CollisionPos == hero.Cell)
                    {
                        bestDist = d;
                        hitHero = true;
                    }
                }
            }

            foreach (var mob in floor.Mobs.Values.OrderBy(m => m.ActorId.Value))
            {
                if (!mob.IsAlive)
                    continue;
                var d = EuclideanDistance(floor.Size, trapCell, mob.Cell);
                if (d > range || d >= bestDist)
                    continue;
                var trace = TraceProjectile(floor, occupiedAll, trapCell, mob.Cell, BallisticaFlags.Projectile);
                if (trace.CollisionPos == mob.Cell)
                {
                    bestDist = d;
                    hitHero = false;
                    hitMob = mob;
                }
            }
        }

        if (!hitHero && hitMob is null)
        {
            dungeon.AppendLog(runId, $"{def.NameZh} 被触发，但射程内没有目标。", new(AdventureAction.HistoryOnly));
            return;
        }

        var rawDamage = rng.NormalIntRange(4, 8);
        var projTag = kind == TrapKind.PoisonDart ? "poison_dart" : "dart";

        if (hitHero)
        {
            var dr = RollHeroArmorDr(hero, rng);
            var dmg = Math.Max(0, rawDamage - dr);
            if (dmg > 0)
            {
                var tenacityMult = WandAndRingRules.ComputeTenacityDamageMultiplier(hero.Belongings, hero.Hp, hero.MaxHp);
                if (MathF.Abs(tenacityMult - 1f) > 0.0001f)
                    dmg = Math.Max(0, (int)MathF.Ceiling(dmg * tenacityMult));
            }
            dmg = ApplyHeroDamage(hero, dmg, out var damageBeat);
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.ProjectileThrown, trapCell, hero.Cell, 0, projTag) { TriggeredTrap = kind });
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.MobAttackHit, trapCell, hero.Cell, dmg, $"-{dmg}") { HeroDamage = damageBeat, TriggeredTrap = kind });
            dungeon.AppendLog(runId, $"_{def.NameZh}_ 发射飞镖击中了你，造成 _{dmg}_ 点伤害！", new(AdventureAction.HistoryOnly));

            if (kind == TrapKind.PoisonDart && hero.IsAlive)
            {
                var rawPoison = TrapCatalog.ComputePoisonDartDuration(floor.Depth);
                var poisonDur = Math.Max(1, (int)MathF.Round(rawPoison * WandAndRingRules.ComputeElementsPowerMultiplier(hero.Belongings)));
                BuffRules.ApplyPoison(hero.Buffs, poisonDur);
                dungeon.AppendLog(runId, $"_毒镖的剧毒渗入了伤口！_（中毒 {poisonDur} 回合）", new(AdventureAction.HistoryOnly));
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, hero.Cell, hero.Cell, poisonDur, "中毒!") { EffectBuff = BuffKind.Poison, TriggeredTrap = kind });
            }

            if (!hero.IsAlive)
            {
                var cause = $"你在下水道第 {dungeon.CurrentDepth} 层触发{def.NameZh}阵亡。";
                FatalDamage(runId, dungeon, cause, trapCell, feedback);
            }
            return;
        }

        if (hitMob is not null)
        {
            var dr = hitMob.DrMax > 0 ? rng.NormalIntRange(0, hitMob.DrMax) : 0;
            var dmg = Math.Max(0, rawDamage - dr);
            if (hitMob.AiState == MobAiState.Sleeping)
            {
                hitMob.AlertOnNextAct = true;
                hitMob.AiState = MobAiState.Hunting;
                hitMob.TargetCell = hero.Cell;
            }
            BuffRules.RecoverCharm(hitMob.Buffs);
            DamageMob(runId, dungeon, floor, hitMob, dmg, feedback);
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.ProjectileThrown, trapCell, hitMob.Cell, 0, projTag) { TriggeredTrap = kind });
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.HeroAttackHit, trapCell, hitMob.Cell, dmg, $"-{dmg}") { TriggeredTrap = kind });
            if (floor.Visibility.IsVisible(hitMob.Cell))
                dungeon.AppendLog(runId, $"{def.NameZh} 发射飞镖击中了 {hitMob.NameZh}，造成 _{dmg}_ 点伤害。", new(AdventureAction.HistoryOnly));

            if (kind == TrapKind.PoisonDart && hitMob.IsAlive)
            {
                var poisonDur = TrapCatalog.ComputePoisonDartDuration(floor.Depth);
                BuffRules.ApplyPoison(hitMob.Buffs, poisonDur);
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, hitMob.Cell, hitMob.Cell, poisonDur, "中毒") { EffectBuff = BuffKind.Poison, TriggeredTrap = kind });
            }

            if (!hitMob.IsAlive)
                HandleMobDeath(runId, dungeon, floor, hero, hitMob, actors, rng, feedback);
        }
    }

    private static void ActivateOozeTrap(
        RunId runId,
        DungeonModel dungeon,
        FloorRuntimeState floor,
        HeroState hero,
        int trapCell,
        List<DungeonFeedbackEvent> feedback)
    {
        var center = floor.Size.CellToPoint(trapCell);
        var affectedAny = false;
        for (var dy = -1; dy <= 1; dy++)
        {
            for (var dx = -1; dx <= 1; dx++)
            {
                var nx = center.X + dx;
                var ny = center.Y + dy;
                if (!floor.Size.ContainsPoint(nx, ny))
                    continue;
                var n = floor.Size.PointToCell(nx, ny);
                if ((TerrainRules.GetBaseFlags(floor.Terrain[n]) & TerrainFlags.Solid) != 0)
                    continue;

                if (hero.IsAlive && hero.Cell == n)
                {
                    BuffRules.ApplyOoze(hero.Buffs);
                    affectedAny = true;
                    dungeon.AppendLog(runId, "_淤泥陷阱喷溅出苛性淤泥！_ 踩入积水可将其洗净。", new(AdventureAction.HistoryOnly));
                    feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, trapCell, hero.Cell, 0, "淤泥!") { EffectBuff = BuffKind.Ooze, TriggeredTrap = TrapKind.Ooze });
                }

                if (FindAliveMobAt(floor, n) is { OozeImmune: false } mob && !mob.Flying)
                {
                    BuffRules.ApplyOoze(mob.Buffs);
                    affectedAny = true;
                    if (mob.AiState == MobAiState.Sleeping)
                    {
                        mob.AlertOnNextAct = true;
                        mob.AiState = MobAiState.Hunting;
                        mob.TargetCell = hero.Cell;
                    }
                    if (mob.IsBoss)
                        EnsureBossFloorLocked(runId, dungeon, floor, mob, feedback);
                    if (floor.Visibility.IsVisible(mob.Cell))
                        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, trapCell, mob.Cell, 0, "淤泥") { EffectBuff = BuffKind.Ooze, TriggeredTrap = TrapKind.Ooze });
                }
            }
        }

        if (!affectedAny)
            dungeon.AppendLog(runId, "淤泥陷阱被触发，四周溅满苛性淤泥。", new(AdventureAction.HistoryOnly));
    }

    private void ActivateBurningTrap(
        RunId runId,
        DungeonModel dungeon,
        FloorRuntimeState floor,
        HeroState hero,
        int trapCell,
        IRandomStream rng,
        List<DungeonFeedbackEvent> feedback)
    {
        var center = floor.Size.CellToPoint(trapCell);
        var affectedAny = false;
        for (var dy = -1; dy <= 1; dy++)
        {
            for (var dx = -1; dx <= 1; dx++)
            {
                var nx = center.X + dx;
                var ny = center.Y + dy;
                if (!floor.Size.ContainsPoint(nx, ny))
                    continue;
                var n = floor.Size.PointToCell(nx, ny);
                if (floor.Terrain[n] is TerrainType.Barricade or TerrainType.Bookshelf)
                {
                    var wasBarricade = floor.Terrain[n] == TerrainType.Barricade;
                    floor.SetTerrain(n, TerrainType.Embers);
                    affectedAny = true;
                    if (wasBarricade)
                        dungeon.AppendLog(runId, "_火焰陷阱烧毁了木质路障！_", new(AdventureAction.HistoryOnly));
                    continue;
                }
                if ((TerrainRules.GetBaseFlags(floor.Terrain[n]) & TerrainFlags.Solid) != 0)
                    continue;

                if (floor.Terrain[n] is TerrainType.HighGrass or TerrainType.Grass or TerrainType.FurrowedGrass)
                    floor.SetTerrain(n, TerrainType.Embers);

                if (floor.Terrain[n] == TerrainType.Water)
                    continue;

                BurnGroundItems(runId, dungeon, floor, n, rng, feedback);
                if (hero.IsAlive && hero.Cell == n && ArmorGlyphEffects.TryIgnite(hero, rng))
                {
                    affectedAny = true;
                    dungeon.AppendLog(runId, "_火焰陷阱引燃了烈火！_ 你陷入燃烧状态（踩水可熄灭）！", new(AdventureAction.HistoryOnly));
                    feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, trapCell, hero.Cell, 0, "燃烧!") { EffectBuff = BuffKind.Burning, TriggeredTrap = TrapKind.Burning });
                }

                if (FindAliveMobAt(floor, n) is { } mob && mob.Kind != MobKind.RatKing)
                {
                    if (mob.Kind == MobKind.Statue && mob.IsPassiveNpc)
                    {
                        mob.IsPassiveNpc = false;
                        mob.AiState = MobAiState.Hunting;
                        mob.TargetCell = hero.Cell;
                    }
                    BuffRules.ApplyBurning(mob.Buffs);
                    affectedAny = true;
                    if (mob.AiState == MobAiState.Sleeping)
                    {
                        mob.AlertOnNextAct = true;
                        mob.AiState = MobAiState.Hunting;
                        mob.TargetCell = hero.Cell;
                    }
                    if (mob.IsBoss)
                        EnsureBossFloorLocked(runId, dungeon, floor, mob, feedback);
                    if (floor.Visibility.IsVisible(mob.Cell))
                        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, trapCell, mob.Cell, 0, "燃烧") { EffectBuff = BuffKind.Burning, TriggeredTrap = TrapKind.Burning });
                }
            }
        }

        if (!affectedAny)
            dungeon.AppendLog(runId, "火焰陷阱轰然燃起，烤焦了周围的地面。", new(AdventureAction.HistoryOnly));
    }

    private static void ActivateAlarmTrap(
        RunId runId,
        DungeonModel dungeon,
        FloorRuntimeState floor,
        int trapCell,
        List<DungeonFeedbackEvent> feedback)
    {
        foreach (var mob in floor.Mobs.Values)
        {
            if (!mob.IsAlive || mob.Kind == MobKind.RatKing || mob.IsPassiveNpc)
                continue;
            mob.ShowBeckon();
            if (mob.AiState is not (MobAiState.Hunting or MobAiState.Fleeing))
            {
                if (mob.AiState != MobAiState.Passive) mob.AiState = MobAiState.Wandering;
                mob.TargetCell = trapCell;
            }
            if (mob.IsBoss)
                EnsureBossFloorLocked(runId, dungeon, floor, mob, feedback);
        }

        if (floor.Visibility.IsVisible(trapCell))
            dungeon.AppendLog(runId, "陷阱产生的尖锐的警报声在地牢里回荡！", new(AdventureAction.Alarm));
    }

    private static bool[] BuildAllCharOccupiedMask(FloorRuntimeState floor, HeroState hero)
    {
        var mask = BuildOccupiedMobMask(floor);
        if (hero.IsAlive && floor.Size.ContainsCell(hero.Cell))
            mask[hero.Cell] = true;
        return mask;
    }

    private static int RollHeroArmorDr(HeroState hero, IRandomStream rng)
    {
        var armor = hero.EquippedArmor;
        var armorDef = armor?.Definition;
        var armorLvl = armor?.EquipmentLevel ?? 0;
        var drPenalty = EquipmentRules.ComputeArmorDrPenalty(armorDef, armorLvl, hero.EffectiveStrength);
        var dr = 0;
        if (armor != null)
        {
            var clampedMin = Math.Clamp(hero.ArmorDrMin, 0, hero.ArmorDrMax);
            dr = rng.NormalIntRange(clampedMin, hero.ArmorDrMax);
            if (drPenalty > 0)
                dr = Math.Max(0, dr - drPenalty);
        }

        var weaponDef = hero.EquippedWeapon?.Definition;
        var weaponLvl = hero.EquippedWeapon?.EquipmentLevel ?? 0;
        if (weaponDef is not null && weaponDef.DefenseBonus > 0)
        {
            var enc = EquipmentRules.ComputeWeaponEncumbrance(weaponDef, weaponLvl, hero.EffectiveStrength);
            var bonus = EquipmentRules.ComputeWeaponDefense(weaponDef, weaponLvl);
            dr += Math.Max(0, rng.NormalIntRange(0, bonus) - 2 * enc);
        }

        return dr;
    }

    private static float EuclideanDistance(GridSize size, int a, int b)
    {
        var pa = size.CellToPoint(a);
        var pb = size.CellToPoint(b);
        var dx = pa.X - pb.X;
        var dy = pa.Y - pb.Y;
        return MathF.Sqrt(dx * dx + dy * dy);
    }
}
