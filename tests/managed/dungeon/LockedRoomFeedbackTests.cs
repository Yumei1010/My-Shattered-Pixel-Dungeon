using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.run.events;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.Tests.items;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.dungeon;

public sealed class LockedRoomFeedbackTests : EquipmentCommandFixture
{
    [Theory]
    [InlineData(GroundHeapKind.CrystalChest, EtherealChains, ItemCategory.Artifact)]
    [InlineData(GroundHeapKind.CrystalChest, WandBlastWave, ItemCategory.Wand)]
    [InlineData(GroundHeapKind.CrystalChest, RingForce, ItemCategory.Ring)]
    [InlineData(GroundHeapKind.LockedChest, EtherealChains, null)]
    public async Task OnlyInspectionOfCrystalChestShowsPrizeCategory(GroundHeapKind kind, string id, ItemCategory? hint)
    {
        int cell = Hero.Cell;
        var chest = new GroundHeapState { Kind = kind, Cell = cell };
        chest.Items.Add(ItemInstance.Create(Dungeon.AllocateItemId(Run), id, 1, 0, false, false));
        Floor.Heaps[cell] = chest;
        float before = Time;
        await Act(HeroIntent.OpenHeap(Floor.Depth, cell, kind));

        var view = Dungeon.BuildViewSnapshot();
        Assert.Equal(hint, Assert.Single(view.KnownHeaps, h => h.Cell == cell).CrystalHint);
        Assert.Equal("箱子锁着而你没有对应的钥匙。", view.RecentLogs[^1]);
        Assert.Equal(new AdventureMessage(AdventureAction.LockedChest), view.LogMessages[^1]);
        Assert.Equal(before, Time);
    }

    [Theory]
    [InlineData(TerrainType.LockedDoor)]
    [InlineData(TerrainType.CrystalDoor)]
    public async Task MissingDoorKeyRejectsWithoutSpendingTime(TerrainType door)
    {
        int start = Hero.Cell;
        Floor.SetTerrain(start + 1, door);
        float before = Time;
        var results = new List<RunRequestResultEvent>();
        _arch.Context.RegisterEvent<RunRequestResultEvent>(results.Add);
        await Act(HeroIntent.Step(1, 0));

        Assert.Equal("你没有对应的钥匙。", Assert.Single(results).DiagnosticMessage);
        Assert.Equal((start, before, door), (Hero.Cell, Time, Floor.Terrain[start + 1]));
    }
}
