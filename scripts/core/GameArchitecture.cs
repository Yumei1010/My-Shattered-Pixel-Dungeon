using GFramework.Core.Abstractions.Architectures;
using GFramework.Core.Architectures;
using GFramework.Core.Abstractions.Events;
using GFramework.Cqrs.Abstractions.Cqrs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using GFramework.Godot.Architectures;
using Godot;
using MyShatteredPixelDungeon.scripts.framework.events;
using MyShatteredPixelDungeon.scripts.module;
using MyShatteredPixelDungeon.scripts.persistence;

namespace MyShatteredPixelDungeon.scripts.core;

public sealed class GameArchitecture(IArchitectureConfiguration configuration, IRunSaveStore? saveStore = null)
    : AbstractArchitecture(configuration)
{
    public IEventBus Events => Services.GetRequiredService<IEventBus>();
    public ChannelEventBus Channels => Services.GetRequiredService<ChannelEventBus>();
    public ICqrsRuntime Requests => Services.GetRequiredService<ICqrsRuntime>();
    public ILogger<T> Logger<T>() => Services.GetRequiredService<ILogger<T>>();

    protected override void InstallModules(IServiceCollection services)
    {
        // 冒烟脚本可在架构初始化后设置 SPD_SAVE_DIR。Unix 下 CLR 环境副本看不到 Godot 的更新。
        services.AddModule(new ApplicationModule(saveStore ?? AtomicFileRunSaveStore.CreateDefault(OS.GetEnvironment)));
    }
}
