using MyShatteredPixelDungeon.scripts.cqrs.run;

namespace MyShatteredPixelDungeon.scripts.system.run;

public sealed record RunOperationOutcome
{
    public required RunRequestStatus Status { get; init; }
    public required string ReasonCode { get; init; }
    public bool StateChanged { get; init; }
    public bool TimeConsumed { get; init; }
    public string DiagnosticMessage { get; init; } = string.Empty;

    public static RunOperationOutcome Accepted(bool stateChanged = true, bool timeConsumed = false, string diagnosticMessage = "") => new()
    {
        Status = RunRequestStatus.Accepted,
        ReasonCode = RunReasonCodes.None,
        StateChanged = stateChanged,
        TimeConsumed = timeConsumed,
        DiagnosticMessage = diagnosticMessage
    };

    public static RunOperationOutcome Rejected(string reasonCode, string diagnosticMessage, bool stateChanged = false, bool timeConsumed = false) => new()
    {
        Status = RunRequestStatus.Rejected,
        ReasonCode = reasonCode,
        StateChanged = stateChanged,
        TimeConsumed = timeConsumed,
        DiagnosticMessage = diagnosticMessage
    };

    public static RunOperationOutcome Cancelled(string diagnosticMessage = "Operation cancelled before state mutation.") => new()
    {
        Status = RunRequestStatus.Cancelled,
        ReasonCode = RunReasonCodes.RequestCancelled,
        StateChanged = false,
        TimeConsumed = false,
        DiagnosticMessage = diagnosticMessage
    };
}
