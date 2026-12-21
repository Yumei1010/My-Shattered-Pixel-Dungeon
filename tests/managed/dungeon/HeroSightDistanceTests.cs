using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.visibility;
using MyShatteredPixelDungeon.Tests.items;
using Xunit;

namespace MyShatteredPixelDungeon.Tests.dungeon;

public sealed class HeroSightDistanceTests : EquipmentCommandFixture
{
    protected override long RunSeed => 9;

    [Theory]
    [InlineData(-1, 5, 6)]
    [InlineData(0, 4, 5)]
    [InlineData(1, 4, 5)]
    [InlineData(2, 3, 4)]
    [InlineData(3, 3, 3)]
    public async Task DarkFloorTorchRaisesBaseBeforeEyeMultiplier(int level, int unlit, int lit)
    {
        Hero.Cell = Floor.ExitCell;
        await Act(HeroIntent.Descend());
        Assert.Equal(SewerFeeling.Dark, Floor.Generation!.Feeling);
        if (level >= 0) Give(ItemDefinitionId.EyeOfNewt).Level = level;
        var torch = Give(ItemDefinitionId.Torch);
        // 种子 9 二层向东直线，不改地形或怪物分布。
        Hero.Cell = 752;
        Assert.DoesNotContain(Floor.Mobs.Values, m => Floor.Size.ChebyshevDistance(Hero.Cell, m.Cell) <= 5);
        await Act(HeroIntent.Wait());
        CheckSight(unlit);
        if (level == 1)
        {
            await Resume();
            CheckSight(unlit);
            if (Environment.GetEnvironmentVariable("SPD_P507_SIGHT") is { Length: > 0 } root)
            {
                var source = new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId);
                File.Copy(source, Path.Combine(Directory.CreateDirectory(root).FullName, "slot_1.json"), true);
            }
        }
        await Act(HeroIntent.UseItem(torch.ItemId));
        Assert.True(BuffRules.HasBuff(Hero.Buffs, BuffKind.Light));
        CheckSight(lit);
        await Resume();
        CheckSight(lit);
        BuffRules.GetBuff(Hero.Buffs, BuffKind.Light)!.Remaining = 1;
        await Act(HeroIntent.Wait());
        Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.Light));
        CheckSight(unlit);
        Assert.True(Floor.Visibility.IsVisited(Hero.Cell + lit));
    }

    private void CheckSight(int distance)
    {
        var blocking = TerrainRules.BuildLosBlockingMask(Floor.GetCachedFlags());
        var expected = ShadowCaster.CastShadow(Floor.Size, Hero.Cell, blocking, distance);
        var actual = Dungeon.BuildViewSnapshot().Visible;
        Assert.True(actual[Hero.Cell + distance], $"Expected radius {distance} from {Hero.Cell}");
        Assert.False(actual[Hero.Cell + distance + 1], $"Beyond radius {distance} from {Hero.Cell}");
        Assert.Equal(expected.AsSpan(), actual.AsSpan());
    }
}
