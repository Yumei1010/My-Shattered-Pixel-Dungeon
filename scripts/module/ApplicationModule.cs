using GFramework.Core.Abstractions.Architectures;
using MyShatteredPixelDungeon.scripts.model.application;
using MyShatteredPixelDungeon.scripts.system.application;

namespace MyShatteredPixelDungeon.scripts.module;

public sealed class ApplicationModule : IArchitectureModule
{
    public void Install(IArchitecture architecture)
    {
        architecture.RegisterModel(new ProjectModel());
        architecture.RegisterSystem(new ProjectStatusSystem());
        new RunModule().Install(architecture);
    }
}
