using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.mechanics;
using MyShatteredPixelDungeon.scripts.world.random;

using MyShatteredPixelDungeon.scripts.simulation.combat;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

/// <summary>
/// M3-04 法杖施放（7 种核心法杖差异化弹道/效果、诅咒乱射、被动使用鉴定与每回合充能，无 Godot 依赖）。
/// </summary>
public sealed partial class DungeonGameplaySystem
{
    private (bool Accepted, float TimeCost, bool FloorChanged, string? RejectReason, string? RejectMessage) ExecuteZapWand(
        RunId runId,
        DungeonModel dungeon,
        FloorRuntimeState floor,
        HeroState hero,
        ActorModel actors,
        SimulationModel simulation,
        IRandomStream rng,
        int wandItemId,
        int targetCell,
        List<DungeonFeedbackEvent> feedback)
    {
        if (!floor.Size.ContainsCell(targetCell) || targetCell == hero.Cell)
            return (false, 0f, false, RunReasonCodes.InvalidTarget, "不能以自身为目标施放法杖。");

        var wand = hero.Belongings.FindInBackpack(wandItemId);
        if (BuffRules.HasBuff(hero.Buffs, BuffKind.MagicImmune))
            return (false, 0, false, RunReasonCodes.InvalidTarget, "驱魔期间无法施放法杖。");
        if (wand is null || wand.Definition.Category != ItemCategory.Wand)
            return (false, 0f, false, RunReasonCodes.InvalidTarget, "背包中未找到指定的法杖。");

        if (wand.MaxCharges <= 0)
            wand.InitializeMagicState();

        var chargesToSpend = wand.Cursed
            ? 1
            : WandAndRingRules.ComputeWandChargesPerCast(wand.DefinitionId, wand.CurCharges);

        if (wand.CurCharges < chargesToSpend)
            return (false, 0f, false, RunReasonCodes.InvalidTarget, $"_{wand.FormatDisplayNameZh(hero.Belongings.Identification)}_ 充能不足，请等待充能恢复。");

        var heroPt = floor.Size.CellToPoint(hero.Cell);
        var tgtPt = floor.Size.CellToPoint(targetCell);
        if (tgtPt.X < heroPt.X) hero.FacingLeft = true;
        else if (tgtPt.X > heroPt.X) hero.FacingLeft = false;

        hero.JustMovedThroughDoor = false;
        BuffRules.RemoveBuff(hero.Buffs, BuffKind.Invisibility);
        EndTimeBubble(runId, dungeon, floor, hero, actors, simulation, rng, feedback);

        // 检查魔弹法杖赋予的 MagicCharge 强化（低级法杖临时借用高等级）
        var effectiveLvl = wand.Level;
        var magicCharge = BuffRules.GetBuff(hero.Buffs, BuffKind.MagicCharge);
        var consumedMagicCharge = false;
        if (magicCharge is not null
            && !string.Equals(wand.DefinitionId, ItemDefinitionId.WandMagicMissile, StringComparison.Ordinal)
            && magicCharge.FlatPerTick > effectiveLvl)
        {
            effectiveLvl = magicCharge.FlatPerTick;
            consumedMagicCharge = true;
        }

        wand.CurCharges = Math.Max(0, wand.CurCharges - chargesToSpend);
        if (wand.CurCharges == 0 && hero.Warrior.TransformedRank("backup_barrier") is > 0 and var barrier)
            WarriorRules.GiveBarrier(hero, 1 + 2 * barrier);
        wand.CurChargeKnown = true;
        wand.CursedKnown = true;

        var occupied = BuildOccupiedMobMask(floor);
        var flags = WandAndRingRules.GetWandCollisionFlags(wand.DefinitionId, wand.Cursed);
        var bolt = Ballistica.Cast(floor.Size, floor.Terrain, occupied, hero.Cell, targetCell, flags);

        if (wand.Cursed)
        {
            ResolveCursedWandZap(runId, dungeon, floor, hero, actors, simulation, wand, bolt, rng, feedback);
        }
        else
        {
            ResolveNormalWandZap(runId, dungeon, floor, hero, actors, simulation, wand, bolt, effectiveLvl, chargesToSpend, rng, feedback);
        }

        if (consumedMagicCharge)
            BuffRules.RemoveBuff(hero.Buffs, BuffKind.MagicCharge);

        // 原版 Wand.wandUsed 被动使用鉴定（累计 10 次后自动揭示等级与完整属性）
        if (!wand.Identified)
        {
            wand.UsesLeftToId = MathF.Max(0f, wand.UsesLeftToId - 1f);
            if (wand.UsesLeftToId <= 0f)
            {
                wand.Identified = true;
                dungeon.AppendLog(runId, $"通过反复施法，你彻底摸清了 _{wand.FormatDisplayNameZh(hero.Belongings.Identification)}_ 的特性！");
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.ItemIdentified, hero.Cell, hero.Cell, wand.Level, "法杖已鉴定"));
            }
        }

        dungeon.TouchMutation(runId);
        return (true, WandAndRingRules.WandZapTime, false, null, null);
    }

    private void ResolveNormalWandZap(
        RunId runId,
        DungeonModel dungeon,
        FloorRuntimeState floor,
        HeroState hero,
        ActorModel actors,
        SimulationModel simulation,
        ItemInstance wand,
        BallisticaResult bolt,
        int effectiveLvl,
        int chargesUsed,
        IRandomStream rng,
        List<DungeonFeedbackEvent> feedback)
    {
        var arcanaMult = WandAndRingRules.ComputeArcanaPowerMultiplier(hero.Belongings);
        var dmgMult = MathF.Sqrt(MathF.Max(0.25f, arcanaMult));

        switch (wand.DefinitionId)
        {
            case ItemDefinitionId.WandMagicMissile:
                ZapMagicMissile(runId, dungeon, floor, hero, actors, simulation, wand, bolt, effectiveLvl, dmgMult, rng, feedback);
                break;
            case ItemDefinitionId.WandFireblast:
                ZapFireblast(runId, dungeon, floor, hero, actors, simulation, bolt, effectiveLvl, chargesUsed, dmgMult, rng, feedback);
                break;
            case ItemDefinitionId.WandFrost:
                ZapFrost(runId, dungeon, floor, hero, actors, simulation, bolt, effectiveLvl, dmgMult, rng, feedback);
                break;
            case ItemDefinitionId.WandLightning:
                ZapLightning(runId, dungeon, floor, hero, actors, simulation, bolt, effectiveLvl, dmgMult, rng, feedback);
                break;
            case ItemDefinitionId.WandDisintegration:
                ZapDisintegration(runId, dungeon, floor, hero, actors, simulation, bolt, effectiveLvl, dmgMult, rng, feedback);
                break;
            case ItemDefinitionId.WandBlastWave:
                ZapBlastWave(runId, dungeon, floor, hero, actors, simulation, bolt, effectiveLvl, dmgMult, rng, feedback);
                break;
            case ItemDefinitionId.WandPrismaticLight:
                ZapPrismaticLight(runId, dungeon, floor, hero, actors, simulation, bolt, effectiveLvl, dmgMult, rng, feedback);
                break;
            default:
                ZapMagicMissile(runId, dungeon, floor, hero, actors, simulation, wand, bolt, effectiveLvl, dmgMult, rng, feedback);
                break;
        }
    }

    private void ZapMagicMissile(
        RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero, ActorModel actors, SimulationModel simulation,
        ItemInstance wand, BallisticaResult bolt, int lvl, float dmgMult, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        var hitCell = bolt.CollisionPos;
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.WandZapped, hero.Cell, hitCell, 0, ItemDefinitionId.WandMagicMissile));

        var mob = FindAliveMobAt(floor, hitCell);
        if (mob is null)
        {
            TryTriggerTrapAtCell(runId, dungeon, floor, hero, actors, hitCell, rng, feedback);
            dungeon.AppendLog(runId, "奥术魔弹击中了空地。");
            return;
        }

        var (min, max) = WandAndRingRules.ComputeWandDamageRange(ItemDefinitionId.WandMagicMissile, lvl);
        var dmg = Math.Max(1, (int)MathF.Round(rng.NormalIntRange(min, max) * dmgMult));
        ApplyWandDamageToMob(runId, dungeon, floor, hero, mob, actors, simulation, dmg, "魔弹法杖", rng, feedback);

        var hasLowerWand = hero.Belongings.Backpack.Any(i => i.ItemId != wand.ItemId && i.Definition.Category == ItemCategory.Wand && i.Level < lvl);
        if (hasLowerWand || BuffRules.HasBuff(hero.Buffs, BuffKind.MagicCharge))
        {
            BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.MagicCharge, BuffRules.MagicChargeDuration, flatPayload: lvl);
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, hero.Cell, hero.Cell, lvl, "魔力强化"));
        }
    }

    private void ZapFireblast(
        RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero, ActorModel actors, SimulationModel simulation,
        BallisticaResult bolt, int lvl, int chargesUsed, float dmgMult, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        var maxAllowedRange = WandAndRingRules.ComputeFireblastRange(chargesUsed);
        var maxRange = Math.Min(bolt.Distance, maxAllowedRange);
        var endCell = bolt.Path[maxRange];
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.WandZapped, hero.Cell, endCell, chargesUsed, ItemDefinitionId.WandFireblast));

        var affectedCells = new HashSet<int>();
        for (var i = 1; i <= maxRange; i++)
        {
            var c = bolt.Path[i];
            affectedCells.Add(c);
            if (chargesUsed >= 2 && i >= 2)
            {
                var pt = floor.Size.CellToPoint(c);
                ReadOnlySpan<(int Dx, int Dy)> orth = [(1, 0), (-1, 0), (0, 1), (0, -1)];
                foreach (var (dx, dy) in orth)
                {
                    if (!floor.Size.ContainsPoint(pt.X + dx, pt.Y + dy)) continue;
                    var adj = floor.Size.PointToCell(pt.X + dx, pt.Y + dy);
                    if (adj != hero.Cell && ((TerrainRules.GetBaseFlags(floor.Terrain[adj]) & TerrainFlags.Solid) == 0 || floor.Terrain[adj] is TerrainType.Barricade or TerrainType.Bookshelf))
                        affectedCells.Add(adj);
                }
            }
        }
        // Ballistica 在硬实体格前 1 格停止，因此阻挡射线的易燃实体格位于 bolt.Path[bolt.Distance + 1]。
        if (bolt.Distance < maxAllowedRange && bolt.Distance + 1 < bolt.Path.Length)
        {
            var blockedCell = bolt.Path[bolt.Distance + 1];
            if (floor.Terrain[blockedCell] is TerrainType.Barricade or TerrainType.Bookshelf)
                affectedCells.Add(blockedCell);
        }

        var (min, max) = WandAndRingRules.ComputeWandDamageRange(ItemDefinitionId.WandFireblast, lvl, chargesUsed);
        var hitCount = 0;
        foreach (var cell in affectedCells.OrderBy(c => c))
        {
            BurnGroundItems(runId, dungeon, floor, cell, rng);
            if (floor.Terrain[cell] == TerrainType.Door)
                floor.SetTerrain(cell, TerrainType.OpenDoor);
            if (floor.Terrain[cell] == TerrainType.Barricade)
            {
                floor.SetTerrain(cell, TerrainType.Embers);
                dungeon.AppendLog(runId, "_焰浪烧毁了木质路障！_");
            }
            else if (floor.Terrain[cell] is TerrainType.HighGrass or TerrainType.Grass or TerrainType.FurrowedGrass or TerrainType.Bookshelf)
            {
                floor.SetTerrain(cell, TerrainType.Embers);
            }

            var mob = FindAliveMobAt(floor, cell);
            if (mob is null)
                continue;

            hitCount++;
            var dmg = Math.Max(1, (int)MathF.Round(rng.NormalIntRange(min, max) * dmgMult));
            ApplyWandDamageToMob(runId, dungeon, floor, hero, mob, actors, simulation, dmg, "焰浪法杖", rng, feedback);
            if (!mob.IsAlive)
                continue;

            if (floor.Terrain[mob.Cell] != TerrainType.Water)
                BuffRules.ApplyBurning(mob.Buffs);
            if (chargesUsed == 2)
                BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Chill, 4f);
            else if (chargesUsed >= 3)
                BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Paralysis, 4f);
        }

        if (hitCount == 0)
            dungeon.AppendLog(runId, $"焰浪法杖倾泻 {chargesUsed} 格魔力，灼烧了前方区域。");
    }

    private void ZapFrost(
        RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero, ActorModel actors, SimulationModel simulation,
        BallisticaResult bolt, int lvl, float dmgMult, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        var hitCell = bolt.CollisionPos;
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.WandZapped, hero.Cell, hitCell, 0, ItemDefinitionId.WandFrost));
        FreezeGroundItems(runId, dungeon, floor, hero, hitCell, rng, feedback);

        var mob = FindAliveMobAt(floor, hitCell);
        if (mob is null)
        {
            TryTriggerTrapAtCell(runId, dungeon, floor, hero, actors, hitCell, rng, feedback);
            dungeon.AppendLog(runId, "冰霜魔弹落在了空地上。");
            return;
        }

        BuffRules.RemoveBuff(mob.Buffs, BuffKind.Burning);
        if (BuffRules.HasBuff(mob.Buffs, BuffKind.Frost))
        {
            dungeon.AppendLog(runId, $"{mob.NameZh} 已被冰封，冰霜魔弹未能造成额外伤害。");
            return;
        }

        var (min, max) = WandAndRingRules.ComputeWandDamageRange(ItemDefinitionId.WandFrost, lvl);
        var rawDmg = rng.NormalIntRange(min, max) * dmgMult;
        var existingChill = BuffRules.GetBuff(mob.Buffs, BuffKind.Chill);
        if (existingChill is not null)
        {
            var chillTurns = MathF.Min(10f, existingChill.Remaining);
            rawDmg *= MathF.Pow(0.9333f, chillTurns);
        }

        var dmg = Math.Max(1, (int)MathF.Round(rawDmg));
        ApplyWandDamageToMob(runId, dungeon, floor, hero, mob, actors, simulation, dmg, "冰霜法杖", rng, feedback);
        if (mob.IsAlive)
        {
            var onWater = !mob.Flying && floor.Terrain[mob.Cell] == TerrainType.Water;
            var chillDur = (onWater ? 4 : 2) + lvl;
            BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Chill, chillDur);
            if (onWater && existingChill is not null && existingChill.Remaining >= 6f)
            {
                BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Frost, 6f);
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, mob.Cell, mob.Cell, 6, "冰冻!"));
            }
            else
            {
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, mob.Cell, mob.Cell, chillDur, "寒冷"));
            }
        }
    }

    private void ZapLightning(
        RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero, ActorModel actors, SimulationModel simulation,
        BallisticaResult bolt, int lvl, float dmgMult, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        var hitCell = bolt.CollisionPos;
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.WandZapped, hero.Cell, hitCell, 0, ItemDefinitionId.WandLightning));

        var primary = FindAliveMobAt(floor, hitCell);
        if (primary is null)
        {
            TryTriggerTrapAtCell(runId, dungeon, floor, hero, actors, hitCell, rng, feedback);
            dungeon.AppendLog(runId, "雷霆电弧在地面噼啪作响。");
            return;
        }

        // 原版 WandOfLightning.arc：沿距离 1（涉水距离 2）递归传导；英雄仅在相邻时受半伤。
        var affectedMobs = new List<MobState> { primary };
        var visitedMobIds = new HashSet<ActorId> { primary.ActorId };
        var hitHero = false;
        var queue = new Queue<MobState>();
        queue.Enqueue(primary);

        while (queue.Count > 0)
        {
            var cur = queue.Dequeue();
            var arcDist = floor.Terrain[cur.Cell] == TerrainType.Water ? 2 : 1;

            if (!hitHero && ChebyshevDistance(floor.Size, cur.Cell, hero.Cell) <= 1)
                hitHero = true;

            foreach (var other in floor.Mobs.Values.OrderBy(m => m.ActorId.Value))
            {
                if (!other.IsAlive || visitedMobIds.Contains(other.ActorId))
                    continue;
                if (ChebyshevDistance(floor.Size, cur.Cell, other.Cell) <= arcDist)
                {
                    visitedMobIds.Add(other.ActorId);
                    affectedMobs.Add(other);
                    queue.Enqueue(other);
                    feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.WandZapped, cur.Cell, other.Cell, 0, ItemDefinitionId.WandLightning));
                }
            }
        }

        var totalTargets = affectedMobs.Count + (hitHero ? 1 : 0);
        var mult = floor.Terrain[hitCell] == TerrainType.Water
            ? 1.0f
            : 0.4f + (0.6f / Math.Max(1, totalTargets));
        var (min, max) = WandAndRingRules.ComputeWandDamageRange(ItemDefinitionId.WandLightning, lvl);

        foreach (var mob in affectedMobs)
        {
            var dmg = Math.Max(1, (int)MathF.Round(rng.NormalIntRange(min, max) * mult * dmgMult));
            ApplyWandDamageToMob(runId, dungeon, floor, hero, mob, actors, simulation, dmg, "雷霆法杖", rng, feedback);
        }

        if (hitHero && hero.IsAlive)
        {
            var selfDmg = Math.Max(1, (int)MathF.Round(rng.NormalIntRange(min, max) * mult * 0.5f * WandAndRingRules.ComputeElementsPowerMultiplier(hero.Belongings)));
            selfDmg = WarriorRules.Absorb(hero, ArmorGlyphEffects.ResistMagic(hero, selfDmg, rng));
            hero.Hp = Math.Max(0, hero.Hp - selfDmg);
            dungeon.AppendLog(runId, $"连锁闪电反噬到了你自身，造成 _{selfDmg}_ 点电击伤害！");
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.MobAttackHit, hitCell, hero.Cell, selfDmg, $"-{selfDmg}"));
            if (!hero.IsAlive)
            {
                var cause = $"你在下水道第 {dungeon.CurrentDepth} 层被自己的雷霆法杖电击倒下。";
                dungeon.MarkGameOver(runId, cause);
                dungeon.AppendLog(runId, $"_{cause}_");
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.HeroDied, hero.Cell, hero.Cell, 0, "阵亡"));
            }
        }
    }

    private void ZapDisintegration(
        RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero, ActorModel actors, SimulationModel simulation,
        BallisticaResult bolt, int lvl, float dmgMult, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        var maxDist = Math.Min(WandAndRingRules.ComputeDisintegrationRange(lvl), bolt.Path.Length - 1);
        var endCell = bolt.Path[maxDist];
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.WandZapped, hero.Cell, endCell, 0, ItemDefinitionId.WandDisintegration));

        var hitMobs = new List<MobState>();
        var terrainPassed = 2;
        var terrainBonus = 0;

        for (var i = 1; i <= maxDist; i++)
        {
            var c = bolt.Path[i];
            if (FindAliveMobAt(floor, c) is { } mob)
            {
                terrainBonus += terrainPassed / 3;
                terrainPassed %= 3;
                hitMobs.Add(mob);
            }

            var tFlags = TerrainRules.GetBaseFlags(floor.Terrain[c]);
            if ((tFlags & TerrainFlags.Solid) != 0)
                terrainPassed++;
            if (floor.Terrain[c] == TerrainType.Barricade)
            {
                floor.SetTerrain(c, TerrainType.Embers);
                dungeon.AppendLog(runId, "_解离射线摧毁了木质路障！_");
            }
            else if (floor.Terrain[c] is TerrainType.HighGrass or TerrainType.Grass or TerrainType.FurrowedGrass or TerrainType.Bookshelf)
            {
                floor.SetTerrain(c, TerrainType.Embers);
            }
        }

        var bonusLvl = lvl + Math.Max(0, hitMobs.Count - 1) + terrainBonus;
        var (min, max) = WandAndRingRules.ComputeWandDamageRange(ItemDefinitionId.WandDisintegration, bonusLvl);
        foreach (var mob in hitMobs)
        {
            var dmg = Math.Max(1, (int)MathF.Round(rng.NormalIntRange(min, max) * dmgMult));
            ApplyWandDamageToMob(runId, dungeon, floor, hero, mob, actors, simulation, dmg, "解离法杖", rng, feedback);
        }

        if (hitMobs.Count == 0)
            dungeon.AppendLog(runId, "解离射线穿透前方空间，但未命中敌人。");
    }

    private void ZapBlastWave(
        RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero, ActorModel actors, SimulationModel simulation,
        BallisticaResult bolt, int lvl, float dmgMult, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        var hitCell = bolt.CollisionPos;
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.WandZapped, hero.Cell, hitCell, 0, ItemDefinitionId.WandBlastWave));

        var center = floor.Size.CellToPoint(hitCell);
        var (min, max) = WandAndRingRules.ComputeWandDamageRange(ItemDefinitionId.WandBlastWave, lvl);
        var targetsToPush = new List<(MobState Mob, int DirX, int DirY, int Strength)>();

        for (var dy = -1; dy <= 1; dy++)
        {
            for (var dx = -1; dx <= 1; dx++)
            {
                var nx = center.X + dx;
                var ny = center.Y + dy;
                if (!floor.Size.ContainsPoint(nx, ny)) continue;
                var cell = floor.Size.PointToCell(nx, ny);
                TryTriggerTrapAtCell(runId, dungeon, floor, hero, actors, cell, rng, feedback);

                var mob = FindAliveMobAt(floor, cell);
                if (mob is null) continue;

                var dmg = Math.Max(1, (int)MathF.Round(rng.NormalIntRange(min, max) * dmgMult));
                ApplyWandDamageToMob(runId, dungeon, floor, hero, mob, actors, simulation, dmg, "冲击波法杖", rng, feedback);
                if (!mob.IsAlive) continue;

                if (dx == 0 && dy == 0)
                {
                    var fromPt = floor.Size.CellToPoint(hero.Cell);
                    var pushDx = Math.Sign(center.X - fromPt.X);
                    var pushDy = Math.Sign(center.Y - fromPt.Y);
                    if (pushDx != 0 || pushDy != 0)
                        targetsToPush.Add((mob, pushDx, pushDy, lvl + 3));
                }
                else
                {
                    targetsToPush.Add((mob, dx, dy, (int)MathF.Round(1.5f + lvl / 2f)));
                }
            }
        }

        foreach (var (mob, pdx, pdy, power) in targetsToPush)
        {
            if (!mob.IsAlive) continue;
            var collidedWall = PushMobAlongDirection(floor, hero, mob, pdx, pdy, power);
            if (collidedWall && mob.IsAlive)
            {
                var wallDmg = rng.NormalIntRange(power, power * 2);
                BuffRules.RecoverCharm(mob.Buffs);
                mob.Hp = Math.Max(0, mob.Hp - wallDmg);
                dungeon.AppendLog(runId, $"{mob.NameZh} 被冲击波狠狠撞在墙上，额外受到 _{wallDmg}_ 点撞击伤害并陷入麻痹！");
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.HeroAttackHit, hitCell, mob.Cell, wallDmg, $"撞墙 -{wallDmg}!"));
                if (!mob.IsAlive)
                    HandleMobDeath(runId, dungeon, floor, hero, mob, actors, rng, feedback);
                else
                    BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Paralysis, power);
            }
        }
    }

    private void ZapPrismaticLight(
        RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero, ActorModel actors, SimulationModel simulation,
        BallisticaResult bolt, int lvl, float dmgMult, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        var hitCell = bolt.CollisionPos;
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.WandZapped, hero.Cell, hitCell, 0, ItemDefinitionId.WandPrismaticLight));

        var secretsRevealed = 0;
        var sub = bolt.SubPathToCollision();
        foreach (var c in sub)
        {
            var pt = floor.Size.CellToPoint(c);
            for (var dy = -1; dy <= 1; dy++)
            {
                for (var dx = -1; dx <= 1; dx++)
                {
                    var nx = pt.X + dx;
                    var ny = pt.Y + dy;
                    if (!floor.Size.ContainsPoint(nx, ny)) continue;
                    var cell = floor.Size.PointToCell(nx, ny);
                    floor.Visibility.MarkMapped(cell);
                    if (floor.Terrain[cell] == TerrainType.SecretDoor)
                    {
                        floor.SetTerrain(cell, TerrainType.Door);
                        secretsRevealed++;
                        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.SecretFound, hero.Cell, cell, 0, "棱光显影!"));
                    }
                    else if (floor.Terrain[cell] == TerrainType.SecretTrap && floor.Traps.TryGetValue(cell, out var hidden))
                    {
                        floor.SetTerrain(cell, hidden.Active ? TerrainType.Trap : TerrainType.InactiveTrap);
                        hidden.Visible = true;
                        secretsRevealed++;
                        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.SecretFound, hero.Cell, cell, 0, "发现陷阱!"));
                    }
                }
            }
        }

        if (secretsRevealed > 0)
            dungeon.AppendLog(runId, $"棱光照亮了沿途区域，揭示了 _{secretsRevealed}_ 处隐藏机关！");

        var mob = FindAliveMobAt(floor, hitCell);
        if (mob is null)
            return;

        var (min, max) = WandAndRingRules.ComputeWandDamageRange(ItemDefinitionId.WandPrismaticLight, lvl);
        var dmg = Math.Max(1, (int)MathF.Round(rng.NormalIntRange(min, max) * dmgMult));
        ApplyWandDamageToMob(runId, dungeon, floor, hero, mob, actors, simulation, dmg, "棱光法杖", rng, feedback);

        if (mob.IsAlive && rng.NextInt(5 + lvl) >= 3)
        {
            var blindDur = 2f + lvl * 0.333f;
            BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Blindness, blindDur);
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, mob.Cell, mob.Cell, (int)MathF.Ceiling(blindDur), "致盲!"));
        }
    }

    private void ResolveCursedWandZap(
        RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero, ActorModel actors, SimulationModel simulation,
        ItemInstance wand, BallisticaResult bolt, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        var hitCell = bolt.CollisionPos;
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.WandZapped, hero.Cell, hitCell, 1, "cursed_wand"));
        dungeon.AppendLog(runId, $"_警告！{wand.FormatDisplayNameZh(hero.Belongings.Identification)} 带有诅咒_，触发了失控的混沌魔力！");

        var mob = FindAliveMobAt(floor, hitCell);
        switch (rng.NextInt(4))
        {
            case 0: // 烈焰反噬
                var ignited = ArmorGlyphEffects.TryIgnite(hero, rng);
                if (mob is not null) BuffRules.ApplyBurning(mob.Buffs);
                dungeon.AppendLog(runId, ignited ? "失控火焰在法杖尖端爆开，引燃了你自身！" : "你抵挡了失控的火焰。");
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, hero.Cell, hero.Cell, 0, "诅咒反噬!"));
                break;

            case 1: // 随机传送英雄
                TryTeleportHeroOnCurrentFloor(runId, dungeon, floor, hero, rng, feedback);
                break;

            case 2: // 反向震荡
                var dmg = rng.NormalIntRange(2, 5 + floor.Depth);
                dmg = WarriorRules.Absorb(hero, ArmorGlyphEffects.ResistMagic(hero, dmg, rng));
                hero.Hp = Math.Max(1, hero.Hp - dmg);
                dungeon.AppendLog(runId, $"诅咒魔力反冲，使你受到了 _{dmg}_ 点伤害！");
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffDamage, hero.Cell, hero.Cell, dmg, $"反噬 -{dmg}"));
                break;

            default: // 治疗敌人或哑火
                if (mob is not null && mob.Hp < mob.MaxHp)
                {
                    var heal = Math.Min(mob.MaxHp - mob.Hp, Math.Max(3, mob.MaxHp / 4));
                    mob.Hp += heal;
                    dungeon.AppendLog(runId, $"诅咒魔弹竟然替 {mob.NameZh} 回复了 _{heal}_ 点生命！");
                    feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.MobHealed, mob.Cell, mob.Cell, heal, $"+{heal}"));
                }
                else
                {
                    dungeon.AppendLog(runId, "诅咒法杖喷出一股黑烟后哑火了。");
                }
                break;
        }
    }

    private void ApplyWandDamageToMob(
        RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero, MobState mob,
        ActorModel actors, SimulationModel simulation, int dmg, string wandNameZh, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        if (mob.Kind == MobKind.Sheep) return;
        if (mob.Kind == MobKind.RatKing)
        {
            dungeon.AppendLog(runId, "鼠王敏捷地躲开了魔法攻击，毫发无损！");
            return;
        }
        if (mob.IsHiddenMimic)
            RevealHiddenMimic(runId, dungeon, floor, hero, mob, feedback);
        if (mob.IsPassiveNpc)
        {
            mob.IsPassiveNpc = false;
            mob.AiState = MobAiState.Hunting;
            mob.TargetCell = hero.Cell;
            dungeon.AppendLog(runId, "_活体雕像_ 受到魔法攻击而苏醒了！");
        }
        if (mob.AiState == MobAiState.Sleeping)
        {
            mob.AiState = MobAiState.Hunting;
            mob.TargetCell = hero.Cell;
        }
        if (mob.IsBoss)
            EnsureBossFloorLocked(runId, dungeon, floor, mob, feedback);

        BuffRules.RemoveBuff(mob.Buffs, BuffKind.Frost);
        BuffRules.RemoveBuff(mob.Buffs, BuffKind.Terror);

        BuffRules.RecoverCharm(mob.Buffs);
        mob.Hp = Math.Max(0, mob.Hp - dmg);
        dungeon.AppendLog(runId, $"你的 _{wandNameZh}_ 击中了 {mob.NameZh}，造成 _{dmg}_ 点魔法伤害。");
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.HeroAttackHit, hero.Cell, mob.Cell, dmg, $"-{dmg}"));

        if (!mob.IsAlive)
            HandleMobDeath(runId, dungeon, floor, hero, mob, actors, rng, feedback);
        else if (mob.Kind == MobKind.Swarm && mob.Hp >= 2)
            TrySplitSwarm(runId, dungeon, floor, mob, actors, simulation.Now, rng, feedback);
    }

    private static bool PushMobAlongDirection(FloorRuntimeState floor, HeroState hero, MobState mob, int dx, int dy, int power)
    {
        for (var step = 0; step < power; step++)
        {
            var pt = floor.Size.CellToPoint(mob.Cell);
            var nx = pt.X + dx;
            var ny = pt.Y + dy;
            if (!floor.Size.ContainsPoint(nx, ny))
                return true;
            var next = floor.Size.PointToCell(nx, ny);
            var flags = TerrainRules.GetBaseFlags(floor.Terrain[next]);
            if ((flags & TerrainFlags.Solid) != 0)
                return true;
            if (next == hero.Cell || FindAliveMobAt(floor, next) is not null)
                return false;
            mob.Cell = next;
        }
        return false;
    }

    private static void TickWandRechargesOneTurn(HeroState hero)
    {
        var canNaturalRegen = !hero.Hunger.IsStarving;
        var energyMult = WandAndRingRules.ComputeEnergyRechargeMultiplier(hero.Belongings);
        var hasRecharging = BuffRules.HasBuff(hero.Buffs, BuffKind.Recharging);

        foreach (var item in hero.Belongings.Backpack)
        {
            if (item.Definition.Category != ItemCategory.Wand)
                continue;
            if (item.MaxCharges <= 0)
                item.InitializeMagicState();
            if (item.CurCharges >= item.MaxCharges)
            {
                item.PartialCharge = 0f;
                continue;
            }

            var gain = WandAndRingRules.ComputeWandChargeGainPerTurn(
                item.CurCharges, item.MaxCharges, canNaturalRegen, energyMult, hasRecharging, item.ContainerId != 0);
            WandAndRingRules.AddWandCharge(item, gain);
        }
    }
}
