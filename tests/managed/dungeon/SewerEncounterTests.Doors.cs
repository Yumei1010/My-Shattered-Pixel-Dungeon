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
    [InlineData(ItemDefinitionId.StoneOfDeepSleep, true)]
    [InlineData(ItemDefinitionId.StoneOfBlink, true)]
    [InlineData(ItemDefinitionId.PotionHealing, true)]
    [InlineData(ItemDefinitionId.SeedSungrass, false)]
    [InlineData(ItemDefinitionId.AquaBrew, false)]
    [InlineData(ItemDefinitionId.PotionStormClouds, false)]
    public async Task OnlyEffectsThatPressTheCellOpenTheDoor(string id, bool opens)
    {
        Corridor();
        int door = Hero.Cell + 2;
        Floor.SetTerrain(door, TerrainType.Door);
        var item = Bag.FindFirstInBackpackByDefinition(id) ?? Give(id);
        await Act(HeroIntent.Throw(item.ItemId, door));
        Assert.Single(_events, e => e.Kind == DungeonFeedbackKind.ProjectileThrown && e.TargetCell == door);
        Assert.Equal(opens ? TerrainType.OpenDoor : TerrainType.Door, Floor.Terrain[door]);
        Assert.Equal(opens ? 1 : 0, _events.Count(e => e.Kind == DungeonFeedbackKind.DoorOpened));
    }

    [Theory]
    [InlineData(ItemDefinitionId.Ration, 0)]
    [InlineData(ItemDefinitionId.ThrowingStone, 1)]
    public async Task ThrownItemOpensDoorAtImpactAndPropsItOpen(string id, int beyond)
    {
        Corridor();
        int start = Hero.Cell, door = start + 2;
        Floor.SetTerrain(door, TerrainType.Door);
        await Act(HeroIntent.Wait());
        Assert.False(Floor.Visibility.IsVisible(door + 1));
        var item = Bag.FindFirstInBackpackByDefinition(id) ?? Give(id);
        await Act(HeroIntent.Throw(item.ItemId, door + beyond));

        Assert.Equal(start, Hero.Cell);
        Assert.Equal(door, Assert.Single(_events, e => e.Kind == DungeonFeedbackKind.ProjectileThrown).TargetCell);
        Assert.Equal(TerrainType.OpenDoor, Floor.Terrain[door]);
        Assert.Equal(door, Assert.Single(_events, e => e.Kind == DungeonFeedbackKind.DoorOpened).TargetCell);
        Assert.True(Floor.Visibility.IsVisible(door + 1));
        Assert.Single(Floor.Items, i => i.Cell == door && i.DefinitionId == id && i.Quantity == 1);
        await Act(HeroIntent.Step(1, 0));
        // 行走经过门格，避免单步移动自动捡走撑门的物品。
        await Act(HeroIntent.WalkTo(door));
        Assert.Equal(door, Hero.Cell);
        Assert.DoesNotContain(_events, e => e.Kind == DungeonFeedbackKind.DoorOpened);
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal(door + 1, Hero.Cell);
        Assert.Equal(TerrainType.OpenDoor, Floor.Terrain[door]);

        await Resume();
        Assert.Equal(TerrainType.OpenDoor, Floor.Terrain[door]);
        Assert.Single(Floor.Items, i => i.Cell == door && i.DefinitionId == id);
    }

    [Theory]
    [InlineData(TerrainType.LockedDoor)]
    [InlineData(TerrainType.SecretDoor)]
    public async Task ThrownStoneStopsShortOfImpassableDoor(TerrainType terrain)
    {
        Corridor();
        int door = Hero.Cell + 2;
        Floor.SetTerrain(door, terrain);
        var stone = Bag.FindFirstInBackpackByDefinition(ItemDefinitionId.ThrowingStone)!;
        await Act(HeroIntent.Throw(stone.ItemId, door));
        Assert.Equal(terrain, Floor.Terrain[door]);
        Assert.Single(Floor.Items, i => i.Cell == door - 1 && i.DefinitionId == stone.DefinitionId);
        Assert.DoesNotContain(_events, e => e.Kind == DungeonFeedbackKind.DoorOpened);
    }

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
