using GFramework.Core.Command;
using GFramework.Core.Extensions;
using GFramework.Core.SourceGenerators.Abstractions.Logging;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.system.persistence;

namespace MyShatteredPixelDungeon.scripts.cqrs.persistence.command;

[Log]
public sealed partial class QuerySaveSlotSummaryCommand(
    RequestId requestId,
    string slotId = SaveFormatConstants.DefaultSlotId) : AbstractAsyncCommand
{
    protected override Task OnExecuteAsync()
    {
        var persistence = this.GetSystem<RunPersistenceSystem>()
                          ?? throw new InvalidOperationException("RunPersistenceSystem is not registered.");
        _log.Debug($"Dispatching QuerySaveSlotSummaryCommand. RequestId={requestId}; SlotId={slotId}.");
        return persistence.QuerySaveSlotSummaryAsync(requestId, slotId);
    }
}
