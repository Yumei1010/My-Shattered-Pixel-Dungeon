using GFramework.Core.Abstractions.Architectures;
using MyShatteredPixelDungeon.scripts.model.application;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.system.application;

namespace MyShatteredPixelDungeon.scripts.module;

public sealed class ApplicationModule(IRunSaveStore? saveStore = null) : IArchitectureModule
{
    public void Install(IArchitecture architecture)
    {
        architecture.RegisterModel(new ProjectModel());
        architecture.RegisterSystem(new ProjectStatusSystem());
        new RunModule(saveStore).Install(architecture);
    }
}
