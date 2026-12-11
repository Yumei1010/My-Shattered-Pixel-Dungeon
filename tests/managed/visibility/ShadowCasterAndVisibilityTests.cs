using System.Text.Json;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.visibility;

namespace MyShatteredPixelDungeon.Tests.visibility;

public sealed class ShadowCasterAndVisibilityTests
{
    private static string FixturePath(params string[] segments)
    {
        var path = Path.Combine([AppContext.BaseDirectory, "fixtures", .. segments]);
        Assert.True(File.Exists(path), $"Fixture not found: '{path}'.");
        return path;
    }

    [Fact]
    public void FOV01To03_All14UpstreamR001BitmapsAndRoundingTableMatchCellForCell()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(FixturePath("shattered", "4.0.3", "fov", "cases.json")));
        var root = doc.RootElement;
        Assert.Equal(14, root.GetProperty("caseCount").GetInt32());

        // 1. 核对 ShadowCaster rounding[1..20] 表逐项一致（验证 Java Math.round 语义）。
        var roundingEntries = root.GetProperty("shadowCasterRounding").EnumerateArray().ToArray();
        Assert.Equal(ShadowCaster.MaxDistance, roundingEntries.Length);
        foreach (var entry in roundingEntries)
        {
            var dist = entry.GetProperty("distance").GetInt32();
            var expectedRow = entry.GetProperty("maxColumnPerRow").EnumerateArray()
                .Select(e => e.GetInt32())
                .ToArray();
            Assert.Equal<int>(expectedRow, ShadowCaster.GetRoundingRow(dist));
        }

        // 2. 加载全部测试地图。
        var maps = new Dictionary<string, (GridSize Size, bool[] Blocking)>(StringComparer.Ordinal);
        foreach (var mapProp in root.GetProperty("maps").EnumerateObject())
        {
            var width = mapProp.Value.GetProperty("width").GetInt32();
            var height = mapProp.Value.GetProperty("height").GetInt32();
            var rows = mapProp.Value.GetProperty("rows").EnumerateArray().Select(r => r.GetString()!).ToArray();
            var blocking = new bool[width * height];
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                    blocking[x + y * width] = rows[y][x] == '#';
            }
            maps[mapProp.Name] = (new GridSize(width, height), blocking);
        }

        // 3. 逐格比对全部 14 张完整 41x41 位图（1,681 格/张）。
        var checkedCases = 0;
        foreach (var testCase in root.GetProperty("cases").EnumerateArray())
        {
            var caseId = testCase.GetProperty("caseId").GetString()!;
            var input = testCase.GetProperty("input");
            var expected = testCase.GetProperty("expected");

            var mapId = input.GetProperty("mapId").GetString()!;
            var (size, blocking) = maps[mapId];
            var sourceCell = input.GetProperty("source").GetProperty("cell").GetInt32();
            var distance = input.GetProperty("distance").GetInt32();
            var prefillAllTrue = input.GetProperty("visibleArrayBeforeCall").GetString()!.Contains("all cells true", StringComparison.OrdinalIgnoreCase);

            bool[] actualFov;
            if (prefillAllTrue)
            {
                actualFov = Enumerable.Repeat(true, size.Length).ToArray();
                ShadowCaster.CastShadow(size, sourceCell, blocking, distance, actualFov);
            }
            else
            {
                actualFov = [.. ShadowCaster.CastShadow(size, sourceCell, blocking, distance)];
            }

            var bitmapRows = expected.GetProperty("visibleBitmap").EnumerateArray().Select(r => r.GetString()!).ToArray();
            Assert.Equal(size.Height, bitmapRows.Length);

            var visibleCount = 0;
            for (var y = 0; y < size.Height; y++)
            {
                var row = bitmapRows[y];
                Assert.Equal(size.Width, row.Length);
                for (var x = 0; x < size.Width; x++)
                {
                    var cell = x + y * size.Width;
                    var expectedVisible = row[x] == 'o';
                    if (actualFov[cell])
                        visibleCount++;

                    Assert.True(expectedVisible == actualFov[cell],
                        $"FOV mismatch in '{caseId}' at cell {cell} ({x},{y}): expected={expectedVisible}, actual={actualFov[cell]}.");
                }
            }

            Assert.Equal(expected.GetProperty("visibleCount").GetInt32(), visibleCount);
            Assert.Equal(expected.GetProperty("sourceCellVisible").GetBoolean(), actualFov[sourceCell]);
            checkedCases++;
        }

        Assert.Equal(14, checkedCases);
    }

    [Fact]
    public void FOV03And04_InvalidInputsRejectClearlyAndExplorationMemorySurvivesBlindness()
    {
        var size = new GridSize(7, 7);
        var blocking = new bool[size.Length];

        Assert.Throws<ArgumentException>(() => ShadowCaster.CastShadow(size, 24, new bool[10], 4));
        Assert.Throws<ArgumentOutOfRangeException>(() => ShadowCaster.CastShadow(size, -1, blocking, 4));
        Assert.Throws<ArgumentOutOfRangeException>(() => ShadowCaster.CastShadow(size, 99, blocking, 4));
        Assert.Throws<ArgumentOutOfRangeException>(() => ShadowCaster.CastShadow(size, 24, blocking, -1));

        // 探索记忆分离（FOV-04）：失明清空 Visible 不擦除 Visited 与 Mapped。
        var visibility = new FloorVisibilityState(size);
        var fov = ShadowCaster.CastShadow(size, size.PointToCell(3, 3), blocking, 2);
        visibility.ApplyCurrentFov(fov.AsSpan());
        visibility.MarkMapped(size.PointToCell(0, 0));

        var center = size.PointToCell(3, 3);
        Assert.True(visibility.IsVisible(center));
        Assert.True(visibility.IsVisited(center));
        Assert.True(visibility.IsMapped(0));
        Assert.False(visibility.IsVisited(0));

        visibility.ClearCurrentVisibility();
        Assert.False(visibility.IsVisible(center));
        Assert.True(visibility.IsVisited(center));
        Assert.True(visibility.IsMapped(0));
    }
}
