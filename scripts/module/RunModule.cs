using GFramework.Core.Abstractions.Architectures;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.random;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.system.dungeon;
using MyShatteredPixelDungeon.scripts.system.persistence;
using MyShatteredPixelDungeon.scripts.system.run;

namespace MyShatteredPixelDungeon.scripts.module;

public sealed class RunModule(IRunSaveStore? saveStore = null) : IArchitectureModule
{
    public void Install(IArchitecture architecture)
    {
        architecture.RegisterModel(new RunModel());
        architecture.RegisterModel(new SimulationModel());
        architecture.RegisterModel(new ActorModel());
        architecture.RegisterModel(new RandomModel());
        architecture.RegisterModel(new DungeonModel());
        architecture.RegisterSystem(new RunSessionSystem());
        architecture.RegisterSystem(new DungeonGameplaySystem());
        architecture.RegisterSystem(new RunPersistenceSystem(saveStore ?? AtomicFileRunSaveStore.CreateDefault()));
    }
}
