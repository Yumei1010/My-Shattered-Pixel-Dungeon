using GFramework.Core.Abstractions.Architectures;
using GFramework.Core.Architectures;
using GFramework.Cqrs.Abstractions.Cqrs;
using Microsoft.Extensions.DependencyInjection;
using MyShatteredPixelDungeon.scripts.module;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.Tests.random;

namespace MyShatteredPixelDungeon.Tests.run;

// 仅在测试宿主注册故障注入命令。每种请求仍经过生产 CQRS 的处理器解析与分发。
internal interface ITestCommand : IRequest<Unit>
{
    Task ExecuteAsync(TestServices services);
}

internal sealed class RunTestArchitecture(IArchitectureModule module) : Architecture
{
    public TestServices Context => Services.GetRequiredService<TestServices>();

    protected override void ConfigureServices(IServiceCollection services)
    {
        services.AddModule(module);
        services.AddSingleton<TestServices>();
        Register<RunContractDispatcherTests.TestSimulationWriteThenThrowCommand>();
        Register<RunContractDispatcherTests.TestRecordVisitedFloorCommand>();
        Register<RunContractDispatcherTests.TestNestedSerializedCommand>();
        Register<RunContractDispatcherTests.TestPartialFailureCommand>();
        Register<RunMutationFailureTests.PartiallyFailingSimulationCommand>();
        Register<RandomSessionIntegrationTests.DrawRandomThenFailCommand>();

        void Register<T>() where T : ITestCommand =>
            services.AddSingleton<IRequestHandler<T, Unit>, TestCommandHandler<T>>();
    }

    private sealed class TestCommandHandler<T>(TestServices services) : IRequestHandler<T, Unit> where T : ITestCommand
    {
        public async ValueTask<Unit> Handle(T request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await request.ExecuteAsync(services).ConfigureAwait(false);
            return Unit.Value;
        }
    }

    public static RunTestArchitecture CreateWithProductionModule(IRunSaveStore? saveStore = null) =>
        new(new ApplicationModule(saveStore));

    public static RunTestArchitecture CreateWithRunModuleOnly(IRunSaveStore? saveStore = null) =>
        new(new RunModule(saveStore));
}
