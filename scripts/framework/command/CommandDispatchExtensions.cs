using GFramework.Cqrs.Abstractions.Cqrs;
using Godot;
using Microsoft.Extensions.Logging;
using MyShatteredPixelDungeon.global;

namespace MyShatteredPixelDungeon.scripts.framework.command;

public static class CommandDispatchExtensions
{
    // 同步信号回调在这里观察异步异常。先捕获本次会话的分发器和日志，避免跨局访问。
    public static async void SendCommandDetached<T>(this T owner, IRequest<Unit> command) where T : Node
    {
        ILogger<T>? logger = null;
        var name = command.GetType().Name;
        try
        {
            var architecture = GameEntryPoint.Architecture;
            logger = architecture.Logger<T>();
            logger.LogDebug("Dispatching command: {Command}.", name);
            await architecture.Requests.SendAsync(command);
            logger.LogDebug("Completed command: {Command}.", name);
        }
        catch (Exception exception)
        {
            if (logger is null)
                GD.PushError($"Failed to dispatch command {name}: {exception}");
            else
                logger.LogError(exception, "Failed to execute command: {Command}.", name);
        }
    }
}
