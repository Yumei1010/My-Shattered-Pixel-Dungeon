using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.persistence;

namespace MyShatteredPixelDungeon.scripts.cqrs.persistence.events;

public sealed record RunSaveCompletedEvent(
    RequestId RequestId,
    RunId? RunId,
    string SlotId,
    bool Success,
    SaveErrorCode ErrorCode,
    SaveSlotSummary? Summary,
    string DiagnosticMessage);
