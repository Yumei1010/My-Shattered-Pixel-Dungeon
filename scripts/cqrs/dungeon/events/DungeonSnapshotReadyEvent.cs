using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.model.run;

namespace MyShatteredPixelDungeon.scripts.cqrs.dungeon.events;

public sealed record DungeonSnapshotReadyEvent(
    RequestId RequestId,
    RunId? RunId,
    long StateRevision,
    DungeonViewSnapshot? Snapshot);
