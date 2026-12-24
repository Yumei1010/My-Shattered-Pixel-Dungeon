using GFramework.Core.Architectures;
using Microsoft.Extensions.DependencyInjection;
using MyShatteredPixelDungeon.scripts.module;

namespace MyShatteredPixelDungeon.Tests.application;

// 与运行时复用同一个生产模块；Core 宿主让托管测试不依赖 Godot 原生进程。
internal sealed class ApplicationTestArchitecture : Architecture
{
    public TestServices Context => Services.GetRequiredService<TestServices>();

    protected override void ConfigureServices(IServiceCollection services)
    {
        services.AddModule(new ApplicationModule());
        services.AddSingleton<TestServices>();
    }

    public static ApplicationTestArchitecture Create() => new();
}
