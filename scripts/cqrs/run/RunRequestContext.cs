using MyShatteredPixelDungeon.scripts.model.run;

namespace MyShatteredPixelDungeon.scripts.cqrs.run;

public sealed record RunRequestContext
{
    public required RunId RunId { get; init; }
    public required RequestId RequestId { get; init; }

    public bool IsValid => RunId.IsValid && RequestId.IsValid;

    public static RunRequestContext Create(RunId runId, RequestId requestId)
    {
        if (!runId.IsValid)
            throw new ArgumentException("A valid RunId is required.", nameof(runId));
        if (!requestId.IsValid)
            throw new ArgumentException("A valid RequestId is required.", nameof(requestId));

        return new RunRequestContext
        {
            RunId = runId,
            RequestId = requestId
        };
    }
}
