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

public abstract class EquipmentCommandFixture : IAsyncLifetime
{
    protected readonly string _dir = Path.Combine(Path.GetTempPath(), "mspd_equipment_" + Guid.NewGuid().ToString("N"));
    private protected RunTestArchitecture _arch = null!;
    protected RunId Run => _arch.Context.GetModel<RunModel>()!.CurrentRunId!.Value;
    protected DungeonModel Dungeon => _arch.Context.GetModel<DungeonModel>()!;
    protected HeroState Hero => Dungeon.Hero!;
    protected HeroBelongingsState Bag => Hero.Belongings;
    protected FloorRuntimeState Floor => Dungeon.CurrentFloor;
    protected float Time => _arch.Context.GetModel<SimulationModel>()!.Now;
    protected RunRequestContext Request() => RunRequestContext.Create(Run, RequestId.NewId());

    protected virtual long RunSeed => 301004L;

    public Task InitializeAsync() => StartHero("warrior");

    protected async Task StartHero(string heroClassId, bool laboratoryKnown = false)
    {
        if (_arch != null) await _arch.DestroyAsync();
        Directory.CreateDirectory(_dir);
        _arch = RunTestArchitecture.CreateWithProductionModule(new AtomicFileRunSaveStore(_dir));
        await _arch.InitializeAsync();
        if (laboratoryKnown)
            await SewerTestProfile.LoadPages(_arch, _dir, search: false, laboratory: true);
        await _arch.Context.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: RunSeed));
        await _arch.Context.SendCommandAsync(new EnterDungeonCommand(Request(), heroClassId));
        Hero.Strength = 15;
        Hero.AttackSkill = 10000;
        Hero.MaxHp = Hero.Hp = 100;
    }

    public async Task DisposeAsync()
    {
        await _arch.DestroyAsync();
        Directory.Delete(_dir, true);
    }

    protected async Task Resume()
    {
        RunSaveCompletedEvent? saved = null;
        _arch.Context.RegisterEvent<RunSaveCompletedEvent>(e => saved = e);
        await _arch.Context.SendCommandAsync(new SaveActiveRunCommand(Request()));
        Assert.True(saved!.Success, saved.DiagnosticMessage);
        await _arch.DestroyAsync();
        _arch = RunTestArchitecture.CreateWithProductionModule(new AtomicFileRunSaveStore(_dir));
        await _arch.InitializeAsync();
        RunLoadCompletedEvent? loaded = null;
        _arch.Context.RegisterEvent<RunLoadCompletedEvent>(e => loaded = e);
        await _arch.Context.SendCommandAsync(new LoadSavedRunCommand(RequestId.NewId()));
        Assert.True(loaded!.Success, loaded.DiagnosticMessage);
    }

    protected async Task Act(HeroIntent intent) =>
        await _arch.Context.SendCommandAsync(new SubmitHeroIntentCommand(Request(), intent));

    protected ItemInstance Give(string id, int count = 1)
    {
        var item = ItemInstance.Create(Dungeon.AllocateItemId(Run), id, count, 0, true, false);
        Assert.True(Bag.TryCollect(item));
        return item;
    }

    protected MobState Target()
    {
        var mob = Floor.Mobs.Values.First(m => m.IsAlive && !m.IsPassiveNpc && !m.IsHiddenMimic && !m.IsHeroAlly);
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
}
