using System.Collections.Immutable;

namespace MyShatteredPixelDungeon.scripts.world.random;

public sealed class RuleRandomContext : IRandomStream
{
    private readonly List<FrameEntry> _frames;

    public RuleRandomContext(long rawRunSeed)
    {
        RootSeed = rawRunSeed;
        _frames = [new FrameEntry(new JavaRandomStream(rawRunSeed))];
    }

    public long RootSeed { get; private set; }
    public int Depth => _frames.Count;

    public IDisposable PushSeed(long rawSeed)
    {
        var frame = new FrameEntry(new JavaRandomStream(rawSeed));
        _frames.Add(frame);
        return new ScopeLease(this, frame);
    }

    public RandomStackState CaptureStack()
    {
        var builder = ImmutableArray.CreateBuilder<RandomStreamState>(_frames.Count);
        for (var i = 0; i < _frames.Count; i++)
            builder.Add(_frames[i].Stream.Capture());

        return new RandomStackState(
            Java48RandomCore.CurrentSchemaVersion,
            Java48RandomCore.FormatInt64Hex(RootSeed),
            builder.MoveToImmutable());
    }

    public RandomStackState CaptureForSave()
    {
        if (_frames.Count != 1)
        {
            throw new InvalidOperationException(
                $"Cannot capture save state while nested random scopes are active (Depth={_frames.Count}; safepoint requires Depth=1).");
        }

        return CaptureStack();
    }

    public void RestoreStack(RandomStackState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        // 活动 scope 下先于 payload 校验拒绝，避免静默丢弃嵌套作用域。
        if (_frames.Count != 1)
        {
            throw new InvalidOperationException(
                $"Cannot restore random stack while nested random scopes are active (Depth={_frames.Count}; safepoint requires Depth=1).");
        }

        Java48RandomCore.ParseAndValidateSaveStackState(
            state,
            nameof(state),
            out var parsedRootSeed,
            out var parsedState48,
            out var parsedAdvanceCount);

        _frames[0] = new FrameEntry(new JavaRandomStream(parsedState48, parsedAdvanceCount));
        RootSeed = parsedRootSeed;
    }

    public int NextInt() => CurrentStream.NextInt();
    public int NextInt(int exclusiveMax) => CurrentStream.NextInt(exclusiveMax);
    public int NextInt(int min, int exclusiveMax) => CurrentStream.NextInt(min, exclusiveMax);
    public int IntRange(int min, int inclusiveMax) => CurrentStream.IntRange(min, inclusiveMax);
    public int NormalIntRange(int min, int inclusiveMax) => CurrentStream.NormalIntRange(min, inclusiveMax);
    internal long PeekLong() => CurrentStream.PeekLong();
    public long NextLong() => CurrentStream.NextLong();
    public float NextFloat() => CurrentStream.NextFloat();
    public float NextFloat(float max) => CurrentStream.NextFloat(max);
    public float NextFloat(float min, float max) => CurrentStream.NextFloat(min, max);
    public float NormalFloat(float min, float max) => CurrentStream.NormalFloat(min, max);

    private JavaRandomStream CurrentStream => _frames[^1].Stream;

    private void PopFrame(FrameEntry expectedTop)
    {
        if (_frames.Count <= 1 || !ReferenceEquals(_frames[^1], expectedTop))
        {
            throw new InvalidOperationException(
                "Random scope leases must be disposed in strict LIFO order; dispose inner scopes before closing an outer scope.");
        }

        _frames.RemoveAt(_frames.Count - 1);
    }

    private sealed class FrameEntry(JavaRandomStream stream)
    {
        public JavaRandomStream Stream { get; } = stream;
    }

    private sealed class ScopeLease(RuleRandomContext owner, FrameEntry frame) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed)
                return;

            owner.PopFrame(frame);
            _disposed = true;
        }
    }
}
