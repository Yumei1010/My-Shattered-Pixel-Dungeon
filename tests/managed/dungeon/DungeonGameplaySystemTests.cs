using System.Collections.Concurrent;
using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.model.simulation;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.cqrs.run.events;
using MyShatteredPixelDungeon.scripts.system.run;
using MyShatteredPixelDungeon.scripts.system.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.command;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.events;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.cqrs.run.command;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.random;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.pathfinding;
using MyShatteredPixelDungeon.Tests.run;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.random;
using MyShatteredPixelDungeon.scripts.simulation.combat;
using MyShatteredPixelDungeon.scripts.world.items;
using Xunit;

namespace MyShatteredPixelDungeon.Tests.dungeon;

public sealed class DungeonGameplaySystemTests : IAsyncLifetime
{
    private readonly RunTestArchitecture _architecture = RunTestArchitecture.CreateWithProductionModule();

    public Task InitializeAsync() => _architecture.InitializeAsync();
    public Task DisposeAsync() => _architecture.DestroyAsync().AsTask();

    private async Task<RunId> StartWarriorAsync()
    {
        var ctx = _architecture.Context;
        await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 20260401L));
        var id = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
        await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(id, RequestId.NewId()), "warrior"));
        return id;
    }

    private MobState SetUpAdjacentRat(RunId id)
    {
        var ctx = _architecture.Context;
        var dungeon = ctx.GetModel<DungeonModel>()!;
        var floor = dungeon.CurrentFloor;
        var actors = ctx.GetModel<ActorModel>()!;
        var first = floor.Mobs.Keys.First();
        foreach (var key in floor.Mobs.Keys.Where(k => k != first)) actors.RemoveActor(id, key);
        floor.Mobs.Clear();
        var cell = dungeon.Hero!.Cell + 1;
        floor.Terrain[cell] = TerrainType.Empty;
        var rat = MobState.Create(first, MobKind.Rat, cell);
        floor.Mobs.Add(first, rat);
        return rat;
    }

    [Theory]
    [InlineData(HeroIntentKind.WalkToCell)]
    [InlineData(HeroIntentKind.MoveToCell)]
    [InlineData(HeroIntentKind.StepOrAttack)]
    public async Task P502_GroundLootIsIndependentOfPointerMovement(HeroIntentKind kind)
    {
        var id = await StartWarriorAsync();
        var ctx = _architecture.Context;
        var dungeon = ctx.GetModel<DungeonModel>()!;
        var floor = dungeon.CurrentFloor;
        var hero = dungeon.Hero!;
        int cell = hero.Cell + 1;
        floor.SetTerrain(cell, TerrainType.Empty);
        var food = ItemInstance.Create(dungeon.AllocateItemId(id), ItemDefinitionId.Ration, 1, 0, true, false);
        floor.Items.Add(GroundItemState.FromItemInstance(food, cell));
        int CountFood() => dungeon.BuildViewSnapshot().Hero.Backpack
            .Where(i => i.DefinitionId == ItemDefinitionId.Ration).Sum(i => i.Quantity);
        int before = CountFood();
        Task Submit(HeroIntent action) => ctx.SendCommandAsync(
            new SubmitHeroIntentCommand(RunRequestContext.Create(id, RequestId.NewId()), action));

        await Submit(kind switch
        {
            HeroIntentKind.StepOrAttack => HeroIntent.Step(1, 0),
            HeroIntentKind.MoveToCell => HeroIntent.MoveTo(cell),
            _ => HeroIntent.WalkTo(cell)
        });
        Assert.Equal(cell, hero.Cell);
        Assert.Equal(1, dungeon.TurnCount);
        if (kind == HeroIntentKind.WalkToCell)
        {
            Assert.Equal(before, CountFood());
            Assert.Contains(floor.Items, item => item.ItemId == food.ItemId);
            await Submit(HeroIntent.WalkTo(cell));
            Assert.Equal(1, dungeon.TurnCount);
            hero.Hp -= 2;
            await Submit(HeroIntent.RestStep());
            Assert.Equal(2, dungeon.TurnCount);
            Assert.Equal(hero.MaxHp - 2, hero.Hp);
            Assert.Equal(before, CountFood());
            await Submit(HeroIntent.Wait());
            Assert.Equal(3, dungeon.TurnCount);
        }
        Assert.Equal(before + 1, CountFood());
        Assert.DoesNotContain(floor.Items, item => item.ItemId == food.ItemId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task P502_PickUpTargetsOnlyTheVisibleTop_LegacyWaitStillCollectsAll(bool legacy)
    {
        var id = await StartWarriorAsync();
        var ctx = _architecture.Context;
        var dungeon = ctx.GetModel<DungeonModel>()!;
        var floor = dungeon.CurrentFloor;
        var cell = dungeon.Hero!.Cell;
        GroundItemState Drop(string kind)
        {
            var item = ItemInstance.Create(dungeon.AllocateItemId(id), kind, 1, 0, true, false);
            var ground = GroundItemState.FromItemInstance(item, cell);
            floor.Items.Add(ground);
            return ground;
        }
        Task Submit(HeroIntent action) => ctx.SendCommandAsync(
            new SubmitHeroIntentCommand(RunRequestContext.Create(id, RequestId.NewId()), action));
        var lower = Drop(ItemDefinitionId.PotionHealing);
        var top = Drop(ItemDefinitionId.Ration);
        var hidden = Drop(ItemDefinitionId.Ration);
        hidden.Hidden = true;
        if (legacy)
        {
            await Submit(HeroIntent.Wait());
            Assert.Equal(1, dungeon.TurnCount);
            Assert.DoesNotContain(floor.Items, i => i.Cell == cell);
            return;
        }

        var pickup = HeroIntent.PickUp(cell, top.ItemId);
        await Submit(HeroIntent.PickUp(cell, lower.ItemId));
        await Submit(HeroIntent.PickUp(cell + 1, top.ItemId));
        await Submit(HeroIntent.PickUp(cell, hidden.ItemId));
        floor.Heaps[cell] = new GroundHeapState { Cell = cell, Kind = GroundHeapKind.Chest };
        await Submit(pickup);
        floor.Heaps.Remove(cell);
        Assert.Equal(0, dungeon.TurnCount);
        Assert.Contains(top, floor.Items);
        await Submit(pickup);
        Assert.DoesNotContain(top, floor.Items);
        await Submit(pickup);
        Assert.Equal(1, dungeon.TurnCount);
        Assert.Contains(lower, floor.Items);
        await Submit(HeroIntent.PickUp(cell, lower.ItemId));
        Assert.Equal(2, dungeon.TurnCount);
        Assert.DoesNotContain(lower, floor.Items);
        Assert.Contains(hidden, floor.Items);
        Assert.True(hidden.Hidden);
    }

    [Fact]
    public async Task P502_FullBagDoesNotSpendATurnOrFallThroughToLowerRation()
    {
        var id = await StartWarriorAsync();
        var ctx = _architecture.Context;
        var dungeon = ctx.GetModel<DungeonModel>()!;
        var hero = dungeon.Hero!;
        var items = dungeon.CurrentFloor.Items;
        ItemInstance Sword() => ItemInstance.Create(dungeon.AllocateItemId(id), ItemDefinitionId.Shortsword, 1, 0, true, false);
        while (!hero.Belongings.IsBackpackFull)
            Assert.True(hero.Belongings.TryCollect(Sword()));
        var lower = ItemInstance.Create(dungeon.AllocateItemId(id), ItemDefinitionId.Ration, 1, 0, true, false);
        var top = Sword();
        items.Add(GroundItemState.FromItemInstance(lower, hero.Cell));
        items.Add(GroundItemState.FromItemInstance(top, hero.Cell));

        await ctx.SendCommandAsync(new SubmitHeroIntentCommand(
            RunRequestContext.Create(id, RequestId.NewId()), HeroIntent.PickUp(hero.Cell, top.ItemId)));

        Assert.Equal(0, dungeon.TurnCount);
        Assert.Contains(items, i => i.ItemId == top.ItemId);
        Assert.Contains(items, i => i.ItemId == lower.ItemId);
    }

    [Fact]
    public async Task OccupantPrecedesChestAndLockedDoor_EnclosedMoveCostsNothing()
    {
        var id = await StartWarriorAsync();
        var ctx = _architecture.Context;
        var dungeon = ctx.GetModel<DungeonModel>()!;
        var floor = dungeon.CurrentFloor;
        var start = dungeon.Hero!.Cell;
        var rat = SetUpAdjacentRat(id);
        rat.Hp = 20;
        floor.Heaps[rat.Cell] = new GroundHeapState { Cell = rat.Cell, Kind = GroundHeapKind.Chest };
        floor.SetTerrain(rat.Cell, TerrainType.LockedDoor);
        Task Move(int cell) => ctx.GetSystem<DungeonGameplaySystem>()!.SubmitHeroIntentAsync(
            RunRequestContext.Create(id, RequestId.NewId()), HeroIntent.MoveTo(cell));
        await Move(rat.Cell);
        Assert.True(rat.Hp < 20);
        Assert.Equal(GroundHeapKind.Chest, floor.Heaps[rat.Cell].Kind);
        Assert.Equal(TerrainType.LockedDoor, floor.Terrain[rat.Cell]);
        var random = ctx.GetModel<RandomModel>()!;
        var before = random.CaptureStack(id);
        for (var cell = 0; cell < floor.Size.Length; cell++)
            if (floor.Size.ChebyshevDistance(start, cell) == 1) floor.SetTerrain(cell, TerrainType.Wall);
        await Move(start + 2);
        Assert.Equal(before, random.CaptureStack(id));
        Assert.Equal(1, dungeon.TurnCount);
        Assert.Equal(start, dungeon.Hero.Cell);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task Review02_FrostWaitsUntilLastControlExpires(int paralysis)
    {
        var id = await StartWarriorAsync();
        var ctx = _architecture.Context;
        var dungeon = ctx.GetModel<DungeonModel>()!;
        var hero = dungeon.Hero!;
        var rat = SetUpAdjacentRat(id);
        BuffRules.ApplyDurationBuff(rat.Buffs, BuffKind.Paralysis, 5);
        BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Paralysis, paralysis);
        BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Frost, 3);
        await ctx.SendCommandAsync(new SubmitHeroIntentCommand(
            RunRequestContext.Create(id, RequestId.NewId()), HeroIntent.Search()));
        Assert.Equal(3, dungeon.TurnCount);
        Assert.Equal(3f, hero.Hunger.Level);
        Assert.Empty(hero.Buffs);
        Assert.Equal(2f, Assert.Single(rat.Buffs).Remaining);
    }

    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public async Task Review02_HuntingRatUsesOwnSight(bool blindRat, bool wall, bool seesHero)
    {
        var id = await StartWarriorAsync();
        var ctx = _architecture.Context;
        var dungeon = ctx.GetModel<DungeonModel>()!;
        var hero = dungeon.Hero!;
        var floor = dungeon.CurrentFloor;
        var rat = SetUpAdjacentRat(id);
        rat.Cell = hero.Cell + 2;
        floor.SetTerrain(rat.Cell, TerrainType.Empty);
        rat.AiState = MobAiState.Hunting;
        rat.TargetCell = -1;
        if (wall) floor.SetTerrain(hero.Cell + 1, TerrainType.Wall);
        if (blindRat) BuffRules.ApplyDurationBuff(rat.Buffs, BuffKind.Blindness, 4);
        BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Blindness, 4);
        ctx.GetModel<ActorModel>()!.UpdateTime(id, rat.ActorId, 0.5f);
        await ctx.SendCommandAsync(new SubmitHeroIntentCommand(
            RunRequestContext.Create(id, RequestId.NewId()), HeroIntent.Wait()));
        Assert.False(floor.Visibility.IsVisible(hero.Cell + 2));
        Assert.Equal(seesHero, rat.SawHeroLastTurn);
        if (!seesHero)
        {
            Assert.NotEqual(hero.Cell, rat.TargetCell);
            return;
        }
        Assert.Equal(hero.Cell, rat.TargetCell);
        Assert.Equal(1, floor.Size.ChebyshevDistance(hero.Cell, rat.Cell));
    }

    [Fact]
    public async Task Review02_AppendedHealingInstancesTickBeforePoison()
    {
        var id = await StartWarriorAsync();
        var ctx = _architecture.Context;
        var hero = ctx.GetModel<DungeonModel>()!.Hero!;
        hero.Warrior = new() { Cooldown = 10 }; // Isolate lethal damage and buff order.
        hero.Hp = 1;
        BuffRules.AppendDuration(hero.Buffs, BuffKind.Healing, 1);
        BuffRules.AppendDuration(hero.Buffs, BuffKind.Healing, 1);
        BuffRules.ApplyPoison(hero.Buffs, 4);
        var updates = new List<DungeonStateUpdatedEvent>();
        ctx.RegisterEvent<DungeonStateUpdatedEvent>(updates.Add);
        await ctx.SendCommandAsync(new SubmitHeroIntentCommand(
            RunRequestContext.Create(id, RequestId.NewId()), HeroIntent.Wait()));
        Assert.Equal(1, hero.Hp);
        Assert.Equal([DungeonFeedbackKind.HeroHealed, DungeonFeedbackKind.HeroHealed, DungeonFeedbackKind.BuffDamage],
            Assert.Single(updates).Snapshot.Feedback.Select(f => f.Kind));
        Assert.Equal(BuffKind.Poison, Assert.Single(hero.Buffs).Kind);
    }

    private sealed class CombatSamples(params float[] draws) : IRandomStream
    {
        public List<string> Calls { get; } = [];
        private int _index;
        private float Draw() => _index < draws.Length ? draws[_index++] : 0.5f;
        public float NextFloat() { Calls.Add("F"); return Draw(); }
        public float NextFloat(float max) => NextFloat() * max;
        public int NormalIntRange(int min, int inclusiveMax)
        {
            Calls.Add($"N({min},{inclusiveMax})");
            return min + (int)((Draw() + Draw()) * (inclusiveMax - min + 1) / 2);
        }
        public int NextInt() => throw new NotSupportedException();
        public int NextInt(int exclusiveMax) => throw new NotSupportedException();
        public int NextInt(int min, int exclusiveMax) => throw new NotSupportedException();
        public int IntRange(int min, int inclusiveMax) => throw new NotSupportedException();
        public long NextLong() => throw new NotSupportedException();
        public float NextFloat(float min, float max) => throw new NotSupportedException();
        public float NormalFloat(float min, float max) => throw new NotSupportedException();
    }

    [Fact]
    public void WarriorSamples_EqualRollsAndAlertRat()
    {
        Assert.True(CombatRules.Hits(new CombatSamples(0.25f, 0.5f), 10, 5));
        var rng = new CombatSamples();
        var hit = CombatRules.RollAttack(rng, new AttackRoll(10, 1, 10, Hero: true), new DefenseRoll(2, 1));
        Assert.Equal(3, 8 - hit.Damage);
        Assert.Equal(["F", "F", "N(0,0)", "N(0,1)", "F", "N(1,10)"], rng.Calls);
        rng.Calls.Clear();
        CombatRules.RollAttack(rng, new AttackRoll(10, 1, 10, Hero: true, Surprise: true, Invisible: true),
            new DefenseRoll(2, 1));
        Assert.Equal(["N(0,0)", "N(0,1)", "F", "N(1,10)"], rng.Calls);
        Assert.Equal(0, CombatRules.ResolveDamage(1, 2));
    }

    [Fact]
    public async Task TargetRemovedBeforeHit_NoDamageRollOrTimeSpent()
    {
        var id = await StartWarriorAsync();
        var ctx = _architecture.Context;
        var dungeon = ctx.GetModel<DungeonModel>()!;
        var rat = SetUpAdjacentRat(id);
        var random = ctx.GetModel<RandomModel>()!;
        var before = random.CaptureStack(id);
        await ctx.GetSystem<DungeonGameplaySystem>()!.SubmitHeroIntentAsync(
            RunRequestContext.Create(id, RequestId.NewId()), HeroIntent.Step(1, 0), presentAttack: cue =>
            {
                dungeon.CurrentFloor.Mobs.Remove(rat.ActorId);
                ctx.GetModel<ActorModel>()!.RemoveActor(id, rat.ActorId);
                cue.TryComplete(id, cue.ActionId);
            });
        Assert.Equal(8, rat.Hp);
        Assert.Equal(before, random.CaptureStack(id));
        Assert.Equal(0, dungeon.TurnCount);
        Assert.Equal(SimulationPhase.AwaitingInput, ctx.GetModel<SimulationModel>()!.Phase);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(256)]
    public async Task SlowAttack_PoisonRemovesRatBeforeItsFractionalTurn(int budget)
    {
        var id = await StartWarriorAsync();
        var ctx = _architecture.Context;
        var dungeon = ctx.GetModel<DungeonModel>()!;
        var rat = SetUpAdjacentRat(id);
        var actors = ctx.GetModel<ActorModel>()!;
        actors.UpdateTime(id, rat.ActorId, 1.5f);
        rat.Hp = 1;
        rat.DefenseSkill = CombatRules.InfiniteSkill;
        BuffRules.ApplyPoison(rat.Buffs, 1);
        BuffRules.ApplyDurationBuff(dungeon.Hero!.Buffs, BuffKind.Chill, 10);
        DungeonViewSnapshot? latest = null;
        ctx.RegisterEvent<DungeonStateUpdatedEvent>(e => latest = e.Snapshot);
        await ctx.GetSystem<DungeonGameplaySystem>()!.SubmitHeroIntentAsync(
            RunRequestContext.Create(id, RequestId.NewId()), HeroIntent.Step(1, 0), pumpBudget: budget);
        Assert.Equal(2f, ctx.GetModel<SimulationModel>()!.Now);
        Assert.Equal(2f, dungeon.Hero.Hunger.Level);
        Assert.False(actors.TryGetEntry(rat.ActorId, out _));
        Assert.Equal(1, dungeon.Hero.Exp);
        Assert.Equal(new[] { DungeonFeedbackKind.HeroAttackMiss, DungeonFeedbackKind.BuffDamage,
            DungeonFeedbackKind.MobDied, DungeonFeedbackKind.ExperienceGained }, latest!.Feedback.Select(e => e.Kind));
        Assert.Equal(BuffKind.Poison, latest.Feedback[1].EffectBuff);
        Assert.Null(latest.Feedback[1].HeroDamage);
        Assert.Equal(new DungeonFeedbackEvent(DungeonFeedbackKind.ExperienceGained, rat.Cell, dungeon.Hero.Cell, 1),
            latest.Feedback[3]);
    }

    [Theory]
    [InlineData(false, false, 256)]
    [InlineData(true, false, 1)]
    [InlineData(true, true, 256)]
    public async Task AttackCompletion_OneHitAndCostAcrossPresentationModes(bool visible, bool cancel, int budget)
    {
        var id = await StartWarriorAsync();
        var ctx = _architecture.Context;
        var dungeon = ctx.GetModel<DungeonModel>()!;
        var rat = SetUpAdjacentRat(id);
        // 单独核对英雄的攻击回调和随机数消耗，让反击排在下一次输入之后。
        ctx.GetModel<ActorModel>()!.UpdateTime(id, rat.ActorId, 1f);
        var hero = dungeon.Hero!;
        rat.Hp = rat.MaxHp = 40;
        var sim = ctx.GetModel<SimulationModel>()!;
        var random = ctx.GetModel<RandomModel>()!;
        var initial = random.CaptureStack(id);
        var reference = new JavaRandomStream(0);
        reference.Restore(Assert.Single(initial.Frames));
        reference.NextFloat(10);
        reference.NextFloat(0);
        reference.NormalIntRange(0, 0);
        var dr = reference.NormalIntRange(0, 1);
        reference.NextFloat();
        var damage = reference.NormalIntRange(1, 10) - dr;
        using var lifetime = new CancellationTokenSource();
        var ready = new TaskCompletionSource<DungeonGameplaySystem.AttackCue>(TaskCreationOptions.RunContinuationsAsynchronously);
        DungeonViewSnapshot? latest = null;
        ctx.RegisterEvent<DungeonStateUpdatedEvent>(e => latest = e.Snapshot);
        var task = ctx.GetSystem<DungeonGameplaySystem>()!.SubmitHeroIntentAsync(
            RunRequestContext.Create(id, RequestId.NewId()), HeroIntent.Step(1, 0), lifetime.Token, budget,
            visible ? ready.SetResult : null);
        if (visible)
        {
            var cue = await ready.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(hero.ActorId, cue.Attacker);
            Assert.Equal(rat.ActorId, cue.Target);
            Assert.Equal(SimulationPhase.AwaitingPresentation, sim.Phase);
            Assert.False(cue.TryComplete(RunId.NewId(), cue.ActionId));
            Assert.False(cue.TryComplete(id, ActionId.Create(cue.ActionId.Value + 1)));
            Assert.Equal(40, rat.Hp);
            Assert.Equal(0, dungeon.TurnCount);
            Assert.Equal(initial, random.CaptureStack(id));
            if (cancel) lifetime.Cancel();
            else Assert.True(cue.TryComplete(id, cue.ActionId));
            Assert.False(cue.TryComplete(id, cue.ActionId));
        }
        await task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(40 - damage, rat.Hp);
        Assert.Equal(reference.Capture(), Assert.Single(random.CaptureStack(id).Frames));
        Assert.Equal(1, dungeon.TurnCount);
        Assert.Equal(1f, sim.Now);
        Assert.Null(sim.PendingActionId);
        Assert.Equal(SimulationPhase.AwaitingInput, sim.Phase);
        Assert.Single(latest!.Feedback, e => e.Kind == DungeonFeedbackKind.HeroSurpriseHit);
    }

    [Fact]
    public async Task LateHeroAttackCompletionCannotReleasePendingCounterattack()
    {
        var id = await StartWarriorAsync();
        var ctx = _architecture.Context;
        var dungeon = ctx.GetModel<DungeonModel>()!;
        var hero = dungeon.Hero!;
        var rat = SetUpAdjacentRat(id);
        rat.Hp = rat.MaxHp = 40;
        rat.AttackSkill = CombatRules.InfiniteSkill;
        rat.DamageMin = rat.DamageMax = 6;
        var initialHp = hero.Hp;
        var sim = ctx.GetModel<SimulationModel>()!;
        var strike = new TaskCompletionSource<DungeonGameplaySystem.AttackCue>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var counter = new TaskCompletionSource<DungeonGameplaySystem.AttackCue>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var updates = new List<DungeonStateUpdatedEvent>();
        ctx.RegisterEvent<DungeonStateUpdatedEvent>(updates.Add);
        var action = ctx.GetSystem<DungeonGameplaySystem>()!.SubmitHeroIntentAsync(
            RunRequestContext.Create(id, RequestId.NewId()), HeroIntent.Step(1, 0), pumpBudget: 1,
            presentAttack: cue => (cue.Attacker == hero.ActorId ? strike : counter).SetResult(cue));

        var first = await strike.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.True(first.TryComplete(id, first.ActionId));
        var second = await counter.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(rat.ActorId, second.Attacker);
        Assert.NotEqual(first.ActionId, second.ActionId);
        var ratHpAfterHit = rat.Hp;
        Assert.True(ratHpAfterHit < rat.MaxHp);

        // 第一段动画重复通知，或按旧动作号误投到正在等待的反击。
        Assert.False(first.TryComplete(id, first.ActionId));
        Assert.False(second.TryComplete(id, first.ActionId));
        Assert.False(action.IsCompleted);
        Assert.Equal(second.ActionId, sim.PendingActionId);
        Assert.Equal(SimulationPhase.AwaitingPresentation, sim.Phase);
        Assert.Equal(initialHp, hero.Hp);
        Assert.Empty(updates);

        Assert.True(second.TryComplete(id, second.ActionId));
        await action.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(ratHpAfterHit, rat.Hp);
        var feedback = Assert.Single(updates).Snapshot.Feedback;
        Assert.Equal(rat.MaxHp - rat.Hp, Assert.Single(feedback, e => e.Kind == DungeonFeedbackKind.HeroSurpriseHit).Amount);
        Assert.True(hero.Hp < initialHp);
        Assert.Equal(initialHp - hero.Hp, Assert.Single(feedback, e => e.Kind == DungeonFeedbackKind.MobAttackHit).Amount);
        Assert.Equal(1, dungeon.TurnCount);
        Assert.Equal(1f, sim.Now);
        Assert.Null(sim.PendingActionId);
        Assert.Equal(SimulationPhase.AwaitingInput, sim.Phase);
    }

    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, false, true)]
    [InlineData(true, false, false)]
    [InlineData(true, true, true)]
    public async Task InvisibleRatAttackingVisibleHeroRespectsPresentationAndEvasion(
        bool invisible, bool infiniteEvasion, bool present)
    {
        var id = await StartWarriorAsync();
        var ctx = _architecture.Context;
        var hero = ctx.GetModel<DungeonModel>()!.Hero!;
        var rat = SetUpAdjacentRat(id);
        rat.AiState = MobAiState.Hunting;
        rat.SawHeroLastTurn = true;
        if (invisible) BuffRules.ApplyDurationBuff(rat.Buffs, BuffKind.Invisibility, 3);
        if (infiniteEvasion) hero.DefenseSkill = CombatRules.InfiniteSkill;
        var actors = ctx.GetModel<ActorModel>()!;
        actors.UpdateTime(id, rat.ActorId, .5f);
        var sim = ctx.GetModel<SimulationModel>()!;
        var random = ctx.GetModel<RandomModel>()!;
        random.ResetForNewRun(id, 11L); // 同一组掷骰，未隐身时落空。
        var before = random.CaptureStack(id);
        var updates = new List<DungeonStateUpdatedEvent>();
        ctx.RegisterEvent<DungeonStateUpdatedEvent>(updates.Add);
        int calls = 0;
        void Present(DungeonGameplaySystem.AttackCue cue)
        {
            calls++;
            Assert.Equal((rat.ActorId, hero.ActorId), (cue.Attacker, cue.Target));
            Assert.Equal(SimulationPhase.AwaitingPresentation, sim.Phase);
            Assert.Equal(before, random.CaptureStack(id));
            Assert.True(cue.TryComplete(id, cue.ActionId));
        }

        await ctx.GetSystem<DungeonGameplaySystem>()!.SubmitHeroIntentAsync(
            RunRequestContext.Create(id, RequestId.NewId()), HeroIntent.Wait(), presentAttack: present ? Present : null);
        var attack = Assert.Single(Assert.Single(updates).Snapshot.Feedback,
            e => e.Kind is DungeonFeedbackKind.MobAttackHit or DungeonFeedbackKind.MobAttackMiss);
        Assert.Equal(invisible && !infiniteEvasion ? DungeonFeedbackKind.MobAttackHit : DungeonFeedbackKind.MobAttackMiss, attack.Kind);
        Assert.Equal(present ? 1 : 0, calls);
        Assert.False(BuffRules.HasBuff(rat.Buffs, BuffKind.Invisibility));
        Assert.True(actors.TryGetEntry(rat.ActorId, out var scheduled));
        Assert.Equal(1.5f, scheduled.Time);
        Assert.Equal(1f, sim.Now);
        Assert.Null(sim.PendingActionId);
    }

    [Theory]
    [InlineData("removed", 1)]
    [InlineData("removed", 256)]
    [InlineData("unscheduled", 256)]
    [InlineData("inactive", 1)]
    [InlineData("replaced", 256)]
    [InlineData("registered-again", 1)]
    public async Task RetiredAttackerCannotHitOrRescheduleItsReplacement(string change, int budget)
    {
        var id = await StartWarriorAsync();
        var ctx = _architecture.Context;
        var dungeon = ctx.GetModel<DungeonModel>()!;
        var hero = dungeon.Hero!;
        var hp = hero.Hp;
        var rat = SetUpAdjacentRat(id);
        rat.AiState = MobAiState.Hunting;
        rat.AttackSkill = CombatRules.InfiniteSkill;
        rat.DamageMin = rat.DamageMax = 6;
        var actors = ctx.GetModel<ActorModel>()!;
        var entry = actors.UpdateTime(id, rat.ActorId, .5f);
        var sim = ctx.GetModel<SimulationModel>()!;
        var random = ctx.GetModel<RandomModel>()!;
        var before = random.CaptureStack(id);
        var updates = new List<DungeonStateUpdatedEvent>();
        ctx.RegisterEvent<DungeonStateUpdatedEvent>(updates.Add);

        int calls = 0;
        await ctx.GetSystem<DungeonGameplaySystem>()!.SubmitHeroIntentAsync(
            RunRequestContext.Create(id, RequestId.NewId()), HeroIntent.Wait(), pumpBudget: budget, presentAttack: cue =>
            {
                calls++;
                Assert.Equal(rat.ActorId, cue.Attacker);
                Assert.Equal(SimulationPhase.AwaitingPresentation, sim.Phase);
                switch (change)
                {
                    case "removed":
                    case "unscheduled":
                        if (change == "removed") dungeon.CurrentFloor.Mobs.Remove(rat.ActorId);
                        Assert.True(actors.RemoveActor(id, rat.ActorId));
                        break;
                    case "inactive":
                        entry = actors.SetActive(id, rat.ActorId, false);
                        break;
                    case "replaced":
                        dungeon.CurrentFloor.Mobs[rat.ActorId] = MobState.Create(rat.ActorId, MobKind.Rat, rat.Cell);
                        entry = actors.UpdateTime(id, rat.ActorId, 4f);
                        break;
                    case "registered-again":
                        actors.RemoveActor(id, rat.ActorId);
                        entry = actors.RegisterActor(id, rat.ActorId, 4f, 0, entry.Priority, dungeon.AllocateRegistrationOrder(id));
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(change));
                }
                Assert.True(cue.TryComplete(id, cue.ActionId));
            });

        Assert.Equal(1, calls);
        Assert.Equal(hp, hero.Hp);
        Assert.Equal(before, random.CaptureStack(id));
        Assert.DoesNotContain(Assert.Single(updates).Snapshot.Feedback,
            e => e.Kind is DungeonFeedbackKind.MobAttackHit or DungeonFeedbackKind.MobAttackMiss);
        var scheduled = actors.TryGetEntry(rat.ActorId, out var after);
        Assert.Equal(change is not ("removed" or "unscheduled"), scheduled);
        if (scheduled) Assert.Equal(entry, after);
        Assert.Equal(1, dungeon.TurnCount);
        Assert.Equal(1f, sim.Now);
        Assert.Equal(SimulationPhase.AwaitingInput, sim.Phase);
        Assert.Null(sim.PendingActionId);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(256)]
    public async Task MobAttackAfterControlExpires_ResumesOnceAtSameClock(int budget)
    {
        var id = await StartWarriorAsync();
        var ctx = _architecture.Context;
        var dungeon = ctx.GetModel<DungeonModel>()!;
        var rat = SetUpAdjacentRat(id);
        var hero = dungeon.Hero!;
        var sim = ctx.GetModel<SimulationModel>()!;
        rat.AiState = MobAiState.Hunting;
        rat.AttackSkill = CombatRules.InfiniteSkill;
        rat.DamageMin = rat.DamageMax = 6;
        BuffRules.ApplyDurationBuff(rat.Buffs, BuffKind.Paralysis, 1);
        BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Bless, 1);
        var cues = new List<DungeonGameplaySystem.AttackCue>();
        Task Wait() => ctx.GetSystem<DungeonGameplaySystem>()!.SubmitHeroIntentAsync(
            RunRequestContext.Create(id, RequestId.NewId()), HeroIntent.Wait(), pumpBudget: budget,
            presentAttack: cue =>
            {
                cues.Add(cue);
                cue.TryComplete(id, cue.ActionId);
            });
        await Wait();
        Assert.Empty(cues);
        Assert.Empty(hero.Buffs);
        Assert.Empty(rat.Buffs);
        await Wait();
        var cue = Assert.Single(cues);
        Assert.Equal(rat.ActorId, cue.Attacker);
        Assert.False(cue.TryComplete(id, cue.ActionId));
        Assert.InRange(hero.Hp, 14, 16);
        Assert.Equal(2f, sim.Now);
        Assert.True(ctx.GetModel<ActorModel>()!.TryGetEntry(rat.ActorId, out var scheduled));
        Assert.Equal(2f, scheduled.Time);
    }

    [Fact]
    public async Task FatalTick_StopsBeforeMobDeathAndFurtherInput()
    {
        var id = await StartWarriorAsync();
        var ctx = _architecture.Context;
        var dungeon = ctx.GetModel<DungeonModel>()!;
        var rat = SetUpAdjacentRat(id);
        var hero = dungeon.Hero!;
        hero.Warrior = new() { Cooldown = 10 }; // Isolate lethal damage and buff order.
        hero.Hp = rat.Hp = 1;
        BuffRules.ApplyPoison(hero.Buffs, 2);
        BuffRules.ApplyPoison(rat.Buffs, 2);
        var updates = new List<DungeonStateUpdatedEvent>();
        ctx.RegisterEvent<DungeonStateUpdatedEvent>(updates.Add);
        for (var i = 0; i < 2; i++)
            await ctx.GetSystem<DungeonGameplaySystem>()!.SubmitHeroIntentAsync(
                RunRequestContext.Create(id, RequestId.NewId()), HeroIntent.Rest());
        Assert.Single(Assert.Single(updates).Snapshot.Feedback, e => e.Kind == DungeonFeedbackKind.HeroDied);
        Assert.Equal(1, rat.Hp);
        Assert.Equal(1, dungeon.TurnCount);
        Assert.Equal(SimulationPhase.Stopped, ctx.GetModel<SimulationModel>()!.Phase);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(256)]
    public async Task RestUntilFull_AdvancesEachTickAndPublishesOnce(int budget)
    {
        var id = await StartWarriorAsync();
        var ctx = _architecture.Context;
        var dungeon = ctx.GetModel<DungeonModel>()!;
        var hero = dungeon.Hero!;
        var rat = SetUpAdjacentRat(id);
        ctx.GetModel<ActorModel>()!.RemoveActor(id, rat.ActorId);
        dungeon.CurrentFloor.Mobs.Clear();
        var random = ctx.GetModel<RandomModel>()!;
        var before = random.CaptureStack(id);
        var start = hero.Cell;
        hero.Hp -= 2;
        var updates = 0;
        ctx.RegisterEvent<DungeonStateUpdatedEvent>(_ => updates++);
        await ctx.GetSystem<DungeonGameplaySystem>()!.SubmitHeroIntentAsync(
            RunRequestContext.Create(id, RequestId.NewId()), HeroIntent.Rest(), pumpBudget: budget);
        Assert.Equal(20f, ctx.GetModel<SimulationModel>()!.Now);
        Assert.Equal(20, dungeon.TurnCount);
        Assert.Equal(20f, hero.Hunger.Level);
        Assert.Equal(hero.MaxHp, hero.Hp);
        Assert.Equal(start, hero.Cell);
        Assert.Equal(before, random.CaptureStack(id));
        Assert.Equal(1, updates);
    }

    [Fact]
    public async Task TargetedAttack_RejectsStaleInvisibleAndCharmedWithoutCost()
    {
        var id = await StartWarriorAsync();
        var ctx = _architecture.Context;
        var dungeon = ctx.GetModel<DungeonModel>()!;
        var hero = dungeon.Hero!;
        var rat = SetUpAdjacentRat(id);
        var system = ctx.GetSystem<DungeonGameplaySystem>()!;
        var random = ctx.GetModel<RandomModel>()!;
        var before = random.CaptureStack(id);
        var start = hero.Cell;
        var intent = HeroIntent.Attack(rat.ActorId, rat.Cell);
        var results = new List<RunRequestResultEvent>();
        ctx.RegisterEvent<RunRequestResultEvent>(results.Add);
        Task Submit(HeroIntent action) =>
            system.SubmitHeroIntentAsync(RunRequestContext.Create(id, RequestId.NewId()), action);
        rat.Hp = 0;
        await Submit(intent);
        rat.Hp = 8;
        await Submit(intent with { TargetCell = start });
        BuffRules.ApplyDurationBuff(rat.Buffs, BuffKind.Invisibility, 2);
        await Submit(HeroIntent.Step(1, 0));
        rat.Buffs.Clear();
        BuffRules.AppendDuration(hero.Buffs, BuffKind.Charm, 1, rat.ActorId.Value);
        await Submit(HeroIntent.Step(1, 0));
        Assert.Equal(4, results.Count);
        Assert.All(results, r => Assert.Equal(RunRequestStatus.Rejected, r.Status));
        Assert.Equal(0, dungeon.TurnCount);
        Assert.Equal(before, random.CaptureStack(id));
        Assert.Equal(start, hero.Cell);
        await Submit(HeroIntent.Rest());
        Assert.Equal(1, dungeon.TurnCount);
        Assert.Empty(hero.Buffs);
        await Submit(intent);
        Assert.Equal(2, dungeon.TurnCount);
        Assert.Equal(start, hero.Cell);
    }

    [Theory]
    [InlineData(1, 9, 2, 0, 25)]
    [InlineData(30, 154, 30, 0, 20)]
    public async Task LethalAttack_GrantsExperienceAndRemovesActorOnce(
        int level, int exp, int expectedLevel, int expectedExp, int expectedHp)
    {
        var id = await StartWarriorAsync();
        var ctx = _architecture.Context;
        var dungeon = ctx.GetModel<DungeonModel>()!;
        var hero = dungeon.Hero!;
        var rat = SetUpAdjacentRat(id);
        hero.Level = level;
        hero.Exp = exp;
        rat.Hp = 1;
        rat.DrMax = 0;
        rat.MaxExpLevel = 30;
        DungeonViewSnapshot? latest = null;
        ctx.RegisterEvent<DungeonStateUpdatedEvent>(e => latest = e.Snapshot);
        await ctx.GetSystem<DungeonGameplaySystem>()!.SubmitHeroIntentAsync(
            RunRequestContext.Create(id, RequestId.NewId()), HeroIntent.Step(1, 0));
        Assert.False(ctx.GetModel<ActorModel>()!.TryGetEntry(rat.ActorId, out _));
        Assert.Single(latest!.Feedback, e => e.Kind == DungeonFeedbackKind.MobDied);
        Assert.Equal(expectedLevel, hero.Level);
        Assert.Equal(expectedExp, hero.Exp);
        Assert.Equal(expectedHp, hero.Hp);
        Assert.Equal(level == 30, BuffRules.HasBuff(hero.Buffs, BuffKind.Bless));
        Assert.Equal(level == 30 ? 10 : 11, hero.AttackSkill);
        Assert.Equal(level == 30 ? 5 : 6, hero.DefenseSkill);
    }

    [Fact]
    public void DurationBuffs_SeparateAppendAffectProlongAndDetach()
    {
        var buffs = new List<ActorBuffState>();
        var first = BuffRules.AppendDuration(buffs, BuffKind.Bless, 2);
        var second = BuffRules.AppendDuration(buffs, BuffKind.Bless, 1);
        Assert.NotSame(first, second);
        Assert.Same(first, BuffRules.AffectDuration(buffs, BuffKind.Bless, 3));
        BuffRules.ApplyDurationBuff(buffs, BuffKind.Bless, 4);
        Assert.Equal(5, first!.Remaining);
        BuffRules.ApplyDurationBuff(buffs, BuffKind.Bless, 6);
        Assert.Equal(6, first.Remaining);
        Assert.True(BuffRules.TickBuffOneTurn(second!, 1, false, new JavaRandomStream(0)).Expired);
        Assert.True(buffs.Remove(second!));
        Assert.Same(first, Assert.Single(buffs));
        BuffRules.ApplyDurationBuff(buffs, BuffKind.BlobImmunity, 2);
        Assert.Null(BuffRules.AppendDuration(buffs, BuffKind.Frost, 5));
        Assert.Null(BuffRules.AffectDuration(buffs, BuffKind.Frost, 5));
        Assert.False(BuffRules.RemoveBuff(buffs, BuffKind.Frost));
    }

    [Fact]
    public void Combat_OrdersRollsAndShortCircuitsInfiniteSkills()
    {
        var rng = new JavaRandomStream(42);
        var reference = new JavaRandomStream(42);
        Assert.False(CombatRules.Hits(rng, 1000000, 1000000));
        Assert.True(CombatRules.Hits(rng, 1000000, 5));
        Assert.Equal(reference.Capture(), rng.Capture());
        Assert.True(CombatRules.Hits(rng, 0, 0));
        reference.NextFloat();
        reference.NextFloat();
        Assert.Equal(reference.Capture(), rng.Capture());
        for (var i = 0; i < 30; i++)
        {
            var surprise = i % 2 == 0;
            var hit = reference.NextFloat(10) >= reference.NextFloat(surprise ? 0 : 2);
            var damage = 0;
            if (hit)
            {
                reference.NormalIntRange(0, 0);
                var dr = reference.NormalIntRange(0, 1);
                reference.NextFloat();
                damage = reference.NormalIntRange(1, 10) - dr;
            }
            var result = CombatRules.RollAttack(rng,
                new AttackRoll(10, 1, 10, Hero: true, Surprise: surprise), new DefenseRoll(2, 1));
            Assert.Equal(new CombatAttackOutcome(hit, surprise, damage), result);
            Assert.Equal(reference.Capture(), rng.Capture());
        }
    }

    [Theory]
    [InlineData(-1, 0, 0)]
    [InlineData(0, 0, 1)]
    [InlineData(7, 5, 1)]
    public void Combat_DefenseProcPrecedesArmorAndVulnerability(int defended, int expected, int calls)
    {
        var count = 0;
        var damage = CombatRules.ResolveDamage(10, 3, raw =>
        {
            Assert.Equal(10, raw);
            return defended;
        }, value => { count++; return value; }, vulnerable: true);
        Assert.Equal(expected, damage);
        Assert.Equal(calls, count);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(256)]
    public async Task Turn04_WaitAndParalysisReachNextInputWithoutExtraCommands(int budget)
    {
        var id = await StartWarriorAsync();
        var ctx = _architecture.Context;
        var system = ctx.GetSystem<DungeonGameplaySystem>()!;
        var dungeon = ctx.GetModel<DungeonModel>()!;
        var hero = dungeon.Hero!;
        var sim = ctx.GetModel<SimulationModel>()!;
        await system.SubmitHeroIntentAsync(RunRequestContext.Create(id, RequestId.NewId()), HeroIntent.Wait(), pumpBudget: budget);
        Assert.Equal(1f, sim.Now);
        BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Paralysis, 3f);
        await system.SubmitHeroIntentAsync(RunRequestContext.Create(id, RequestId.NewId()), HeroIntent.Search(), pumpBudget: budget);
        Assert.Equal(4f, sim.Now);
        Assert.Equal(4, dungeon.TurnCount);
        Assert.Equal(5f, hero.NextBuffTickTime);
        Assert.False(BuffRules.HasBuff(hero.Buffs, BuffKind.Paralysis));
        Assert.Equal(SimulationPhase.AwaitingInput, sim.Phase);
    }

    [Fact]
    public async Task ProjectionSubscriberCannotOvertakeItsOwnNotification()
    {
        var id = await StartWarriorAsync();
        var ctx = _architecture.Context;
        var system = ctx.GetSystem<DungeonGameplaySystem>()!;
        var read = RequestId.NewId();
        Task? followUp = null;
        var events = new List<string>();
        ctx.RegisterEvent<DungeonStateUpdatedEvent>(_ =>
        {
            events.Add("begin");
            followUp = system.RequestDungeonSnapshotAsync(read);
            events.Add("end");
        });
        ctx.RegisterEvent<DungeonSnapshotReadyEvent>(e =>
        {
            if (e.RequestId == read) events.Add("read");
        });
        await system.SubmitHeroIntentAsync(RunRequestContext.Create(id, RequestId.NewId()), HeroIntent.Wait());
        Assert.NotNull(followUp);
        await followUp.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(["begin", "end", "read"], events);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CancelledSnapshotKeepsItsPlaceBetweenWaitProjectionAndSearch(bool cancelBeforeRequest)
    {
        var id = await StartWarriorAsync();
        var ctx = _architecture.Context;
        var run = ctx.GetModel<RunModel>()!;
        var revision = run.StateRevision;
        var wait = RequestId.NewId();
        var read = RequestId.NewId();
        var search = RequestId.NewId();
        using var cancellation = new CancellationTokenSource();
        var results = new ConcurrentQueue<RunRequestResultEvent>();
        var trace = new ConcurrentQueue<(RequestId, string)>();
        Task? query = null;
        Task? followUp = null;
        ctx.RegisterEvent<RunRequestResultEvent>(e =>
        {
            results.Enqueue(e);
            trace.Enqueue((e.RequestId, e.Status.ToString()));
        });
        ctx.RegisterEvent<DungeonStateUpdatedEvent>(e => trace.Enqueue((e.RequestId, "projection")));
        ctx.RegisterEvent<RunSnapshotReadyEvent>(e => trace.Enqueue((e.RequestId, "snapshot")));
        ctx.RegisterEvent<RunStateChangedEvent>(e =>
        {
            if (e.RequestId != wait) return;
            if (cancelBeforeRequest) cancellation.Cancel();
            query = ctx.SendCommandAsync(new RequestRunSnapshotCommand(read, cancellation.Token));
            followUp = ctx.SendCommandAsync(new SubmitHeroIntentCommand(
                RunRequestContext.Create(id, search), HeroIntent.Search()));
            if (!cancelBeforeRequest) cancellation.Cancel();
        });

        await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(id, wait), HeroIntent.Wait()));
        Assert.NotNull(query);
        Assert.NotNull(followUp);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => query.WaitAsync(TimeSpan.FromSeconds(5)));
        await followUp.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal([(wait, "Accepted"), (wait, "projection"), (read, "Cancelled"),
            (search, "Accepted"), (search, "projection")], trace.ToArray());
        var cancelled = Assert.Single(results, e => e.RequestId == read);
        Assert.Equal(RunReasonCodes.RequestCancelled, cancelled.ReasonCode);
        Assert.Equal(id, cancelled.RunId);
        Assert.Equal(revision + 1, cancelled.StateRevision);
        Assert.False(cancelled.StateChanged);
        Assert.False(cancelled.TimeConsumed);
        Assert.Equal(revision + 2, run.StateRevision);
        Assert.Equal(2, ctx.GetModel<DungeonModel>()!.TurnCount);
    }

    [Fact]
    public async Task ConcurrentIntentsAndDelayedProjectionPublishInCommitOrder()
    {
        var id = await StartWarriorAsync();
        var ctx = _architecture.Context;
        var run = ctx.GetModel<RunModel>()!;
        var revision = run.StateRevision;
        var system = ctx.GetSystem<DungeonGameplaySystem>()!;
        var gate = ctx.GetSystem<RunSessionSystem>()!;
        var first = RequestId.NewId();
        var read = RequestId.NewId();
        var second = RequestId.NewId();
        var nested = RequestId.NewId();
        var trace = new List<(RequestId, long, int)>();
        var results = new List<RunRequestResultEvent>();
        ctx.RegisterEvent<RunRequestResultEvent>(results.Add);
        ctx.RegisterEvent<DungeonStateUpdatedEvent>(e => trace.Add((e.RequestId, e.StateRevision, e.Snapshot.TurnCount)));
        ctx.RegisterEvent<DungeonSnapshotReadyEvent>(e => trace.Add((e.RequestId, e.StateRevision, e.Snapshot!.TurnCount)));

        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var blocker = gate.ExecuteSerializedOperationAsync(RunRequestContext.Create(id, RequestId.NewId()), "hold", async _ =>
        {
            await system.RequestDungeonSnapshotAsync(nested);
            await release.Task;
            return RunOperationOutcome.Accepted(false);
        });
        var a = system.SubmitHeroIntentAsync(RunRequestContext.Create(id, first), HeroIntent.Wait(), pumpBudget: 1);
        var query = system.RequestDungeonSnapshotAsync(read);
        var b = system.SubmitHeroIntentAsync(RunRequestContext.Create(id, second), HeroIntent.Search());
        var leaked = query.IsCompleted || trace.Count != 0;
        release.SetResult();
        await Task.WhenAll(blocker, a, query, b).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.False(leaked);
        Assert.Equal(RunRequestStatus.Rejected, Assert.Single(results, e => e.RequestId == nested).Status);
        Assert.Equal([(first, revision + 1, 1), (read, revision + 1, 1), (second, revision + 2, 2)], trace);
        foreach (var (request, version, _) in trace)
        {
            var result = Assert.Single(results, e => e.RequestId == request);
            Assert.Equal(RunRequestStatus.Accepted, result.Status);
            Assert.Equal(version, result.StateRevision);
            Assert.Equal(request != read, result.StateChanged);
        }
        Assert.Equal(revision + 2, run.StateRevision);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SearchFaultAfterFirstWriteBlocksFurtherInput(bool floorWrite)
    {
        var id = await StartWarriorAsync();
        var ctx = _architecture.Context;
        var dungeon = ctx.GetModel<DungeonModel>()!;
        var hero = dungeon.Hero!;
        var floor = dungeon.CurrentFloor;
        var run = ctx.GetModel<RunModel>()!;
        var results = new List<RunRequestResultEvent>();
        var updates = new List<DungeonStateUpdatedEvent>();
        ctx.RegisterEvent<RunRequestResultEvent>(results.Add);
        ctx.RegisterEvent<DungeonStateUpdatedEvent>(updates.Add);
        // 搜索先清除过门标记，再逐格揭示暗门。用下一个非法读取隔断日志与版本推进。
        hero.JustMovedThroughDoor = !floorWrite;
        hero.Cell = floorWrite ? floor.Size.Width + 1 : -1;
        if (floorWrite)
        {
            var visible = new bool[floor.Size.Length];
            visible[0] = visible[1] = true;
            floor.Visibility.ApplyCurrentFov(visible);
            floor.SetTerrain(0, TerrainType.SecretDoor);
            floor.SetTerrain(1, TerrainType.SecretTrap);
            floor.Traps[1] = null!;
        }
        var request = RunRequestContext.Create(id, RequestId.NewId());
        var error = await Record.ExceptionAsync(async () =>
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(request, HeroIntent.Search())));
        if (floorWrite)
        {
            Assert.IsType<NullReferenceException>(error);
            Assert.Equal(TerrainType.Door, floor.Terrain[0]);
        }
        else
        {
            Assert.IsType<ArgumentOutOfRangeException>(error);
            Assert.False(hero.JustMovedThroughDoor);
        }
        Assert.Equal(RunLifecycle.Faulted, run.Lifecycle);
        Assert.Equal("execute_hero_intent", run.FaultStage);
        Assert.Equal(RunReasonCodes.PartialFailure, Assert.Single(results).ReasonCode);
        await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(id, RequestId.NewId()), HeroIntent.Wait()));
        Assert.Equal(RunReasonCodes.RunFaulted, results.Last().ReasonCode);
        Assert.Empty(updates);
    }

    [Fact]
    public async Task EnterDungeon_ActivatesRunAndComputesFovDeterministically()
    {
        var ctx = _architecture.Context;
        DungeonSnapshotReadyEvent? ready = null;
        ctx.RegisterEvent<DungeonSnapshotReadyEvent>(e => ready = e);

        await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 20260401L));
        var runModel = ctx.GetModel<RunModel>()!;
        var runId = runModel.CurrentRunId!.Value;
        Assert.Equal(RunLifecycle.Starting, runModel.Lifecycle);
        var random = ctx.GetModel<RandomModel>()!;
        var parent = random.CaptureStack(runId);

        await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(runId, RequestId.NewId()), "warrior"));

        Assert.Equal(parent, random.CaptureStack(runId));
        Assert.Equal(RunLifecycle.Active, runModel.Lifecycle);
        Assert.NotNull(ready);
        Assert.NotNull(ready!.Snapshot);
        Assert.Equal(1, ready.Snapshot!.Depth);
        Assert.Equal("战士", ready.Snapshot.Hero.NameZh);
        Assert.Equal(ready.Snapshot.EntranceCell, ready.Snapshot.Hero.Cell);
        Assert.True(ready.Snapshot.Visible[ready.Snapshot.Hero.Cell]);
        Assert.True(ready.Snapshot.Visited[ready.Snapshot.Hero.Cell]);
    }

    [Fact]
    public async Task Descend_ActorIdExhaustionDuringAssemblyLeavesLiveFloorAndScheduleIntact()
    {
        var ctx = _architecture.Context;
        await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 0));
        var run = ctx.GetModel<RunModel>()!;
        var id = run.CurrentRunId!.Value;
        await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(id, RequestId.NewId()), "warrior"));
        var dungeon = ctx.GetModel<DungeonModel>()!;
        var actors = ctx.GetModel<ActorModel>()!;
        var random = ctx.GetModel<RandomModel>()!;
        var original = dungeon.CurrentFloor;
        dungeon.Hero!.Cell = original.ExitCell;
        // 只剩一个合法 ID，第二个怪物装配时溢出。
        var sentinel = ActorId.Create(int.MaxValue - 2);
        actors.RegisterActor(id, sentinel, 0, 1, 0, dungeon.AllocateRegistrationOrder(id));
        actors.RemoveActor(id, sentinel);
        var schedule = actors.CaptureEntries();
        var parent = random.CaptureStack(id);
        var counters = (actors.NextActorIdValue, dungeon.NextItemId, dungeon.NextRegistrationOrder);
        await Assert.ThrowsAsync<OverflowException>(async () =>
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(
                RunRequestContext.Create(id, RequestId.NewId()), HeroIntent.Descend())));
        Assert.Equal(counters, (actors.NextActorIdValue, dungeon.NextItemId, dungeon.NextRegistrationOrder));
        Assert.Equal(schedule.ToArray(), actors.CaptureEntries().ToArray());
        Assert.Same(original, dungeon.CurrentFloor);
        Assert.Equal(original.ExitCell, dungeon.Hero.Cell);
        Assert.False(dungeon.TryGetFloor(2, out _));
        Assert.Equal(parent, random.CaptureStack(id));
        Assert.Equal(RunLifecycle.Active, run.Lifecycle);
    }

    [Fact]
    public async Task HeroExploration_PathfindingWalk_Wait_Search_DescendAndAscend_AndEndRunCleanup()
    {
        var ctx = _architecture.Context;
        DungeonViewSnapshot? latest = null;
        ctx.RegisterEvent<DungeonSnapshotReadyEvent>(e => latest = e.Snapshot);
        ctx.RegisterEvent<DungeonStateUpdatedEvent>(e => latest = e.Snapshot);

        await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 777777L));
        var runId = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
        await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(runId, RequestId.NewId()), "mage"));
        Assert.NotNull(latest);

        // 执行等待与搜索回合
        var initialTurn = latest!.TurnCount;
        await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Wait()));
        Assert.Equal(initialTurn + 1, latest.TurnCount);

        await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Search()));
        Assert.Equal(initialTurn + 2, latest.TurnCount);

        // 使用真实 GridPathfinder 沿一步步走到出口（若遇怪自动接战，血低喝治疗药水）
        var pathfinder = new GridPathfinder();
        var reachedExit = false;
        for (var step = 0; step < 160 && !latest.IsGameOver; step++)
        {
            if (latest.Hero.Cell == latest.ExitCell)
            {
                reachedExit = true;
                break;
            }

            if (latest.Hero.Hp <= 10 && latest.Hero.HealingPotions > 0)
            {
                await ctx.SendCommandAsync(new SubmitHeroIntentCommand(
                    RunRequestContext.Create(runId, RequestId.NewId()),
                    HeroIntent.Use(QuickItemKind.HealingPotion)));
                continue;
            }

            // 若周围有可见怪物，优先直接步进攻击；否则朝出口走 1 步。
            var adjacentMob = latest.VisibleMobs.FirstOrDefault(m =>
            {
                var hp = latest.Size.CellToPoint(latest.Hero.Cell);
                var mp = latest.Size.CellToPoint(m.Cell);
                return Math.Abs(hp.X - mp.X) <= 1 && Math.Abs(hp.Y - mp.Y) <= 1;
            });

            if (adjacentMob is not null)
            {
                await ctx.SendCommandAsync(new SubmitHeroIntentCommand(
                    RunRequestContext.Create(runId, RequestId.NewId()),
                    HeroIntent.MoveTo(adjacentMob.Cell)));
            }
            else
            {
                var flags = TerrainRules.BuildFlagMap(latest.Terrain.AsSpan());
                var passable = TerrainRules.BuildPassableMask(flags);
                var next = pathfinder.GetStep(latest.Size, latest.Hero.Cell, latest.ExitCell, passable);
                Assert.True(next.HasValue, "Exit must remain reachable.");
                await ctx.SendCommandAsync(new SubmitHeroIntentCommand(
                    RunRequestContext.Create(runId, RequestId.NewId()),
                    HeroIntent.MoveTo(next!.Value)));
            }
        }

        Assert.True(reachedExit, "Hero should reach floor 1 exit cleanly.");

        // 下楼到第 2 层，再上楼返回第 1 层（回到第 1 层出口格）
        await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Descend()));
        Assert.Equal(2, latest.Depth);
        Assert.Equal(latest.EntranceCell, latest.Hero.Cell);

        await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Ascend()));
        Assert.Equal(1, latest.Depth);
        Assert.Equal(latest.ExitCell, latest.Hero.Cell);

        // 结束单局必须同步清空 DungeonModel
        await ctx.SendCommandAsync(new EndRunCommand(RunRequestContext.Create(runId, RequestId.NewId()), "test_completed"));
        Assert.False(ctx.GetModel<DungeonModel>()!.HasActiveDungeon);
    }

    [Fact]
    public async Task SurpriseAttack_OnSleepingMob_AlwaysHits()
    {
        var ctx = _architecture.Context;
        DungeonViewSnapshot? latest = null;
        ctx.RegisterEvent<DungeonSnapshotReadyEvent>(e => latest = e.Snapshot);
        ctx.RegisterEvent<DungeonStateUpdatedEvent>(e => latest = e.Snapshot);

        await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 123456L));
        var runId = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
        await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(runId, RequestId.NewId()), "rogue"));

        // 将一只沉睡怪物置于英雄相邻格，验证偷袭必中反馈（HeroSurpriseHit）。
        var dungeonModel = ctx.GetModel<DungeonModel>()!;
        var floor = dungeonModel.CurrentFloor;
        var hero = dungeonModel.Hero!;
        var mob = floor.Mobs.Values.First(m => !m.IsPassiveNpc && !m.IsHiddenMimic && !m.Flying);
        var heroPt = floor.Size.CellToPoint(hero.Cell);
        var adjCell = floor.Size.PointToCell(heroPt.X + 1, heroPt.Y);
        floor.Terrain[adjCell] = TerrainType.Empty;
        mob.Cell = adjCell;
        mob.AiState = MobAiState.Sleeping;
        mob.DefenseSkill = 9999; // 极高闪避以证明突袭必中

        await ctx.SendCommandAsync(new SubmitHeroIntentCommand(
            RunRequestContext.Create(runId, RequestId.NewId()),
            HeroIntent.Step(1, 0)));

        Assert.NotNull(latest);
        Assert.Contains(latest!.Feedback, f => f.Kind == DungeonFeedbackKind.HeroSurpriseHit);
    }

    [Fact]
    public async Task RejectedHeroIntents_DoNotMutateModelsOrAdvanceRevision()
    {
        var ctx = _architecture.Context;
        var results = new List<MyShatteredPixelDungeon.scripts.cqrs.run.events.RunRequestResultEvent>();
        ctx.RegisterEvent<MyShatteredPixelDungeon.scripts.cqrs.run.events.RunRequestResultEvent>(e => results.Add(e));

        await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 998877L));
        var runModel = ctx.GetModel<RunModel>()!;
        var dungeonModel = ctx.GetModel<DungeonModel>()!;
        var runId = runModel.CurrentRunId!.Value;
        await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(runId, RequestId.NewId()), "warrior"));

        var revBefore = runModel.StateRevision;
        var turnBefore = dungeonModel.TurnCount;
        var dewBefore = dungeonModel.Hero!.DewCharges;
        var depthBefore = dungeonModel.CurrentDepth;

        var descReq = RequestId.NewId();
        await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, descReq), HeroIntent.Descend()));
        var descResult = Assert.Single(results, r => r.RequestId == descReq);
        Assert.Equal(RunRequestStatus.Rejected, descResult.Status);
        Assert.False(descResult.StateChanged);
        Assert.Equal(revBefore, runModel.StateRevision);
        Assert.Equal(turnBefore, dungeonModel.TurnCount);
        Assert.Equal(depthBefore, dungeonModel.CurrentDepth);

        var waterReq = RequestId.NewId();
        await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, waterReq), HeroIntent.Use(QuickItemKind.Waterskin)));
        var waterResult = Assert.Single(results, r => r.RequestId == waterReq);
        Assert.Equal(RunRequestStatus.Rejected, waterResult.Status);
        Assert.False(waterResult.StateChanged);
        Assert.Equal(revBefore, runModel.StateRevision);
        Assert.Equal(turnBefore, dungeonModel.TurnCount);
        Assert.Equal(dewBefore, dungeonModel.Hero.DewCharges);
    }
}
