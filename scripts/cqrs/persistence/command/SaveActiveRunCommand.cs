using GFramework.Core.Command;
using GFramework.Core.Extensions;
using GFramework.Core.SourceGenerators.Abstractions.Logging;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.system.persistence;

namespace MyShatteredPixelDungeon.scripts.cqrs.persistence.command;

[Log]
public sealed partial class SaveActiveRunCommand(
    RunRequestContext context,
    string slotId = SaveFormatConstants.DefaultSlotId) : AbstractAsyncCommand
{
    private readonly RunRequestContext _context = context ?? throw new ArgumentNullException(nameof(context));
    private readonly string _slotId = slotId;

    protected override Task OnExecuteAsync()
    {
        var persistence = this.GetSystem<RunPersistenceSystem>()
                          ?? throw new InvalidOperationException("RunPersistenceSystem is not registered.");
        _log.Debug($"Dispatching SaveActiveRunCommand. RunId={_context.RunId}; RequestId={_context.RequestId}; SlotId={_slotId}.");
        return persistence.SaveActiveRunAsync(_context, _slotId);
    }
}
