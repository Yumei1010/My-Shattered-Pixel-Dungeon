using MyShatteredPixelDungeon.scripts.world.plants;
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
    private void SummonEnemies(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ActorModel actors, SimulationModel simulation, int cell, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        int count = rng.NextInt(2) == 0 ? rng.NextInt(2) == 0 ? 3 : 2 : 1;
        var candidates = CubeCells(floor.Size, cell).Where(c => c != cell && FreeSummonCell(floor, hero, c)).ToList();
        var appeared = new List<MobState>();
        while (candidates.Count > 0 && appeared.Count < count)
        {
            int index = rng.NextInt(candidates.Count);
            int dest = candidates[index];
            candidates.RemoveAt(index);
            var mob = Summon(runId, dungeon, floor, actors, simulation, dest, CursedWandRules.SummonedMonster(floor.Depth, rng), null, 2);
            mob.AiState = MobAiState.Wandering;
            appeared.Add(mob);
        }
        foreach (var mob in appeared)
        {
            if (!mob.IsAlive) continue;
            TryTriggerTrapAtCell(runId, dungeon, floor, hero, actors, mob.Cell, rng, feedback);
            if (mob.IsAlive) TryTriggerPlantAtCell(runId, dungeon, floor, hero, actors, simulation, mob.Cell, rng, feedback);
        }
    }

    private void ResolveCursedWandZap(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ActorModel actors, SimulationModel simulation, ItemInstance wand, CurseOrigin origin, BallisticaResult bolt,
        IRandomStream rng, List<DungeonFeedbackEvent> feedback, bool forcePositive = false)
    {
        int resin = hero.Belongings.Rank(ItemDefinitionId.WondrousResin);
        bool positive = resin > 0 && rng.NextFloat() < (forcePositive ? 1 : .25f * resin);
        int cell = bolt.CollisionPos;
        var target = FindAliveMobAt(floor, cell);
        if (positive && target?.IsHeroAlly == true) target = null;
        bool canPlant = floor.Terrain[cell] is not (TerrainType.Alchemy or TerrainType.Chasm) && !floor.Traps.ContainsKey(cell);
        bool canPolymorph = target is { IsBossOrMiniboss: false, IsPassiveNpc: false, Kind: not MobKind.RatKing };
        var effect = CursedWandRules.Roll(rng, target != null, canPlant, canPolymorph,
            origin, !floor.IsBossFloor && floor.Depth < 5, positive);
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.WandZapped, hero.Cell, cell, 1, "cursed_wand"));
        dungeon.AppendLog(runId, $"_{wand.FormatDisplayNameZh(hero.Belongings.Identification)}_ 释放了失控的混沌魔力！", new(AdventureAction.HistoryOnly));

        switch (effect)
        {
            case CursedEffect.BurnAndFreeze:
                if (rng.NextInt(2) == 0)
                {
                    if (target != null) BuffRules.ApplyBurning(target.Buffs);
                    if (!positive) BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Frost, BuffRules.FrostDuration);
                }
                else
                {
                    if (!positive) ArmorGlyphEffects.TryIgnite(hero, rng);
                    if (target != null) BuffRules.ApplyDurationBuff(target.Buffs, BuffKind.Frost, BuffRules.FrostDuration);
                }
                break;
            case CursedEffect.Regrow:
                PressEmpty();
                SeedGas(floor.Regrowth, cell, 30);
                break;
            case CursedEffect.Teleport:
                if (target != null && !target.Immovable && target.Kind != MobKind.Sheep && (positive || rng.NextInt(2) == 0))
                {
                    int dest = FindRandomTeleportDestination(floor, hero.Cell, rng);
                    if (dest >= 0)
                    {
                        target.Cell = dest;
                        if (!target.Flying) TryTriggerPlantAtCell(runId, dungeon, floor, hero, actors, simulation, dest, rng, feedback);
                    }
                }
                else if (!positive) TryTeleportHeroOnCurrentFloor(runId, dungeon, floor, hero, rng, feedback);
                break;
            case CursedEffect.Gas:
                PressEmpty();
                var (gas, volume) = rng.NextInt(3) switch
                {
                    0 => (floor.ConfusionGas, 800), 1 => (floor.ToxicGas, 500), _ => (floor.ParalyticGas, 200)
                };
                SeedGas(gas, cell, volume);
                break;
            case CursedEffect.Area:
                PressEmpty();
                int area = rng.NextInt(3);
                foreach (int c in CubeCells(floor.Size, cell).Where(floor.Size.IsInteriorCell))
                {
                    if (area == 0) SeedGas(floor.LiquidFire, c, 4);
                    else if (area == 1) SeedGas(floor.Freezing, c, 4);
                    else Shock(c);
                }
                break;
            case CursedEffect.Bubbles:
                PressEmpty();
                dungeon.AppendLog(runId, "一串泡泡升上了空中。");
                break;
            case CursedEffect.RandomWand:
                // 借用一次法术，所有权、耗时、鉴定和扣费只在外层结算。
                var pool = ItemCatalog.TransmutableWandIds;
                var spell = ItemInstance.Create(wand.ItemId, pool[rng.NextInt(pool.Count)], 1, wand.EquipmentLevel, true, false);
                ResolveNormalWandZap(runId, dungeon, floor, hero, actors, simulation, spell, bolt, spell.Level,
                    WandAndRingRules.ComputeWandChargesPerCast(spell.DefinitionId, spell.CurCharges), rng, feedback);
                break;
            case CursedEffect.Ooze:
                foreach (int c in StoneArea(floor, hero.Cell, 2))
                {
                    var victim = FindAliveMobAt(floor, c);
                    if (victim?.OozeImmune == true || positive && (c == hero.Cell || victim?.IsHeroAlly == true)) continue;
                    if (Buffs(c) is { } buffs) BuffRules.ApplyOoze(buffs);
                }
                break;
            case CursedEffect.Plant:
                WitherPlant(runId, dungeon, floor, cell, rng, feedback);
                if (floor.Terrain[cell] is TerrainType.Empty or TerrainType.EmptyDeco or TerrainType.Embers
                    or TerrainType.FurrowedGrass or TerrainType.HighGrass) floor.SetTerrain(cell, TerrainType.Grass);
                PlantWithLotus(runId, dungeon, floor, hero, actors, simulation, cell, PlantCatalog.RollDefaultSeed(rng), rng, feedback);
                break;
            case CursedEffect.Transfer:
                if (positive || rng.NextInt(2) == 0)
                {
                    hero.Hp = Math.Min(hero.MaxHp, hero.Hp + floor.Depth);
                    Damage(cell, 2 * floor.Depth);
                }
                else
                {
                    target!.Hp = Math.Min(target.MaxHp, target.Hp + floor.Depth);
                    Damage(hero.Cell, 2 * floor.Depth);
                }
                break;
            case CursedEffect.Explosion:
                ExplodeAt(runId, dungeon, floor, hero, actors, cell, rng, feedback, spareAllies: positive);
                break;
            case CursedEffect.Lightning:
                BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Recharging, BuffRules.RechargingDuration / 3);
                foreach (int c in CubeCells(floor.Size, hero.Cell).Union(CubeCells(floor.Size, cell))) Shock(c);
                break;
            case CursedEffect.Geyser:
                SprayGeyser(runId, dungeon, floor, hero, target, actors, simulation, rng, feedback, true, cell);
                break;
            case CursedEffect.Flock:
                SpawnSheep(runId, dungeon, floor, hero, actors, simulation, cell, 2, 8, rng, feedback);
                break;
            case CursedEffect.Levitate:
                var airborne = (!positive || target?.Kind == MobKind.Piranha) && target is { Flying: false, Immovable: false, Kind: not MobKind.Sheep } ? target.Buffs : hero.Buffs;
                BuffRules.ApplyDurationBuff(airborne, BuffKind.Levitation, BuffRules.LevitationDuration);
                break;
            case CursedEffect.Alarm:
                if (positive) BeginChallenge(floor, hero);
                foreach (var mob in floor.Mobs.Values.Where(IsEnemy))
                {
                    mob.ShowBeckon();
                    mob.AiState = MobAiState.Hunting;
                    mob.TargetCell = hero.Cell;
                }
                break;
            case CursedEffect.SheepPolymorph:
                if (target == null) break;
                // 变形移除原角色，不触发击杀奖励。黏附武器仍须归还。
                RemoveWithoutRewards(runId, floor, actors, target!);
                SpawnSheep(runId, dungeon, floor, hero, actors, simulation, cell, 0, 10, rng, feedback);
                break;
            case CursedEffect.CurseEquipment:
                if (positive)
                {
                    foreach (var enemy in floor.Mobs.Values.Where(m => IsEnemy(m) && floor.Visibility.IsVisible(m.Cell)))
                        BuffRules.ApplyDurationBuff(enemy.Buffs, BuffKind.Hex, 20);
                    break;
                }
                CursedWandRules.CurseGear(hero.Belongings, rng);
                dungeon.AppendLog(runId, "你的装备受到了诅咒！");
                break;
            case CursedEffect.InterFloorTeleport:
                if (!positive && floor.Depth > 1 && !floor.IsLocked) floor.CurseReturnDepth = CursedWandRules.ReturnDepth(floor.Depth, rng);
                else TryTeleportHeroOnCurrentFloor(runId, dungeon, floor, hero, rng, feedback);
                break;
            case CursedEffect.SummonMonsters:
                if (positive) SpawnImages(runId, dungeon, floor, hero, actors, simulation, rng, feedback, 2, center: cell);
                else SummonEnemies(runId, dungeon, floor, hero, actors, simulation, cell, rng, feedback);
                break;
            case CursedEffect.Petrify:
                BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.TimeStasis, 100);
                dungeon.AppendLog(runId, "时间在你周围凝固了！");
                break;
            case CursedEffect.FireBall:
                foreach (var c in StoneArea(floor, cell, 3))
                {
                    if ((floor.GetCachedFlags()[c] & TerrainFlags.Flammable) != 0) SeedGas(floor.LiquidFire, c, 4);
                    if (positive && (c == hero.Cell || FindAliveMobAt(floor, c)?.IsHeroAlly == true)) continue;
                    if (Buffs(c) is not { } buffs) continue;
                    BuffRules.ApplyBurning(buffs);
                    Damage(c, rng.NormalIntRange(5 + floor.Depth, 10 + 2 * floor.Depth), DungeonDamageSource.Burning);
                }
                break;
            case CursedEffect.Colors:
                var ray = TraceProjectile(floor, [], hero.Cell, cell, BallisticaFlags.StopSolid);
                foreach (var c in WandCone.Cells(floor.Size, floor.Terrain, ray, 8, 90, BallisticaFlags.StopSolid))
                {
                    if (positive && (c == hero.Cell || FindAliveMobAt(floor, c)?.IsHeroAlly == true)) continue;
                    if (Buffs(c) is not { } buffs) continue;
                    Damage(c, rng.NormalIntRange(5 + floor.Depth, 10 + 2 * floor.Depth));
                    if (FindAliveMobAt(floor, c) == null) continue;
                    switch (rng.NextInt(5))
                    {
                        case 0: BuffRules.ApplyBurning(buffs); break;
                        case 1: BuffRules.ApplyDurationBuff(buffs, BuffKind.Frost, BuffRules.FrostDuration); break;
                        case 2: BuffRules.ApplyPoison(buffs, 4 + floor.Depth / 2); break;
                        case 3:
                            if (FindAliveMobAt(floor, c)?.OozeImmune != true) BuffRules.ApplyOoze(buffs);
                            break;
                        default: BuffRules.ApplyDurationBuff(buffs, BuffKind.Paralysis, BuffRules.ParalysisDuration); break;
                    }
                }
                break;
            case CursedEffect.Invulnerability:
                foreach (var buffs in floor.Mobs.Values.Where(m => m.IsAlive && (!positive || m.IsHeroAlly) && m.Kind is not (MobKind.Sheep or MobKind.Lotus))
                    .Select(m => m.Buffs).Append(hero.Buffs))
                {
                    BuffRules.ApplyDurationBuff(buffs, BuffKind.Invulnerability, 10);
                    BuffRules.ApplyDurationBuff(buffs, BuffKind.Bless, BuffRules.BlessDuration);
                }
                break;
            case CursedEffect.GoldenMimic:
                int spawn = FreeSummonCell(floor, hero, cell) ? cell : -1;
                if (spawn < 0)
                {
                    var cells = CubeCells(floor.Size, cell).Where(c => FreeSummonCell(floor, hero, c)).ToArray();
                    if (cells.Length == 0) break;
                    spawn = cells[rng.NextInt(cells.Length)];
                }
                var mimic = Summon(runId, dungeon, floor, actors, simulation, spawn, MobKind.GoldenMimic, null);
                mimic.AiState = MobAiState.Hunting;
                mimic.TargetCell = positive ? -1 : hero.Cell;
                if (positive) BuffRules.ApplyDurationBuff(mimic.Buffs, BuffKind.Enthralled, 1);
                mimic.LootItems.Add(CursedWandRules.Prize(dungeon.AllocateItemId(runId), floor.Depth, false, rng));
                TryTriggerPlantAtCell(runId, dungeon, floor, hero, actors, simulation, spawn, rng, feedback);
                TryTriggerTrapAtCell(runId, dungeon, floor, hero, actors, spawn, rng, feedback);
                break;
            case CursedEffect.AbortRetryFail:
                // 原版非英文界面跳过模拟崩溃的玩笑，仍然消耗本次施法。
                break;
            case CursedEffect.Transmogrify:
                if (positive)
                {
                    if (hero.HeroClassId == "warrior" && hero.Belongings.FindFirstInBackpackByDefinition(ItemDefinitionId.WondrousResin) is { } source)
                    {
                        hero.PendingScroll = new(source.ItemId, ItemDefinitionId.ScrollMetamorphosis, 0, 0, [], FromResin: true);
                        dungeon.AppendLog(runId, "奇迹树脂触发了免费的天赋蜕变！");
                    }
                    break;
                }
                if (!hero.Belongings.TryDetachForGround(wand.ItemId, 1, () => dungeon.AllocateItemId(runId), out _))
                    throw new InvalidOperationException("The casting wand changed ownership.");
                PlaceLooseItem(floor, CursedWandRules.Prize(dungeon.AllocateItemId(runId), floor.Depth, true, rng), hero.Cell);
                dungeon.AppendLog(runId, "法杖变成了一件被诅咒的装备！");
                break;
            case CursedEffect.ShapeShift:
                BuffRules.RemoveBuff(hero.Buffs, BuffKind.HeroDisguise);
                BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.HeroDisguise, 1000, CursedWandRules.PickDisguise(hero.HeroClassId, rng));
                dungeon.AppendLog(runId, "你的外貌变了！");
                break;
            case CursedEffect.SuperNova:
                floor.Novas.Add(new(cell, 11, positive));
                dungeon.AppendLog(runId, "一颗超新星正在形成，快找掩护！");
                break;
            case CursedEffect.SinkHole:
                floor.Sinkhole = new(hero.Cell, 2, positive);
                dungeon.AppendLog(runId, "脚下的地面即将塌陷！");
                break;
            case CursedEffect.GravityChaos:
                BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.GravityChaos, 2, rng.NormalIntRange(30, 70));
                if (BuffRules.GetBuff(hero.Buffs, BuffKind.GravityChaos) is { } gravity) gravity.SpareAllies = positive;
                dungeon.AppendLog(runId, "重力开始紊乱！");
                break;
            case CursedEffect.ForestFire:
                for (int c = 0; c < floor.Size.Length; c++)
                    if (floor.Size.IsInteriorCell(c)) SeedGas(floor.Regrowth, c, 15);
                if (positive) break;
                do
                {
                    int dest = FindRandomTeleportDestination(floor, hero.Cell, rng);
                    if (dest >= 0) SeedGas(floor.LiquidFire, dest, 10);
                } while (rng.NextInt(5) != 0);
                break;
        }
        if (!hero.IsAlive && !dungeon.IsGameOver) FatalDamage(runId, dungeon, "你死于失控的魔法。", hero.Cell, feedback);

        List<ActorBuffState>? Buffs(int c) => c == hero.Cell ? hero.Buffs : FindAliveMobAt(floor, c)?.Buffs;

        void Damage(int c, int amount, DungeonDamageSource source = DungeonDamageSource.Magic)
        {
            if (c == hero.Cell)
                ApplyIndirectDamage(hero, ArmorGlyphEffects.ResistMagic(hero, amount, rng), c, feedback, source);
            else if (FindAliveMobAt(floor, c) is { } victim)
                ApplyWandDamageToMob(runId, dungeon, floor, hero, victim, actors, simulation, amount, "失控魔法", rng, feedback, source);
        }

        void Shock(int c)
        {
            if (positive && (c == hero.Cell || FindAliveMobAt(floor, c)?.IsHeroAlly == true)) return;
            if (Buffs(c) is not { } buffs) return;
            Damage(c, rng.NormalIntRange(5 + floor.Depth / 4, 10 + floor.Depth / 4), DungeonDamageSource.Electricity);
            if (Buffs(c) != null) BuffRules.ApplyDurationBuff(buffs, BuffKind.Paralysis, BuffRules.ParalysisDuration / 2);
        }

        void PressEmpty()
        {
            if (target != null) return;
            PressWandCell(runId, dungeon, floor, hero, actors, simulation, cell, rng, feedback);
        }
    }
}
