using MyShatteredPixelDungeon.scripts.model.run;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.query.result;

/// <summary>
/// 显式区分无局（NoRun）与有效局快照头，避免伪造 RunId 或 depth=0 楼层。
/// </summary>
public sealed record RunSnapshotQueryResult
{
    public required bool HasRun { get; init; }
    public required RunLifecycle Lifecycle { get; init; }
    public RunSnapshotHeader? Header { get; init; }

    public static RunSnapshotQueryResult None() => new()
    {
        HasRun = false,
        Lifecycle = RunLifecycle.NoRun,
        Header = null
    };

    public static RunSnapshotQueryResult FromHeader(RunSnapshotHeader header)
    {
        ArgumentNullException.ThrowIfNull(header);
        return new RunSnapshotQueryResult
        {
            HasRun = true,
            Lifecycle = header.Lifecycle,
            Header = header
        };
    }
}
