using GFramework.Core.Command;
using GFramework.Core.Extensions;
using GFramework.Core.SourceGenerators.Abstractions.Logging;
using MyShatteredPixelDungeon.scripts.system.run;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.command;

[Log]
public sealed partial class EndRunCommand(
    RunRequestContext context,
    string endReasonCode,
    CancellationToken cancellationToken = default) : AbstractAsyncCommand
{
    protected override async Task OnExecuteAsync()
    {
        var system = this.GetSystem<RunSessionSystem>()
            ?? throw new InvalidOperationException("RunSessionSystem is not registered.");

        _log.Debug($"Dispatching EndRunCommand. RunId={context?.RunId}; RequestId={context?.RequestId}; EndReason={endReasonCode}.");
        await system.EndRunAsync(context!, endReasonCode, cancellationToken).ConfigureAwait(false);
    }
}
