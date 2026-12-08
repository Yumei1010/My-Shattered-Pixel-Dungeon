using GFramework.Core.Abstractions.Command;
using GFramework.Core.Abstractions.Logging;
using GFramework.Core.Abstractions.Rule;
using GFramework.Core.Extensions;

namespace MyShatteredPixelDungeon.scripts.framework.command;

public static class CommandDispatchExtensions
{
    // Godot 同步信号回调的最终异常观察者；可 await 的调用方直接使用 SendCommandAsync。
    public static async void SendCommandDetached(this IContextAware owner, IAsyncCommand command, ILogger logger)
    {
        try
        {
            logger.Debug($"Dispatching command: {command.GetType().Name}.");
            await owner.SendCommandAsync(command);
            logger.Debug($"Completed command: {command.GetType().Name}.");
        }
        catch (Exception exception)
        {
            logger.Error($"Failed to execute command: {command.GetType().Name}.", exception);
        }
    }
}
