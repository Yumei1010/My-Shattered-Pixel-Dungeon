using MyShatteredPixelDungeon.scripts.world.generation;

namespace MyShatteredPixelDungeon.scripts.model.world;

/// <summary>受控生成的单局状态。只有成功生成的楼层才能成为下层前置。</summary>
public sealed class SewerPlacementRun(long seed)
{
    private readonly List<SewerPlacement> _floors = [];
    private int _visiting;
    public GhostPlacement? Quest { get; private set; }
    public int Deepest => _floors.Count;

    public SewerPlacement Visit(int depth, Func<PrizeRequest, PrizeResponse> respond,
        CancellationToken token = default)
    {
        if (Interlocked.Exchange(ref _visiting, 1) != 0)
            throw new InvalidOperationException("A floor visit is already in progress for this run.");
        try
        {
            token.ThrowIfCancellationRequested();
            if (depth is < 1 or > 5 || depth > Deepest + 1)
                throw new ArgumentOutOfRangeException(nameof(depth));
            if (depth <= Deepest) return _floors[depth - 1];

            var next = SewerFloorGenerator.PlaceNext(seed, depth, _floors.LastOrDefault()?.Generation,
                Quest is not null, respond, token);
            _floors.Add(next);
            Quest ??= next.Ghost;
            return next;
        }
        finally
        {
            Volatile.Write(ref _visiting, 0);
        }
    }
}
