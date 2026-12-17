using MyShatteredPixelDungeon.scripts.simulation.buffs;
using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.command;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.command;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.events;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.cqrs.run.command;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.Tests.run;
using Xunit;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class DartTests : IAsyncLifetime
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mspd_darts_" + Guid.NewGuid().ToString("N"));
    private RunTestArchitecture _arch = null!;
    private RunId Run => _arch.Context.GetModel<RunModel>()!.CurrentRunId!.Value;
    private DungeonModel Dungeon => _arch.Context.GetModel<DungeonModel>()!;
    private HeroState Hero => Dungeon.Hero!;
    private HeroBelongingsState Bag => Hero.Belongings;
    private FloorRuntimeState Floor => Dungeon.CurrentFloor;
    private float Time => _arch.Context.GetModel<SimulationModel>()!.Now;
    private RunRequestContext Request() => RunRequestContext.Create(Run, RequestId.NewId());

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(_dir);
        _arch = RunTestArchitecture.CreateWithProductionModule(new AtomicFileRunSaveStore(_dir));
        await _arch.InitializeAsync();
        await _arch.Context.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 301004L));
        await _arch.Context.SendCommandAsync(new EnterDungeonCommand(Request(), "warrior"));
        Hero.Strength = 15;
        Hero.AttackSkill = 10000;
        Hero.MaxHp = Hero.Hp = 100;
    }

    public async Task DisposeAsync()
    {
        await _arch.DestroyAsync();
        Directory.Delete(_dir, true);
    }

    private async Task Resume()
    {
        await _arch.Context.SendCommandAsync(new SaveActiveRunCommand(Request()));
        await _arch.DestroyAsync();
        _arch = RunTestArchitecture.CreateWithProductionModule(new AtomicFileRunSaveStore(_dir));
        await _arch.InitializeAsync();
        RunLoadCompletedEvent? loaded = null;
        _arch.Context.RegisterEvent<RunLoadCompletedEvent>(e => loaded = e);
        await _arch.Context.SendCommandAsync(new LoadSavedRunCommand(RequestId.NewId()));
        Assert.True(loaded!.Success, loaded.DiagnosticMessage);
    }

    private async Task Act(HeroIntent intent) =>
        await _arch.Context.SendCommandAsync(new SubmitHeroIntentCommand(Request(), intent));

    private ItemInstance Give(string id, int count = 1)
    {
        var item = ItemInstance.Create(Dungeon.AllocateItemId(Run), id, count, 0, true, false);
        Assert.True(Bag.TryCollect(item));
        return item;
    }

    private MobState Target()
    {
        var mob = Floor.Mobs.Values.First(m => m.IsAlive);
        mob.Cell = Hero.Cell + 1;
        Floor.SetTerrain(mob.Cell, TerrainType.Empty);
        mob.AiState = MobAiState.Sleeping;
        mob.Hp = 100;
        mob.MaxHp = 200;
        mob.DrMax = 0;
        mob.AttackSkill = 0;
        mob.SawHeroLastTurn = false;
        return mob;
    }

    [Theory]
    [InlineData("seed_swiftthistle", "adrenaline_dart", BuffKind.Cripple)]
    [InlineData("seed_blindweed", "blinding_dart", BuffKind.Blindness)]
    [InlineData("seed_icecap", "chilling_dart", BuffKind.Chill)]
    [InlineData("seed_mageroyal", "cleansing_dart", null)]
    [InlineData("seed_fadeleaf", "displacing_dart", BuffKind.DartAwareness)]
    [InlineData("seed_sungrass", "healing_dart", BuffKind.Healing)]
    [InlineData("seed_starflower", "holy_dart", BuffKind.Bless)]
    [InlineData("seed_firebloom", "incendiary_dart", BuffKind.Burning)]
    [InlineData("seed_earthroot", "paralytic_dart", BuffKind.Paralysis)]
    [InlineData("seed_sorrowmoss", "poison_dart", BuffKind.Poison)]
    [InlineData("seed_rotberry", "rot_dart", BuffKind.Corrosion)]
    [InlineData("seed_stormvine", "shocking_dart", null)]
    public async Task TipCleanHitAndResume(string seed, string tip, BuffKind? effect)
    {
        var darts = Give("dart", 3);
        var seeds = Give(seed, 2);
        var before = Time;
        Assert.True(Dungeon.BuildViewSnapshot().Hero.Backpack.Single(i => i.ItemId == darts.ItemId).CanTip);
        await Act(HeroIntent.TipDarts(darts.ItemId, seeds.ItemId, all: true));
        Assert.Equal(before + 1, Time);
        Assert.Null(Bag.FindInBackpack(darts.ItemId));
        Assert.Null(Bag.FindInBackpack(seeds.ItemId));
        var stack = Bag.FindFirstInBackpackByDefinition(tip)!;
        Assert.Equal(3, stack.Quantity);
        var snap = Dungeon.BuildViewSnapshot().Hero.Backpack.Single(i => i.ItemId == stack.ItemId);
        Assert.True(snap.CanClean && snap.Throwable && !snap.CanTip && !snap.Upgradable);
        Assert.Equal(11, snap.StrReq);
        var crossbow = ItemInstance.Create(999, "crossbow", 1, 2, true, false);
        Assert.Equal((6, 18), EquipmentRules.MissileDamage(stack.Definition, 0, crossbow));
        Assert.Equal((1, 2), EquipmentRules.MissileDamage(stack.Definition, 0, null));
        await Act(HeroIntent.CleanDarts(stack.ItemId));
        Assert.Equal(2, stack.Quantity);
        Assert.Equal(1, Bag.CountByDefinition("dart"));
        var mob = Target();
        var from = mob.Cell;
        if (tip == "cleansing_dart") BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Bless, 20);
        if (tip == "healing_dart") BuffRules.ApplyPoison(mob.Buffs, 10);
        await Act(HeroIntent.Throw(stack.ItemId, from));
        Assert.Equal(before + 3, Time);
        Assert.Equal(1, stack.Quantity);
        Assert.Equal(tip == "rot_dart" ? 80f : 100f, stack.Durability);
        if (effect.HasValue) Assert.True(BuffRules.HasBuff(mob.Buffs, effect.Value), tip);
        if (tip == "cleansing_dart") Assert.False(BuffRules.HasBuff(mob.Buffs, BuffKind.Bless));
        if (tip == "displacing_dart") Assert.NotEqual(from, mob.Cell);
        if (tip == "healing_dart") Assert.False(BuffRules.HasBuff(mob.Buffs, BuffKind.Poison));
        if (tip == "shocking_dart") Assert.InRange(mob.Hp, 84, 94);
        var stuck = Assert.Single(mob.StuckMissiles);
        Assert.Equal(tip == "rot_dart" ? tip : "dart", stuck.DefinitionId);
        Assert.Equal(100f, stuck.Durability);
        await Resume();
        var restored = Floor.Mobs[mob.ActorId];
        Assert.Equal(stuck.ItemId, Assert.Single(restored.StuckMissiles).ItemId);
        Assert.Equal(stack.Durability, Bag.FindInBackpack(stack.ItemId)!.Durability);
        if (effect.HasValue) Assert.True(BuffRules.HasBuff(restored.Buffs, effect.Value));
        await Act(HeroIntent.CleanDarts(stack.ItemId, all: true));
        Assert.Null(Bag.FindInBackpack(stack.ItemId));
        Assert.Equal(2, Bag.CountByDefinition("dart"));
    }

    [Fact]
    public async Task InvalidInputsDoNotSpendAndFullBagDropsOnlyProduct()
    {
        var darts = Give("dart", 5);
        var seed = Give("seed_icecap", 2);
        var before = Time;
        await Act(HeroIntent.TipDarts(darts.ItemId, darts.ItemId));
        await Act(HeroIntent.TipDarts(darts.ItemId, int.MaxValue));
        await Act(HeroIntent.CleanDarts(darts.ItemId));
        await Act(HeroIntent.TipDarts(darts.ItemId, seed.ItemId) with { Quantity = -1 });
        Assert.Equal(before, Time);
        Assert.Equal(5, darts.Quantity);
        Assert.Equal(2, seed.Quantity);
        while (!Bag.IsBackpackFull) Give("sword");
        await Act(HeroIntent.TipDarts(darts.ItemId, seed.ItemId));
        Assert.Equal(3, darts.Quantity);
        Assert.Equal(1, seed.Quantity);
        var drop = Assert.Single(Floor.Items, i => i.Cell == Hero.Cell && i.DefinitionId == "chilling_dart");
        Assert.Equal(2, drop.Quantity);
        Assert.Equal(0, Bag.CountByDefinition("chilling_dart"));
        Assert.Equal(before + 1, Time);
    }

    [Fact]
    public async Task RotDartLastUseAndIncendiaryTerrain()
    {
        var rot = Give("rot_dart");
        Assert.Equal(20f, EquipmentRules.ComputeMissileDurabilityPerUse(rot.Definition, 0, true, 5f));
        rot.Durability = 20;
        var target = Target();
        await Act(HeroIntent.Throw(rot.ItemId, target.Cell));
        Assert.Equal("dart", Assert.Single(target.StuckMissiles).DefinitionId);
        var fire = Give("incendiary_dart");
        var cell = Hero.Cell + Floor.Size.Width;
        Floor.SetTerrain(cell, TerrainType.HighGrass);
        await Act(HeroIntent.Throw(fire.ItemId, cell));
        Assert.Equal(TerrainType.Embers, Floor.Terrain[cell]);
        Assert.Contains(Floor.Items, i => i.Cell == cell && i.DefinitionId == "dart" && i.Durability == 100);
    }

    [Fact]
    public async Task OneDartAndOneSeedProduceOneTip()
    {
        var dart = Give("dart");
        var seeds = Give("seed_sorrowmoss", 3);
        await Act(HeroIntent.TipDarts(dart.ItemId, seeds.ItemId));
        Assert.Equal(2, seeds.Quantity);
        Assert.Null(Bag.FindOwnedAnywhere(dart.ItemId));
        Assert.Equal(1, Bag.CountByDefinition("poison_dart"));
        await Act(HeroIntent.TipDarts(dart.ItemId, seeds.ItemId));
        Assert.Equal(2, seeds.Quantity);
        Assert.Equal(1, Bag.CountByDefinition("poison_dart"));
    }

    [Theory]
    [InlineData("miss")]
    [InlineData("kill")]
    [InlineData("undead")]
    [InlineData("demon")]
    public async Task HitDeterminesRecovery(string scenario)
    {
        var dart = Give("holy_dart");
        var mob = Target();
        if (scenario is "undead" or "demon")
        {
            mob = MobState.Create(mob.ActorId, scenario == "undead" ? MobKind.Wraith : MobKind.Mimic, mob.Cell);
            Floor.Mobs[mob.ActorId] = mob;
            mob.IsHiddenMimic = false;
            mob.Hp = mob.MaxHp = 100;
            mob.DrMax = mob.AttackSkill = mob.DefenseSkill = 0;
            mob.AiState = MobAiState.Sleeping;
        }
        if (scenario == "miss") mob.DefenseSkill = 1_000_000;
        if (scenario == "kill") mob.Hp = 1;
        int cell = mob.Cell;
        await Act(HeroIntent.Throw(dart.ItemId, cell));
        if (scenario is "undead" or "demon")
        {
            Assert.InRange(mob.Hp, 74, 89);
            Assert.False(BuffRules.HasBuff(mob.Buffs, BuffKind.Bless));
            Assert.Equal("dart", Assert.Single(mob.StuckMissiles).DefinitionId);
            return;
        }
        var drop = Assert.Single(Floor.Items, i => i.ItemId == dart.ItemId);
        Assert.Equal(scenario == "miss" ? "holy_dart" : "dart", drop.DefinitionId);
        Assert.Equal(100f, drop.Durability);
        Assert.Equal(cell, drop.Cell);
        Assert.Empty(mob.StuckMissiles);
        Assert.Equal(scenario == "miss", mob.IsAlive);
    }

    [Fact]
    public async Task CleanOneResetsWearAndDropsWhenFull()
    {
        var rot = Give("rot_dart", 2);
        rot.Durability = 20;
        while (!Bag.IsBackpackFull) Give("sword");
        await Act(HeroIntent.CleanDarts(rot.ItemId));
        Assert.Equal(1, rot.Quantity);
        Assert.Equal(100f, rot.Durability);
        Assert.Single(Floor.Items, i => i.Cell == Hero.Cell && i.DefinitionId == "dart");
        await Act(HeroIntent.CleanDarts(rot.ItemId, all: true));
        Assert.Equal(1, Bag.CountByDefinition("dart"));
        Assert.Null(Bag.FindInBackpack(rot.ItemId));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public async Task TransmutationChangesOneTipOnly(int count)
    {
        var source = Give("rot_dart", count);
        source.Durability = 40;
        Bag.QuickSlots.BindItem(4, source);
        var scroll = Give(ItemDefinitionId.ScrollTransmutation);
        await Act(HeroIntent.UseItem(scroll.ItemId, source.ItemId));
        Assert.Equal(count - 1, Bag.CountByDefinition("rot_dart"));
        Assert.Equal(40f, source.Durability);
        var result = Assert.Single(Bag.Backpack, i => DartRules.IsTipped(i.DefinitionId) && i != source);
        Assert.Equal(1, result.Quantity);
        Assert.Equal(100f, result.Durability);
        Assert.False(result.CanUpgrade);
        Assert.Null(Bag.FindInBackpack(scroll.ItemId));
        await Resume();
        Assert.Equal(count - 1, Bag.CountByDefinition("rot_dart"));
        Assert.Equal(1, Bag.CountByDefinition(result.DefinitionId));
        Assert.Equal(4, Bag.QuickSlots.FindSlotForItem(count == 1 ? result.ItemId : source.ItemId));
    }
}
