using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using Xunit;

namespace MyShatteredPixelDungeon.Tests.dungeon;

public sealed partial class SewerEncounterTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DoorClosesOnDepartureAndKeepsExplorationMemory(bool floating)
    {
        Corridor();
        int start = Hero.Cell, door = start + 1;
        Floor.SetTerrain(door, TerrainType.Door);
        if (floating) BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Levitation, 6);
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal(door, Hero.Cell);
        Assert.Equal(TerrainType.OpenDoor, Floor.Terrain[door]);
        Assert.Single(_events, e => e.Kind == DungeonFeedbackKind.DoorOpened);
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal(start + 2, Hero.Cell);
        Assert.Equal(TerrainType.Door, Floor.Terrain[door]);
        Assert.DoesNotContain(_events, e => e.Kind == DungeonFeedbackKind.DoorOpened);
        Assert.False(Floor.Visibility.IsVisible(start));
        Assert.True(Floor.Visibility.IsVisited(start));
        Assert.True(Floor.Visibility.IsVisible(door));
        await Act(HeroIntent.Step(-1, 0));
        Assert.True(Floor.Visibility.IsVisible(start));
        Assert.Equal(TerrainType.OpenDoor, Floor.Terrain[door]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DoorStaysOpenOverLooseLootOrChest(bool chest)
    {
        Corridor();
        int door = Hero.Cell;
        Floor.SetTerrain(door, TerrainType.OpenDoor);
        if (chest) Floor.Heaps[door] = new GroundHeapState { Cell = door, Kind = GroundHeapKind.Chest };
        else
        {
            var ration = ItemInstance.Create(Dungeon.AllocateItemId(Run), ItemDefinitionId.Ration, 1, 0, true, false);
            Floor.Items.Add(GroundItemState.FromItemInstance(ration, door));
        }
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal(door + 1, Hero.Cell);
        Assert.Equal(TerrainType.OpenDoor, Floor.Terrain[door]);
        Assert.True(Floor.Visibility.IsVisible(door - 1));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HuntingMobOpensThenClosesDoor(bool flying)
    {
        Corridor();
        int door = Hero.Cell + 2;
        Floor.SetTerrain(door, TerrainType.Door);
        var rat = Spawn(MobKind.Rat, 3);
        rat.Flying = flying;
        rat.AiState = MobAiState.Hunting;
        rat.TargetCell = Hero.Cell;
        await Turn(rat, HeroIntent.Wait());
        Assert.Equal(door, rat.Cell);
        Assert.Equal(TerrainType.OpenDoor, Floor.Terrain[door]);
        Assert.True(Floor.Visibility.IsVisible(door + 1));
        await Turn(rat, HeroIntent.Wait());
        Assert.Equal(door - 1, rat.Cell);
        Assert.Equal(TerrainType.Door, Floor.Terrain[door]);
        Assert.False(Floor.Visibility.IsVisible(door + 1));
    }

    [Fact]
    public async Task DoorRemainsOpenWhenAllyTakesTheVacatedCell()
    {
        Corridor();
        int door = Hero.Cell;
        Floor.SetTerrain(door, TerrainType.OpenDoor);
        var ally = Spawn(MobKind.MirrorImage, 1);
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal(door + 1, Hero.Cell);
        Assert.Equal(door, ally.Cell);
        Assert.Equal(TerrainType.OpenDoor, Floor.Terrain[door]);
    }
}
