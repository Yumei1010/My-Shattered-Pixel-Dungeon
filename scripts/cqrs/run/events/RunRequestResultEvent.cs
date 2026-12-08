using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.events;

public sealed class RunRequestResultEvent
{
    public required RunId? RunId { get; init; }
    public required RequestId RequestId { get; init; }
    public required RunRequestStatus Status { get; init; }
    public required string ReasonCode { get; init; }
    public required long StateRevision { get; init; }
    public bool StateChanged { get; init; }
    public bool TimeConsumed { get; init; }
    public ActionId? ActionId { get; init; }
    public string DiagnosticMessage { get; init; } = string.Empty;
}
