using GFramework.Core.Command;
using GFramework.Core.Extensions;
using GFramework.Core.SourceGenerators.Abstractions.Logging;
using MyShatteredPixelDungeon.scripts.system.run;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.command;

[Log]
public sealed partial class CompleteRunActionCommand(
    RunActionRequestContext context,
    CancellationToken cancellationToken = default) : AbstractAsyncCommand
{
    protected override async Task OnExecuteAsync()
    {
        var system = this.GetSystem<RunSessionSystem>()
            ?? throw new InvalidOperationException("RunSessionSystem is not registered.");

        _log.Debug($"Dispatching CompleteRunActionCommand. RunId={context?.RunId}; RequestId={context?.RequestId}; ActionId={context?.ActionId}.");
        await system.CompleteActionAsync(context!, cancellationToken).ConfigureAwait(false);
    }
}
