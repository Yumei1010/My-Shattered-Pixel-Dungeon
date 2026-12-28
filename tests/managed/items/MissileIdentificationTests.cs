using System.Text.Json.Nodes;
using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.events;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class MissileIdentificationTests : EquipmentCommandFixture
{
    private ItemInstance Unknown(string definition = ThrowingClub)
    {
        var item = ItemInstance.Create(Dungeon.AllocateItemId(Run), definition, 3, 1, false, false);
        Assert.True(Bag.TryCollect(item));
        return item;
    }

    [Fact]
    public async Task GroundPickupDoesNotRevealTheSetOnSightOrOnAnEmptyThrow()
    {
        var drop = ItemInstance.Create(Dungeon.AllocateItemId(Run), HeavyBoomerang, 3, 1, false, false);
        var slot = GroundItemState.FromItemInstance(drop, Hero.Cell + 1);
        Floor.Items.Add(slot);
        int id = slot.ItemId;
        var cell = Hero.Cell + 1;
        Floor.SetTerrain(cell, TerrainType.Empty);
        slot.Cell = cell;
        await Act(HeroIntent.Step(1, 0));
        var item = Bag.FindInBackpack(id)!;
        Assert.NotNull(item);
        Assert.False(item.CursedKnown || item.Identified);
        Assert.Equal(3, item.Quantity);
        var log = Dungeon.BuildViewSnapshot().RecentLogs;
        await Act(HeroIntent.Throw(id, Hero.Cell - 1));
        Assert.Equal(2, item.Quantity);
        Assert.Equal(log.ToArray(), Dungeon.BuildViewSnapshot().RecentLogs.ToArray());
        Assert.False(item.CursedKnown || item.Identified);
        Assert.Equal(0, item.UsesLeftToId);
        await Act(HeroIntent.Step(-1, 0));
        Assert.Equal(3, item.Quantity);
        Assert.Equal(slot.Modifier, item.Modifier);
        Assert.Equal(slot.Level, item.Level);
    }

    [Theory]
    [InlineData(ThrowingClub)]
    [InlineData(ForceCube)]
    [InlineData(FishingSpear)]
    public async Task HitAdvancesBothCopiesAndResumeRejectsForgedProgress(string definition)
    {
        var item = Unknown(definition);
        var id = item.ItemId;
        Hero.Level = 3;
        Hero.Warrior = Hero.Warrior with { Ranks = Hero.Warrior.Ranks.Add(WarriorTalent.VeteransIntuition, 2) };
        var mob = Target();
        await Act(HeroIntent.Throw(id, mob.Cell));
        Assert.Equal(2, item.Quantity);
        Assert.Equal((true, false, 9f, 4f), (item.CursedKnown, item.Identified, item.UsesLeftToId, item.AvailableUsesToId));
        await Resume();
        item = Bag.FindInBackpack(id)!;
        var away = Assert.Single(Floor.Items.Where(i => i.MissileSetId == id).Select(i => i.ToItemInstance())
            .Concat(Floor.Mobs.Values.SelectMany(m => m.StuckMissiles).Where(i => i.MissileSetId == id)));
        Assert.Equal((true, false, 9f, 4f), (item.CursedKnown, item.Identified, item.UsesLeftToId, item.AvailableUsesToId));
        Assert.Equal((true, false, 9f, 4f), (away.CursedKnown, away.Identified, away.UsesLeftToId, away.AvailableUsesToId));
        var path = new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId);
        var doc = JsonNode.Parse(await File.ReadAllTextAsync(path))!;
        var ground = doc["dungeon"]!["floors"]![0]!["items"]!.AsArray().SingleOrDefault(i => (int)i!["itemId"]! == away.ItemId);
        if (definition == FishingSpear)
        {
            Assert.Null(ground);
            return;
        }
        Assert.NotNull(ground);
        ground["availableUsesToId"] = 5.01;
        Assert.False(RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).Success);
        ground["availableUsesToId"] = 4;
        ground["usesLeftToId"] = 10.01;
        Assert.False(RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).Success);
    }

    [Fact]
    public async Task ExperienceOnlyRechargesCarriedMissilesAndCollectionDoesNotSpendOrRefillUses()
    {
        var item = Unknown();
        for (int i = 0; i < 7; i++) WarriorRules.Identify(Hero, item, true);
        Assert.Equal((5f, 0f), (item.UsesLeftToId, item.AvailableUsesToId));
        var mob = Target();
        mob.Hp = 1;
        mob.ExpReward = 5;
        var cell = mob.Cell;
        await Act(HeroIntent.Throw(item.ItemId, cell));
        Assert.False(mob.IsAlive);
        Assert.Equal((5f, 5f), (item.UsesLeftToId, item.AvailableUsesToId));
        var ground = Assert.Single(Floor.Items, i => i.MissileSetId == item.MissileSetId);
        Assert.Equal((5f, 0f), (ground.UsesLeftToId, ground.AvailableUsesToId));
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal(3, item.Quantity);
        Assert.Equal((5f, 5f), (item.UsesLeftToId, item.AvailableUsesToId));
        for (int i = 0; i < 5; i++) WarriorRules.Identify(Hero, item, true);
        Assert.True(item.Identified && item.CursedKnown);
        Assert.Equal((0f, 0f), (item.UsesLeftToId, item.AvailableUsesToId));
    }

    [Fact]
    public async Task GroundAndBackpackKeepTheIdentifiedCopyWithoutCrossingSets()
    {
        var item = Unknown();
        var other = Unknown();
        int cell = Hero.Cell + 1;
        Floor.SetTerrain(cell, TerrainType.Empty);
        await Act(HeroIntent.Throw(item.ItemId, cell));
        await Act(HeroIntent.UseItem(Give(ScrollIdentify).ItemId, item.ItemId));
        Assert.True(item.Identified);
        await Act(HeroIntent.Throw(item.ItemId, cell));
        var ground = Assert.Single(Floor.Items, i => i.MissileSetId == item.ItemId);
        Assert.True(ground.Identified && ground.CursedKnown);
        Assert.Equal(2, ground.Quantity);
        await Resume();
        await Act(HeroIntent.Step(1, 0));
        item = Bag.FindInBackpack(item.ItemId)!;
        Assert.Equal(3, item.Quantity);
        Assert.True(item.Identified);
        Assert.False(Bag.FindInBackpack(other.ItemId)!.Identified);
    }

    [Fact]
    public async Task ReturningFlightCarriesTheLastIdentificationHitAcrossResume()
    {
        var item = Unknown(HeavyBoomerang);
        item.UsesLeftToId = item.AvailableUsesToId = 1;
        List<DungeonFeedbackEvent> cues = [];
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e => cues.AddRange(e.Snapshot.Feedback));
        await Act(HeroIntent.Throw(item.ItemId, Target().Cell));
        Assert.False(Assert.Single(cues, c => c.Kind == DungeonFeedbackKind.ProjectileThrown).IsBoomerangReturn);
        Assert.True(item.Identified && item.CursedKnown);
        await Resume();
        var flight = Assert.Single(Floor.ReturningBoomerangs);
        Assert.True(flight.Item.Identified && flight.Item.CursedKnown);
        Assert.Equal((0f, 0f), (flight.Item.UsesLeftToId, flight.Item.AvailableUsesToId));
        cues.Clear();
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e => cues.AddRange(e.Snapshot.Feedback));
        for (int i = 0; i < flight.Remaining; i++) await Act(HeroIntent.Wait());
        var returning = Assert.Single(cues, c => c.Kind == DungeonFeedbackKind.ProjectileThrown);
        Assert.True(returning.IsBoomerangReturn);
        Assert.Equal((flight.From, flight.Destination), (returning.SourceCell, returning.TargetCell));
        item = Bag.FindInBackpack(item.ItemId)!;
        Assert.True(item.Identified);
        Assert.Equal(3, item.Quantity);
        Assert.Empty(Floor.ReturningBoomerangs);
    }

    [Fact]
    public async Task LaterDropKeepsEarnedUsesWithoutAddingTheTwoCopies()
    {
        var item = Unknown();
        WarriorRules.Identify(Hero, item, true);
        var cell = Hero.Cell + 1;
        Floor.SetTerrain(cell, TerrainType.Empty);
        await Act(HeroIntent.Throw(item.ItemId, cell));
        WarriorRules.GainExperience(item, 0.05f);
        await Act(HeroIntent.Throw(item.ItemId, cell));
        var ground = Assert.Single(Floor.Items, i => i.MissileSetId == item.ItemId);
        Assert.Equal((2, 9f, 4.5f), (ground.Quantity, ground.UsesLeftToId, ground.AvailableUsesToId));
    }

    [Fact]
    public void CollectingACleansedSplitCopyDoesNotRestoreItsCurseOrDuplicateProgress()
    {
        var item = Unknown();
        item.Modifier = new(WeaponModifierRules.Wayward);
        item.Cursed = true;
        WarriorRules.Identify(Hero, item, true);
        Assert.True(Bag.TryDetachForGround(item.ItemId, 1, () => Dungeon.AllocateItemId(Run), out var away));
        Assert.True(EquipmentRules.Cleanse(away!));
        WarriorRules.Identify(Hero, away, true);
        Assert.True(Bag.TryCollect(away!));
        Assert.False(item.Cursed);
        Assert.Null(item.Modifier);
        Assert.Equal((8f, 3f), (item.UsesLeftToId, item.AvailableUsesToId));
        Assert.Equal(3, item.Quantity);
    }
}
