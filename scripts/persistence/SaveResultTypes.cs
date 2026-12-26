namespace MyShatteredPixelDungeon.scripts.persistence;

public enum SaveErrorCode
{
    None = 0,
    NotFound = 1,
    CorruptedFormat = 2,
    UnsupportedSchemaVersion = 3,
    UnsupportedRuleVersion = 4,
    ValidationFailed = 5,
    IoFailure = 6,
    UnstableSimulationBoundary = 7,
    InvalidSlotId = 8,
    RunAlreadyActive = 9
}

public sealed record SaveSlotSummary(
    string SlotId,
    Guid RunId,
    string HeroClassId,
    string HeroNameZh,
    int HeroLevel,
    int Depth,
    int Branch,
    int TurnCount,
    int Gold,
    int Hp,
    int MaxHp,
    long StateRevision,
    string SavedAtUtc,
    int Strength,
    int Exp,
    int MaxExp,
    int DeepestDepth,
    long Seed,
    int BaseStrength,
    long Shield,
    long GoldCollected,
    bool IncompleteGoldHistory,
    string? CustomSeed);

public sealed record SaveReadResult<T>(
    bool Success,
    SaveErrorCode ErrorCode,
    string DiagnosticMessage,
    T? Value = default)
{
    public static SaveReadResult<T> Ok(T value) =>
        new(true, SaveErrorCode.None, string.Empty, value);

    public static SaveReadResult<T> Fail(SaveErrorCode code, string diagnosticMessage) =>
        new(false, code, diagnosticMessage, default);
}

public sealed record SaveWriteResult(
    bool Success,
    SaveErrorCode ErrorCode,
    string DiagnosticMessage,
    SaveSlotSummary? Summary = null)
{
    public static SaveWriteResult Ok(SaveSlotSummary summary) =>
        new(true, SaveErrorCode.None, string.Empty, summary);

    public static SaveWriteResult Fail(SaveErrorCode code, string diagnosticMessage) =>
        new(false, code, diagnosticMessage, null);
}
