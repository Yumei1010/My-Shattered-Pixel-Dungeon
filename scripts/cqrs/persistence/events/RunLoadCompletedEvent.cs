using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.persistence;

namespace MyShatteredPixelDungeon.scripts.cqrs.persistence.events;

public sealed record RunLoadCompletedEvent(
    RequestId RequestId,
    RunId? RunId,
    string SlotId,
    bool Success,
    SaveErrorCode ErrorCode,
    DungeonViewSnapshot? Snapshot,
    string DiagnosticMessage);
