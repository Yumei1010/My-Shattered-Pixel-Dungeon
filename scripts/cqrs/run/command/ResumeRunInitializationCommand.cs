using GFramework.Core.Command;
using GFramework.Core.Extensions;
using GFramework.Core.SourceGenerators.Abstractions.Logging;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.world;
using MyShatteredPixelDungeon.scripts.system.run;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.command;

[Log]
public sealed partial class ResumeRunInitializationCommand(
    RequestId requestId,
    RunId restoredRunId,
    long restoredRevision,
    FloorId? restoredFloorId = null,
    IReadOnlyList<FloorId>? visitedFloors = null,
    long nextActionSequence = 1,
    CancellationToken cancellationToken = default,
    RandomStackState? restoredRandomState = null) : AbstractAsyncCommand
{
    protected override async Task OnExecuteAsync()
    {
        var system = this.GetSystem<RunSessionSystem>()
            ?? throw new InvalidOperationException("RunSessionSystem is not registered.");

        _log.Debug($"Dispatching ResumeRunInitializationCommand. RequestId={requestId}; RestoredRunId={restoredRunId}.");
        await system.ResumeRunInitializationAsync(
            requestId,
            restoredRunId,
            restoredRevision,
            restoredFloorId,
            visitedFloors,
            nextActionSequence,
            cancellationToken,
            restoredRandomState).ConfigureAwait(false);
    }
}
