using GFramework.Core.Abstractions.Architectures;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.system.run;

namespace MyShatteredPixelDungeon.scripts.module;

public sealed class RunModule : IArchitectureModule
{
    public void Install(IArchitecture architecture)
    {
        architecture.RegisterModel(new RunModel());
        architecture.RegisterSystem(new RunSessionSystem());
    }
}
