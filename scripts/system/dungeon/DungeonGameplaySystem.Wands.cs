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
            return (false, 0f, false, RunReasonCodes.InvalidTarget, WandRefusal.Self);

        var wand = hero.Belongings.FindOwnedAnywhere(wandItemId);
        if (wand?.CastWandId is not { } castId)
            return (false, 0f, false, RunReasonCodes.InvalidTarget, "未持有指定的法杖或魔杖尚未注魔。");

        // 哨卫的维持上限与法杖剩余充能是两种独立限制，先检查能否维持目标。
        if (!wand.CursedZap && castId == ItemDefinitionId.WandWarding && !HasWardEnergy(floor, hero)
            && FindAliveMobAt(floor, targetCell) is not { Kind: MobKind.Ward, Summon.Tier: >= 4 })
            return (false, 0, false, RunReasonCodes.InvalidTarget, WandRefusal.WardLimit);
        if (BuffRules.HasBuff(hero.Buffs, BuffKind.MagicImmune))
            return (false, 0, false, RunReasonCodes.InvalidTarget, WandRefusal.NoMagic);

        var chargesToSpend = WandAndRingRules.ComputeWandChargesPerCast(castId, wand.CurCharges, wand.CursedZap);

        if (wand.CurCharges < chargesToSpend)
            return (false, 0f, false, RunReasonCodes.InvalidTarget, WandRefusal.Empty);

        var occupied = BuildOccupiedMobMask(floor);
        var flags = WandAndRingRules.GetWandCollisionFlags(castId, wand.CursedZap);
        if (!wand.CursedZap && castId == ItemDefinitionId.WandWarding && !floor.Visibility.IsVisible(targetCell))
            flags = BallisticaFlags.Projectile;
        var bolt = TraceProjectile(floor, occupied, hero.Cell, targetCell, flags);

        if (bolt.CollisionPos == hero.Cell)
            return (false, 0f, false, RunReasonCodes.InvalidTarget, "弹道被近处的障碍挡住了。");

        var heroPt = floor.Size.CellToPoint(hero.Cell);
        var tgtPt = floor.Size.CellToPoint(targetCell);
        if (tgtPt.X < heroPt.X) hero.FacingLeft = true;
        else if (tgtPt.X > heroPt.X) hero.FacingLeft = false;

        hero.JustMovedThroughDoor = false;
        DispelStealth(hero);
        EndTimeBubble(runId, dungeon, floor, hero, actors, simulation, rng, feedback);

        // 检查魔弹法杖赋予的 MagicCharge 强化（低级法杖临时借用高等级）
        var effectiveLvl = wand.EquipmentLevel;
        var magicCharge = BuffRules.GetBuff(hero.Buffs, BuffKind.MagicCharge);
        var consumedMagicCharge = false;
        if (magicCharge is not null
            && magicCharge.FlatPerTick > effectiveLvl)
        {
            effectiveLvl = magicCharge.FlatPerTick;
            consumedMagicCharge = true;
        }

        wand.CurCharges -= chargesToSpend;
        if (wand.CurCharges == 0 && hero.Warrior.TransformedRank("backup_barrier") is > 0 and var barrier
            && !hero.Belongings.EnumerateAllOwned().Any(i => i.CastWandId != null && i.EquipmentLevel > wand.EquipmentLevel))
            WarriorRules.GiveBarrier(hero, 1 + 2 * barrier);
        if (!wand.Identified && hero.Belongings.Rank(ItemDefinitionId.ShardOfOblivion) > 0) hero.Trinkets.Wand = 50;
        if (wand.CursedZap && !wand.CursedKnown)
            dungeon.AppendLog(runId, $"这根{wand.Definition.NameZh}是诅咒的！",
                new(AdventureAction.WandCurse, wand.Definition.NameZh));
        wand.CursedKnown = true;

        if (wand.CursedZap)
        {
            ResolveCursedWandZap(runId, dungeon, floor, hero, actors, simulation, wand,
                wand.ImbuedWandId == null ? CurseOrigin.Wand : CurseOrigin.Staff, bolt, rng, feedback);
        }
        else
        {
            ResolveNormalWandZap(runId, dungeon, floor, hero, actors, simulation, wand, bolt, effectiveLvl, chargesToSpend, rng, feedback);
            int resin = hero.Belongings.Rank(ItemDefinitionId.WondrousResin);
            if (resin > 0 && hero.IsAlive && rng.NextFloat() < .125f * resin)
            {
                var extra = TraceProjectile(floor, BuildOccupiedMobMask(floor),
                    hero.Cell, targetCell, BallisticaFlags.MagicBolt);
                ResolveCursedWandZap(runId, dungeon, floor, hero, actors, simulation, wand,
                    wand.ImbuedWandId == null ? CurseOrigin.Wand : CurseOrigin.Staff, extra, rng, feedback, true);
            }
        }

        if (consumedMagicCharge)
            BuffRules.RemoveBuff(hero.Buffs, BuffKind.MagicCharge);

        if (wand.ImbuedWandId == null && hero.Belongings.FindInBackpack(wand.ItemId) == wand && WandAndRingRules.IdentifyOnZap(wand, hero.Belongings.Rank(ItemDefinitionId.ShardOfOblivion) > 0))
        {
            dungeon.AppendLog(runId, $"通过反复施法，你彻底摸清了 _{wand.FormatDisplayNameZh(hero.Belongings.Identification)}_ 的特性！",
                new(AdventureAction.WandIdentified));
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.ItemIdentified, hero.Cell, hero.Cell, wand.Level, "法杖已鉴定"));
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
        switch (wand.CastWandId)
        {
            case ItemDefinitionId.WandMagicMissile:
                ZapMagicMissile(runId, dungeon, floor, hero, actors, simulation, wand, bolt, effectiveLvl, rng, feedback);
                break;
            case ItemDefinitionId.WandFireblast:
                ZapFireblast(runId, dungeon, floor, hero, actors, simulation, bolt, effectiveLvl, chargesUsed, rng, feedback);
                break;
            case ItemDefinitionId.WandRegrowth:
                ZapRegrowth(runId, dungeon, floor, hero, actors, simulation, wand, bolt, effectiveLvl, chargesUsed, rng, feedback);
                break;
            case ItemDefinitionId.WandWarding:
                ZapWard(runId, dungeon, floor, hero, actors, simulation, bolt, effectiveLvl, rng, feedback);
                break;
            case ItemDefinitionId.WandLivingEarth:
                ZapEarth(runId, dungeon, floor, hero, actors, simulation, bolt.CollisionPos, effectiveLvl, rng, feedback);
                break;
            case ItemDefinitionId.WandCorruption:
            case ItemDefinitionId.WandTransfusion:
                ZapSoul(runId, dungeon, floor, hero, actors, simulation, wand.CastWandId, bolt.CollisionPos, effectiveLvl, rng, feedback);
                break;
            case ItemDefinitionId.WandCorrosion:
            {
                int cell = bolt.CollisionPos;
                var cloud = WandAndRingRules.CorrosiveCloud(effectiveLvl);
                SeedGas(floor.CorrosiveGas, cell, cloud.Volume);
                floor.CorrosiveGasStrength = Math.Max(floor.CorrosiveGasStrength, cloud.Strength);
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.WandZapped, hero.Cell, cell, cloud.Volume, ItemDefinitionId.WandCorrosion));
                if (FindAliveMobAt(floor, cell) == null)
                {
                    PressWandCell(runId, dungeon, floor, hero, actors, simulation, cell, rng, feedback);
                }
                break;
            }
            case ItemDefinitionId.WandFrost:
                ZapFrost(runId, dungeon, floor, hero, actors, simulation, bolt, effectiveLvl, rng, feedback);
                break;
            case ItemDefinitionId.WandLightning:
                ZapLightning(runId, dungeon, floor, hero, actors, simulation, bolt, effectiveLvl, rng, feedback);
                break;
            case ItemDefinitionId.WandDisintegration:
                ZapDisintegration(runId, dungeon, floor, hero, actors, simulation, bolt, effectiveLvl, rng, feedback);
                break;
            case ItemDefinitionId.WandBlastWave:
                ZapBlastWave(runId, dungeon, floor, hero, actors, simulation, bolt, effectiveLvl, rng, feedback);
                break;
            case ItemDefinitionId.WandPrismaticLight:
                ZapPrismaticLight(runId, dungeon, floor, hero, actors, simulation, bolt, effectiveLvl, rng, feedback);
                break;
            default:
                throw new InvalidOperationException($"No wand effect registered for '{wand.CastWandId}'.");
        }
    }

    private void PressWandCell(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ActorModel actors, SimulationModel simulation, int cell, IRandomStream rng,
        List<DungeonFeedbackEvent> feedback, bool guardianLanding = false)
    {
        switch (floor.Terrain[cell])
        {
            case TerrainType.Door:
                floor.SetTerrain(cell, TerrainType.OpenDoor);
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.DoorOpened, cell, cell));
                break;
            case TerrainType.HighGrass:
            case TerrainType.FurrowedGrass:
                floor.SetTerrain(cell, TerrainType.Grass);
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.GrassTrampled, cell, cell));
                break;
        }

        // 法术直接击中会触发隐藏陷阱，守卫占格只踩响可见陷阱。
        if (!guardianLanding || floor.Traps.TryGetValue(cell, out var trap) && trap.Visible)
            TryTriggerTrapAtCell(runId, dungeon, floor, hero, actors, cell, rng, feedback);
        TryTriggerPlantAtCell(runId, dungeon, floor, hero, actors, simulation, cell, rng, feedback);
    }

    private void ZapMagicMissile(
        RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero, ActorModel actors, SimulationModel simulation,
        ItemInstance wand, BallisticaResult bolt, int lvl, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        var hitCell = bolt.CollisionPos;
        var mob = FindAliveMobAt(floor, hitCell);
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.WandZapped, hero.Cell, hitCell, lvl, ItemDefinitionId.WandMagicMissile)
            { WandImpact = mob == null ? WandImpactKind.None : WandImpactKind.Hit });
        if (mob is null)
        {
            PressWandCell(runId, dungeon, floor, hero, actors, simulation, hitCell, rng, feedback);
            dungeon.AppendLog(runId, "奥术魔弹击中了空地。", new(AdventureAction.HistoryOnly));
            return;
        }

        var (min, max) = WandAndRingRules.ComputeWandDamageRange(ItemDefinitionId.WandMagicMissile, lvl);
        var dmg = rng.NormalIntRange(min, max);
        ApplyWandDamageToMob(runId, dungeon, floor, hero, mob, actors, simulation, dmg, "魔弹法杖", rng, feedback);

        var hasLowerWand = hero.Belongings.EnumerateAllOwned().Any(i => i.ItemId != wand.ItemId && i.CastWandId != null && i.EquipmentLevel < lvl);
        if (hasLowerWand || BuffRules.HasBuff(hero.Buffs, BuffKind.MagicCharge))
        {
            BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.MagicCharge, BuffRules.MagicChargeDuration, flatPayload: lvl);
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, hero.Cell, hero.Cell, lvl, "魔力强化"));
        }
    }

    private void ZapFireblast(
        RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero, ActorModel actors, SimulationModel simulation,
        BallisticaResult bolt, int lvl, int chargesUsed, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        var cone = WandAim.Fireblast(chargesUsed);
        var endCell = cone.Path(bolt)[^1];
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.WandZapped, hero.Cell, endCell, chargesUsed, ItemDefinitionId.WandFireblast));

        var affectedCells = cone.Area(floor.Size, floor.Terrain, bolt);
        var adjacent = new List<int>();
        if (affectedCells.Count == 0) adjacent.Add(hero.Cell);
        foreach (int cell in affectedCells)
        {
            if (!floor.Size.IsInteriorCell(cell)) continue;
            if (floor.Terrain[cell] == TerrainType.Door) floor.SetTerrain(cell, TerrainType.OpenDoor);
            if (IsAdjacent(floor.Size, hero.Cell, cell) &&
                (TerrainRules.GetBaseFlags(floor.Terrain[cell]) & (TerrainFlags.Flammable | TerrainFlags.Solid)) == 0)
            {
                adjacent.Add(cell);
                BurnGroundItems(runId, dungeon, floor, cell, rng, feedback);
            }
            else SeedGas(floor.LiquidFire, cell, 1 + chargesUsed);
        }

        // 短距离贴墙施放时，光线在路障前停止。只点燃朝向目标一侧的可燃格。
        var end = floor.Size.CellToPoint(bolt.CollisionPos);
        int DistanceSquared(int cell)
        {
            var p = floor.Size.CellToPoint(cell);
            return (p.X - end.X) * (p.X - end.X) + (p.Y - end.Y) * (p.Y - end.Y);
        }
        foreach (var cell in adjacent)
        foreach (var n in CubeCells(floor.Size, cell))
            if (n != hero.Cell && floor.Size.IsInteriorCell(n) && DistanceSquared(n) < DistanceSquared(cell) &&
                (TerrainRules.GetBaseFlags(floor.Terrain[n]) & TerrainFlags.Flammable) != 0)
                floor.LiquidFire.TryAdd(n, 1 + chargesUsed);

        var (min, max) = WandAndRingRules.ComputeWandDamageRange(ItemDefinitionId.WandFireblast, lvl, chargesUsed);
        var hitCount = 0;
        foreach (var cell in affectedCells.OrderBy(c => c))
        {
            var mob = FindAliveMobAt(floor, cell);
            if (mob is null)
                continue;

            hitCount++;
            var dmg = rng.NormalIntRange(min, max);
            ApplyWandDamageToMob(runId, dungeon, floor, hero, mob, actors, simulation, dmg, "焰浪法杖", rng, feedback);
            if (!mob.IsAlive)
                continue;

            if (floor.Terrain[mob.Cell] != TerrainType.Water)
                BuffRules.ApplyBurning(mob.Buffs);
            if (chargesUsed == 2)
                BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Cripple, 4f);
            else if (chargesUsed >= 3)
                BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Paralysis, 4f);
        }

        if (hitCount == 0)
            dungeon.AppendLog(runId, $"焰浪法杖倾泻 {chargesUsed} 格魔力，灼烧了前方区域。", new(AdventureAction.HistoryOnly));
    }

    private void ZapFrost(
        RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero, ActorModel actors, SimulationModel simulation,
        BallisticaResult bolt, int lvl, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        var hitCell = bolt.CollisionPos;
        int zap = feedback.Count;
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.WandZapped, hero.Cell, hitCell, lvl, ItemDefinitionId.WandFrost));
        FreezeGroundItems(runId, dungeon, floor, hero, hitCell, rng, feedback);
        if (floor.EternalFire.Contains(hitCell)) floor.ExtinguishBarrier();
        floor.LiquidFire.Remove(hitCell);

        var mob = FindAliveMobAt(floor, hitCell);
        if (mob is null)
        {
            PressWandCell(runId, dungeon, floor, hero, actors, simulation, hitCell, rng, feedback);
            dungeon.AppendLog(runId, "冰霜魔弹落在了空地上。", new(AdventureAction.HistoryOnly));
            return;
        }

        var (min, max) = WandAndRingRules.ComputeWandDamageRange(ItemDefinitionId.WandFrost, lvl);
        var dmg = rng.NormalIntRange(min, max);
        if (BuffRules.HasBuff(mob.Buffs, BuffKind.Frost)) return;
        feedback[zap] = feedback[zap] with { WandImpact = WandImpactKind.Hit };
        if (BuffRules.GetBuff(mob.Buffs, BuffKind.Chill) is { } chill)
            dmg = (int)Math.Floor(dmg * Math.Pow(.9333f, Math.Min(10, chill.Remaining)) + .5);

        BuffRules.RemoveBuff(mob.Buffs, BuffKind.Burning);
        ApplyWandDamageToMob(runId, dungeon, floor, hero, mob, actors, simulation, dmg, "冰霜法杖", rng, feedback);
        if (!mob.IsAlive) return;
        var chillDur = (floor.Terrain[mob.Cell] == TerrainType.Water ? 4 : 2) + lvl;
        BuffRules.AffectDuration(mob.Buffs, BuffKind.Chill, chillDur);
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, mob.Cell, mob.Cell, chillDur, "寒冷"));
    }

    private void ZapLightning(
        RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero, ActorModel actors, SimulationModel simulation,
        BallisticaResult bolt, int lvl, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        var hitCell = bolt.CollisionPos;
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.WandZapped, hero.Cell, hitCell, 0, ItemDefinitionId.WandLightning));

        var primary = FindAliveMobAt(floor, hitCell);
        if (primary is null)
        {
            dungeon.AppendLog(runId, "雷霆电弧在地面噼啪作响。", new(AdventureAction.HistoryOnly));
            return;
        }

        // 盟友与施法者也能传导电弧。完成遍历后再排除未被直接瞄准的盟友。
        var open = floor.GetCachedFlags().ToArray().Select(f => (f & TerrainFlags.Solid) == 0).ToArray();
        var affectedMobs = new List<MobState> { primary };
        var visited = new HashSet<int> { primary.Cell };
        var queue = new Queue<int>();
        queue.Enqueue(primary.Cell);
        while (queue.TryDequeue(out var cell))
        {
            var radius = floor.Terrain[cell] == TerrainType.Water ? 2 : 1;
            var distance = _pathfinder.BuildDistanceMap(floor.Size, cell, open, radius);
            foreach (var other in floor.Mobs.Values.Where(m => m.IsAlive).OrderBy(m => m.Cell))
            {
                if (distance[other.Cell] > radius || !visited.Add(other.Cell)) continue;
                affectedMobs.Add(other);
                Chain(other.Cell);
            }
            if (distance[hero.Cell] <= 1 && visited.Add(hero.Cell)) Chain(hero.Cell);

            void Chain(int next)
            {
                queue.Enqueue(next);
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.WandZapped, cell, next, 0, ItemDefinitionId.WandLightning));
            }
        }
        affectedMobs.RemoveAll(mob => mob != primary && mob.IsHeroAlly);
        bool hitHero = visited.Contains(hero.Cell);
        var totalTargets = affectedMobs.Count + (hitHero ? 1 : 0);
        var mult = floor.Terrain[hitCell] == TerrainType.Water
            ? 1.0f
            : 0.4f + (0.6f / Math.Max(1, totalTargets));
        var (min, max) = WandAndRingRules.ComputeWandDamageRange(ItemDefinitionId.WandLightning, lvl);

        foreach (var mob in affectedMobs)
        {
            var dmg = (int)MathF.Floor(rng.NormalIntRange(min, max) * mult + 0.5f);
            ApplyWandDamageToMob(runId, dungeon, floor, hero, mob, actors, simulation, dmg, "雷霆法杖", rng, feedback, DungeonDamageSource.Lightning);
        }

        if (hitHero && hero.IsAlive)
        {
            var selfDmg = (int)MathF.Floor(rng.NormalIntRange(min, max) * mult * 0.5f + .5f);
            selfDmg = (int)MathF.Ceiling(selfDmg * WandAndRingRules.ComputeTenacityDamageMultiplier(hero.Belongings, hero.Hp, hero.MaxHp));
            selfDmg = (int)MathF.Floor(selfDmg * WandAndRingRules.ComputeElementsPowerMultiplier(hero.Belongings) + .5f);
            selfDmg = ApplyHeroDamage(hero, ArmorGlyphEffects.ResistMagic(hero, selfDmg, rng), out var damageBeat);
            dungeon.AppendLog(runId, $"连锁闪电反噬到了你自身，造成 _{selfDmg}_ 点电击伤害！", new(AdventureAction.HistoryOnly));
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.MobAttackHit, hitCell, hero.Cell, selfDmg, $"-{selfDmg}") { HeroDamage = damageBeat, DamageSource = DungeonDamageSource.Lightning });
            if (!hero.IsAlive)
            {
                var cause = $"你在下水道第 {dungeon.CurrentDepth} 层被自己的雷霆法杖电击倒下。";
                FatalDamage(runId, dungeon, cause, hero.Cell, feedback);
            }
        }
    }

    private void ZapDisintegration(
        RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero, ActorModel actors, SimulationModel simulation,
        BallisticaResult bolt, int lvl, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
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
                if (!mob.IsPassiveNpc || floor.Visibility.IsVisited(c) || floor.Visibility.IsMapped(c))
                    hitMobs.Add(mob);
            }

            var tFlags = TerrainRules.GetBaseFlags(floor.Terrain[c]);
            if ((tFlags & TerrainFlags.Solid) != 0)
                terrainPassed++;
            if (floor.Terrain[c] == TerrainType.Barricade)
            {
                floor.SetTerrain(c, TerrainType.Embers);
                dungeon.AppendLog(runId, "_解离射线摧毁了木质路障！_", new(AdventureAction.HistoryOnly));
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
            var dmg = rng.NormalIntRange(min, max);
            ApplyWandDamageToMob(runId, dungeon, floor, hero, mob, actors, simulation, dmg, "解离法杖", rng, feedback);
        }

        if (hitMobs.Count == 0)
            dungeon.AppendLog(runId, "解离射线穿透前方空间，但未命中敌人。", new(AdventureAction.HistoryOnly));
    }

    private void ZapBlastWave(
        RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero, ActorModel actors, SimulationModel simulation,
        BallisticaResult bolt, int lvl, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        var hitCell = bolt.CollisionPos;
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.WandZapped, hero.Cell, hitCell, 0, ItemDefinitionId.WandBlastWave));

        var cells = CubeCells(floor.Size, hitCell).Order().ToArray();
        foreach (var cell in cells)
        {
            PressWandCell(runId, dungeon, floor, hero, actors, simulation, cell, rng, feedback);
        }

        var (min, max) = WandAndRingRules.ComputeWandDamageRange(ItemDefinitionId.WandBlastWave, lvl);
        int edgePower = 2 + lvl / 2;
        foreach (var cell in cells.Where(c => c != hitCell).Append(hitCell))
        {
            bool center = cell == hitCell;
            int toward = center ? bolt.Path.ElementAtOrDefault(bolt.Distance + 1) : cell + (cell - hitCell);
            bool canPush = center ? bolt.Distance + 1 < bolt.Path.Length : floor.Size.IsInteriorCell(cell);
            if (cell == hero.Cell && !center && canPush && hero.IsAlive && !BuffRules.HasBuff(hero.Buffs, BuffKind.Roots))
            {
                var (landing, distance, collision) = Knockback(floor, hero, cell, toward, edgePower);
                if (distance == 0) continue;
                hero.Cell = landing;
                if (collision)
                {
                    var damage = ApplyHeroDamage(hero, rng.NormalIntRange(distance, 2 * distance), out var damageBeat);
                    feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffDamage, cell, landing, damage, $"撞击 -{damage}") { HeroDamage = damageBeat, DamageSource = DungeonDamageSource.Collision });
                    if (!hero.IsAlive)
                    {
                        FatalDamage(runId, dungeon, "你被冲击波击退后撞伤倒下。", landing, feedback);
                        return;
                    }
                    BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Paralysis, 1 + distance / 2f);
                }
                if (floor.Terrain[landing] == TerrainType.Door) floor.SetTerrain(landing, TerrainType.OpenDoor);
                if (!BuffRules.HasBuff(hero.Buffs, BuffKind.Levitation))
                {
                    PressGround(runId, dungeon, floor, hero, actors, simulation, landing, rng, feedback);
                }
                continue;
            }

            var mob = FindAliveMobAt(floor, cell);
            if (mob is null) continue;
            if (center || !mob.IsHeroAlly)
                ApplyWandDamageToMob(runId, dungeon, floor, hero, mob, actors, simulation,
                    rng.NormalIntRange(min, max), "冲击波法杖", rng, feedback);
            if (mob.IsAlive && mob.Cell == cell && canPush)
                PushMob(runId, dungeon, floor, hero, mob, actors, simulation, center ? lvl + 3 : edgePower,
                    rng, feedback, toward, collisionDamage: true, closeDoor: false);
        }
    }

    private void ZapPrismaticLight(
        RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero, ActorModel actors, SimulationModel simulation,
        BallisticaResult bolt, int lvl, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        var hitCell = bolt.CollisionPos;
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.WandZapped, hero.Cell, hitCell, 0, ItemDefinitionId.WandPrismaticLight));

        if (floor.Generation?.Feeling == SewerFeeling.Dark)
            BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Light, 10 + lvl * 5);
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
            dungeon.AppendLog(runId, $"棱光照亮了沿途区域，揭示了 _{secretsRevealed}_ 处隐藏机关！", new(AdventureAction.HistoryOnly));

        var mob = FindAliveMobAt(floor, hitCell);
        if (mob is null)
            return;

        var (min, max) = WandAndRingRules.ComputeWandDamageRange(ItemDefinitionId.WandPrismaticLight, lvl);
        var dmg = rng.NormalIntRange(min, max);
        if (mob.Kind == MobKind.Wraith) dmg = (int)MathF.Floor(dmg * 1.333f + .5f);
        if (rng.NextInt(5 + lvl) >= 3)
        {
            var blindDur = 2f + lvl * 0.333f;
            BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Blindness, blindDur);
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, mob.Cell, mob.Cell, (int)MathF.Ceiling(blindDur), "致盲!"));
        }
        ApplyWandDamageToMob(runId, dungeon, floor, hero, mob, actors, simulation, dmg, "棱光法杖", rng, feedback);
    }

    private void ApplyWandDamageToMob(
        RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero, MobState mob,
        ActorModel actors, SimulationModel simulation, int dmg, string wandNameZh, IRandomStream rng, List<DungeonFeedbackEvent> feedback,
        DungeonDamageSource source = DungeonDamageSource.Magic)
    {
        if (mob.Kind is MobKind.Sheep or MobKind.Lotus or MobKind.SadGhost or MobKind.Sentry) return;
        if (CrabBlocks(hero, mob, HeroInvisible(hero)))
        {
            dungeon.AppendLog(runId, "巨大螃蟹挡住了法杖的攻击。", new(AdventureAction.CrabBlock));
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.HeroAttackMiss, hero.Cell, mob.Cell, 0, "格挡")
                { IsParried = true, DamageSource = DungeonDamageSource.Magic });
            return;
        }
        if (mob.Kind == MobKind.RatKing)
        {
            dungeon.AppendLog(runId, "鼠王敏捷地躲开了魔法攻击，毫发无损！", new(AdventureAction.HistoryOnly));
            return;
        }
        if (mob.IsHiddenMimic)
            RevealHiddenMimic(runId, dungeon, floor, hero, mob, feedback);
        if (mob.IsPassiveNpc && mob.Summon == null)
        {
            mob.IsPassiveNpc = false;
            mob.AiState = MobAiState.Hunting;
            mob.TargetCell = hero.Cell;
            dungeon.AppendLog(runId, "_活体雕像_ 受到魔法攻击而苏醒了！", new(AdventureAction.HistoryOnly));
        }
        mob.AlertToHero(hero.Cell);

        BuffRules.RemoveBuff(mob.Buffs, BuffKind.Frost);
        BuffRules.RemoveBuff(mob.Buffs, BuffKind.Terror);

        BuffRules.RecoverCharm(mob.Buffs);
        dmg = DamageMob(runId, dungeon, floor, mob, dmg, feedback);
        if (floor.Visibility.IsVisible(mob.Cell))
            dungeon.AppendLog(runId, $"你的 _{wandNameZh}_ 击中了 {mob.NameZh}，造成 _{dmg}_ 点伤害。", new(AdventureAction.HistoryOnly));
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.HeroAttackHit, hero.Cell, mob.Cell, dmg, $"-{dmg}")
            { DamageSource = source });

        if (!mob.IsAlive)
            HandleMobDeath(runId, dungeon, floor, hero, mob, actors, rng, feedback);
    }

    private static void TickWandRechargesOneTurn(HeroState hero, bool canNaturalRegen)
    {
        var energyMult = WandAndRingRules.ComputeEnergyRechargeMultiplier(hero.Belongings);
        var remaining = BuffRules.GetBuff(hero.Buffs, BuffKind.Recharging)?.Remaining ?? 0;

        foreach (var item in hero.Belongings.EnumerateAllOwned())
        {
            if (item.CastWandId == null)
                continue;
            if (item.MaxCharges <= 0)
                item.InitializeMagicState();
            if (item.CurCharges >= item.MaxCharges)
            {
                item.PartialCharge = 0f;
                continue;
            }

            var gain = WandAndRingRules.ComputeWandChargeGainPerTurn(
                item.CurCharges, item.MaxCharges, canNaturalRegen, energyMult, remaining > 0, item.ContainerId != 0, remaining, item.ImbuedWandId != null);
            WandAndRingRules.AddWandCharge(item, gain);
        }
    }
}
