using MyShatteredPixelDungeon.scripts.cqrs.run.query.result;
using MyShatteredPixelDungeon.scripts.model.run;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.events;

public sealed class RunStateChangedEvent
{
    public required RunId RunId { get; init; }
    public required RequestId RequestId { get; init; }
    public required long PreviousRevision { get; init; }
    public required long StateRevision { get; init; }
    public required RunSnapshotHeader Snapshot { get; init; }
}
