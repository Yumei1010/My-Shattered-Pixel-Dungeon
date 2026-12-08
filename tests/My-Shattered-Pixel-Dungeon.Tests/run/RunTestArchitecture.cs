using GFramework.Core.Architectures;
using GFramework.Core.Environment;
using MyShatteredPixelDungeon.scripts.module;

namespace MyShatteredPixelDungeon.Tests.run;

// 复用生产 ApplicationModule / RunModule 在 Core 宿主中运行真实 CQRS 分发测试。
internal sealed class RunTestArchitecture : Architecture
{
    private readonly bool _installFullApplicationModule;

    private RunTestArchitecture(ArchitectureServices services, ArchitectureContext context, bool installFullApplicationModule)
        : base(new ArchitectureConfiguration(), new DefaultEnvironment(), services, context)
    {
        _installFullApplicationModule = installFullApplicationModule;
    }

    protected override void OnInitialize()
    {
        if (_installFullApplicationModule)
            new ApplicationModule().Install(this);
        else
            new RunModule().Install(this);
    }

    public static RunTestArchitecture CreateWithProductionModule()
    {
        var services = new ArchitectureServices();
        return new RunTestArchitecture(services, new ArchitectureContext(services.Container), installFullApplicationModule: true);
    }

    public static RunTestArchitecture CreateWithRunModuleOnly()
    {
        var services = new ArchitectureServices();
        return new RunTestArchitecture(services, new ArchitectureContext(services.Container), installFullApplicationModule: false);
    }
}
