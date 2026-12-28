using MyShatteredPixelDungeon.scripts.simulation;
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
    private static int SummonPriority(MobKind kind) => ActorPriorities.Mob + (kind is MobKind.EarthGuardian or MobKind.MirrorImage ? 1 : 0);

    private static MobState Summon(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, ActorModel actors,
        SimulationModel simulation, int cell, MobKind kind, WandSummon? state, float delay = 1)
    {
        var id = actors.AllocateActorId(runId);
        var mob = MobState.Create(id, kind, cell, floor.Depth);
        mob.Summon = state;
        mob.NextBuffTickTime = MathF.Floor(simulation.Now) + 1;
        floor.Mobs.Add(id, mob);
        actors.RegisterActor(runId, id, simulation.Now, delay, SummonPriority(kind), dungeon.AllocateRegistrationOrder(runId));
        return mob;
    }

    private static bool HasWardEnergy(FloorRuntimeState floor, HeroState hero) =>
        floor.Mobs.Values.Where(m => m.IsAlive && m.Kind == MobKind.Ward).Sum(m => m.Summon!.Tier)
        < hero.Belongings.EnumerateAllOwned().Where(i => i.CastWandId == ItemDefinitionId.WandWarding)
            .Sum(i => 2L + i.EquipmentLevel);

    private void ZapWard(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ActorModel actors, SimulationModel simulation, BallisticaResult bolt, int level, IRandomStream rng,
        List<DungeonFeedbackEvent> feedback)
    {
        int cell = bolt.CollisionPos;
        var occupant = FindAliveMobAt(floor, cell);
        if (occupant is { Kind: not MobKind.Ward } && bolt.Distance > 1)
        {
            cell = bolt.Path[bolt.Distance - 1];
            occupant = FindAliveMobAt(floor, cell);
        }
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.WandZapped, hero.Cell, cell, 0, ItemDefinitionId.WandWarding));
        if (occupant is { Kind: MobKind.Ward, Summon: { } old })
        {
            var next = old with { Level = Math.Max(level, old.Level) };
            if (old.Tier < 6 && HasWardEnergy(floor, hero))
            {
                next = next with { Tier = old.Tier + 1, Shots = old.Tier == 3 ? 0 : old.Shots };
                occupant.Hp = old.Tier == 3 ? 35 - 4 * old.Shots : occupant.Hp + next.WardHealth - old.WardHealth;
                occupant.MaxHp = next.WardHealth;
                occupant.DefenseSkill = next.Tier >= 4 ? 4 + floor.Depth : 0;
                occupant.DrMax = next.Tier >= 4 ? (int)((3 + floor.Depth / 2) / (7f - next.Tier) + .5f) : 0;
            }
            else
                occupant.Hp = Math.Min(occupant.MaxHp, occupant.Hp + (old.Tier switch { 4 => 9, 5 => 12, 6 => 16, _ => 0 }));
            occupant.Summon = next;
            return;
        }

        if (occupant == null && FreeSummonCell(floor, hero, cell) && HasWardEnergy(floor, hero))
            Summon(runId, dungeon, floor, actors, simulation, cell, MobKind.Ward, new(level, 1));
        else
        {
            if (occupant != null) cell = bolt.CollisionPos;
            dungeon.AppendLog(runId, "你不能在那里设置一个哨卫。", new(AdventureAction.WardBadLocation));
        }
        PressWandCell(runId, dungeon, floor, hero, actors, simulation, cell, rng, feedback);
    }

    private static bool FreeSummonCell(FloorRuntimeState floor, HeroState hero, int cell) =>
        cell != hero.Cell && floor.Size.IsInteriorCell(cell) && FindAliveMobAt(floor, cell) == null &&
        (TerrainRules.GetBaseFlags(floor.Terrain[cell]) & TerrainFlags.Passable) != 0;

    private static int SquaredDistance(GridSize size, int a, int b)
    {
        var pa = size.CellToPoint(a);
        var pb = size.CellToPoint(b);
        return (pa.X - pb.X) * (pa.X - pb.X) + (pa.Y - pb.Y) * (pa.Y - pb.Y);
    }

    private static ActorBuffState GiveRockArmor(HeroState hero, int level, int amount)
    {
        var armor = BuffRules.GetBuff(hero.Buffs, BuffKind.RockArmor);
        if (armor == null)
        {
            armor = new ActorBuffState { Kind = BuffKind.RockArmor };
            hero.Buffs.Add(armor);
        }
        armor.FlatPerTick = Math.Max(armor.FlatPerTick, level);
        armor.Remaining = Math.Min(armor.Remaining + amount, 2 * WandSummon.GuardianThreshold(armor.FlatPerTick));
        return armor;
    }

    private void ZapEarth(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero, ActorModel actors,
        SimulationModel simulation, int cell, int level, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        var target = FindAliveMobAt(floor, cell);
        var guardian = floor.Mobs.Values.FirstOrDefault(m => m.Kind == MobKind.EarthGuardian && m.IsAlive);
        var (min, max) = WandAndRingRules.ComputeWandDamageRange(ItemDefinitionId.WandLivingEarth, level);
        int damage = rng.NormalIntRange(min, max);
        int zap = feedback.Count;
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.WandZapped, hero.Cell, cell, level, ItemDefinitionId.WandLivingEarth)
        {
            WandImpact = target == null ? WandImpactKind.None
                : target == guardian ? WandImpactKind.Guardian : WandImpactKind.Hit
        });
        bool grant = target != null && (target == guardian || IsEnemy(target) || target.IsHiddenMimic);
        if (target != null && target != guardian)
            ApplyWandDamageToMob(runId, dungeon, floor, hero, target, actors, simulation, damage, "灵壤法杖", rng, feedback);

        bool spawning = guardian == null;
        if (guardian == null)
        {
            var armor = grant ? GiveRockArmor(hero, level, damage) : BuffRules.GetBuff(hero.Buffs, BuffKind.RockArmor);
            if (armor == null || armor.Remaining < WandSummon.GuardianThreshold(armor.FlatPerTick))
            {
                if (target == null)
                    PressWandCell(runId, dungeon, floor, hero, actors, simulation, cell, rng, feedback);
                return;
            }

            // 直接落在空的命中格（包括明陷阱），只有击中角色才搜索可通行的邻格。
            int dest = cell;
            if (target != null)
            {
                dest = CubeCells(floor.Size, cell).Where(c => FreeSummonCell(floor, hero, c))
                    .OrderBy(c => SquaredDistance(floor.Size, hero.Cell, c)).FirstOrDefault(-1);
                if (dest == -1) return;
            }
            else if (!FreeSummonCell(floor, hero, cell) && floor.Terrain[cell] != TerrainType.Trap)
                return;
            level = armor.FlatPerTick;
            guardian = Summon(runId, dungeon, floor, actors, simulation, dest, MobKind.EarthGuardian, new(level));
            feedback[zap] = feedback[zap] with { WandImpact = WandImpactKind.Guardian };
            guardian.Hp = (int)armor.Remaining;
            hero.Buffs.Remove(armor);
        }
        else
        {
            if (target == null)
                PressWandCell(runId, dungeon, floor, hero, actors, simulation, cell, rng, feedback);
            if (!grant) return;
            level = Math.Max(guardian.Summon!.Level, level);
            guardian.Summon = new(level);
            guardian.Hp += damage;
        }
        guardian.MaxHp = 2 * WandSummon.GuardianThreshold(level);
        guardian.Hp = Math.Min(guardian.Hp, guardian.MaxHp);
        guardian.DefenseSkill = (hero.Level + 4) / 2;
        guardian.AttackSkill = 2 * guardian.DefenseSkill + 5;
        guardian.DamageMin = 2;
        guardian.DamageMax = WandSummon.GuardianDamageMax(floor.Depth);
        guardian.DrMax = WandSummon.GuardianDrMax(level);
        if (target is { IsAlive: true } && IsEnemy(target))
        {
            guardian.TargetCell = target.Cell;
            target.TargetCell = guardian.Cell;
        }
        if (spawning)
            PressWandCell(runId, dungeon, floor, hero, actors, simulation, guardian.Cell, rng, feedback, guardianLanding: true);
    }

    private float RunSummon(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        MobState mob, ActorModel actors, SimulationModel simulation, Func<MobState, int, bool> sees,
        IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        var state = mob.Summon!;
        if (mob.Kind == MobKind.Lotus)
        {
            if (--mob.Hp <= 0) RemoveWithoutRewards(runId, floor, actors, mob);
            return 1;
        }
        if (BuffRules.IsParalyzed(mob.Buffs)) return 1;
        bool ward = mob.Kind == MobKind.Ward;
        var occupied = ward ? BuildAllCharOccupiedMask(floor, hero) : null;
        var target = floor.Mobs.Values.Where(m => IsEnemy(m) && !BuffRules.HasBuff(m.Buffs, BuffKind.Invisibility)
                && sees(mob, m.Cell) && (ward || m.AiState == MobAiState.Hunting || m.Cell == mob.TargetCell))
            .OrderBy(m => m.Cell != mob.TargetCell).ThenBy(m => floor.Size.ChebyshevDistance(mob.Cell, m.Cell))
            .ThenBy(m => m.ActorId.Value).FirstOrDefault(m => !ward ||
                TraceProjectile(floor, occupied!, mob.Cell, m.Cell, BallisticaFlags.MagicBolt).CollisionPos == m.Cell);
        if (!ward)
        {
            if (target != null) return RunAllyTurn(runId, dungeon, floor, hero, mob, actors, simulation, rng, feedback, target);
            GiveRockArmor(hero, state.Level, mob.Hp);
            RemoveWithoutRewards(runId, floor, actors, mob);
            return 1;
        }
        if (target == null) return 1;
        var (min, max) = WandAndRingRules.ComputeWandDamageRange(ItemDefinitionId.WandWarding, state.Level);
        var damage = DamageMob(runId, dungeon, floor, target, rng.NormalIntRange(min, max), feedback);
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.MobAttackHit, mob.Cell, target.Cell, damage, "哨卫")
            { DamageSource = DungeonDamageSource.Magic });
        if (!target.IsAlive) HandleMobDeath(runId, dungeon, floor, hero, target, actors, rng, feedback);
        else
        {
            target.AiState = MobAiState.Hunting;
            target.TargetCell = mob.Cell;
        }
        if (state.Tier <= 3)
        {
            mob.Summon = state with { Shots = state.Shots + 1 };
            if (state.Shots + 1 >= 2 * state.Tier - 1) RemoveWithoutRewards(runId, floor, actors, mob);
        }
        else if ((mob.Hp -= state.Tier + 1) <= 0) RemoveWithoutRewards(runId, floor, actors, mob);
        return 1;
    }

    private static void RemoveWithoutRewards(RunId runId, FloorRuntimeState floor, ActorModel actors, MobState mob)
    {
        foreach (var missile in mob.StuckMissiles) PlaceLooseItem(floor, missile, mob.Cell);
        mob.StuckMissiles.Clear();
        mob.Hp = 0;
        actors.RemoveActor(runId, mob.ActorId);
        floor.Mobs.Remove(mob.ActorId);
    }
}
