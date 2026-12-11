using GFramework.Core.Architectures;
using GFramework.Core.Environment;
using MyShatteredPixelDungeon.scripts.module;
using MyShatteredPixelDungeon.scripts.persistence;

namespace MyShatteredPixelDungeon.Tests.run;

// 复用生产 ApplicationModule / RunModule 在 Core 宿主中运行真实 CQRS 分发测试。
internal sealed class RunTestArchitecture : Architecture
{
    private readonly bool _installFullApplicationModule;
    private readonly IRunSaveStore? _saveStore;

    private RunTestArchitecture(ArchitectureServices services, ArchitectureContext context, bool installFullApplicationModule, IRunSaveStore? saveStore = null)
        : base(new ArchitectureConfiguration(), new DefaultEnvironment(), services, context)
    {
        _installFullApplicationModule = installFullApplicationModule;
        _saveStore = saveStore;
    }

    protected override void OnInitialize()
    {
        if (_installFullApplicationModule)
            new ApplicationModule(_saveStore).Install(this);
        else
            new RunModule(_saveStore).Install(this);
    }

    public static RunTestArchitecture CreateWithProductionModule(IRunSaveStore? saveStore = null)
    {
        var services = new ArchitectureServices();
        return new RunTestArchitecture(services, new ArchitectureContext(services.Container), installFullApplicationModule: true, saveStore);
    }

    public static RunTestArchitecture CreateWithRunModuleOnly(IRunSaveStore? saveStore = null)
    {
        var services = new ArchitectureServices();
        return new RunTestArchitecture(services, new ArchitectureContext(services.Container), installFullApplicationModule: false, saveStore);
    }
}
