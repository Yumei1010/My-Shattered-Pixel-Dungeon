using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using MyShatteredPixelDungeon.scripts.model.world;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.Tests.random;

public sealed class UpstreamRngFixtureReplayTests
{
    private const string FixedUpstreamCommit = "0fbf411d7e785c4cd99e2459d5361e2c534d65f6";
    private const string RandomJavaBlob = "38c1fe541f00b77376cf5492a84972a80b11338a";
    private const string DungeonJavaBlob = "1c025059ec848fbd0ea2e6da344c870b7045afca";

    // 按 random-v1.md 明确排除原版 unseeded/global 的 3 个参考案例，不冒充规则 API 直译支持。
    private static readonly HashSet<string> ExcludedUpstreamCases =
    [
        "rng.scoped.unseeded-child",
        "rng.scoped.pop-last-guard",
        "rng.base-generator-isolation"
    ];

    private static string FixturePath(params string[] relativeSegments)
    {
        var path = Path.Combine([AppContext.BaseDirectory, "fixtures", .. relativeSegments]);
        Assert.True(File.Exists(path), $"Expected fixture file not found at '{path}'.");
        return path;
    }

    [Fact]
    public void ARNG01_All19DeterministicUpstreamRngProgramsMatchBitForBit()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(FixturePath("shattered", "4.0.3", "rng", "cases.json")));
        var root = doc.RootElement;

        Assert.Equal(1, root.GetProperty("schemaVersion").GetInt32());
        Assert.Equal("rng", root.GetProperty("group").GetString());
        Assert.Equal(FixedUpstreamCommit, root.GetProperty("upstreamBaseline").GetProperty("commit").GetString());
        Assert.Equal(22, root.GetProperty("caseCount").GetInt32());
        Assert.Equal(RandomJavaBlob, root.GetProperty("sources")[0].GetProperty("gitBlob").GetString());

        var replayedCaseIds = new List<string>();
        var skippedCaseIds = new List<string>();

        foreach (var testCase in root.GetProperty("cases").EnumerateArray())
        {
            var caseId = testCase.GetProperty("caseId").GetString()!;
            if (ExcludedUpstreamCases.Contains(caseId))
            {
                skippedCaseIds.Add(caseId);
                continue;
            }

            Assert.Equal("jvm-executed", testCase.GetProperty("sourceKind").GetString());
            replayedCaseIds.Add(caseId);

            var expectedByCallId = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
            foreach (var expectedEntry in testCase.GetProperty("expected").GetProperty("results").EnumerateArray())
            {
                var callId = expectedEntry.GetProperty("callId").GetString()!;
                Assert.True(expectedByCallId.TryAdd(callId, expectedEntry), $"Duplicate callId '{callId}' in case '{caseId}'.");
            }

            var actualByCallId = new Dictionary<string, object?>(StringComparer.Ordinal);
            var advanceDeltaByCallId = new Dictionary<string, ulong>(StringComparer.Ordinal);

            foreach (var programProp in testCase.GetProperty("input").GetProperty("programs").EnumerateObject())
            {
                var adapter = new RuleRandomFixtureAdapter();
                foreach (var call in programProp.Value.EnumerateArray())
                {
                    var callId = call.GetProperty("callId").GetString()!;
                    var api = call.GetProperty("api").GetString()!;
                    var args = call.GetProperty("args");

                    var beforeCount = adapter.TryGetTopAdvanceCount();
                    var actual = adapter.Execute(api, args);
                    var afterCount = adapter.TryGetTopAdvanceCount();
                    if (beforeCount.HasValue && afterCount.HasValue)
                        advanceDeltaByCallId[callId] = afterCount.Value - beforeCount.Value;

                    Assert.True(actualByCallId.TryAdd(callId, actual), $"Duplicate executed callId '{callId}' in case '{caseId}'.");
                    Assert.True(expectedByCallId.TryGetValue(callId, out var expected), $"Missing expected entry for '{caseId}/{callId}'.");
                    VerifyCallResult(caseId, callId, api, expected, actual);
                }

                adapter.AssertCleanedUp(caseId, programProp.Name);
            }

            Assert.Equal(expectedByCallId.Count, actualByCallId.Count);

            // A-RNG-02: 核对拒绝采样大 bound 的真实 next(31) 消费次数 [2, 1, 3] 与错误单次取余的区分。
            if (caseId == "rng.int-max.rejection-1073741825")
            {
                var expectedDraws = testCase.GetProperty("expected").GetProperty("assertions")
                    .GetProperty("perCallUnderlyingNext31Draws")
                    .EnumerateArray()
                    .Select(e => (ulong)e.GetInt32())
                    .ToArray();
                Assert.Equal<ulong>([2UL, 1UL, 3UL], expectedDraws);
                Assert.Equal(expectedDraws[0], advanceDeltaByCallId["s2"]);
                Assert.Equal(expectedDraws[1], advanceDeltaByCallId["s3"]);
                Assert.Equal(expectedDraws[2], advanceDeltaByCallId["s4"]);

                var wrongSingleModulo = testCase.GetProperty("expected").GetProperty("assertions")
                    .GetProperty("singleAttemptModuloValueForFirstCall").GetInt32();
                Assert.NotEqual(wrongSingleModulo, Assert.IsType<int>(actualByCallId["s2"]));
            }
            else if (caseId.StartsWith("rng.int-max.non-positive.", StringComparison.Ordinal))
            {
                Assert.Equal(0UL, advanceDeltaByCallId["s2"]);
                Assert.Equal(0, Assert.IsType<int>(actualByCallId["s2"]));
            }
        }

        Assert.Equal(19, replayedCaseIds.Count);
        Assert.Equal(3, skippedCaseIds.Count);
    }

    [Fact]
    public void ARNG07_All43FloorVectorsAnd4FloatEdgesMatchSourceDerivedReference()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(FixturePath("reference", "random_activation_v1", "cases.json")));
        var root = doc.RootElement;

        Assert.Equal(1, root.GetProperty("schemaVersion").GetInt32());
        Assert.Equal("source-derived", root.GetProperty("sourceKind").GetString());
        Assert.Equal(FixedUpstreamCommit, root.GetProperty("commit").GetString());

        var sources = root.GetProperty("sources").EnumerateArray().ToArray();
        Assert.Equal(2, sources.Length);
        Assert.Equal(RandomJavaBlob, sources[0].GetProperty("gitBlob").GetString());
        Assert.Equal(DungeonJavaBlob, sources[1].GetProperty("gitBlob").GetString());

        var floorCases = root.GetProperty("floorCases").EnumerateArray().ToArray();
        Assert.Equal(43, floorCases.Length);

        var largeStopwatch = Stopwatch.StartNew();
        foreach (var floorCase in floorCases)
        {
            var caseId = floorCase.GetProperty("caseId").GetString()!;
            Assert.Equal("source-derived", floorCase.GetProperty("sourceKind").GetString());

            var input = floorCase.GetProperty("input");
            var expected = floorCase.GetProperty("expected");
            var runSeed = ParseLongObject(input.GetProperty("runSeed"));
            var depth = input.GetProperty("depth").GetInt32();
            var branch = input.GetProperty("branch").GetInt32();
            var expectedFloorSeed = ParseLongObject(expected.GetProperty("floorSeed"));

            RuleRandomContext? parent = null;
            RandomStackState? parentStateBeforeFloor = null;
            if (input.TryGetProperty("parentSeed", out var parentSeedElement))
            {
                parent = new RuleRandomContext(ParseLongObject(parentSeedElement));
                var before = parent.NextLong();
                AssertLongMatches(caseId, "parentBefore", expected.GetProperty("parentBefore"), before);
                parentStateBeforeFloor = parent.CaptureForSave();
            }

            var actualFloorSeed = FloorSeedRules.ForFloor(runSeed, FloorId.Create(depth, branch));
            AssertLongMatches(caseId, "floorSeed", expected.GetProperty("floorSeed"), actualFloorSeed);
            Assert.Equal(expectedFloorSeed, actualFloorSeed);

            if (parent is not null)
            {
                Assert.Equal(parentStateBeforeFloor, parent.CaptureForSave());
                var after = parent.NextLong();
                AssertLongMatches(caseId, "parentAfter", expected.GetProperty("parentAfter"), after);
            }
        }
        largeStopwatch.Stop();
        Assert.True(largeStopwatch.Elapsed < TimeSpan.FromSeconds(5),
            $"All 43 floor vectors (including k=int.MaxValue) must complete in bounded time, actual={largeStopwatch.Elapsed}.");

        // 换序和重复查询同一组楼层，结果恒定且不修改正在使用的 RuleRandomContext。
        var liveContext = new RuleRandomContext(777L);
        var beforeQueries = liveContext.CaptureForSave();
        for (var i = floorCases.Length - 1; i >= 0; i--)
        {
            var input = floorCases[i].GetProperty("input");
            var runSeed = ParseLongObject(input.GetProperty("runSeed"));
            var floor = FloorId.Create(input.GetProperty("depth").GetInt32(), input.GetProperty("branch").GetInt32());
            var expectedSeed = ParseLongObject(floorCases[i].GetProperty("expected").GetProperty("floorSeed"));
            Assert.Equal(expectedSeed, FloorSeedRules.ForFloor(runSeed, floor));
            Assert.Equal(expectedSeed, FloorSeedRules.ForFloor(runSeed, floor));
        }
        Assert.Equal(beforeQueries, liveContext.CaptureForSave());

        var floatEdges = root.GetProperty("floatEdges").EnumerateArray().ToArray();
        Assert.Equal(4, floatEdges.Length);

        foreach (var edge in floatEdges)
        {
            var caseId = edge.GetProperty("caseId").GetString()!;
            Assert.Equal("source-derived", edge.GetProperty("sourceKind").GetString());

            var input = edge.GetProperty("input");
            var expected = edge.GetProperty("expected");
            var seed = ParseLongObject(input.GetProperty("seed"));
            var api = input.GetProperty("api").GetString()!;
            var argBits = input.GetProperty("argumentBitsHex32").EnumerateArray()
                .Select(e => ParseFloatFromBitsHex(e.GetString()!))
                .ToArray();

            var stream = new JavaRandomStream(seed);
            float actualFloat;
            ulong expectedAdvances;
            switch (api)
            {
                case "Float(float)":
                    actualFloat = stream.NextFloat(argBits[0]);
                    expectedAdvances = 1UL;
                    break;
                case "Float(float,float)":
                    actualFloat = stream.NextFloat(argBits[0], argBits[1]);
                    expectedAdvances = 1UL;
                    break;
                case "NormalFloat(float,float)":
                    actualFloat = stream.NormalFloat(argBits[0], argBits[1]);
                    expectedAdvances = 2UL;
                    break;
                default:
                    throw new NotSupportedException($"Unexpected float edge API '{api}' in '{caseId}'.");
            }

            var actualBitsHex = FormatFloatBitsHex(actualFloat);
            Assert.Equal(expected.GetProperty("floatBitsHex32").GetString(), actualBitsHex);
            Assert.Equal(expectedAdvances, ulong.Parse(stream.Capture().AdvanceCountHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture));

            var actualContinuation = stream.NextLong();
            AssertLongMatches(caseId, "continuation", expected.GetProperty("continuation"), actualContinuation);
        }
    }

    private static void VerifyCallResult(string caseId, string callId, string api, JsonElement expected, object? actual)
    {
        if (expected.TryGetProperty("returns", out var returnsProp))
        {
            Assert.Equal("void", returnsProp.GetString());
            Assert.Null(actual);
            return;
        }

        Assert.False(expected.TryGetProperty("nondeterministic", out var nd) && nd.GetBoolean(),
            $"Deterministic case '{caseId}/{callId}' must not contain nondeterministic results.");

        var expectedValue = expected.GetProperty("value");
        switch (actual)
        {
            case int actualInt:
                Assert.True(expectedValue.ValueKind == JsonValueKind.Number,
                    $"Expected integer JSON for '{caseId}/{callId}' ({api}).");
                Assert.Equal(expectedValue.GetInt32(), actualInt);
                break;

            case long actualLong:
                AssertLongMatches(caseId, callId, expectedValue, actualLong);
                break;

            case float actualFloat:
                var expectedBitsHex = expectedValue.GetProperty("bitsHex32").GetString()!;
                var actualBitsHex = FormatFloatBitsHex(actualFloat);
                Assert.True(string.Equals(expectedBitsHex, actualBitsHex, StringComparison.Ordinal),
                    $"Float bit mismatch at {caseId}/{callId} ({api}): expected={expectedBitsHex}, actual={actualBitsHex} ({actualFloat:R}).");
                break;

            default:
                throw new InvalidOperationException($"Unexpected return value type '{actual?.GetType().Name ?? "null"}' at {caseId}/{callId}.");
        }
    }

    private static void AssertLongMatches(string caseId, string label, JsonElement expectedLongObject, long actual)
    {
        var expectedDec = expectedLongObject.GetProperty("dec").GetString()!;
        var expectedHex = expectedLongObject.GetProperty("hex64").GetString()!;
        var actualDec = actual.ToString(CultureInfo.InvariantCulture);
        var actualHex = unchecked((ulong)actual).ToString("X16", CultureInfo.InvariantCulture);

        Assert.True(string.Equals(expectedDec, actualDec, StringComparison.Ordinal) &&
                    string.Equals(expectedHex, actualHex, StringComparison.Ordinal),
            $"Long mismatch at {caseId}/{label}: expected=({expectedDec}, {expectedHex}), actual=({actualDec}, {actualHex}).");
    }

    private static long ParseLongObject(JsonElement element)
    {
        var dec = long.Parse(element.GetProperty("dec").GetString()!, NumberStyles.Integer, CultureInfo.InvariantCulture);
        var hex = ulong.Parse(element.GetProperty("hex64").GetString()!, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        Assert.Equal(unchecked((long)hex), dec);
        return dec;
    }

    private static float ParseFloatObject(JsonElement element) =>
        ParseFloatFromBitsHex(element.GetProperty("bitsHex32").GetString()!);

    private static float ParseFloatFromBitsHex(string bitsHex32)
    {
        var bits = uint.Parse(bitsHex32, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return BitConverter.UInt32BitsToSingle(bits);
    }

    private static string FormatFloatBitsHex(float value) =>
        BitConverter.SingleToUInt32Bits(value).ToString("X8", CultureInfo.InvariantCulture);

    private sealed class RuleRandomFixtureAdapter
    {
        private RuleRandomContext? _context;
        private readonly Stack<IDisposable> _leases = new();

        public ulong? TryGetTopAdvanceCount()
        {
            if (_context is null)
                return null;

            var top = _context.CaptureStack().Frames[^1];
            return ulong.Parse(top.AdvanceCountHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        }

        public object? Execute(string api, JsonElement args)
        {
            switch (api)
            {
                case "com.watabou.utils.Random.resetGenerators()":
                    while (_leases.Count > 0)
                        _leases.Pop().Dispose();
                    _context = null;
                    return null;

                case "com.watabou.utils.Random.pushGenerator(long)":
                    var seed = ParseLongObject(args[0]);
                    if (_context is null)
                    {
                        _context = new RuleRandomContext(seed);
                    }
                    else
                    {
                        _leases.Push(_context.PushSeed(seed));
                    }
                    return null;

                case "com.watabou.utils.Random.popGenerator()":
                    if (_leases.Count > 0)
                    {
                        _leases.Pop().Dispose();
                    }
                    else
                    {
                        Assert.NotNull(_context);
                        Assert.Equal(1, _context!.Depth);
                        _context = null;
                    }
                    return null;

                case "com.watabou.utils.Random.Int()":
                    return RequireContext().NextInt();

                case "com.watabou.utils.Random.Int(int)":
                    return RequireContext().NextInt(args[0].GetInt32());

                case "com.watabou.utils.Random.Int(int,int)":
                    return RequireContext().NextInt(args[0].GetInt32(), args[1].GetInt32());

                case "com.watabou.utils.Random.IntRange(int,int)":
                    return RequireContext().IntRange(args[0].GetInt32(), args[1].GetInt32());

                case "com.watabou.utils.Random.NormalIntRange(int,int)":
                    return RequireContext().NormalIntRange(args[0].GetInt32(), args[1].GetInt32());

                case "com.watabou.utils.Random.Long()":
                    return RequireContext().NextLong();

                case "com.watabou.utils.Random.Float()":
                    return RequireContext().NextFloat();

                case "com.watabou.utils.Random.Float(float)":
                    return RequireContext().NextFloat(ParseFloatObject(args[0]));

                case "com.watabou.utils.Random.Float(float,float)":
                    return RequireContext().NextFloat(ParseFloatObject(args[0]), ParseFloatObject(args[1]));

                case "com.watabou.utils.Random.NormalFloat(float,float)":
                    return RequireContext().NormalFloat(ParseFloatObject(args[0]), ParseFloatObject(args[1]));

                default:
                    throw new NotSupportedException($"Unsupported upstream RNG fixture API '{api}'.");
            }
        }

        public void AssertCleanedUp(string caseId, string programName)
        {
            Assert.Empty(_leases);
            Assert.True(_context is null, $"Program '{caseId}/{programName}' did not close its root generator frame.");
        }

        private RuleRandomContext RequireContext() =>
            _context ?? throw new InvalidOperationException("No active seeded RuleRandomContext for fixture call.");
    }
}
