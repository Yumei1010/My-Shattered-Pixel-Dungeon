using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.simulation.combat;
using MyShatteredPixelDungeon.scripts.model.simulation;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.command;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.events;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.cqrs.run.command;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.random;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.Tests.run;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.random;
using MyShatteredPixelDungeon.scripts.world.items;
using Xunit;

using MyShatteredPixelDungeon.scripts.cqrs.persistence.command;
using MyShatteredPixelDungeon.scripts.persistence;
using static MyShatteredPixelDungeon.scripts.model.dungeon.WarriorTalent;
#if DEBUG
using MyShatteredPixelDungeon.scripts.ui.dev.sewer_lab;
#endif

namespace MyShatteredPixelDungeon.Tests.dungeon;

public sealed class WarriorTests : IAsyncLifetime
{
    private readonly string _path = Directory.CreateTempSubdirectory("p203-").FullName;
    private RunTestArchitecture _arch = null!;
    private RunId _run;
    private DungeonModel Model => _arch.Context.GetModel<DungeonModel>()!;
    private HeroState Hero => Model.Hero!;
    private RunRequestContext Request() => RunRequestContext.Create(_run, RequestId.NewId());
    private async Task Send(HeroIntent intent) =>
        await _arch.Context.SendCommandAsync(new SubmitHeroIntentCommand(Request(), intent));

    private async Task Open(bool start = true, bool water = true, bool armor = true)
    {
        _arch = RunTestArchitecture.CreateWithProductionModule(new AtomicFileRunSaveStore(_path));
        await _arch.InitializeAsync();
        if (start) await _arch.Context.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 20260401L));
        else await _arch.Context.SendCommandAsync(new LoadSavedRunCommand(RequestId.NewId(), "warrior"));
        _run = _arch.Context.GetModel<RunModel>()!.CurrentRunId!.Value;
        if (start) await _arch.Context.SendCommandAsync(new EnterDungeonCommand(Request(), "warrior", new StarterOptions(water, armor)));
    }

    public Task InitializeAsync() => Open();
    public async Task DisposeAsync()
    {
        await _arch.DestroyAsync();
        Directory.Delete(_path, true);
    }

    private ItemInstance Add(string id, int quantity = 1)
    {
        var item = ItemInstance.Create(Model.AllocateItemId(_run), id, quantity, 0, true, false);
        Assert.True(Hero.Belongings.TryCollect(item));
        return item;
    }

    private async Task Grow(int level)
    {
        var potion = Add(ItemDefinitionId.PotionExperience, level - 1);
        while (Hero.Level < level)
        {
            var before = Hero.Level;
            await Send(HeroIntent.UseItem(potion.ItemId));
            Assert.Equal(before + 1, Hero.Level);
        }
    }

    [Fact]
    public async Task H1_BlockedClothArmorSkipsTheSeal()
    {
        await _arch.DestroyAsync();
        await Open(armor: false);
        Assert.Null(Hero.EquippedArmor);
        Assert.False(Hero.Warrior.SealSeen);
        Assert.Equal(0, Hero.ShieldLimit);
        Assert.Equal(0, Hero.Belongings.CountByDefinition(ItemDefinitionId.BrokenSeal));
    }

    [Fact]
    public async Task H1_StarterAndRestart()
    {
        var bag = Hero.Belongings;
        Assert.Equal((1, 0, 20, 20, 10, 10, 5), (Hero.Level, Hero.Exp, Hero.Hp, Hero.MaxHp, Hero.Strength, Hero.AttackSkill, Hero.DefenseSkill));
        Assert.Equal(ItemDefinitionId.WornShortsword, Hero.EquippedWeapon!.DefinitionId);
        Assert.True(Hero.EquippedArmor is { Identified: true, Seal.Level: 0 });
        Assert.Equal(1, Hero.Rations);
        Assert.Equal(0, Hero.HealingPotions);
        Assert.Equal(1, bag.CountByDefinition(ItemDefinitionId.VelvetPouch));
        var stones = bag.FindInBackpack(bag.QuickSlots.GetSlot(0).ItemId)!;
        Assert.Equal((ItemDefinitionId.ThrowingStone, 3, 5, false), (stones.DefinitionId, stones.Quantity, stones.Definition.BaseUses, stones.Definition.Sticky));
        Assert.Equal(QuickSlotBinding.Waterskin, bag.QuickSlots.GetSlot(1));
        Assert.All(new[] { ItemDefinitionId.ScrollIdentify, ItemDefinitionId.PotionHealing, ItemDefinitionId.ScrollRage },
            id => Assert.True(bag.IsTypeIdentified(id)));
        await Grow(2);
        await Send(HeroIntent.Train(IronWill, 0));
        await Send(HeroIntent.Detach(Hero.EquippedArmor!.ItemId));
        await _arch.DestroyAsync();
        await Open(water: false);
        Assert.Equal(QuickSlotBinding.Empty, Hero.Belongings.QuickSlots.GetSlot(1));
        Assert.Equal(new WarriorState { SealSeen = true, PouchGranted = true }, Hero.Warrior);
        Assert.Equal(5, Hero.ShieldLimit);
        Assert.True(Hero.MaxDewCharges > 0);
    }

    [Theory]
    [InlineData(1, 0, 0)]
    [InlineData(2, 1, 0)]
    [InlineData(3, 2, 0)]
    [InlineData(6, 5, 0)]
    [InlineData(7, 5, 1)]
    [InlineData(8, 5, 2)]
    [InlineData(12, 5, 6)]
    [InlineData(13, 5, 6)]
    [InlineData(15, 5, 6)]
    [InlineData(21, 5, 6)]
    public void T0_TierBudgets(int level, int first, int second)
    {
        Assert.Equal(first, Hero.Warrior.Available(level, 1));
        Assert.Equal(second, Hero.Warrior.Available(level, 2));
        Assert.Equal(0, Hero.Warrior.Available(level, 3));
        Assert.Equal(0, Hero.Warrior.Available(level, 4));
    }

    [Fact]
    public async Task P509_ShuffleConfirmsOneOrAllWithinOneTierAndRejectsStaleRequestsBeforeDrawing()
    {
        await Grow(8);
        await Send(HeroIntent.Train(IronWill, 0));
        await Send(HeroIntent.Train(IronWill, 1));
        int turn = Model.TurnCount;
        var events = new List<DungeonStateUpdatedEvent>();
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(events.Add);
        var once = HeroIntent.TrainRandom(1, 3, false);
        await Send(once);
        Assert.Single(events);
        Assert.Equal(2, Hero.Warrior.Available(8, 1));
        Assert.Equal(2, Hero.Warrior.Available(8, 2));
        var random = _arch.Context.GetModel<RandomModel>()!;
        var state = random.CaptureForSave(_run);
        await Send(once);
        await Send(HeroIntent.TrainRandom(3, 1, true));
        await Send(HeroIntent.TrainRandom(1, 2, true) with { Quantity = 3 });
        await Send(HeroIntent.TrainRandom(2, 2, true) with { Quantity = 0 });
        Assert.Equal(state, random.CaptureForSave(_run));
        Assert.Single(events);
        await Send(HeroIntent.TrainRandom(1, 2, true));
        await Send(HeroIntent.TrainRandom(1, 0, false));
        Assert.Equal(2, events.Count);
        Assert.Equal(0, Hero.Warrior.Available(8, 1));
        Assert.Equal(2, Hero.Warrior.Rank(IronWill));
        Assert.Equal(2, Hero.Warrior.Available(8, 2));
        await Send(HeroIntent.TrainRandom(2, 2, true));
        Assert.Equal(3, events.Count);
        Assert.Equal(0, Hero.Warrior.Available(8, 2));
        Assert.True(Hero.Warrior.Valid(8));
        Assert.Equal(turn, Model.TurnCount);
        var trained = Hero.Warrior;
        await _arch.Context.SendCommandAsync(new SaveActiveRunCommand(Request(), "warrior"));
        await _arch.DestroyAsync();
        await Open(start: false);
        Assert.Equal(trained, Hero.Warrior);
        Assert.Equal(turn, Model.TurnCount);
    }

    [Fact]
    public async Task T0_StaleAndExhaustedConfirmationsDoNotPublish()
    {
        var events = new List<DungeonStateUpdatedEvent>();
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(events.Add);
        await Send(HeroIntent.Train(IronWill, 0));
        Assert.Empty(events);
        await Grow(3);
        events.Clear();
        await Send(HeroIntent.Train(IronWill, 0));
        await Send(HeroIntent.Train(IronWill, 0));
        Assert.Equal(6, Assert.Single(events).Snapshot.Hero.ShieldLimit);
        await Send(HeroIntent.Train(IronWill, 1));
        await Send(HeroIntent.Train(IronWill, 2));
        await Send(HeroIntent.Train(HeartyMeal, 0));
        await Send(HeroIntent.Train((WarriorTalent)99, 0));
        Assert.Equal(2, events.Count);
        Assert.Equal(7, Hero.ShieldLimit);
        Assert.Equal(0, Hero.Warrior.Shield);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task T1_EatingAndImmunity(int rank)
    {
        await Grow(rank + 1);
        for (int n = 0; n < rank; n++) await Send(HeroIntent.Train(HeartyMeal, n));
        Hero.Hp = 6;
        await Send(HeroIntent.Use(QuickItemKind.Ration));
        Assert.Equal(rank == 1 ? 10 : 12, Hero.Hp);
        Assert.Equal(0, Hero.Rations);
        Hero.Hp = 9;
        Hero.MaxHp = 25;
        Hero.Warrior = Hero.Warrior with { Ranks = Hero.Warrior.Ranks.Add(IronStomach, rank) };
        Assert.Equal(1, WarriorRules.Eat(Hero));
        Assert.Equal(9, Hero.Hp);
        Hero.Hp = 25;
        Assert.Equal(rank == 1 ? 3 : 0, WarriorRules.Absorb(Hero, 10));
        WarriorRules.Tick(Hero, false, true);
        Assert.Equal(10, WarriorRules.Absorb(Hero, 10));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task T_Intuition(int rank)
    {
        await Grow(3);
        var armor = Hero.EquippedArmor!;
        armor.Identified = false;
        for (int n = 0; n < rank; n++) await Send(HeroIntent.Train(VeteransIntuition, n));
        Assert.Equal(rank == 2, armor.Identified);
        var weapon = Hero.EquippedWeapon!;
        weapon.Identified = false;
        WarriorRules.Identify(Hero, weapon, true);
        Assert.Equal(20 - (rank == 1 ? 1.75f : 2.5f), weapon.UsesLeftToId);
        for (int n = 0; n < 20; n++) WarriorRules.Identify(Hero, weapon, true);
        Assert.Equal(10, weapon.UsesLeftToId);
        WarriorRules.GainExperience(weapon, 0.5f);
        for (int n = 0; n < 10; n++) WarriorRules.Identify(Hero, weapon, true);
        Assert.True(weapon.Identified);
        var other = Add(ItemDefinitionId.ArmorLeather);
        other.Identified = false;
        WarriorRules.Identify(Hero, other, true, false);
        Assert.False(other.Identified);
        await Send(HeroIntent.Equip(other.ItemId));
        Assert.Equal(rank == 2, other.Identified);
        WarriorRules.Identify(Hero, other, true);
        Assert.Equal(rank == 2 ? 0 : 8, other.UsesLeftToId);
    }

    [Theory]
    [InlineData(1, 3, 7)]
    [InlineData(2, 6, 9)]
    public async Task T_BarrierBreakAndMomentum(int rank, int expected, int hit)
    {
        await Grow(6 + rank);
        for (int n = 0; n < rank; n++) await Send(HeroIntent.Train(LiquidWillpower, n));
        var potion = Add(ItemDefinitionId.PotionHealing);
        await Send(HeroIntent.UseItem(potion.ItemId));
        Assert.Equal(expected, Hero.Warrior.Barrier);
        Hero.Warrior = Hero.Warrior with { Barrier = 8 };
        WarriorRules.Potion(Hero);
        Assert.Equal(8, Hero.Warrior.Barrier);
        Hero.Warrior = Hero.Warrior with
        {
            Shield = 2,
            InitialShield = 2,
            Cooldown = 10,
            Ranks = Hero.Warrior.Ranks.Add(ProvokedAnger, rank).Add(LethalMomentum, rank)
        };
        Assert.Equal(0, WarriorRules.Absorb(Hero, 1));
        Assert.Equal(0, Hero.Warrior.Anger);
        Assert.Equal(0, WarriorRules.Absorb(Hero, 1));
        Assert.Equal(8, Hero.Warrior.Barrier);
        Assert.Equal(5, Hero.Warrior.Anger);
        Assert.Equal(hit, WarriorRules.Attack(Hero, 4));
        Assert.Equal(4, WarriorRules.Attack(Hero, 4));
        var random = new JavaRandomStream(0);
        var reference = new JavaRandomStream(0);
        Assert.InRange(reference.NextFloat(), .67f, .99f);
        Assert.Equal(rank == 2, WarriorRules.Momentum(Hero, random));
        Assert.Equal(reference.NextFloat(), random.NextFloat());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task T_ThrowCooldownAndMissileExclusion(int rank)
    {
        await Grow(6 + rank);
        for (int n = 0; n < rank; n++) await Send(HeroIntent.Train(ImprovisedProjectiles, n));
        var mob = Model.CurrentFloor.Mobs.Values.First();
        mob.IsPassiveNpc = false;
        WarriorRules.Throw(Hero, mob);
        Assert.Equal(rank + 1, Assert.Single(mob.Buffs, b => b.Kind == BuffKind.Blindness).Remaining);
        Assert.Equal(50, Hero.Warrior.ProjectileCooldown);
        mob.Buffs.Clear();
        WarriorRules.Throw(Hero, mob);
        Assert.Empty(mob.Buffs);
        for (int n = 0; n < 50; n++) WarriorRules.Tick(Hero, false, true);
        await Send(HeroIntent.Throw(Hero.Belongings.QuickSlots.GetSlot(0).ItemId, mob.Cell));
        Assert.Equal(0, Hero.Warrior.ProjectileCooldown);
    }

    [Theory]
    [InlineData(1, 50, 7, 2, 0f)]
    [InlineData(1, 50, 36, 1, .95000017f)]
    [InlineData(2, 55, 4, 5, 0f)]
    [InlineData(2, 55, 12, 4, .8f)]
    public void P203_BarrierDiscardsOvershoot(int rank, int hp, int turns, int barrier, float decay)
    {
        Hero.MaxHp = hp;
        Hero.Warrior = Hero.Warrior with { Ranks = Hero.Warrior.Ranks.Add(LiquidWillpower, rank).Add(ProvokedAnger, 1) };
        WarriorRules.Potion(Hero);
        for (int i = 0; i < turns; i++) WarriorRules.Tick(Hero, false, true);
        Assert.Equal((barrier, decay, 0), (Hero.Warrior.Barrier, Hero.Warrior.Decay, Hero.Warrior.Anger));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task P203_DrinkThenWaitThroughBarrierDecay(bool reload)
    {
        await Grow(8);
        await Send(HeroIntent.Train(LiquidWillpower, 0));
        await Send(HeroIntent.Train(LiquidWillpower, 1));
        await Send(HeroIntent.UseItem(Add(ItemDefinitionId.PotionHealing).ItemId));
        Assert.Equal(6, Hero.Warrior.Barrier);
        for (int i = 0; i < 11; i++)
        {
            if (reload && i == 5)
            {
                await _arch.Context.SendCommandAsync(new SaveActiveRunCommand(Request(), "warrior"));
                await _arch.DestroyAsync();
                await Open(false);
            }
            await Send(HeroIntent.Wait());
        }
        Assert.Equal((4, .8f), (Hero.Warrior.Barrier, Hero.Warrior.Decay));
    }

    [Theory]
    [InlineData(1, 1, 0, 1, 0, 4)]
    [InlineData(1, 2, 0, 0, 5, 7)]
    [InlineData(2, 3, 1, 0, 5, 9)]
    [InlineData(0, 3, 1, 0, 0, 4)]
    public void P203_BlockingTriggersOnlyOnBreak(int rank, int damage, int leftover, int shield, int anger, int hit)
    {
        if (rank > 0) Hero.Warrior = Hero.Warrior with { Ranks = Hero.Warrior.Ranks.Add(ProvokedAnger, rank) };
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Blocking, 5, 2);
        Assert.Equal(leftover, WarriorRules.Absorb(Hero, damage, out int absorbed));
        Assert.Equal(damage - leftover, absorbed);
        Assert.Equal(shield, BuffRules.GetBuff(Hero.Buffs, BuffKind.Blocking)?.FlatPerTick ?? 0);
        Assert.Equal(anger, Hero.Warrior.Anger);
        Assert.Equal(hit, WarriorRules.Attack(Hero, 4));
        Assert.Equal(4, WarriorRules.Attack(Hero, 4));
    }

    [Theory]
    [InlineData(1, 0, 1, 5)]
    [InlineData(2, 0, 0, 10)]
    public async Task P203_PerShieldAngerPersistsAndIsConsumedOnce(int damage, int seal, int barrier, int anger)
    {
        await Grow(2);
        await Send(HeroIntent.Train(ProvokedAnger, 0));
        Hero.Warrior = Hero.Warrior with { Shield = 1, InitialShield = 5, Cooldown = 100 };
        WarriorRules.GiveBarrier(Hero, 1);
        Assert.Equal(0, WarriorRules.Absorb(Hero, damage, out int absorbed));
        Assert.Equal(damage, absorbed);
        Assert.Equal((seal, barrier, anger), (Hero.Warrior.Shield, Hero.Warrior.Barrier, Hero.Warrior.Anger));
        await _arch.Context.SendCommandAsync(new SaveActiveRunCommand(Request(), "warrior"));
        await _arch.DestroyAsync();
        await Open(false);
        Assert.Equal(anger, Hero.Warrior.Anger);
        for (int i = 0; i < 5; i++) WarriorRules.Tick(Hero, false, true);
        Assert.Equal(anger - 5, Hero.Warrior.Anger);
        Assert.Equal(anger > 5 ? 7 : 4, WarriorRules.Attack(Hero, 4));
        Assert.Equal(4, WarriorRules.Attack(Hero, 4));
    }

    [Fact]
    public void P203_AllThreeShieldsAndRepeatedBreaksExtendExistingAnger()
    {
        Hero.Warrior = Hero.Warrior with
        {
            Ranks = Hero.Warrior.Ranks.Add(ProvokedAnger, 2), Shield = 1, InitialShield = 5, Cooldown = 90
        };
        WarriorRules.GiveBarrier(Hero, 1);
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Blocking, 5, 2);
        Assert.Equal(1, WarriorRules.Absorb(Hero, 5, out int absorbed));
        Assert.Equal(4, absorbed);
        Assert.Equal((0, 0, false, 15), (Hero.Warrior.Shield, Hero.Warrior.Barrier, Hero.Warrior.ExternalBarrier, Hero.Warrior.Anger));
        WarriorRules.Tick(Hero, false, true);
        WarriorRules.GiveBarrier(Hero, 2);
        Assert.Equal(0, WarriorRules.Absorb(Hero, 1));
        Assert.Equal(14, Hero.Warrior.Anger);
        Assert.Equal(0, WarriorRules.Absorb(Hero, 1));
        Assert.Equal(19, Hero.Warrior.Anger);
    }

    [Fact]
    public async Task P203_AngerClockSaturatesAndRejectsInvalidSaves()
    {
        await Grow(2);
        Assert.False((Hero.Warrior with { Anger = 1 }).Valid(Hero.Level));
        await Send(HeroIntent.Train(ProvokedAnger, 0));
        Hero.Warrior = Hero.Warrior with { Anger = 999_999 };
        WarriorRules.GiveBarrier(Hero, 1);
        WarriorRules.Absorb(Hero, 1);
        Assert.Equal(1_000_000, Hero.Warrior.Anger);
        await _arch.Context.SendCommandAsync(new SaveActiveRunCommand(Request(), "warrior"));
        string json = await File.ReadAllTextAsync(Path.Combine(_path, "warrior.json"));
        var node = System.Text.Json.Nodes.JsonNode.Parse(json)!;
        var warrior = node["dungeon"]!["hero"]!["warrior"]!;
        Assert.Equal(1_000_000, warrior["anger"]!.GetValue<int>());
        Assert.True(RunSaveCodec.DeserializeAndValidate(json).Success);
        foreach (int invalid in new[] { -1, 1_000_001, int.MaxValue })
        {
            warrior["anger"] = invalid;
            Assert.Equal(SaveErrorCode.ValidationFailed, RunSaveCodec.DeserializeAndValidate(node.ToJsonString()).ErrorCode);
        }
        warrior["anger"] = 5;
        warrior["ranks"]!.AsObject().Remove("ProvokedAnger");
        Assert.False(RunSaveCodec.DeserializeAndValidate(node.ToJsonString()).Success);
    }

    [Theory]
    [InlineData(1, 12)]
    [InlineData(2, 13)]
    public async Task P203_ImprovisedBlindnessAddsOnceAndSurvivesReload(int rank, int expected)
    {
        await Grow(8);
        for (int i = 0; i < rank; i++) await Send(HeroIntent.Train(ImprovisedProjectiles, i));
        var mob = Model.CurrentFloor.Mobs.Values.First(m => !m.IsPassiveNpc && !m.IsHeroAlly && m.IsAlive);
        BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Blindness, 10);
        WarriorRules.Throw(Hero, mob);
        WarriorRules.Throw(Hero, mob);
        Assert.Equal(expected, Assert.Single(mob.Buffs, b => b.Kind == BuffKind.Blindness).Remaining);
        await _arch.Context.SendCommandAsync(new SaveActiveRunCommand(Request(), "warrior"));
        await _arch.DestroyAsync();
        await Open(false);
        Assert.Equal(50, Hero.Warrior.ProjectileCooldown);
        var saved = Model.CurrentFloor.Mobs[mob.ActorId];
        Assert.Equal(expected, Assert.Single(saved.Buffs, b => b.Kind == BuffKind.Blindness).Remaining);
    }

    [Theory]
    [InlineData(MobKind.Rat, true, 49)]
    [InlineData(MobKind.Goo, true, 49)]
    [InlineData(MobKind.Mimic, true, 49)]
    [InlineData(MobKind.Statue, true, 49)]
    [InlineData(MobKind.RatKing, false, 49)]
    [InlineData(MobKind.SadGhost, false, 49)]
    [InlineData(MobKind.Sheep, false, 49)]
    [InlineData(MobKind.Lotus, false, 49)]
    [InlineData(MobKind.Sentry, false, 49)]
    [InlineData(MobKind.Rat, false, 0, BuffKind.Corruption)]
    [InlineData(MobKind.Rat, false, 0, BuffKind.Enthralled)]
    [InlineData(MobKind.MirrorImage, false, 0)]
    public async Task P203_ImprovisedThrowChecksAlignmentBeforeImmunity(MobKind kind, bool blinded, int cooldown, BuffKind? ally = null)
    {
        var floor = Model.CurrentFloor;
        var mob = MobState.Create(floor.Mobs.Keys.First(), kind, Hero.Cell + 1);
        floor.Mobs[mob.ActorId] = mob;
        floor.SetTerrain(mob.Cell, TerrainType.Empty);
        if (ally.HasValue) BuffRules.ApplyDurationBuff(mob.Buffs, ally.Value, 1);
        Hero.Level = 7;
        await Send(HeroIntent.Train(ImprovisedProjectiles, 0));
        await Send(HeroIntent.Throw(Add(ItemDefinitionId.Dagger).ItemId, mob.Cell));
        Assert.Equal(cooldown, Hero.Warrior.ProjectileCooldown);
        Assert.Equal(blinded, BuffRules.HasBuff(mob.Buffs, BuffKind.Blindness));
        if (kind == MobKind.Mimic) Assert.False(mob.IsHiddenMimic);
        if (kind == MobKind.Statue) Assert.Equal((false, MobAiState.Hunting), (mob.IsPassiveNpc, mob.AiState));
    }

    [Theory]
    [InlineData(MobKind.Ward)]
    [InlineData(MobKind.EarthGuardian)]
    public void P203_ImprovisedThrowSkipsAlliedSummons(MobKind kind)
    {
        var ally = MobState.Create(Model.CurrentFloor.Mobs.Keys.First(), kind, Hero.Cell + 1);
        Hero.Warrior = Hero.Warrior with { Ranks = Hero.Warrior.Ranks.Add(ImprovisedProjectiles, 1) };
        WarriorRules.Throw(Hero, ally);
        Assert.False(BuffRules.HasBuff(ally.Buffs, BuffKind.Blindness));
        Assert.Equal(0, Hero.Warrior.ProjectileCooldown);
    }

    [Fact]
    public void P203_CleansedStatueRejectsBlindnessButStillCostsCooldown()
    {
        var statue = MobState.Create(Model.CurrentFloor.Mobs.Keys.First(), MobKind.Statue, Hero.Cell + 1);
        BuffRules.Cleanse(statue.Buffs);
        Hero.Warrior = Hero.Warrior with { Ranks = Hero.Warrior.Ranks.Add(ImprovisedProjectiles, 1) };
        WarriorRules.Throw(Hero, statue);
        Assert.True(statue.IsPassiveNpc);
        Assert.False(BuffRules.HasBuff(statue.Buffs, BuffKind.Blindness));
        Assert.Equal(50, Hero.Warrior.ProjectileCooldown);
    }

    [Fact]
    public void P203_BarrierExpiryDoesNotProvokeAnger()
    {
        Hero.Warrior = Hero.Warrior with { Ranks = Hero.Warrior.Ranks.Add(ProvokedAnger, 1) };
        WarriorRules.GiveBarrier(Hero, 1);
        Hero.Warrior = Hero.Warrior with { Decay = .99f };
        WarriorRules.Tick(Hero, false, true);
        Assert.Equal((0, false, 0f, 0), (Hero.Warrior.Barrier, Hero.Warrior.ExternalBarrier, Hero.Warrior.Decay, Hero.Warrior.Anger));
    }

    [Fact]
    public async Task P203_OriginalTargetStillCostsCooldownWhenImpactKillsIt()
    {
        var floor = Model.CurrentFloor;
        var rat = MobState.Create(floor.Mobs.Keys.First(), MobKind.Rat, Hero.Cell + 1);
        floor.Mobs[rat.ActorId] = rat;
        floor.SetTerrain(rat.Cell, TerrainType.Empty);
        rat.Hp = 1;
        rat.DrMax = 0;
        Hero.Level = 7;
        await Send(HeroIntent.Train(ImprovisedProjectiles, 0));
        await Send(HeroIntent.Throw(Add(ItemDefinitionId.StoneOfBlast).ItemId, rat.Cell));
        Assert.False(rat.IsAlive);
        Assert.Equal(49, Hero.Warrior.ProjectileCooldown);
    }

    [Fact]
    public async Task P203_EmptyThrowDoesNotTargetSheepCreatedOnLanding()
    {
        int cell = Hero.Cell + 1;
        Model.CurrentFloor.SetTerrain(cell, TerrainType.Empty);
        Hero.Level = 7;
        await Send(HeroIntent.Train(ImprovisedProjectiles, 0));
        await Send(HeroIntent.Throw(Add(ItemDefinitionId.StoneOfFlock).ItemId, cell));
        Assert.Contains(Model.CurrentFloor.Mobs.Values, m => m.Kind == MobKind.Sheep && m.Cell == cell);
        Assert.Equal(0, Hero.Warrior.ProjectileCooldown);
    }

    [Theory]
    [InlineData(105, 63)]
    [InlineData(146, 105)]
    public void P203_RefundDividesBeforeScaling(int before, int after)
    {
        Hero.Warrior = Hero.Warrior with { Shield = 8, InitialShield = 15, Cooldown = before, Peace = 4 };
        WarriorRules.Tick(Hero, false, true);
        Assert.Equal((0, 0, 0f, after), (Hero.Warrior.Shield, Hero.Warrior.InitialShield, Hero.Warrior.Peace, Hero.Warrior.Cooldown));
    }

    [Theory]
    [InlineData(1, 15, .5f)]
    [InlineData(2, 15, .25f)]
    [InlineData(3, 16, 0f)]
    public void T3_InjectedOnly(int rank, int strength, float factor)
    {
        Hero.Level = 21;
        Assert.False(WarriorRules.Train(Hero, HoldFast, 0));
        Hero.Strength = 14;
        Hero.Warrior = new()
        {
            Ranks = Hero.Warrior.Ranks.Add(HoldFast, rank).Add(Strongman, rank),
            Shield = 4,
            InitialShield = 5,
            Cooldown = 100,
            Barrier = 20
        };
        WarriorRules.Rest(Hero);
        Assert.Equal(strength, Hero.EffectiveStrength);
        Assert.Equal(rank, WarriorRules.Guard(Hero));
        var random = new JavaRandomStream(123);
        var outcome = CombatRules.RollAttack(random, new AttackRoll(100, 10, 10), new DefenseRoll(0, 0, Guard: rank));
        Assert.InRange(outcome.Damage, 10 - 2 * rank, 10 - rank);
        WarriorRules.Tick(Hero, false, true);
        Assert.Equal(factor, Hero.Warrior.Peace);
        Assert.Equal(factor, Hero.Warrior.Decay);
        Hero.Cell++;
        Assert.Equal(0, WarriorRules.Guard(Hero));
        Hero.EquippedArmor!.Seal = null;
        Hero.Warrior = Hero.Warrior with { Shield = 0, Cooldown = 0 };
        WarriorRules.Rest(Hero);
        Assert.Equal(0, WarriorRules.Guard(Hero));
    }

    [Fact]
    public async Task S1_UpgradeDetachAffixAndSwap()
    {
        var armor = Hero.EquippedArmor!;
        var id = armor.Seal!.ItemId;
        var scroll = Add(ItemDefinitionId.ScrollUpgrade, 2);
        await Send(HeroIntent.UseItem(scroll.ItemId, armor.ItemId));
        await Send(HeroIntent.UseItem(scroll.ItemId, armor.ItemId));
        Assert.Equal(new SealLink(id, 1), armor.Seal);
        await Send(HeroIntent.Detach(armor.ItemId));
        Assert.Equal(1, armor.Level);
        Assert.Equal(0, Hero.ShieldLimit);
        var other = Add(ItemDefinitionId.ArmorLeather);
        other.CursedKnown = false;
        await Send(HeroIntent.Affix(id, other.ItemId));
        Assert.Null(other.Seal);
        other.CursedKnown = other.Cursed = true;
        await Send(HeroIntent.Affix(id, other.ItemId));
        Assert.Null(other.Seal);
        other.Cursed = false;
        await Send(HeroIntent.Affix(id, other.ItemId));
        Assert.Equal(1, other.Level);
        Assert.Equal(id, other.Seal!.ItemId);
        Assert.Equal(0, Hero.ShieldLimit);
        var clock = _arch.Context.GetModel<SimulationModel>()!;
        var start = clock.Now;
        await Send(HeroIntent.Equip(other.ItemId));
        Assert.Equal(start + 2, clock.Now);
        Assert.Equal(7, Hero.ShieldLimit);
        await Send(HeroIntent.UnequipArmor());
        Assert.Equal(0, Hero.ShieldLimit);
    }

    [Theory]
    [InlineData(GlyphGrade.Common)]
    [InlineData(GlyphGrade.Uncommon)]
    [InlineData(GlyphGrade.Rare)]
    [InlineData(GlyphGrade.Curse)]
    public void S_GlyphConflictIsAtomic(GlyphGrade grade)
    {
        var armor = Hero.EquippedArmor!;
        var other = Add(ItemDefinitionId.ArmorLeather);
        other.CursedKnown = true;
        var source = armor.Glyph = new("a", grade);
        var target = other.Glyph = new("b", GlyphGrade.Common);
        var seal = armor.Seal;
        var bag = Hero.Belongings;
        Assert.False(SealRules.Affix(bag, armor, other, 2, -1));
        Assert.Equal(seal, armor.Seal);
        Assert.Equal(source, armor.Glyph);
        Assert.True(SealRules.Affix(bag, armor, other, 2, 1));
        Assert.Equal(source, other.Glyph);
        Assert.Null(armor.Glyph);
        armor.Glyph = target;
        Assert.True(SealRules.Affix(bag, other, armor, 1, 0));
        Assert.Equal(target, armor.Glyph);
        Assert.Equal(grade is GlyphGrade.Rare or GlyphGrade.Curse ? source : null, other.Glyph);
    }

    [Fact]
    public async Task S_InvalidSaveRejectsDuplicateIdentityAndExcessPoints()
    {
        await _arch.Context.SendCommandAsync(new SaveActiveRunCommand(Request(), "warrior"));
        string json = await File.ReadAllTextAsync(Path.Combine(_path, "warrior.json"));
        var node = System.Text.Json.Nodes.JsonNode.Parse(json)!;
        var hero = node["dungeon"]!["hero"]!;
        var seal = hero["equippedArmor"]!["seal"]!;
        seal["itemId"] = Hero.EquippedWeapon!.ItemId;
        Assert.Equal(SaveErrorCode.ValidationFailed, RunSaveCodec.DeserializeAndValidate(node.ToJsonString()).ErrorCode);
        seal["itemId"] = Hero.EquippedArmor!.Seal!.ItemId;
        Assert.True(RunSaveCodec.DeserializeAndValidate(node.ToJsonString()).Success);
        hero["warrior"]!["ranks"]!["IronWill"] = 1;
        Assert.Equal(SaveErrorCode.ValidationFailed, RunSaveCodec.DeserializeAndValidate(node.ToJsonString()).ErrorCode);
    }

    [Fact]
    public async Task T_MomentumIsConsumedOnlyByTheKillingAttack()
    {
        var floor = Model.CurrentFloor;
        var rat = MobState.Create(floor.Mobs.Keys.First(), MobKind.Rat, Hero.Cell + 1);
        floor.Mobs[rat.ActorId] = rat;
        floor.Terrain[rat.Cell] = TerrainType.Empty;
        rat.Hp = 1;
        rat.DrMax = 0;
        Hero.Level = 8;
        await Send(HeroIntent.Train(LethalMomentum, 0));
        await Send(HeroIntent.Train(LethalMomentum, 1));
        await Send(HeroIntent.Step(1, 0));
        Assert.False(rat.IsAlive);
        Assert.Equal(0, Model.TurnCount);
        await Send(HeroIntent.Wait());
        Assert.Equal(1, Model.TurnCount);
    }

    [Theory]
    [InlineData(ItemDefinitionId.PotionHealing, 0)]
    [InlineData(ItemDefinitionId.PotionPurity, 4)]
    [InlineData(ItemDefinitionId.PotionLevitation, 4)]
    [InlineData(ItemDefinitionId.PotionToxicGas, 4)]
    [InlineData(ItemDefinitionId.Dreamfruit, 0)]
    public async Task T_ThrownItemsBlindButOnlyThrowPotionsGiveBarrier(string id, int barrier)
    {
        var floor = Model.CurrentFloor;
        var rat = MobState.Create(floor.Mobs.Keys.First(), MobKind.Rat, Hero.Cell + 1);
        floor.Mobs[rat.ActorId] = rat;
        floor.Terrain[rat.Cell] = TerrainType.Empty;
        Hero.Level = 8;
        Hero.UpdateMaxHpForRingsAndLevel(true);
        await Send(HeroIntent.Train(LiquidWillpower, 0));
        await Send(HeroIntent.Train(ImprovisedProjectiles, 0));
        var potion = Add(id);
        await Send(HeroIntent.Throw(potion.ItemId, rat.Cell));
        Assert.Equal(49, Hero.Warrior.ProjectileCooldown);
        Assert.Equal(barrier, Hero.Warrior.Barrier);
        Assert.Contains(rat.Buffs, b => b.Kind == BuffKind.Blindness);
    }

    [Fact]
    public async Task S_FullBagDropsOnce()
    {
        while (!Hero.Belongings.IsBackpackFull) Add(ItemDefinitionId.Shortsword);
        var armor = Hero.EquippedArmor!;
        int id = armor.Seal!.ItemId;
        await Send(HeroIntent.Detach(armor.ItemId));
        await Send(HeroIntent.Detach(armor.ItemId));
        Assert.Single(Model.CurrentFloor.Items, i => i.ItemId == id && i.Cell == Hero.Cell);
    }

    [Fact]
    public async Task BleedingActivatesShieldBeforeItsFirstCooldownTick()
    {
        Hero.Hp = 10;
        BuffRules.ApplyHealing(Hero.Buffs, 10);
        BuffRules.SetBleeding(Hero.Buffs, 2.5f);
        await Send(HeroIntent.Wait());
        Assert.Equal((13, 2, 150, 0f), (Hero.Hp, Hero.Warrior.Shield, Hero.Warrior.Cooldown, Hero.Warrior.Peace));
        await Send(HeroIntent.Wait());
        Assert.Equal(149, Hero.Warrior.Cooldown);
    }

    [Fact]
    public async Task S2_S3_S4_SaveOneTickBeforeRefund()
    {
        await Grow(2);
        await Send(HeroIntent.Train(ProvokedAnger, 0));
        Hero.Hp = 14;
        Assert.Equal(1, WarriorRules.Absorb(Hero, 1));
        Hero.Hp = 13;
        Assert.Equal(0, WarriorRules.Absorb(Hero, 0));
        Assert.Equal(0, Hero.Warrior.Shield);
        Assert.Equal(0, WarriorRules.Absorb(Hero, 1));
        Assert.Equal((4, 5, 150), (Hero.Warrior.Shield, Hero.Warrior.InitialShield, Hero.Warrior.Cooldown));
        WarriorRules.Tick(Hero, false, false);
        WarriorRules.Tick(Hero, true, false);
        Assert.Equal((0f, 150), (Hero.Warrior.Peace, Hero.Warrior.Cooldown));
        for (int n = 0; n < 4; n++) WarriorRules.Tick(Hero, false, true);
        var before = Hero.Warrior;
        var armor = Hero.EquippedArmor!;
        armor.Glyph = new(ArmorGlyphRules.Swiftness, GlyphGrade.Common);
        await _arch.Context.SendCommandAsync(new SaveActiveRunCommand(Request(), "warrior"));
        await _arch.DestroyAsync();
        await Open(false);
        Assert.Equal(before, Hero.Warrior);
        Assert.Equal(armor.Seal, Hero.EquippedArmor!.Seal);
        Assert.Equal(armor.Glyph, Hero.EquippedArmor.Glyph);
        WarriorRules.Tick(Hero, false, true);
        Assert.Equal((0, 85), (Hero.Warrior.Shield, Hero.Warrior.Cooldown));
        Assert.Equal(1, WarriorRules.Absorb(Hero, 1));
        Hero.Warrior = Hero.Warrior with { Cooldown = 1, Shield = 4, InitialShield = 5, Peace = 4 };
        WarriorRules.Tick(Hero, false, false);
        Assert.Equal((0, 0), (Hero.Warrior.Shield, Hero.Warrior.Cooldown));
    }

#if DEBUG
    [Fact]
    public async Task H2_DevelopmentLevelMatchesEarnedLevel()
    {
        await Grow(8);
        var earned = Hero;
        await _arch.DestroyAsync();
        var result = await SewerLab.ReplayAsync(new(20260401, 1, HeroLevel: 8, Action: "none"));
        try
        {
            var doc = await File.ReadAllTextAsync(Path.Combine(result.Directory, "sewer.json"));
            var dev = RunSaveCodec.DeserializeAndValidate(doc).Value!.Hero;
            static int[] Stats(HeroState h) => [h.Level,h.Exp,h.Hp,h.MaxHp,h.AttackSkill,h.DefenseSkill,
                h.Warrior.Available(h.Level,1),h.Warrior.Available(h.Level,2)];
            Assert.Equal(new[] { 8, 0, 55, 55, 17, 12, 5, 2 }, Stats(dev));
            Assert.Equal(Stats(earned), Stats(dev));
        }
        finally { Directory.Delete(result.Directory, true); await Open(); }
    }
#endif

    [Fact]
    public async Task Review03_LooseSealAcceptsExactlyOneUpgrade()
    {
        var armor = Hero.EquippedArmor!;
        var id = armor.Seal!.ItemId;
        await Send(HeroIntent.Detach(armor.ItemId));
        var scroll = Add(ItemDefinitionId.ScrollUpgrade, 2);
        await Send(HeroIntent.UseItem(scroll.ItemId, id));
        Assert.Equal(1, Hero.Belongings.FindInBackpack(id)!.Level);
        var clock = _arch.Context.GetModel<SimulationModel>()!;
        var now = clock.Now;
        await Send(HeroIntent.UseItem(scroll.ItemId, id));
        Assert.Equal(now, clock.Now);
        Assert.Equal(1, Hero.UpgradeScrolls);
        Assert.False(Model.BuildViewSnapshot().Hero.Backpack.Single(x => x.ItemId == id).Upgradable);
        await Send(HeroIntent.Affix(id, armor.ItemId));
        Assert.Equal(1, armor.Level);
        Assert.Equal(new SealLink(id, 1), armor.Seal);
    }

    [Fact]
    public async Task Review03_EqualGlyphNeedsNoConflictChoice()
    {
        var armor = Hero.EquippedArmor!;
        var id = armor.Seal!.ItemId;
        await Send(HeroIntent.Detach(armor.ItemId));
        Hero.Belongings.FindInBackpack(id)!.Glyph = new("flow", GlyphGrade.Common);
        armor.Glyph = new("flow", GlyphGrade.Common);
        await Send(HeroIntent.Affix(id, armor.ItemId));
        Assert.Equal(id, armor.Seal?.ItemId);
        Assert.Null(Hero.Belongings.FindInBackpack(id));
        Assert.Equal("flow", armor.Glyph?.Id);
    }

    [Theory]
    [InlineData("HeartyMeal, IronWill")]
    [InlineData("3")]
    public async Task Review03_RejectNonCanonicalTalentKeys(string key)
    {
        await Grow(2);
        await Send(HeroIntent.Train(IronWill, 0));
        await _arch.Context.SendCommandAsync(new SaveActiveRunCommand(Request(), "warrior"));
        string json = await File.ReadAllTextAsync(Path.Combine(_path, "warrior.json"));
        Assert.Contains("\"IronWill\"", json);
        Assert.False(RunSaveCodec.DeserializeAndValidate(json.Replace("IronWill", key)).Success);
    }

    [Fact]
    public async Task Review03_DropAndRestoreAttachedArmorPreservesShieldClock()
    {
        var armor = Hero.EquippedArmor!;
        var seal = armor.Seal;
        Hero.Warrior = Hero.Warrior with { Shield = 4, InitialShield = 5, Cooldown = 150 };
        await Send(HeroIntent.Drop(armor.ItemId));
        Assert.Equal(0, Hero.ShieldLimit);
        Assert.Equal(149, Hero.Warrior.Cooldown);
        var before = Hero.Warrior;
        await _arch.Context.SendCommandAsync(new SaveActiveRunCommand(Request(), "warrior"));
        await _arch.DestroyAsync();
        await Open(false);
        Assert.Equal(before, Hero.Warrior);
        Assert.Equal(seal, Model.CurrentFloor.Items.Single(x => x.ItemId == armor.ItemId).Seal);
        await Send(HeroIntent.Wait());
        await Send(HeroIntent.Equip(armor.ItemId));
        Assert.Equal(5, Hero.ShieldLimit);
        Assert.Equal(seal, Hero.EquippedArmor!.Seal);
        Assert.Equal(147, Hero.Warrior.Cooldown);
    }
}
