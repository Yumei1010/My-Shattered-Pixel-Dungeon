using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.cqrs.run;

namespace MyShatteredPixelDungeon.scripts.cqrs.persistence.events;

public sealed record SaveSlotSummaryReadyEvent(
    RequestId RequestId,
    string SlotId,
    bool HasSave,
    SaveErrorCode ErrorCode,
    SaveSlotSummary? Summary,
    string DiagnosticMessage);
