using System.Globalization;
using MyShatteredPixelDungeon.scripts.model.world;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.Tests.random;

public sealed class RandomStreamContractTests
{
    private const string ExpectedAlgorithmId = "spd-java48-mx3-v1";

    private static ulong GetAdvanceCount(JavaRandomStream stream) =>
        ulong.Parse(stream.Capture().AdvanceCountHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    [Fact]
    public void ARNG02_AdvanceCountTracksExactUnderlyingNextBitsTransitions()
    {
        var stream = new JavaRandomStream(123456789L);
        Assert.Equal(0UL, GetAdvanceCount(stream));

        // 非正 bound 与空区间 NextInt 不推进计数；Capture 也不推进计数。
        Assert.Equal(0, stream.NextInt(0));
        Assert.Equal(0, stream.NextInt(-1));
        Assert.Equal(0, stream.NextInt(int.MinValue));
        Assert.Equal(42, stream.NextInt(42, 42));
        _ = stream.Capture();
        Assert.Equal(0UL, GetAdvanceCount(stream));

        _ = stream.NextInt();
        Assert.Equal(1UL, GetAdvanceCount(stream));

        Assert.Equal(0, stream.NextInt(1));
        Assert.Equal(2UL, GetAdvanceCount(stream));

        _ = stream.NextInt(16);
        Assert.Equal(3UL, GetAdvanceCount(stream));

        Assert.Equal(7, stream.IntRange(7, 7));
        Assert.Equal(4UL, GetAdvanceCount(stream));

        _ = stream.NextFloat();
        Assert.Equal(5UL, GetAdvanceCount(stream));

        Assert.Equal(0f, stream.NextFloat(0f));
        Assert.Equal(6UL, GetAdvanceCount(stream));

        Assert.Equal(5f, stream.NextFloat(5f, 5f));
        Assert.Equal(7UL, GetAdvanceCount(stream));

        _ = stream.NextLong();
        Assert.Equal(9UL, GetAdvanceCount(stream));

        Assert.Equal(7, stream.NormalIntRange(7, 7));
        Assert.Equal(11UL, GetAdvanceCount(stream));

        Assert.Equal(5f, stream.NormalFloat(5f, 5f));
        Assert.Equal(13UL, GetAdvanceCount(stream));

        // 大 bound 拒绝采样计数必须记录实际 next(31) 次数：seed=2, bound=1073741825 依次消费 [2, 1, 3]。
        var rejectionStream = new JavaRandomStream(2L);
        var draw1 = rejectionStream.NextInt(1073741825);
        Assert.Equal(261183522, draw1);
        Assert.Equal(2UL, GetAdvanceCount(rejectionStream));

        var draw2 = rejectionStream.NextInt(1073741825);
        Assert.Equal(817658223, draw2);
        Assert.Equal(3UL, GetAdvanceCount(rejectionStream));

        var draw3 = rejectionStream.NextInt(1073741825);
        Assert.Equal(525950130, draw3);
        Assert.Equal(6UL, GetAdvanceCount(rejectionStream));
    }

    [Fact]
    public void ARNG06_AdvanceCountOverflowIsAtomicAcrossSimpleCompoundAndRejectionCalls()
    {
        // 1. 计数已满（ulong.MaxValue）：非正 NextInt 与相等区间 NextInt 仍成功且不消费；其余消费调用全部原子抛 OverflowException。
        var fullState = new RandomStreamState(ExpectedAlgorithmId, "123456789ABC", "FFFFFFFFFFFFFFFF");
        var fullStream = new JavaRandomStream(0L);
        fullStream.Restore(fullState);

        Assert.Equal(0, fullStream.NextInt(0));
        Assert.Equal(0, fullStream.NextInt(-99));
        Assert.Equal(0, fullStream.NextInt(int.MinValue));
        Assert.Equal(-12, fullStream.NextInt(-12, -12));
        Assert.Equal(fullState, fullStream.Capture());

        Assert.Throws<OverflowException>(() => fullStream.NextInt());
        Assert.Equal(fullState, fullStream.Capture());
        Assert.Throws<OverflowException>(() => fullStream.NextInt(1));
        Assert.Equal(fullState, fullStream.Capture());
        Assert.Throws<OverflowException>(() => fullStream.IntRange(5, 5));
        Assert.Equal(fullState, fullStream.Capture());
        Assert.Throws<OverflowException>(() => fullStream.NormalIntRange(5, 5));
        Assert.Equal(fullState, fullStream.Capture());
        Assert.Throws<OverflowException>(() => fullStream.NextLong());
        Assert.Equal(fullState, fullStream.Capture());
        Assert.Throws<OverflowException>(() => fullStream.NextFloat());
        Assert.Equal(fullState, fullStream.Capture());
        Assert.Throws<OverflowException>(() => fullStream.NextFloat(0f));
        Assert.Equal(fullState, fullStream.Capture());
        Assert.Throws<OverflowException>(() => fullStream.NextFloat(5f, 5f));
        Assert.Equal(fullState, fullStream.Capture());
        Assert.Throws<OverflowException>(() => fullStream.NormalFloat(5f, 5f));
        Assert.Equal(fullState, fullStream.Capture());

        // 2. 计数距上限仅余 1 次（ulong.MaxValue - 1）：需要 2 次的复合采样抛 OverflowException 且不留下半次推进。
        var oneLeftState = new RandomStreamState(ExpectedAlgorithmId, "123456789ABC", "FFFFFFFFFFFFFFFE");
        var oneLeftStream = new JavaRandomStream(0L);
        oneLeftStream.Restore(oneLeftState);

        Assert.Throws<OverflowException>(() => oneLeftStream.NextLong());
        Assert.Equal(oneLeftState, oneLeftStream.Capture());
        Assert.Throws<OverflowException>(() => oneLeftStream.NormalIntRange(0, 10));
        Assert.Equal(oneLeftState, oneLeftStream.Capture());
        Assert.Throws<OverflowException>(() => oneLeftStream.NormalFloat(0f, 10f));
        Assert.Equal(oneLeftState, oneLeftStream.Capture());

        // 3. 拒绝采样重试中途溢出：seed=2 首次 NextInt(1073741825) 需 2 次，第 3 次调用需 3 次；
        //    分别在剩余 1 次和剩余 2 次时调用，必须完整回退到调用前状态与计数。
        var seed2Initial = new JavaRandomStream(2L).Capture();
        var twoAttemptNeedState = seed2Initial with { AdvanceCountHex = "FFFFFFFFFFFFFFFE" };
        var rejectStream1 = new JavaRandomStream(0L);
        rejectStream1.Restore(twoAttemptNeedState);

        Assert.Throws<OverflowException>(() => rejectStream1.NextInt(1073741825));
        Assert.Equal(twoAttemptNeedState, rejectStream1.Capture());

        var probeBeforeThird = new JavaRandomStream(2L);
        _ = probeBeforeThird.NextInt(1073741825);
        _ = probeBeforeThird.NextInt(1073741825);
        var threeAttemptNeedState = probeBeforeThird.Capture() with { AdvanceCountHex = "FFFFFFFFFFFFFFFD" };
        var rejectStream2 = new JavaRandomStream(0L);
        rejectStream2.Restore(threeAttemptNeedState);

        Assert.Throws<OverflowException>(() => rejectStream2.NextInt(1073741825));
        Assert.Equal(threeAttemptNeedState, rejectStream2.Capture());

        // 同一位置若改给足 3 次余量，则成功且精准落在 ulong.MaxValue。
        var exactFitState = threeAttemptNeedState with { AdvanceCountHex = "FFFFFFFFFFFFFFFC" };
        rejectStream2.Restore(exactFitState);
        Assert.Equal(525950130, rejectStream2.NextInt(1073741825));
        Assert.Equal("FFFFFFFFFFFFFFFF", rejectStream2.Capture().AdvanceCountHex);
    }

    [Fact]
    public void InvalidSamplingAndFloorDomains_RejectBeforeAnyConsumption()
    {
        var stream = new JavaRandomStream(98765L);
        var before = stream.Capture();

        // 整数区间非法参数与跨度溢出。
        Assert.Throws<ArgumentOutOfRangeException>(() => stream.NextInt(10, 9));
        Assert.Throws<ArgumentOutOfRangeException>(() => stream.NextInt(int.MinValue, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => stream.NextInt(-1, int.MaxValue));
        Assert.Throws<ArgumentOutOfRangeException>(() => stream.IntRange(10, 9));
        Assert.Throws<ArgumentOutOfRangeException>(() => stream.IntRange(0, int.MaxValue));
        Assert.Throws<ArgumentOutOfRangeException>(() => stream.IntRange(int.MinValue, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => stream.NormalIntRange(10, 9));
        Assert.Throws<ArgumentOutOfRangeException>(() => stream.NormalIntRange(0, int.MaxValue));
        Assert.Throws<ArgumentOutOfRangeException>(() => stream.NormalIntRange(int.MinValue, -1));

        // 浮点非法参数（NaN / Infinity / 负上界 / 反向区间 / Single 跨度溢出 Infinity）。
        Assert.Throws<ArgumentOutOfRangeException>(() => stream.NextFloat(float.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => stream.NextFloat(float.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => stream.NextFloat(float.NegativeInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => stream.NextFloat(-0.0001f));

        Assert.Throws<ArgumentOutOfRangeException>(() => stream.NextFloat(float.NaN, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => stream.NextFloat(0f, float.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => stream.NextFloat(float.NegativeInfinity, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => stream.NextFloat(0f, float.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => stream.NextFloat(5f, 4f));
        Assert.Throws<ArgumentOutOfRangeException>(() => stream.NextFloat(-float.MaxValue, float.MaxValue));

        Assert.Throws<ArgumentOutOfRangeException>(() => stream.NormalFloat(float.NaN, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => stream.NormalFloat(0f, float.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => stream.NormalFloat(5f, 4f));
        Assert.Throws<ArgumentOutOfRangeException>(() => stream.NormalFloat(-float.MaxValue, float.MaxValue));

        Assert.Equal(before, stream.Capture());

        // FloorSeedRules 有效域：depth 1..30、branch >= 0、depth + 30*branch <= int.MaxValue。
        Assert.Throws<ArgumentOutOfRangeException>(() => FloorSeedRules.ForFloor(0L, default));
        Assert.Throws<ArgumentOutOfRangeException>(() => FloorSeedRules.ForFloor(0L, new FloorId(-1, 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => FloorSeedRules.ForFloor(0L, FloorId.Create(31, 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => FloorSeedRules.ForFloor(0L, new FloorId(1, -1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => FloorSeedRules.ForFloor(0L, FloorId.Create(8, 71582788)));
        Assert.Throws<ArgumentOutOfRangeException>(() => FloorSeedRules.ForFloor(0L, FloorId.Create(1, 71582789)));
        Assert.Throws<ArgumentOutOfRangeException>(() => FloorSeedRules.ForFloor(0L, FloorId.Create(1, int.MaxValue)));
    }

    [Fact]
    public void StreamRestore_AcceptsZeroStateWithoutReScramblingAndRejectsMalformedState()
    {
        var stream = new JavaRandomStream(1234L);

        // State48 = 0 合法且不再次 scramble：(0 * 0x5DEECE66D + 0xB) >> 16 == 0。
        var zeroState = new RandomStreamState(ExpectedAlgorithmId, "000000000000", "0000000000000000");
        stream.Restore(zeroState);
        Assert.Equal(zeroState, stream.Capture());
        Assert.Equal(0, stream.NextInt());
        Assert.Equal("00000000000B", stream.Capture().State48Hex);
        Assert.Equal("0000000000000001", stream.Capture().AdvanceCountHex);

        var snapshotBeforeInvalid = stream.Capture();

        Assert.Throws<ArgumentNullException>(() => stream.Restore(null!));
        Assert.Throws<ArgumentException>(() => stream.Restore(new RandomStreamState("other-algo", "000000000000", "0000000000000000")));
        Assert.Throws<ArgumentException>(() => stream.Restore(new RandomStreamState(ExpectedAlgorithmId, "00000000000a", "0000000000000000")));
        Assert.Throws<ArgumentException>(() => stream.Restore(new RandomStreamState(ExpectedAlgorithmId, "00000000000", "0000000000000000")));
        Assert.Throws<ArgumentException>(() => stream.Restore(new RandomStreamState(ExpectedAlgorithmId, "0000000000000", "0000000000000000")));
        Assert.Throws<ArgumentException>(() => stream.Restore(new RandomStreamState(ExpectedAlgorithmId, "00000000000G", "0000000000000000")));
        Assert.Throws<ArgumentException>(() => stream.Restore(new RandomStreamState(ExpectedAlgorithmId, "000000000000", "000000000000000a")));
        Assert.Throws<ArgumentException>(() => stream.Restore(new RandomStreamState(ExpectedAlgorithmId, "000000000000", "000000000000001")));

        Assert.Equal(snapshotBeforeInvalid, stream.Capture());
    }
}
