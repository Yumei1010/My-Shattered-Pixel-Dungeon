using GFramework.Core.Command;
using GFramework.Core.Extensions;
using GFramework.Core.SourceGenerators.Abstractions.Logging;
using MyShatteredPixelDungeon.scripts.system.run;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.command;

[Log]
public sealed partial class SuspendRunCommand(RunRequestContext context) : AbstractAsyncCommand
{
    private readonly RunRequestContext _context = context ?? throw new ArgumentNullException(nameof(context));

    protected override Task OnExecuteAsync()
    {
        var session = this.GetSystem<RunSessionSystem>()
                      ?? throw new InvalidOperationException("RunSessionSystem is not registered.");
        _log.Debug($"Dispatching SuspendRunCommand. RunId={_context.RunId}; RequestId={_context.RequestId}.");
        return session.SuspendRunToMenuAsync(_context);
    }
}
