using GFramework.Cqrs.Abstractions.Cqrs;
using Microsoft.Extensions.DependencyInjection;
using MyShatteredPixelDungeon.scripts.module;

namespace MyShatteredPixelDungeon.Tests.application;

public sealed class RequestRegistrationTests
{
    [Fact]
    public async Task EachPublicGameRequestResolvesOneHandler()
    {
        await using var host = ApplicationTestArchitecture.Create();
        await host.InitializeAsync();
        // 只在测试中枚举公开请求。游戏运行时按模块注册，不扫描程序集。
        var requests = from type in typeof(ApplicationModule).Assembly.GetExportedTypes()
                       where !type.IsAbstract
                       from contract in type.GetInterfaces()
                       where contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(IRequest<>)
                       select (type, response: contract.GenericTypeArguments[0]);

        Assert.NotEmpty(requests);
        foreach (var (request, response) in requests)
        {
            var handler = typeof(IRequestHandler<,>).MakeGenericType(request, response);
            Assert.Single(host.Services.GetServices(handler));
        }
    }
}
