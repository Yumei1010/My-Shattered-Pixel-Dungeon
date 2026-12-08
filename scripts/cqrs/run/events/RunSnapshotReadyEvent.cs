using MyShatteredPixelDungeon.scripts.cqrs.run.query.result;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.events;

public sealed class RunSnapshotReadyEvent
{
    public required RequestId RequestId { get; init; }
    public required RunSnapshotQueryResult Result { get; init; }
}
