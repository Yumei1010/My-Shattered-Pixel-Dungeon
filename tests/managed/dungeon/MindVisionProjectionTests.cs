using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.Tests.items;
using Xunit;

namespace MyShatteredPixelDungeon.Tests.dungeon;

public sealed class MindVisionProjectionTests : EquipmentCommandFixture
{
    protected override long RunSeed => 0;

    [Fact]
    public async Task DrinkingRevealsRemotePoolAndLeavesMemoryAcrossExpiryAndReload()
    {
        var potion = Give(ItemDefinitionId.PotionMindVision);
        Assert.False(Dungeon.BuildViewSnapshot().Visible[394]);
        Assert.False(Floor.Visibility.IsVisited(394));
        await Act(HeroIntent.UseItem(potion.ItemId));
        Assert.True(BuffRules.HasBuff(Hero.Buffs, BuffKind.MindVision));
        Assert.True(Floor.Visibility.IsVisible(394));
        await Resume();
        var original = Floor.Visibility.CaptureVisible();
        var seen = Floor.Visibility.CaptureVisited();
        var snap = Dungeon.BuildViewSnapshot();
        Assert.Equal(new[] { 505, 507, 394 }, snap.VisibleMobs.Take(3).Select(m => m.Cell));
        foreach (int row in new[] { -37, 0, 37 })
        foreach (int dx in new[] { -1, 0, 1 })
        {
            int cell = 394 + row + dx;
            Assert.True(original[cell]);
            Assert.True(seen[cell]);
            Assert.False(Floor.Visibility.IsMapped(cell));
            Assert.True(snap.Visible[cell]);
        }
        Assert.False(snap.Visible[396]);
        Assert.Equal(original.ToArray(), Floor.Visibility.CaptureVisible().ToArray());
        Assert.Equal(seen.ToArray(), Floor.Visibility.CaptureVisited().ToArray());
        await Export("mind");
        for (int i = 0; i < 21 && BuffRules.HasBuff(Hero.Buffs, BuffKind.MindVision); i++)
            await Act(HeroIntent.Wait());
        Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.MindVision));
        Assert.False(Floor.Visibility.IsVisible(394));
        await Resume();
        var expired = Dungeon.BuildViewSnapshot();
        Assert.DoesNotContain(expired.VisibleMobs, m => m.Cell == 394);
        Assert.False(expired.Visible[394]);
        Assert.True(expired.Visited[394]);
        Assert.False(Floor.Visibility.IsMapped(394));
        Assert.False(Floor.Visibility.IsVisited(396));
        await Export("expired");
    }

    [Fact]
    public async Task AdjacentSleepingFishRevealBothEdgesOfTheirOverlappingSquares()
    {
        // 同一水潭中，395 先于 394 枚举。不能用前一条鱼刚点亮的区域过滤下一条鱼。
        var first = Floor.Mobs.Values.Single(m => m.Cell == 505);
        first.Cell = 395;
        Assert.Equal(TerrainType.Water, Floor.Terrain[first.Cell]);
        await Act(HeroIntent.UseItem(Give(ItemDefinitionId.PotionMindVision).ItemId));
        Assert.Equal(395, first.Cell);
        Assert.True(Floor.Visibility.IsVisible(393));
        Assert.True(Floor.Visibility.IsVisible(396));
        Assert.False(Floor.Visibility.IsVisible(397));
    }

    [Fact]
    public async Task LoadingAnOlderActivePotionRestoresObservationBeforeInput()
    {
        var visible = Floor.Visibility.CaptureVisible();
        var visited = Floor.Visibility.CaptureVisited();
        var mapped = Floor.Visibility.CaptureMapped();
        await Act(HeroIntent.UseItem(Give(ItemDefinitionId.PotionMindVision).ItemId));
        // R6 仅在查询时叠加感知。模拟该版存档未写入的九格。
        Floor.Visibility.RestoreState(visible.AsSpan(), visited.AsSpan(), mapped.AsSpan());
        Assert.False(Floor.Visibility.IsVisited(394));
        await Resume();
        Assert.True(Floor.Visibility.IsVisible(394));
        Assert.True(Floor.Visibility.IsVisited(394));
        Assert.Equal(1, Dungeon.TurnCount);
        var restored = Floor.Visibility.CaptureVisible();
        await Resume();
        Assert.Equal(restored.AsSpan(), Floor.Visibility.CaptureVisible().AsSpan());
    }

    [Fact]
    public async Task MindVisionReachesThroughWallsButSkipsTheFourOuterCorners()
    {
        int center = Hero.Cell, width = Floor.Size.Width;
        for (int y = -2; y <= 2; y++)
        for (int x = -2; x <= 2; x++)
        {
            int d = Math.Max(Math.Abs(x), Math.Abs(y));
            if (d > 0) Floor.SetTerrain(center + x + y * width, d == 1 ? TerrainType.Wall : TerrainType.Empty);
        }
        await Act(HeroIntent.UseItem(Give(ItemDefinitionId.PotionMindVision).ItemId));
        Assert.True(Floor.Visibility.IsVisible(center + 2));
        Assert.True(Floor.Visibility.IsVisible(center + 2 + width));
        Assert.False(Floor.Visibility.IsVisible(center + 2 + 2 * width));
    }

    private async Task Export(string variant)
    {
        if (Environment.GetEnvironmentVariable("SPD_P507_POOL") is not { Length: > 0 } root) return;
        var dest = Directory.CreateDirectory(Path.Combine(root, variant));
        File.Copy(new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId),
            Path.Combine(dest.FullName, "slot_1.json"), true);
        await File.WriteAllTextAsync(Path.Combine(dest.FullName, "desktop.json"),
            """{"Language":"zhs","SystemFont":true,"Zoom":2,"Follow":4,"MusicMuted":true,"EffectsMuted":true}""");
    }
}
