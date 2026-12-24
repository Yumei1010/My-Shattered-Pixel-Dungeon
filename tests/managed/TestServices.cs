using GFramework.Core.Abstractions.Events;
using GFramework.Cqrs.Abstractions.Cqrs;
using Microsoft.Extensions.DependencyInjection;

namespace MyShatteredPixelDungeon.Tests;

// 每个测试宿主从自身容器解析模型、业务系统和生产分发器，避免跨局共享事件或请求。
internal sealed class TestServices(IServiceProvider services, ICqrsRuntime runtime, IEventBus events)
{
    public T GetModel<T>() where T : class => services.GetRequiredService<T>();
    public T GetSystem<T>() where T : class => services.GetRequiredService<T>();

    public IDisposable RegisterEvent<T>(Action<T> handler) => events.Subscribe(handler);
    public Task SendCommandAsync(IRequest<Unit> command) => runtime.SendAsync(command).AsTask();
    public ValueTask<T> SendQueryAsync<T>(IRequest<T> query) => runtime.SendAsync(query);
}
