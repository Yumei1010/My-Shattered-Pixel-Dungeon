using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.events;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.simulation;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;

namespace MyShatteredPixelDungeon.Tests.dungeon;

public sealed partial class SewerEncounterTests
{
    [Fact]
    public async Task FirstStrikeAndCounterShareOneInputAcrossReload()
    {
        await Resume();
        var rat = Target();
        Assert.True(Actors.TryGetEntry(rat.ActorId, out var entry));
        Assert.Equal(Time, entry.Time);
        Assert.Equal(0, Dungeon.TurnCount);
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(
            e => _events = [.. e.Snapshot.Feedback]);
        await Act(HeroIntent.Step(1, 0));
        var attacks = _events.Where(e => e.Kind is DungeonFeedbackKind.HeroSurpriseHit
            or DungeonFeedbackKind.MobAttackHit or DungeonFeedbackKind.MobAttackMiss).ToArray();
        Assert.Equal(2, attacks.Length);
        Assert.Equal(DungeonFeedbackKind.HeroSurpriseHit, attacks[0].Kind);
        Assert.Equal((rat.Cell, Hero.Cell), (attacks[1].SourceCell, attacks[1].TargetCell));
        Assert.Equal(1f, Time);
        Assert.True(Actors.TryGetEntry(rat.ActorId, out entry));
        Assert.Equal(Time, entry.Time);
    }

    [Fact]
    public async Task FloorSwitchRoundsHeroAndFreezesResidualCooldown()
    {
        var sim = _arch.Context.GetModel<SimulationModel>()!;
        var ids = Floor.Mobs.Values.Where(m => m.IsAlive).Select(m => m.ActorId).Take(2).ToArray();
        // 在半拍离层，第一只怪应与英雄一起取整，第二只还需再等半拍。
        sim.SetClockAndActor(Run, .5f, Hero.ActorId, SimulationPhase.AwaitingInput);
        Actors.UpdateTime(Run, Hero.ActorId, .5f);
        foreach (var m in Floor.Mobs.Values.Where(m => m.IsAlive))
            Actors.UpdateTime(Run, m.ActorId, m.ActorId == ids[1] ? 1.5f : .75f);
        Hero.Cell = Floor.ExitCell;
        Hero.DeferredDamage = 1;
        Hero.DeferredAt = .75f;
        await Act(HeroIntent.Descend());
        Assert.Equal((2, 1f, 0), (Floor.Depth, Time, Dungeon.TurnCount));
        await Resume();
        Assert.Equal((1, 1f), (Hero.DeferredDamage, Hero.DeferredAt));
        Assert.All(Actors.CaptureEntries(), entry => Assert.Equal(Time, entry.Time));
        await Act(HeroIntent.RestStep());
        Assert.Equal(0, Hero.DeferredDamage);
        await Resume();
        await Act(HeroIntent.Ascend());
        Assert.Equal((1, 2f, 1), (Floor.Depth, Time, Dungeon.TurnCount));
        Assert.True(Actors.TryGetEntry(ids[0], out var normal));
        Assert.True(Actors.TryGetEntry(ids[1], out var slow));
        Assert.Equal((Time, Time + .5f), (normal.Time, slow.Time));
        Assert.All(Floor.Mobs.Values, mob => Assert.Equal(0f, mob.OffFloorDelay));
        await Resume();
        Assert.True(Actors.TryGetEntry(ids[1], out var restored));
        Assert.Equal(slow, restored);
    }

    [Theory]
    [InlineData(BuffKind.Haste, 1f / 3f, 4)]
    [InlineData(BuffKind.Cripple, 2f, 3)]
    public async Task FirstChaseRespectsActualStepDuration(BuffKind effect, float cost, int distance)
    {
        Corridor();
        var rat = Spawn(MobKind.Rat, 6);
        rat.AiState = MobAiState.Hunting;
        rat.TargetCell = Hero.Cell;
        BuffRules.ApplyDurationBuff(Hero.Buffs, effect, 20);
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal((cost, distance), (Time, rat.Cell - Hero.Cell));
        if (effect != BuffKind.Haste) return;
        for (int i = 0; i < 2; i++) await Act(HeroIntent.Step(1, 0));
        Assert.Equal((1f, 2), (Time, rat.Cell - Hero.Cell));
        await Act(HeroIntent.Step(1, 0));
        Assert.Single(_events, e => e.Kind is DungeonFeedbackKind.MobAttackHit or DungeonFeedbackKind.MobAttackMiss);
    }

    [Theory]
    [InlineData(BuffKind.Slow)]
    [InlineData(BuffKind.Chill)]
    public async Task RestIsConstantButCastingAndWalkingAreSlowed(BuffKind kind)
    {
        await StartHero("mage");
        Corridor();
        BuffRules.ApplyDurationBuff(Hero.Buffs, kind, 9);
        await Act(HeroIntent.RestStep());
        Assert.Equal(1f, Time);
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal(3f, Time);
        await Act(HeroIntent.Zap(Hero.EquippedWeapon!.ItemId, Hero.Cell + 3));
        Assert.Equal(5f, Time);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ChilledMeleeWaitsTwoTurnsWithoutStackingSlow(bool slow)
    {
        Corridor();
        var rat = Spawn(MobKind.Rat, 1);
        rat.AiState = MobAiState.Hunting;
        rat.TargetCell = Hero.Cell;
        BuffRules.ApplyDurationBuff(rat.Buffs, BuffKind.Chill, 9);
        if (slow) BuffRules.ApplyDurationBuff(rat.Buffs, BuffKind.Slow, 9);
        await Act(HeroIntent.RestStep());
        Assert.True(Actors.TryGetEntry(rat.ActorId, out var entry));
        Assert.Equal(2f, entry.Time);
        await Act(HeroIntent.RestStep());
        Assert.DoesNotContain(_events, e => e.Kind is DungeonFeedbackKind.MobAttackHit or DungeonFeedbackKind.MobAttackMiss);
    }

    [Theory]
    [InlineData(BuffKind.Terror, 1)]
    [InlineData(BuffKind.Dread, 2)]
    public async Task DreadDoublesEscapeSpeedOnly(BuffKind kind, int steps)
    {
        Corridor();
        var rat = Spawn(MobKind.Rat, 2);
        int start = rat.Cell;
        BuffRules.ApplyDurationBuff(rat.Buffs, kind, 5);
        await Act(HeroIntent.RestStep());
        Assert.Equal(start + steps, rat.Cell);
    }

    [Fact]
    public async Task FatalFirstAttackStopsOtherMonstersUntilResurrection()
    {
        Give(ItemDefinitionId.Ankh);
        Hero.Hp = 1;
        Hero.Warrior = Hero.Warrior with { Cooldown = 100 };
        var enemies = Floor.Mobs.Values.Where(m => m.Kind == MobKind.Rat).Take(2).ToArray();
        Assert.Equal(2, enemies.Length);
        for (int i = 0; i < enemies.Length; i++)
        {
            var rat = enemies[i];
            rat.Cell = Hero.Cell + (i == 0 ? 1 : -1);
            Floor.SetTerrain(rat.Cell, TerrainType.Empty);
            rat.AiState = MobAiState.Hunting;
            rat.TargetCell = Hero.Cell;
            rat.AttackSkill = 100000;
            rat.DamageMin = rat.DamageMax = 20;
        }
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e => _events = [.. e.Snapshot.Feedback]);
        await Act(HeroIntent.RestStep());
        Assert.True(Hero.PendingResurrection);
        Assert.Single(_events, e => e.Kind == DungeonFeedbackKind.MobAttackHit);
        Assert.Equal(0, Time);
        await Resume();
        Assert.True(Hero.PendingResurrection);
        Assert.True(Actors.TryGetEntry(enemies[1].ActorId, out var pending));
        Assert.Equal(Time, pending.Time);
        await Act(HeroIntent.Resurrect());
        Assert.False(Hero.PendingResurrection);
    }

    [Fact]
    public async Task VoluntaryRestSpendsOneBubbleTickAndNoWorldTime()
    {
        var rat = Target();
        BuffRules.ResetTimeBubble(Hero.Buffs);
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Slow, 5);
        await Act(HeroIntent.RestStep());
        Assert.Equal(0, Time);
        Assert.Equal(6f, BuffRules.GetBuff(Hero.Buffs, BuffKind.TimeBubble)!.Remaining);
        Assert.Equal(MobAiState.Sleeping, rat.AiState);
        Assert.True(Actors.TryGetEntry(rat.ActorId, out var entry));
        Assert.Equal(Time, entry.Time);
    }
}
