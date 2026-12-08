using GFramework.Core.Command;
using GFramework.Core.Extensions;
using GFramework.Core.SourceGenerators.Abstractions.Logging;
using MyShatteredPixelDungeon.scripts.system.application;

namespace MyShatteredPixelDungeon.scripts.cqrs.application.command;

[Log]
public sealed partial class RequestProjectStatusCommand(Guid requestId) : AbstractAsyncCommand
{
    protected override async Task OnExecuteAsync()
    {
        if (requestId == Guid.Empty)
            throw new ArgumentException("A non-empty request ID is required.", nameof(requestId));

        var system = this.GetSystem<ProjectStatusSystem>()
            ?? throw new InvalidOperationException("ProjectStatusSystem is not registered.");
        _log.Debug($"Requesting project status. RequestId={requestId:N}.");
        await system.PublishAsync(requestId).ConfigureAwait(false);
        _log.Debug($"Published project status. RequestId={requestId:N}.");
    }
}
