using GFramework.Core.Command;
using GFramework.Core.Extensions;
using GFramework.Core.SourceGenerators.Abstractions.Logging;
using MyShatteredPixelDungeon.scripts.system.run;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.command;

[Log]
public sealed partial class BeginRunInitializationCommand(
    RequestId requestId,
    CancellationToken cancellationToken = default,
    long? rawRunSeed = null) : AbstractAsyncCommand
{
    protected override async Task OnExecuteAsync()
    {
        var system = this.GetSystem<RunSessionSystem>()
            ?? throw new InvalidOperationException("RunSessionSystem is not registered.");

        _log.Debug($"Dispatching BeginRunInitializationCommand. RequestId={requestId}.");
        await system.BeginRunInitializationAsync(requestId, cancellationToken, rawRunSeed).ConfigureAwait(false);
    }
}
