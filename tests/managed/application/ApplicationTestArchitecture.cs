using GFramework.Core.Architectures;
using GFramework.Core.Environment;
using MyShatteredPixelDungeon.scripts.module;

namespace MyShatteredPixelDungeon.Tests.application;

// 与运行时复用同一个生产模块；Core 宿主让托管测试不依赖 Godot 原生进程。
internal sealed class ApplicationTestArchitecture : Architecture
{
    private ApplicationTestArchitecture(ArchitectureServices services, ArchitectureContext context)
        : base(new ArchitectureConfiguration(), new DefaultEnvironment(), services, context)
    {
    }

    protected override void OnInitialize() => new ApplicationModule().Install(this);

    public static ApplicationTestArchitecture Create()
    {
        var services = new ArchitectureServices();
        return new ApplicationTestArchitecture(services, new ArchitectureContext(services.Container));
    }
}
