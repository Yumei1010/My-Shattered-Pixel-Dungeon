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
        var progress = Floor.RespawnProgress;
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
        Assert.Equal(progress, Floor.RespawnProgress);
    }

    [Fact]
    public async Task P306Review_NoDialHasBaseRate()
    {
        Hero.Cell = Floor.ExitCell;
        await Act(HeroIntent.Descend());
        await Act(HeroIntent.Wait());
        float rate = Floor.Generation!.Feeling == SewerFeeling.Dark ? .03f : .02f;
        Assert.Equal(rate, Floor.RespawnProgress, 6);
    }

    [Fact]
    public async Task P306Review_RespawnTimerRestoresExactlyOnce()
    {
        Hero.Cell = Floor.ExitCell;
        await Act(HeroIntent.Descend());
        await Resume();
        var path = new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId);
        var root = JsonNode.Parse(File.ReadAllText(path))!;
        var dungeon = root["dungeon"]!;
        var timers = dungeon["hero"]!["trinkets"]!;
        var floor = dungeon["floors"]!.AsArray().Single(f => f!["depth"]!.GetValue<int>() == 2)!;
        Assert.Null(timers["spawnDepth"]);
        timers["spawnDepth"] = 2;
        timers["spawnProgress"] = .25f;
        var candidate = RunSaveCodec.DeserializeAndValidate(root.ToJsonString()).Value!;
        Assert.Equal(.25f, candidate.Floors.Single(f => f.Depth == 2).RespawnProgress);
        Assert.Equal(0f, candidate.Floors.Single(f => f.Depth == 1).RespawnProgress);
        floor["respawnProgress"] = .5f;
        Assert.False(RunSaveCodec.DeserializeAndValidate(root.ToJsonString()).Success);
        timers.AsObject().Remove("spawnDepth");
        timers.AsObject().Remove("spawnProgress");
        floor["respawnProgress"] = 1.01f;
        Assert.False(RunSaveCodec.DeserializeAndValidate(root.ToJsonString()).Success);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task P306Review_RespawnCreatesOneScheduledMob(bool dial)
    {
        if (dial) Give(DimensionalSundial).Level = 3;
        Hero.Cell = Floor.ExitCell;
        await Act(HeroIntent.Descend());
        Floor.RespawnProgress = .99f;
        await Resume();
        var old = Floor.Mobs.Values.ToDictionary(m => m.ActorId, m => m.IsPassiveNpc);
        foreach (var mob in Floor.Mobs.Values) mob.IsPassiveNpc = true;
        // 新档二层入口被教学暗门围住，未连通时保留刷怪进度，开门后下一回合重试。
        await Act(HeroIntent.Wait());
        Assert.Equal(1f, Floor.RespawnProgress);
        Assert.Equal(old.Count, Floor.Mobs.Count);
        int door = Enumerable.Range(0, Floor.Size.Length)
            .Where(c => Floor.Terrain[c] == TerrainType.SecretDoor)
            .MinBy(c => Floor.Size.ChebyshevDistance(Hero.Cell, c));
        Floor.SetTerrain(door, TerrainType.Door);
        await Act(HeroIntent.Wait());
        foreach (var pair in old) Floor.Mobs[pair.Key].IsPassiveNpc = pair.Value;
        var spawned = Assert.Single(Floor.Mobs.Values, m => !old.ContainsKey(m.ActorId));
        Assert.False(Floor.Visibility.IsVisible(spawned.Cell));
        Assert.True(Floor.RespawnProgress < .06f);
        await Resume();
        Assert.True(Floor.Mobs.ContainsKey(spawned.ActorId));
        await Act(HeroIntent.Wait());
        Assert.Single(Floor.Mobs.Values, m => !old.ContainsKey(m.ActorId));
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
