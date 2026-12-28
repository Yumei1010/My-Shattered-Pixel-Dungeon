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
    private void ZapSoul(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ActorModel actors, SimulationModel simulation, string id, int cell, int level, IRandomStream rng,
        List<DungeonFeedbackEvent> feedback)
    {
        var mob = FindAliveMobAt(floor, cell);
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.WandZapped, hero.Cell, cell, 0, id)
            { WandImpact = id == ItemDefinitionId.WandCorruption && mob != null ? WandImpactKind.Hit : WandImpactKind.None });
        if (mob == null)
        {
            if (id == ItemDefinitionId.WandCorruption)
            {
                PressWandCell(runId, dungeon, floor, hero, actors, simulation, cell, rng, feedback);
            }
            return;
        }
        if (mob.Kind is MobKind.RatKing or MobKind.Sheep or MobKind.Lotus or MobKind.SadGhost or MobKind.Sentry) return;
        if (id == ItemDefinitionId.WandCorruption)
        {
            Corrupt(runId, dungeon, floor, hero, mob, level, rng, feedback);
            return;
        }

        if (mob.IsHeroAlly || BuffRules.HasBuff(mob.Buffs, BuffKind.Charm))
        {
            int cost = (int)(hero.MaxHp * .05f + .5f);
            int heal = cost + 3 * level;
            int excess = heal - (mob.MaxHp - mob.Hp);
            mob.Hp += heal - Math.Max(0, excess);
            if (excess > 0 && excess >= (BuffRules.GetBuff(mob.Buffs, BuffKind.Barrier)?.Remaining ?? 0))
            {
                BuffRules.RemoveBuff(mob.Buffs, BuffKind.Barrier);
                BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Barrier, excess);
            }
            ApplyIndirectDamage(hero, cost, hero.Cell, feedback, DungeonDamageSource.Magic);
            if (!hero.IsAlive) FatalDamage(runId, dungeon, "你因注魂耗尽生命。", hero.Cell, feedback);
            return;
        }
        if (mob.IsPassiveNpc && !mob.IsHiddenMimic) return;
        WarriorRules.GiveBarrier(hero, 5 + level);
        if (mob.Kind == MobKind.Wraith)
        {
            var (min, max) = WandAndRingRules.ComputeWandDamageRange(id, level);
            ApplyWandDamageToMob(runId, dungeon, floor, hero, mob, actors, simulation,
                rng.NormalIntRange(min, max), "注魂法杖", rng, feedback);
        }
        else BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Charm, 5, hero.ActorId.Value);
    }

    private static readonly (BuffKind Kind, int Weight)[] MinorDebuffs =
        [(BuffKind.Weakness, 2), (BuffKind.Vulnerable, 2), (BuffKind.Cripple, 1), (BuffKind.Blindness, 1), (BuffKind.Terror, 1)];
    private static readonly (BuffKind Kind, int Weight)[] MajorDebuffs =
        [(BuffKind.Amok, 3), (BuffKind.Slow, 2), (BuffKind.Hex, 2), (BuffKind.Paralysis, 1)];

    private void Corrupt(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        MobState mob, int level, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        float resistance = mob.Kind switch
        {
            MobKind.Mimic or MobKind.GoldenMimic or MobKind.Statue => 1 + floor.Depth,
            MobKind.Piranha or MobKind.Bee => 1 + floor.Depth / 2f,
            MobKind.Wraith => (1 + floor.Depth / 4f) / 5,
            MobKind.Swarm when mob.ExpReward == 0 => 4,
            _ => 1 + mob.ExpReward
        };
        var health = mob.Hp / (float)mob.MaxHp;
        resistance *= 1 + 4 * health * health;
        foreach (var buff in mob.Buffs)
        {
            if (buff.IsExpired) continue;
            if (buff.Kind is BuffKind.Amok or BuffKind.Slow or BuffKind.Hex or BuffKind.Paralysis or BuffKind.Dread
                or BuffKind.Charm or BuffKind.MagicalSleep or BuffKind.Corrosion or BuffKind.Frost or BuffKind.Doom)
                resistance *= .5f;
            else if (BuffRules.Negative(buff.Kind) || buff.Kind == BuffKind.Drowsy) resistance *= .75f;
        }

        var converted = mob.IsHeroAlly || BuffRules.HasBuff(mob.Buffs, BuffKind.Doom);
        float power = converted ? resistance - .001f : 3 + level / 3f;
        if (power <= resistance)
        {
            bool major = rng.NextFloat() < power / resistance;
            if (!major && Weaken(MinorDebuffs) || Weaken(MajorDebuffs)) return;
        }
        if (converted) return;
        if (mob.IsBossOrMiniboss)
        {
            BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Doom, 1);
            return;
        }
        if (mob.IsHiddenMimic) RevealHiddenMimic(runId, dungeon, floor, hero, mob, feedback);
        mob.IsPassiveNpc = false;
        if (mob.Kind == MobKind.Bee)
        {
            mob.PotCell = null;
            mob.PotHolder = null;
        }
        mob.Hp = mob.MaxHp;
        mob.Buffs.RemoveAll(b => BuffRules.Negative(b.Kind) || b.Kind is BuffKind.Drowsy or BuffKind.MagicalSleep);
        BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Corruption, 100);
        mob.AiState = MobAiState.Hunting;
        mob.TargetCell = -1;
        // 雕像的武器仍用于攻击，死亡时再掉落。
        ReleaseMobRewards(runId, dungeon, floor, hero, mob, rng, feedback, wasAlly: false, converted: true);
        mob.ExpReward = 0;
        dungeon.AppendLog(runId, $"_{mob.NameZh}_ 已被腐化，将为你战斗。");

        bool Weaken((BuffKind Kind, int Weight)[] effects)
        {
            var choices = effects.Where(e => !BuffRules.HasBuff(mob.Buffs, e.Kind)
                && !BuffRules.IsImmuneToElementalHazard(mob.Buffs, e.Kind)
                && !(mob.IsBoss && e.Kind == BuffKind.Terror)).ToArray();
            if (choices.Length == 0) return false;
            var roll = rng.NextFloat() * choices.Sum(e => e.Weight);
            foreach (var (kind, weight) in choices)
            {
                if ((roll -= weight) >= 0) continue;
                BuffRules.ApplyDurationBuff(mob.Buffs, kind, 6 + 3 * level);
                return true;
            }
            return false;
        }
    }
}
