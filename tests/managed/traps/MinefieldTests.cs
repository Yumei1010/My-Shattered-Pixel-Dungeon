using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.traps;
using MyShatteredPixelDungeon.Tests.items;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.traps;

public sealed class MinefieldTests : EquipmentCommandFixture
{
    // Steam 一区 CJN-SKV-JPY。入口夹具调整英雄位置、生命和背包，地形与陷阱由正式楼层生成。
    protected override long RunSeed => 494175135946;

    private async Task Enter(int depth, int position, string? sample = null)
    {
        // 1204 雷区对应已收齐下水道四张炼金页的档案。缺页档会在炼金房多抽一次位置。
        if (depth == 4) await StartHero("warrior", laboratoryKnown: true);
        for (var i = 1; i < depth; i++)
        {
            Hero.Cell = Floor.ExitCell;
            await Act(HeroIntent.Descend());
            Assert.Equal(i + 1, Floor.Depth);
        }
        Hero.Cell = position;
        Hero.MaxHp = Hero.Hp = 40;
        if (depth == 4) Give(ThrowingSpear);
        await Act(HeroIntent.Wait());
        await Resume();
        if (sample != null) ExportTrapStart(sample);
    }

    private void ExportTrapStart(string sample)
    {
        if (Environment.GetEnvironmentVariable("SPD_P507_TRAP_FIXTURES") is not { Length: > 0 } root) return;
        var save = new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId);
        var dest = Directory.CreateDirectory(Path.Combine(root, sample));
        File.Copy(save, Path.Combine(dest.FullName, "slot_1.json"), overwrite: true);
    }

    [Fact]
    public async Task DistantVisibleRockfallCanBeTriggeredWithAStone()
    {
        await Enter(2, 1015);
        // 独立震屏正例。在视野内、投掷直线上，距英雄三格，保留 975 的暗羊群陷阱。
        const int trap = 895;
        Assert.True(Floor.Visibility.IsVisible(trap));
        Assert.Equal(TerrainType.Empty, Floor.Terrain[trap]);
        Floor.SetTerrain(trap, TerrainType.Trap);
        Floor.Traps.Add(trap, new TrapRuntimeState { Cell = trap, Kind = TrapKind.Rockfall, Visible = true });
        await Resume();
        ExportTrapStart("rockfall");
        await Act(HeroIntent.Throw(Bag.FindFirstInBackpackByDefinition(ThrowingStone)!.ItemId, trap));
        Assert.Equal(2, Dungeon.TurnCount);
        Assert.True(Floor.Traps[975].Active);
        Assert.Equal(TerrainType.InactiveTrap, Floor.Terrain[trap]);
        Assert.Contains(Dungeon.BuildViewSnapshot().KnownTraps, t => t.Cell == trap && t.Kind == TrapKind.Rockfall && !t.Active);
        Assert.Equal(40, Hero.Hp);
    }

    [Fact]
    public async Task ThrownSpearExplodesOneMineAndBurnsTheDoorWithoutBreakingWalls()
    {
        await Enter(4, 1205, "mine");
        const int mine = 1204, other = 1257, hidden = 1310, door = 1151;
        Assert.Equal(TerrainType.Embers, Floor.Terrain[1258]);
        Assert.Equal(TerrainType.Door, Floor.Terrain[door]);
        Assert.Equal(TerrainType.SecretTrap, Floor.Terrain[mine]);
        Assert.DoesNotContain(Dungeon.BuildViewSnapshot().KnownTraps, t => t.Cell is mine or other or hidden);

        await Act(HeroIntent.Search());
        var known = Dungeon.BuildViewSnapshot().KnownTraps;
        Assert.Contains(known, t => t.Cell == mine && t.Kind == TrapKind.Explosive && t.Active);
        Assert.Contains(known, t => t.Cell == other && t.Active);
        Assert.DoesNotContain(known, t => t.Cell == hidden);

        // 固定豺狼的追击起点，不依赖它在搜索的两拍中何时被惊醒。
        var gnoll = Floor.Mobs.Values.Where(m => m.Kind == MobKind.Gnoll).MinBy(m => Math.Abs(m.Cell - hidden))!;
        gnoll.Cell = 1362;
        gnoll.AiState = MobAiState.Hunting;
        gnoll.TargetCell = Hero.Cell;
        int hp = Hero.Hp;
        Assert.False(Floor.Visibility.IsVisible(door - Floor.Size.Width));
        await Act(HeroIntent.Throw(Bag.FindFirstInBackpackByDefinition(ThrowingSpear)!.ItemId, mine));
        Assert.Equal(TerrainType.InactiveTrap, Floor.Terrain[mine]);
        Assert.DoesNotContain(Dungeon.CaptureLogs(), line => line.Contains("_炸弹_ 爆炸了"));
        Assert.InRange(Hero.Hp, 1, hp - 1);
        Assert.Equal(TerrainType.Embers, Floor.Terrain[door]);
        Assert.True(Floor.Visibility.IsVisible(door - Floor.Size.Width));
        Assert.True(gnoll.IsAlive);
        Assert.Equal(hidden, gnoll.Cell);
        Assert.True(Floor.Traps[hidden].Active);
        Assert.Equal(TerrainType.Wall, Floor.Terrain[door - 1]);
        Assert.Equal(TerrainType.Wall, Floor.Terrain[door + 1]);
        Assert.Contains(Floor.Items, i => i.Cell == mine && i.DefinitionId == ThrowingSpear);
        await Resume();
        Assert.False(Floor.Traps[mine].Active);
        Assert.Equal(TerrainType.Trap, Floor.Terrain[other]);
        Assert.True(Floor.Traps[other].Active);
        Assert.Equal(TerrainType.SecretTrap, Floor.Terrain[hidden]);
        var remaining = Dungeon.BuildViewSnapshot().KnownTraps;
        Assert.Contains(remaining, t => t.Cell == mine && !t.Active);
        Assert.Contains(remaining, t => t.Cell == other && t.Active);
        Assert.DoesNotContain(remaining, t => t.Cell == hidden);
    }

    [Fact]
    public async Task OnlyVisibleIdentifiedSpearRetainsItsInspectionStatsAfterLandingAndReload()
    {
        await Enter(4, 1205);
        await Act(HeroIntent.Search());
        var carried = Assert.Single(Dungeon.BuildViewSnapshot().Hero.Backpack, i => i.DefinitionId == ThrowingSpear);
        Assert.Equal(new EquipmentStatsSnapshot(3, 6, 15, 2, 8, 8), carried.EquipmentStats);
        Assert.Equal(13, carried.StrReq);
        await Act(HeroIntent.Throw(carried.ItemId, 1204));

        ItemSnapshot? Missile() => Assert.Single(Dungeon.BuildViewSnapshot().KnownItems,
            i => i.Cell == 1204 && i.DefinitionId == ThrowingSpear).MissileDetails;
        Assert.Equal(carried.EquipmentStats, Missile()?.EquipmentStats);
        await Resume();
        Assert.Equal(carried.EquipmentStats, Missile()?.EquipmentStats);
        Assert.Equal(carried.StrReq, Missile()?.StrReq);
        var spear = Assert.Single(Floor.Items, i => i.Cell == 1204 && i.DefinitionId == ThrowingSpear);
        spear.Hidden = true;
        Assert.Null(Missile());
        spear.Hidden = false;
        spear.Identified = false;
        Assert.Null(Missile());
        spear.Identified = true;
        Floor.Visibility.ClearCurrentVisibility();
        Assert.Null(Missile());
    }

    [Fact]
    public async Task SpawnedSheepTriggersHiddenMineWithoutDying()
    {
        await Enter(2, 1015);
        const int trap = 975, mine = 935;
        Floor.SetTerrain(mine, TerrainType.SecretTrap);
        Floor.Traps[mine] = new TrapRuntimeState { Cell = mine, Kind = TrapKind.Explosive };
        await Act(HeroIntent.Throw(Bag.FindFirstInBackpackByDefinition(ThrowingStone)!.ItemId, trap));
        Assert.Equal(TerrainType.InactiveTrap, Floor.Terrain[mine]);
        Assert.Contains(Floor.Mobs.Values, m => m.IsAlive && m.Cell == mine && m.Kind == MobKind.Sheep);
    }

    [Fact]
    public async Task StoneTriggersFlockAndSheepExpireAfterResume()
    {
        const int trap = 975;
        await Enter(2, 1015, "flock");
        Assert.Equal(TrapKind.Flock, Floor.Traps[trap].Kind);
        await Act(HeroIntent.Throw(Bag.FindFirstInBackpackByDefinition(ThrowingStone)!.ItemId, trap));
        Assert.False(Floor.Traps[trap].Active);
        await Resume();
        var sheep = Floor.Mobs.Values.Where(m => m.Kind == MobKind.Sheep).ToArray();
        Assert.Contains(sheep, m => m.Cell == trap);
        Assert.All(sheep, m =>
        {
            Assert.NotEqual(Hero.Cell, m.Cell);
            Assert.InRange(Floor.Size.ChebyshevDistance(m.Cell, trap), 0, 2);
            var timer = Assert.Single(m.Buffs, b => b.Kind == BuffKind.SheepLife);
            Assert.InRange(timer.Remaining, 3f, 7f);
        });
        await Act(HeroIntent.MoveTo(trap));
        Assert.Equal(1015, Hero.Cell);
        for (var i = 0; i < 7; i++) await Act(HeroIntent.Wait());
        Assert.DoesNotContain(Floor.Mobs.Values, m => m.Kind == MobKind.Sheep);
    }
}
