using GFramework.Core.Abstractions.Architectures;
using GFramework.Core.Architectures;
using GFramework.Core.Environment;
using GFramework.Godot.Architectures;
using MyShatteredPixelDungeon.scripts.module;

namespace MyShatteredPixelDungeon.scripts.core;

public sealed class GameArchitecture(IArchitectureConfiguration configuration)
    : AbstractArchitecture(configuration, new DefaultEnvironment())
{
    protected override void InstallModules()
    {
        InstallModule(new ApplicationModule());
    }
}
