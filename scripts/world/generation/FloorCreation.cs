using MyShatteredPixelDungeon.scripts.model.world;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.world.generation;

public readonly record struct FloorCreation(FloorId Id, long Seed, IRandomStream Random, CancellationToken Token)
{
    // 区域初始化只执行一次。各次尝试共用楼层流，成功返回前不发布候选。
    public static TResult Run<TPlan, TResult>(long rootSeed, FloorId id, RuleRandomContext context,
        Func<FloorCreation, TPlan> initialize, Func<FloorCreation, TPlan, TResult?> build,
        int maxAttempts, CancellationToken token = default) where TResult : class
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxAttempts, 1);
        token.ThrowIfCancellationRequested();
        long seed = FloorSeedRules.ForFloor(rootSeed, id);
        using var scope = context.PushSeed(seed);
        var creation = new FloorCreation(id, seed, context, token);
        var plan = initialize(creation);
        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            token.ThrowIfCancellationRequested();
            var candidate = build(creation, plan);
            token.ThrowIfCancellationRequested();
            if (candidate is not null) return candidate;
        }
        throw new InvalidOperationException($"Floor {id} (seed {seed}) failed after {maxAttempts} attempts.");
    }
}
