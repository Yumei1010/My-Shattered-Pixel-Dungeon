using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.Tests.random;

public sealed class RuleRandomContextAndCodecTests
{
    private const string ExpectedAlgorithmId = "spd-java48-mx3-v1";

    [Fact]
    public void ARNG03_ScopesEnforceStrictLifoRetryOnOutOfOrderExceptionSafetyAndIdempotentOldLeases()
    {
        var baseline = new RuleRandomContext(500L);
        var context = new RuleRandomContext(500L);

        // 1. 单层与两层嵌套后父源序列与无子源基线完全一致。
        var expectedBefore = baseline.NextLong();
        Assert.Equal(expectedBefore, context.NextLong());

        var outer = context.PushSeed(1001L);
        Assert.Equal(2, context.Depth);
        var outerDraw1 = context.NextInt(1000);

        var inner = context.PushSeed(2002L);
        Assert.Equal(3, context.Depth);
        _ = context.NextLong();

        // 2. 越序 Dispose 必须抛 InvalidOperationException，且栈、流和 outer lease 全部不变，关闭内层后可重试成功。
        var stackBeforeOutOfOrder = context.CaptureStack();
        Assert.Equal(3, stackBeforeOutOfOrder.Frames.Length);
        Assert.Throws<InvalidOperationException>(() => outer.Dispose());
        Assert.Equal(3, context.Depth);
        Assert.Equal(stackBeforeOutOfOrder, context.CaptureStack());

        inner.Dispose();
        Assert.Equal(2, context.Depth);
        // 重复释放 inner 无副作用且不弹出 outer。
        inner.Dispose();
        Assert.Equal(2, context.Depth);

        // outer 仍在栈顶且继续自身序列。
        var expectedOuterReference = new JavaRandomStream(1001L);
        Assert.Equal(outerDraw1, expectedOuterReference.NextInt(1000));
        Assert.Equal(expectedOuterReference.NextInt(1000), context.NextInt(1000));

        // 重试释放 outer 成功。
        outer.Dispose();
        Assert.Equal(1, context.Depth);

        // 3. 异常退出嵌套 scope 仍通过 using 正确退栈，不污染父流。
        Assert.Throws<InvalidOperationException>((Action)(() =>
        {
            using var throwingScope = context.PushSeed(3003L);
            Assert.Equal(2, context.Depth);
            _ = context.NextLong();
            throw new InvalidOperationException("Simulated rule failure inside nested scope.");
        }));
        Assert.Equal(1, context.Depth);

        // 4. 父流接续与无子源基线逐值一致。
        for (var i = 0; i < 16; i++)
            Assert.Equal(baseline.NextLong(), context.NextLong());

        // 5. RestoreStack 后重新压入新 scope，对旧已关闭 lease 再次调用 Dispose 必须无效且不能弹出新帧。
        var saved = context.CaptureForSave();
        context.RestoreStack(saved);
        using (var freshScope = context.PushSeed(4004L))
        {
            Assert.Equal(2, context.Depth);
            outer.Dispose();
            inner.Dispose();
            Assert.Equal(2, context.Depth);
        }

        Assert.Equal(1, context.Depth);
    }

    [Fact]
    public void ARNG04_SaveJsonRestoreRoundTripMatchesOver1000MixedStepsAndSnapshotsAreImmutable()
    {
        const long extremeNegativeSeed = long.MinValue + 123456789L;
        var original = new RuleRandomContext(extremeNegativeSeed);

        // 先推进一段混合历史（包含拒绝采样与负数根种子）。
        for (var i = 0; i < 37; i++)
        {
            _ = original.NextInt();
            _ = original.NextInt(1073741825);
            _ = original.NextLong();
            _ = original.NormalIntRange(-15, 25);
            _ = original.NormalFloat(-3.5f, 7.25f);
        }

        var saved = original.CaptureForSave();
        var json = RandomStateCodec.Serialize(saved);
        var roundTripped = RandomStateCodec.Deserialize(json);

        Assert.Equal(saved, roundTripped);
        Assert.NotSame(saved, roundTripped);
        Assert.Equal(unchecked((ulong)extremeNegativeSeed).ToString("X16", CultureInfo.InvariantCulture), roundTripped.RootSeedHex);
        Assert.Equal(1, roundTripped.SchemaVersion);
        Assert.Single(roundTripped.Frames);

        // 验证 ImmutableArray 不可被外部强转修改。
        var framesAsList = (IList<RandomStreamState>)roundTripped.Frames;
        Assert.Throws<NotSupportedException>(() => framesAsList[0] = new RandomStreamState(ExpectedAlgorithmId, "000000000000", "0000000000000000"));

        // 恢复到一个初始完全不同的新 Context。
        var restored = new RuleRandomContext(42L);
        _ = restored.NextLong();
        restored.RestoreStack(roundTripped);
        Assert.Equal(extremeNegativeSeed, restored.RootSeed);
        Assert.Equal(saved, restored.CaptureForSave());

        // 连续 1,050 步混合采样逐值/逐位完全一致。
        for (var step = 0; step < 150; step++)
        {
            Assert.Equal(original.NextInt(), restored.NextInt());
            Assert.Equal(original.NextInt(1073741825), restored.NextInt(1073741825));
            Assert.Equal(original.NextInt(-50, 50), restored.NextInt(-50, 50));
            Assert.Equal(original.IntRange(-20, 20), restored.IntRange(-20, 20));
            Assert.Equal(original.NormalIntRange(0, 100), restored.NormalIntRange(0, 100));
            Assert.Equal(original.NextLong(), restored.NextLong());
            Assert.Equal(
                BitConverter.SingleToUInt32Bits(original.NextFloat()),
                BitConverter.SingleToUInt32Bits(restored.NextFloat()));
            Assert.Equal(
                BitConverter.SingleToUInt32Bits(original.NextFloat(12.5f)),
                BitConverter.SingleToUInt32Bits(restored.NextFloat(12.5f)));
            Assert.Equal(
                BitConverter.SingleToUInt32Bits(original.NextFloat(-10f, 10f)),
                BitConverter.SingleToUInt32Bits(restored.NextFloat(-10f, 10f)));
            Assert.Equal(
                BitConverter.SingleToUInt32Bits(original.NormalFloat(-4f, 8f)),
                BitConverter.SingleToUInt32Bits(restored.NormalFloat(-4f, 8f)));
        }

        Assert.Equal(original.CaptureForSave(), restored.CaptureForSave());

        // 推进 original 不影响先前抓取的 saved 快照。
        Assert.NotEqual(saved, original.CaptureForSave());
        Assert.Equal(roundTripped, saved);
    }

    [Fact]
    public void ARNG05_SafepointGuardsAndCodecRejectMalformedJsonAndSemanticViolations()
    {
        var context = new RuleRandomContext(123L);
        var validSave = context.CaptureForSave();
        var validFrame = validSave.Frames[0];

        // 1. 活动 scope 下拒绝 CaptureForSave 与 RestoreStack（即使 payload 本身非法也优先抛 InvalidOperationException）。
        using (context.PushSeed(456L))
        {
            Assert.Equal(2, context.Depth);
            var diagnosticStack = context.CaptureStack();
            Assert.Equal(2, diagnosticStack.Frames.Length);

            Assert.Throws<InvalidOperationException>(() => context.CaptureForSave());
            Assert.Throws<InvalidOperationException>(() => context.RestoreStack(validSave));
            Assert.Throws<InvalidOperationException>(() => context.RestoreStack(diagnosticStack));
            Assert.Throws<ArgumentNullException>(() => context.RestoreStack(null!));

            // 深度 2 诊断快照本身也不可序列化。
            Assert.Throws<ArgumentException>(() => RandomStateCodec.Serialize(diagnosticStack));
            Assert.Equal(diagnosticStack, context.CaptureStack());
        }

        // 2. Depth==1 时 RestoreStack 与 Serialize 校验语义非法 payload 且不修改原 Context。
        var beforeInvalidRestores = context.CaptureForSave();
        var invalidStacks = new[]
        {
            new RandomStackState(2, validSave.RootSeedHex, validSave.Frames),
            new RandomStackState(0, validSave.RootSeedHex, validSave.Frames),
            new RandomStackState(1, "000000000000000a", validSave.Frames),
            new RandomStackState(1, "000000000000000", validSave.Frames),
            new RandomStackState(1, validSave.RootSeedHex, default),
            new RandomStackState(1, validSave.RootSeedHex, ImmutableArray<RandomStreamState>.Empty),
            new RandomStackState(1, validSave.RootSeedHex, ImmutableArray.Create(validFrame, validFrame)),
            new RandomStackState(1, validSave.RootSeedHex, ImmutableArray.Create([ (RandomStreamState)null! ])),
            new RandomStackState(1, validSave.RootSeedHex, ImmutableArray.Create(validFrame with { AlgorithmId = "wrong-v1" })),
            new RandomStackState(1, validSave.RootSeedHex, ImmutableArray.Create(validFrame with { State48Hex = "00000000000f" })),
            new RandomStackState(1, validSave.RootSeedHex, ImmutableArray.Create(validFrame with { State48Hex = "00000000000" })),
            new RandomStackState(1, validSave.RootSeedHex, ImmutableArray.Create(validFrame with { AdvanceCountHex = "000000000000000g" }))
        };

        Assert.Throws<ArgumentNullException>(() => RandomStateCodec.Serialize(null!));
        Assert.Throws<ArgumentNullException>(() => context.RestoreStack(null!));

        foreach (var bad in invalidStacks)
        {
            Assert.Throws<ArgumentException>(() => RandomStateCodec.Serialize(bad));
            Assert.Throws<ArgumentException>(() => context.RestoreStack(bad));
        }

        Assert.Equal(beforeInvalidRestores, context.CaptureForSave());

        // 3. Deserialize 对 null、语法错误、缺失/重复/未知字段和 JSON 类型错误抛 JsonException。
        Assert.Throws<ArgumentNullException>(() => RandomStateCodec.Deserialize(null!));

        var frameJson = $"{{\"algorithmId\":\"{ExpectedAlgorithmId}\",\"state48Hex\":\"{validFrame.State48Hex}\",\"advanceCountHex\":\"{validFrame.AdvanceCountHex}\"}}";
        var structuralErrorJsons = new[]
        {
            "",
            "   ",
            "[]",
            "null",
            "{",
            $"{{\"schemaVersion\":1,\"rootSeedHex\":\"{validSave.RootSeedHex}\",\"frames\":[{frameJson}]}} trailing",
            $"/* comment */{{\"schemaVersion\":1,\"rootSeedHex\":\"{validSave.RootSeedHex}\",\"frames\":[{frameJson}]}}",
            $"{{\"schemaVersion\":1,\"rootSeedHex\":\"{validSave.RootSeedHex}\",\"frames\":[{frameJson},]}}",
            // 缺失字段（不得默认 seed=0）
            $"{{\"rootSeedHex\":\"{validSave.RootSeedHex}\",\"frames\":[{frameJson}]}}",
            $"{{\"schemaVersion\":1,\"frames\":[{frameJson}]}}",
            $"{{\"schemaVersion\":1,\"rootSeedHex\":\"{validSave.RootSeedHex}\"}}",
            $"{{\"schemaVersion\":1,\"rootSeedHex\":\"{validSave.RootSeedHex}\",\"frames\":[{{\"algorithmId\":\"{ExpectedAlgorithmId}\",\"state48Hex\":\"{validFrame.State48Hex}\"}}]}}",
            // 重复字段（含 Unicode 转义重复键）
            $"{{\"schemaVersion\":1,\"schemaVersion\":1,\"rootSeedHex\":\"{validSave.RootSeedHex}\",\"frames\":[{frameJson}]}}",
            $"{{\"schemaVersion\":1,\"\\u0073chemaVersion\":1,\"rootSeedHex\":\"{validSave.RootSeedHex}\",\"frames\":[{frameJson}]}}",
            $"{{\"schemaVersion\":1,\"rootSeedHex\":\"{validSave.RootSeedHex}\",\"frames\":[{{\"algorithmId\":\"{ExpectedAlgorithmId}\",\"algorithmId\":\"{ExpectedAlgorithmId}\",\"state48Hex\":\"{validFrame.State48Hex}\",\"advanceCountHex\":\"{validFrame.AdvanceCountHex}\"}}]}}",
            // 未知字段
            $"{{\"schemaVersion\":1,\"rootSeedHex\":\"{validSave.RootSeedHex}\",\"frames\":[{frameJson}],\"extra\":true}}",
            $"{{\"schemaVersion\":1,\"rootSeedHex\":\"{validSave.RootSeedHex}\",\"frames\":[{{\"algorithmId\":\"{ExpectedAlgorithmId}\",\"state48Hex\":\"{validFrame.State48Hex}\",\"advanceCountHex\":\"{validFrame.AdvanceCountHex}\",\"unknown\":\"x\"}}]}}",
            // JSON 类型错误（含浮点数 schema、数字 rootSeed、null 字段、null 帧）
            $"{{\"schemaVersion\":\"1\",\"rootSeedHex\":\"{validSave.RootSeedHex}\",\"frames\":[{frameJson}]}}",
            $"{{\"schemaVersion\":1.0,\"rootSeedHex\":\"{validSave.RootSeedHex}\",\"frames\":[{frameJson}]}}",
            $"{{\"schemaVersion\":1,\"rootSeedHex\":0,\"frames\":[{frameJson}]}}",
            $"{{\"schemaVersion\":1,\"rootSeedHex\":null,\"frames\":[{frameJson}]}}",
            $"{{\"schemaVersion\":1,\"rootSeedHex\":\"{validSave.RootSeedHex}\",\"frames\":null}}",
            $"{{\"schemaVersion\":1,\"rootSeedHex\":\"{validSave.RootSeedHex}\",\"frames\":{{}}}}",
            $"{{\"schemaVersion\":1,\"rootSeedHex\":\"{validSave.RootSeedHex}\",\"frames\":[null]}}",
            $"{{\"schemaVersion\":1,\"rootSeedHex\":\"{validSave.RootSeedHex}\",\"frames\":[{{\"algorithmId\":\"{ExpectedAlgorithmId}\",\"state48Hex\":123,\"advanceCountHex\":\"{validFrame.AdvanceCountHex}\"}}]}}"
        };

        foreach (var badJson in structuralErrorJsons)
        {
            Assert.Throws<JsonException>(() => RandomStateCodec.Deserialize(badJson));
        }

        // 4. 结构合法但语义非法的 JSON 抛 ArgumentException。
        var semanticErrorJsons = new[]
        {
            $"{{\"schemaVersion\":2,\"rootSeedHex\":\"{validSave.RootSeedHex}\",\"frames\":[{frameJson}]}}",
            $"{{\"schemaVersion\":1,\"rootSeedHex\":\"{validSave.RootSeedHex}\",\"frames\":[]}}",
            $"{{\"schemaVersion\":1,\"rootSeedHex\":\"{validSave.RootSeedHex}\",\"frames\":[{frameJson},{frameJson}]}}",
            $"{{\"schemaVersion\":1,\"rootSeedHex\":\"{validSave.RootSeedHex.ToLowerInvariant()}\",\"frames\":[{frameJson}]}}",
            $"{{\"schemaVersion\":1,\"rootSeedHex\":\"000000000000001\",\"frames\":[{frameJson}]}}",
            $"{{\"schemaVersion\":1,\"rootSeedHex\":\"{validSave.RootSeedHex}\",\"frames\":[{{\"algorithmId\":\"invalid\",\"state48Hex\":\"{validFrame.State48Hex}\",\"advanceCountHex\":\"{validFrame.AdvanceCountHex}\"}}]}}",
            $"{{\"schemaVersion\":1,\"rootSeedHex\":\"{validSave.RootSeedHex}\",\"frames\":[{{\"algorithmId\":\"{ExpectedAlgorithmId}\",\"state48Hex\":\"00000000000a\",\"advanceCountHex\":\"{validFrame.AdvanceCountHex}\"}}]}}",
            $"{{\"schemaVersion\":1,\"rootSeedHex\":\"{validSave.RootSeedHex}\",\"frames\":[{{\"algorithmId\":\"{ExpectedAlgorithmId}\",\"state48Hex\":\"{validFrame.State48Hex}\",\"advanceCountHex\":\"000000000000000Z\"}}]}}"
        };

        foreach (var semanticBadJson in semanticErrorJsons)
        {
            Assert.Throws<ArgumentException>(() => RandomStateCodec.Deserialize(semanticBadJson));
        }
    }

    [Fact]
    public async Task ARNG08_IndependentInstancesAndNonRuleRandomNoiseDoNotInterfere()
    {
        // 1. 两个独立实例交替采样与并行采样均与各自隔离基线完全一致（不声称单实例并发安全）。
        var baselineA = CollectSequence(new RuleRandomContext(11111L), 200);
        var baselineB = CollectSequence(new RuleRandomContext(22222L), 200);

        var ctxA = new RuleRandomContext(11111L);
        var ctxB = new RuleRandomContext(22222L);
        var interleavedA = new List<long>(200);
        var interleavedB = new List<long>(200);
        for (var i = 0; i < 200; i++)
        {
            interleavedA.Add(ctxA.NextLong());
            interleavedB.Add(ctxB.NextLong());
        }

        Assert.Equal(baselineA, interleavedA);
        Assert.Equal(baselineB, interleavedB);

        var taskA = Task.Run(() => CollectSequence(new RuleRandomContext(11111L), 200));
        var taskB = Task.Run(() => CollectSequence(new RuleRandomContext(22222L), 200));
        var parallelResults = await Task.WhenAll(taskA, taskB);
        Assert.Equal(baselineA, parallelResults[0]);
        Assert.Equal(baselineB, parallelResults[1]);

        // 2. 非规则随机噪声（System.Random.Shared / 独立 System.Random）穿插执行前后，规则上下文状态与输出零偏差。
        var cleanCtx = new RuleRandomContext(999999L);
        var noisyCtx = new RuleRandomContext(999999L);
        var localNoise = new System.Random(12345);

        for (var i = 0; i < 100; i++)
        {
            _ = System.Random.Shared.NextInt64();
            _ = localNoise.NextDouble();

            Assert.Equal(cleanCtx.NextInt(1000), noisyCtx.NextInt(1000));
            Assert.Equal(cleanCtx.NextLong(), noisyCtx.NextLong());
            Assert.Equal(
                BitConverter.SingleToUInt32Bits(cleanCtx.NextFloat()),
                BitConverter.SingleToUInt32Bits(noisyCtx.NextFloat()));
            Assert.Equal(cleanCtx.CaptureStack(), noisyCtx.CaptureStack());
        }
    }

    [Fact]
    public void ARNG09_RandomKernelPublicTypesHaveZeroGodotOrGFrameworkReferences()
    {
        var publicKernelTypes = new[]
        {
            typeof(IRandomStream),
            typeof(JavaRandomStream),
            typeof(RuleRandomContext),
            typeof(RandomStreamState),
            typeof(RandomStackState),
            typeof(RandomStateCodec),
            typeof(FloorSeedRules)
        };

        foreach (var type in publicKernelTypes)
        {
            AssertNoForbiddenDependency(type.BaseType);
            foreach (var iface in type.GetInterfaces())
                AssertNoForbiddenDependency(iface);
            foreach (var prop in type.GetProperties())
                AssertNoForbiddenDependency(prop.PropertyType);
            foreach (var field in type.GetFields())
                AssertNoForbiddenDependency(field.FieldType);
            foreach (var method in type.GetMethods())
            {
                AssertNoForbiddenDependency(method.ReturnType);
                foreach (var param in method.GetParameters())
                    AssertNoForbiddenDependency(param.ParameterType);
            }
        }
    }

    private static List<long> CollectSequence(RuleRandomContext context, int count)
    {
        var result = new List<long>(count);
        for (var i = 0; i < count; i++)
            result.Add(context.NextLong());
        return result;
    }

    private static void AssertNoForbiddenDependency(Type? type)
    {
        if (type is null)
            return;

        var ns = type.Namespace ?? string.Empty;
        Assert.False(ns.StartsWith("Godot", StringComparison.Ordinal),
            $"Random kernel type must not depend on Godot namespace: '{type.FullName}'.");
        Assert.False(ns.StartsWith("GFramework", StringComparison.Ordinal),
            $"Random kernel type must not depend on GFramework namespace: '{type.FullName}'.");
    }
}
