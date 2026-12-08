using System.Collections.Immutable;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;
using MyShatteredPixelDungeon.scripts.model.world;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.query.result;

public sealed record RunSnapshotHeader
{
    public required RunId RunId { get; init; }
    public required long StateRevision { get; init; }
    public required RunLifecycle Lifecycle { get; init; }
    public required FloorId? CurrentFloorId { get; init; }
    public ImmutableArray<FloorId> VisitedFloors { get; init; } = ImmutableArray<FloorId>.Empty;
    public ActionId? PendingActionId { get; init; }
    public string? EndReasonCode { get; init; }
    public string? FaultReasonCode { get; init; }
    public string? FaultStage { get; init; }

    public bool Equals(RunSnapshotHeader? other)
    {
        if (ReferenceEquals(this, other)) return true;
        if (other is null) return false;

        return RunId == other.RunId
               && StateRevision == other.StateRevision
               && Lifecycle == other.Lifecycle
               && CurrentFloorId == other.CurrentFloorId
               && PendingActionId == other.PendingActionId
               && string.Equals(EndReasonCode, other.EndReasonCode, StringComparison.Ordinal)
               && string.Equals(FaultReasonCode, other.FaultReasonCode, StringComparison.Ordinal)
               && string.Equals(FaultStage, other.FaultStage, StringComparison.Ordinal)
               && VisitedFloors.SequenceEqual(other.VisitedFloors);
    }

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(RunId);
        hash.Add(StateRevision);
        hash.Add(Lifecycle);
        hash.Add(CurrentFloorId);
        hash.Add(PendingActionId);
        hash.Add(EndReasonCode, StringComparer.Ordinal);
        hash.Add(FaultReasonCode, StringComparer.Ordinal);
        hash.Add(FaultStage, StringComparer.Ordinal);
        foreach (var floor in VisitedFloors)
            hash.Add(floor);

        return hash.ToHashCode();
    }
}
