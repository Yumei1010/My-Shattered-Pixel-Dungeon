using System.Text.Json.Nodes;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.world;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class TrinketAcceptanceTests : EquipmentCommandFixture
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task P306Review_ShardOnlyCountsMissileHits(bool hit)
    {
        Give(ShardOfOblivion);
        var item = Give(Bolas, 2);
        item.Identified = false;
        int cell = Hero.Cell + 1;
        Floor.SetTerrain(cell, TerrainType.Empty);
        if (hit) Target();
        else Assert.DoesNotContain(Floor.Mobs.Values, m => m.Cell == cell);
        await Act(HeroIntent.Throw(item.ItemId, cell));
        Assert.Equal(1, item.Quantity);
        int left = Hero.Trinkets.Thrown;
        Assert.Equal(hit, left > 0);
        await Resume();
        Assert.Equal(left, Hero.Trinkets.Thrown);
    }

    [Fact]
    public async Task P306Review_StepAwayAndBackCannotReviveCenserShot()
    {
        Give(ChaoticCenser);
        Hero.Cell = Floor.ExitCell;
        Hero.Trinkets.CenserLeft = 60;
        Hero.Trinkets.CheckDelay = 2;
        Hero.Trinkets.Pending = new(1, Hero.Cell, 2);
        await Act(HeroIntent.Descend());
        Assert.Equal(2, Floor.Depth);
        await Resume();
        Hero.Cell = Floor.EntranceCell;
        await Act(HeroIntent.Ascend());
        Assert.Equal(1, Floor.Depth);
        Assert.Equal(60, Hero.Trinkets.CenserLeft);
        await Act(HeroIntent.Wait());
        Assert.Empty(Floor.StenchGas);
    }

    [Fact]
    public async Task P306Review_EachFloorKeepsItsOwnRespawnClock()
    {
        Give(DimensionalSundial);
        Hero.Cell = Floor.ExitCell;
        await Act(HeroIntent.Descend());
        await Act(HeroIntent.Wait());
        var progress = Hero.Trinkets.SpawnProgress;
        Assert.True(progress > 0);
        Hero.Cell = Floor.ExitCell;
        await Act(HeroIntent.Descend());
        Assert.Equal(3, Floor.Depth);
        await Act(HeroIntent.Wait());
        await Act(HeroIntent.Wait());
        await Resume();
        Hero.Cell = Floor.EntranceCell;
        await Act(HeroIntent.Ascend());
        Assert.Equal(2, Floor.Depth);
        Assert.Equal(progress, Hero.Trinkets.SpawnProgress);
    }

    [Fact]
    public async Task P306Review_NoDialHasBaseRate()
    {
        Hero.Cell = Floor.ExitCell;
        await Act(HeroIntent.Descend());
        await Act(HeroIntent.Wait());
        float rate = Floor.Generation!.Feeling == SewerFeeling.Dark ? .03f : .02f;
        Assert.Equal(rate, Hero.Trinkets.SpawnProgress, 6);
    }

    [Theory]
    [InlineData("depth")]
    [InlineData("orphan")]
    [InlineData("missingClock")]
    [InlineData("wrongFloor")]
    [InlineData("emptyClock")]
    public async Task P306Review_ImpossibleTimerState(string field)
    {
        Hero.Cell = Floor.ExitCell;
        await Act(HeroIntent.Descend());
        await Resume();
        var path = new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId);
        var root = JsonNode.Parse(File.ReadAllText(path))!;
        var timers = root["dungeon"]!["hero"]!["trinkets"]!;
        switch (field)
        {
            case "depth": timers["spawnDepth"] = 1; break;
            case "orphan": timers["spawnProgress"] = .5f; break;
            case "missingClock": timers["checkDelay"] = 1; break;
            case "wrongFloor":
                timers["censerLeft"] = 60;
                timers["checkDelay"] = 1;
                timers["pending"] = new JsonObject { ["depth"] = 1, ["cell"] = 908, ["gas"] = 2 };
                break;
            case "emptyClock": timers["pending"] = new JsonObject { ["depth"] = 2, ["cell"] = Hero.Cell, ["gas"] = 0 }; break;
        }
        Assert.False(RunSaveCodec.DeserializeAndValidate(root.ToJsonString()).Success);
    }

    [Fact]
    public void P306Review_SkullDoesNotRerollOrdinaryDrops()
    {
        var plain = SewerFloorGenerator.GenerateNext(301004, 1, null);
        for (int rank = 1; rank <= 4; rank++)
        {
            var skull = SewerFloorGenerator.GenerateNext(301004, 1, null, trinkets: new() { Skull = rank });
            Assert.Equal(plain.MobSpawns.Select(m => m.Cell), skull.MobSpawns.Select(m => m.Cell));
            Assert.Equal(plain.GroundItems.ToArray(), skull.GroundItems.ToArray());
        }
    }

    [Fact]
    public void P306Review_OrdinaryMobVariantsHaveABaseChance()
    {
        bool rare = false;
        for (int seed = 0; seed < 48; seed++)
        {
            var plain = SewerFloorGenerator.GenerateNext(seed, 1, null);
            if (!plain.MobSpawns.Any(m => m.Variant == MobVariant.Albino)) continue;
            var skull = SewerFloorGenerator.GenerateNext(seed, 1, null, trinkets: new() { Skull = 4 });
            foreach (var mob in plain.MobSpawns.Where(m => m.Variant == MobVariant.Albino))
                Assert.Contains(skull.MobSpawns, m => m.Cell == mob.Cell && m.Variant == MobVariant.Albino);
            rare = true;
        }
        Assert.True(rare);
    }
}
