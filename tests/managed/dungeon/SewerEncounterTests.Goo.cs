using System.Text.Json.Nodes;
using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.events;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.simulation;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.ui.spd;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.mechanics;
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.dungeon;

public sealed partial class SewerEncounterTests
{
    // 受控局只替换战斗格和输入条件，正式开局与出口路线见 SewerExplorationTests。
    private async Task<MobState> Arena()
    {
        for (int depth = 2; depth <= 5; depth++)
        {
            Hero.Cell = Floor.ExitCell;
            await Act(HeroIntent.Descend());
            Assert.Equal(depth, Floor.Depth);
        }
        var goo = Assert.Single(Floor.Mobs.Values, m => m.Kind == MobKind.Goo);
        int w = Floor.Size.Width;
        for (int dy = -1; dy <= 1; dy++)
        for (int dx = -1; dx <= 3; dx++)
            Floor.SetTerrain(goo.Cell + dx + dy * w, TerrainType.Empty);
        Hero.Cell = goo.Cell + 1;
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e => _events = [.. e.Snapshot.Feedback]);
        Assert.Null(Dungeon.BuildViewSnapshot().ActiveBoss);
        Assert.Null(Floor.Battle);
        await Act(HeroIntent.Wait());
        Assert.Equal(new GooBattle(49, 0, true), Floor.Battle);
        Assert.Equal(MobAiState.Hunting, goo.AiState);
        Assert.Single(_events, e => e.Kind == DungeonFeedbackKind.BossLocked);
        Assert.Equal(TerrainType.Water, Floor.Terrain[Floor.EntranceCell]);
        return goo;
    }

    [Fact]
    public async Task P107_BossFloorSurvivesReloadUpstairsWithKeyStillOnGround()
    {
        var goo = await Arena();
        goo.Hp = 1;
        goo.DrMax = 0;
        goo.SawHeroLastTurn = false;
        await Act(HeroIntent.Step(-1, 0));
        Assert.True(Floor.BossDefeated);
        var key = Assert.Single(Floor.Items, i => i.DefinitionId == WornKey);
        Assert.Equal(goo.Cell, key.Cell);
        var arena = Floor;
        var nextId = Dungeon.NextItemId;
        var loot = Floor.Items.Select(i => (i.ItemId, i.DefinitionId, i.Cell, i.Quantity)).ToArray();

        // 不拾钥匙，保存时第五层只在已访问的楼层列表中。
        Hero.Cell = Floor.EntranceCell;
        await Act(HeroIntent.Ascend());
        Assert.Equal(4, Floor.Depth);
        await Resume();
        Assert.Equal(4, Floor.Depth);
        Assert.True(Dungeon.TryGetFloor(5, out var restored));
        Assert.NotSame(arena, restored);
        await Act(HeroIntent.Descend());
        Assert.Same(restored, Floor);
        Assert.Equal((arena.FloorSeed, arena.Size, arena.EntranceCell, arena.ExitCell),
            (Floor.FloorSeed, Floor.Size, Floor.EntranceCell, Floor.ExitCell));
        Assert.Equal(Floor.EntranceCell, Hero.Cell);
        Assert.Equal(arena.Terrain, Floor.Terrain);
        Assert.Equal(arena.TileVariance, Floor.TileVariance);
        Assert.Equal(TerrainType.Entrance, Floor.Terrain[Floor.EntranceCell]);
        Assert.Equal(TerrainType.LockedExit, Floor.Terrain[Floor.ExitCell]);
        Assert.True(Floor.BossDefeated);
        Assert.False(Floor.IsLocked);
        var slain = Assert.Single(Floor.Mobs.Values, m => m.Kind == MobKind.Goo);
        Assert.Equal(goo.ActorId, slain.ActorId);
        Assert.False(slain.IsAlive);
        Assert.False(Actors.TryGetEntry(goo.ActorId, out _));
        Assert.Equal(nextId, Dungeon.NextItemId);
        Assert.Equal(loot, Floor.Items.Select(i => (i.ItemId, i.DefinitionId, i.Cell, i.Quantity)));

        Hero.Cell = key.Cell;
        await Act(HeroIntent.PickUp(key.Cell, key.ItemId));
        Assert.Equal(1, Hero.KeyRing.GetCount(5, KeyKind.Worn));
        Hero.Cell = Floor.ExitCell + Floor.Size.Width;
        await Act(HeroIntent.Step(0, -1));
        Assert.Equal(TerrainType.UnlockedExit, Floor.Terrain[Floor.ExitCell]);
        Assert.Equal(0L, Floor.WornKeyCount(Hero.KeyRing));
    }

    [Fact]
    public async Task P510_KillingThrowLandsOnTopOfTheBossKey()
    {
        var goo = await Arena();
        int cell = goo.Cell;
        Hero.Cell = cell + 3;
        goo.Hp = 2;
        goo.DefenseSkill = goo.DrMax = 0;
        var spear = Give(ThrowingSpear);
        await Turn(goo, HeroIntent.Throw(spear.ItemId, cell));
        Assert.False(goo.IsAlive);
        Assert.True(Floor.BossDefeated);
        Assert.Equal(new[] { WornKey, ThrowingSpear },
            Floor.Items.Where(i => i.Cell == cell).Select(i => i.DefinitionId));
        await Resume();
        var top = Dungeon.BuildViewSnapshot().KnownItems.Last(i => i.Cell == cell);
        Assert.Equal(ThrowingSpear, top.DefinitionId);
        Hero.Cell = cell;
        await Act(HeroIntent.PickUp(cell, top.ItemId));
        Assert.NotNull(Bag.FindFirstInBackpackByDefinition(ThrowingSpear));
        Assert.Equal(0, Dungeon.BuildViewSnapshot().Hero.WornKeys);
        await Resume();
        var key = Assert.Single(Floor.Items, i => i.Cell == cell);
        Assert.Equal(WornKey, key.DefinitionId);
        await Act(HeroIntent.PickUp(cell, key.ItemId));
        Assert.Equal(1, Dungeon.BuildViewSnapshot().Hero.WornKeys);
        Assert.DoesNotContain(Floor.Items, i => i.Cell == cell);
    }

    [Theory]
    [InlineData(51, 5, 10, 8)]
    [InlineData(50, 2, 15, 12)]
    public async Task P403_A_NormalHitOozeAndWaterCleanse(int hp, int branch, int skill, int max)
    {
        var goo = await Arena();
        Hero.DefenseSkill = 5;
        goo.Hp = hp;
        int damage = 0;
        int seed = Enumerable.Range(0, 500).First(s =>
        {
            var rng = new JavaRandomStream(s);
            if (rng.NextInt(branch) == 0 || rng.NextFloat(skill) < rng.NextFloat(5)) return false;
            rng.NormalIntRange(0, 0);
            int armor = rng.NormalIntRange(Hero.ArmorDrMin, Hero.ArmorDrMax);
            rng.NormalIntRange(0, 0);
            damage = rng.NormalIntRange(1, max) - armor;
            return damage >= 2 && rng.NextInt(3) == 0;
        });
        int before = Hero.Hp;
        using (Random.PushSeed(Run, seed)) await Act(HeroIntent.Wait());
        var hit = Assert.Single(_events, e => e.Kind == DungeonFeedbackKind.MobAttackHit);
        Assert.Equal(damage, hit.Amount);
        Assert.Equal(before - damage - 1, Hero.Hp);
        Assert.Equal(19, BuffRules.GetBuff(Hero.Buffs, BuffKind.Ooze)!.Remaining);
        Assert.True(Floor.Battle!.Value.Qualified);
        Floor.SetTerrain(Hero.Cell + 1, TerrainType.Water);
        await Act(HeroIntent.Step(1, 0));
        Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.Ooze));
        Assert.Equal(before - damage - 1, Hero.Hp);
    }

    [Fact]
    public async Task P403_A_SlamAgainstMirrorDoesNotPenalizeHero()
    {
        var goo = await Arena();
        int cell = goo.Cell + Floor.Size.Width;
        var id = Actors.AllocateActorId(Run);
        var image = MobState.Create(id, MobKind.MirrorImage, cell);
        Floor.Mobs.Add(id, image);
        Actors.RegisterActor(Run, id, Time, 2, ActorPriorities.Mob,
            Dungeon.AllocateRegistrationOrder(Run));
        goo.PumpedUp = 2;
        goo.TargetCell = cell;
        using (Random.PushSeed(Run, 0)) await Act(HeroIntent.Wait());
        Assert.Equal(0, goo.PumpedUp);
        Assert.Equal(Hero.MaxHp, Hero.Hp);
        Assert.Contains(_events, e => e.Kind == DungeonFeedbackKind.MobAttackHit && e.TargetCell == cell && e.IsGooSlam);
        Assert.Equal(new GooBattle(48, 0, true), Floor.Battle);
    }

    [Theory]
    [InlineData(51, false)]
    [InlineData(50, false)]
    [InlineData(51, true)]
    [InlineData(50, true)]
    public async Task P403_A_ChargeThenSlamAtCurrentCellEvenOnMiss(int hp, bool miss)
    {
        var goo = await Arena();
        goo.Hp = hp;
        int seed = Enumerable.Range(0, 100).First(s => new JavaRandomStream(s).NextInt(hp == 50 ? 2 : 5) == 0);
        float start = Time;
        using (Random.PushSeed(Run, seed)) await Act(HeroIntent.Wait());
        Assert.Equal(1, goo.PumpedUp);
        Assert.Contains(_events, e => e.Kind == DungeonFeedbackKind.BossPumpUp && e.Amount == 1);
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal(goo.Cell + 2, Hero.Cell);
        Assert.Equal(2, goo.PumpedUp);
        Assert.Contains(_events, e => e.Kind == DungeonFeedbackKind.BossPumpUp && e.Amount == 2);
        int before = Hero.Hp;
        Hero.DefenseSkill = 5;
        int skill = hp == 50 ? 30 : 20;
        int last = Enumerable.Range(0, 10000).First(s =>
        {
            var stream = new JavaRandomStream(s);
            return (stream.NextFloat(skill) < stream.NextFloat(5)) == miss;
        });
        using (Random.PushSeed(Run, last)) await Act(HeroIntent.Wait());
        Assert.Equal(start + 3, Time);
        Assert.Equal(0, goo.PumpedUp);
        Assert.Equal(new GooBattle(46, 1, false), Floor.Battle);
        Assert.Equal(-100, Floor.Battle!.Value.Score(false));
        var hit = Assert.Single(_events, e => e.Kind == (miss ? DungeonFeedbackKind.MobAttackMiss : DungeonFeedbackKind.MobAttackHit));
        Assert.Equal((goo.Cell, Hero.Cell), (hit.SourceCell, hit.TargetCell));
        Assert.True(hit.IsGooSlam);
        Assert.InRange(hit.Amount, 0, miss ? 0 : hp == 50 ? 36 : 24);
        Assert.InRange(before - Hero.Hp, hit.Amount, hit.Amount + 1);
    }

    [Fact]
    public void P507_GooTelegraphUsesBothSightAndTwoWayBallistics()
    {
        var size = new GridSize(9, 9);
        var terrain = Enumerable.Repeat(TerrainType.Empty, size.Length).ToArray();
        var visible = Enumerable.Repeat(true, size.Length).ToArray();
        int source = size.PointToCell(4, 4);
        var snapshot = Dungeon.BuildViewSnapshot();
        int[] Cells(int phase) => GooTelegraph.Cells(snapshot with
        {
            Size = size, Terrain = [.. terrain], Visible = [.. visible]
        }, source, phase).ToArray();

        Assert.Empty(Cells(0));
        Assert.Equal(9, Cells(1).Length);
        Assert.Contains(source, Cells(1));
        Assert.Equal(25, Cells(2).Length);
        visible[source - 1] = false;
        Assert.DoesNotContain(source - 1, Cells(1));
        terrain[source + 1] = TerrainType.Wall;
        Assert.DoesNotContain(source + 1, Cells(1));
        Assert.DoesNotContain(source + 2 + size.Width, Cells(2));
        terrain[source + 1] = TerrainType.HighGrass;
        Assert.Contains(source + 1, Cells(1));
        Assert.DoesNotContain(source + 2, Cells(2));
        visible[source] = false;
        Assert.Empty(Cells(2));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task P403_B_OneWayWallRangeAndLossOfHuntingCancelWithoutScore(int phase)
    {
        var goo = await Arena();
        int w = Floor.Size.Width;
        int origin = goo.Cell;
        Hero.Cell = origin + w + 2;
        Floor.SetTerrain(origin + 1, TerrainType.Wall);
        const BallisticaFlags flags = BallisticaFlags.StopTarget | BallisticaFlags.StopSolid | BallisticaFlags.IgnoreSoftSolid;
        bool Clear(int a, int b) => Ballistica.Cast(Floor.Size, Floor.Terrain, [], a, b, flags).CollisionPos == b;
        Assert.True(Clear(origin, Hero.Cell));
        Assert.False(Clear(Hero.Cell, origin));
        goo.PumpedUp = phase;
        await Act(HeroIntent.Wait());
        Assert.Equal(0, goo.PumpedUp);
        Assert.DoesNotContain(_events, e => e.IsGooSlam);
        Floor.SetTerrain(origin + 1, TerrainType.Empty);
        goo.Cell = origin;
        Hero.Cell = origin + 3;
        goo.PumpedUp = phase;
        await Act(HeroIntent.Wait());
        Assert.Equal(0, goo.PumpedUp);
        goo.PumpedUp = phase;
        goo.AiState = MobAiState.Wandering;
        BuffRules.ApplyDurationBuff(goo.Buffs, BuffKind.Paralysis, 2);
        await Act(HeroIntent.Wait());
        Assert.Equal(0, goo.PumpedUp);
        Assert.Equal(new GooBattle(46, 0, true), Floor.Battle);
        Assert.Equal(Hero.MaxHp, Hero.Hp);
    }

    [Fact]
    public async Task P403_A_WaterHealingWhileParalyzedAndRegenTimeout()
    {
        var goo = await Arena();
        float hunger = Hero.Hunger.Level;
        goo.Hp = 51;
        BuffRules.ApplyDurationBuff(goo.Buffs, BuffKind.Paralysis, 100);
        BuffRules.ApplyDurationBuff(goo.Buffs, BuffKind.Corrosion, 1, 6);
        var projected = Dungeon.BuildViewSnapshot().VisibleMobs.Single(m => m.ActorId == goo.ActorId);
        Assert.Equal(1, MobHealthBar.Project(projected, true, goo.MaxHp, 2)?.DotWidth);
        await Act(HeroIntent.Wait());
        Assert.Equal(50, goo.Hp);
        Assert.True(Dungeon.BuildViewSnapshot().ActiveBoss!.IsEnraged);
        Assert.Single(_events, e => e.Kind == DungeonFeedbackKind.BossEnraged);
        Assert.Equal(new GooBattle(50, 0, true), Floor.Battle);
        Floor.SetTerrain(goo.Cell, TerrainType.Water);
        goo.Flying = true;
        await Act(HeroIntent.Wait());
        Assert.Equal(50, goo.Hp);
        goo.Flying = false;
        await Act(HeroIntent.Wait());
        Assert.Equal(51, goo.Hp);
        Assert.False(Dungeon.BuildViewSnapshot().ActiveBoss!.IsEnraged);
        Assert.Equal(new GooBattle(46.5f, 0, false), Floor.Battle);
        for (int i = 0; i < 20; i++) await Act(HeroIntent.Wait());
        Assert.True(Floor.Battle!.Value.RegenTurns < 0);
        Assert.False(Floor.RegenOn);
        Floor.SetTerrain(goo.Cell, TerrainType.Empty);
        Hero.Hp -= 5;
        int before = Hero.Hp;
        for (int i = 0; i < 12; i++) await Act(HeroIntent.Wait());
        Assert.Equal(before, Hero.Hp);
        Assert.Equal(hunger, Hero.Hunger.Level);
        float left = Floor.Battle.Value.RegenTurns;
        BuffRules.ApplyDurationBuff(goo.Buffs, BuffKind.Corrosion, 1, 20);
        await Act(HeroIntent.Wait());
        Assert.Equal(left + 15, Floor.Battle.Value.RegenTurns);
        Assert.True(Floor.RegenOn);
        for (int i = 0; i < 10; i++) await Act(HeroIntent.Wait());
        Assert.Equal(before + 1, Hero.Hp);
        Assert.True(Floor.IsLocked);
    }

    [Fact]
    public async Task P403_B_EarlyKeyDoesNotOpenExitOrConsumeTurn()
    {
        for (int depth = 2; depth <= 5; depth++)
        {
            Hero.Cell = Floor.ExitCell;
            await Act(HeroIntent.Descend());
        }
        Hero.Cell = Floor.ExitCell + Floor.Size.Width;
        Assert.True(Hero.KeyRing.AddKey(5, KeyKind.Worn));
        await Resume();
        float before = Time;
        await Act(HeroIntent.Step(0, -1));
        Assert.Equal(before, Time);
        Assert.Equal(TerrainType.LockedExit, Floor.Terrain[Floor.ExitCell]);
        Assert.Equal(1, Dungeon.BuildViewSnapshot().Hero.WornKeys);
    }

    [Fact]
    public async Task P403_B_BattleValidationAndLegacyLock()
    {
        var goo = await Arena();
        goo.PumpedUp = 1;
        await Resume();
        var file = new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId);
        var doc = JsonNode.Parse(await File.ReadAllTextAsync(file))!;
        var floor = doc["dungeon"]!["floors"]![4]!;
        var battle = floor["battle"]!;
        foreach (var value in new[] { 51f, .25f })
        {
            battle["regenTurns"] = value;
            Assert.False(RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).Success);
        }
        battle["regenTurns"] = 49f;
        battle["slamsAtHero"] = 1;
        Assert.False(RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).Success);
        battle.AsObject().Remove("slamsAtHero");
        Assert.False(RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).Success);
        floor.AsObject().Remove("battle");
        Assert.True(RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).Success);
        floor["isLocked"] = false;
        floor["terrain"]![Floor.EntranceCell] = (int)TerrainType.Entrance;
        Assert.False(RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).Success);
    }

    [Fact]
    public async Task P403_AB_DeathRetriesBlockedNeighborAndCanStackWithoutRepeatingRewards()
    {
        var goo = await Arena();
        int w = Floor.Size.Width;
        int[] offsets = [-w-1, -w, -w+1, -1, 1, w-1, w, w+1];
        foreach (int offset in offsets) Floor.SetTerrain(goo.Cell + offset, offset == 1 ? TerrainType.Empty : TerrainType.Wall);
        var expected = new JavaRandomStream(0);
        expected.NextFloat();
        int count = expected.NextFloat(10) switch { < 6 => 2, < 9 => 3, _ => 4 };
        Assert.Equal(3, count);
        int draws = 0;
        for (int i = 0; i < count; i++)
        {
            int direction;
            do
            {
                direction = expected.NextInt(8);
                if (draws++ == 0) Assert.NotEqual(1, offsets[direction]);
            } while (offsets[direction] != 1);
        }
        Assert.True(draws > count);
        var actual = new JavaRandomStream(0);
        var feedback = new List<DungeonFeedbackEvent>();
        goo.Hp = 0;
        for (int i = 0; i < 2; i++)
            NotifyDeath(null, Run, Dungeon, Floor, Hero, goo, Actors, actual, feedback);
        Assert.Equal(expected.Capture(), actual.Capture());
        Assert.Single(feedback, e => e.Kind == DungeonFeedbackKind.BossSlain);
        Assert.Equal(2, Hero.Level);
        Assert.Equal(0, Hero.Exp);
        Assert.Equal(1000, Floor.Battle!.Value.Score(Floor.BossDefeated));
        Assert.True(Floor.Battle.Value.Qualified);
        Assert.False(Floor.IsLocked);
        Assert.Single(Floor.Items, i => i.DefinitionId == WornKey && i.Cell == goo.Cell);
        var pile = Assert.Single(Floor.Items, i => i.DefinitionId == GooBlob);
        Assert.Equal((goo.Cell + 1, count), (pile.Cell, pile.Quantity));
    }

    [Theory]
    [InlineData(0, .95f, .95f)]
    [InlineData(49, 0f, .1f)]
    public async Task P403_R1_LockedRegenerationClock(int turns, float before, float after)
    {
        var goo = await Arena();
        BuffRules.ApplyDurationBuff(goo.Buffs, BuffKind.Paralysis, 60);
        if (turns > 0) Give(SaltCube).Level = 3;
        else for (int i = 0; i < 49; i++) await Act(HeroIntent.Wait());
        Assert.Equal(turns, Floor.Battle!.Value.RegenTurns);
        Hero.Hp -= 5;
        Hero.Hunger.PartialRegen = before;
        int hp = Hero.Hp;
        await Act(HeroIntent.Wait());
        Assert.Equal(hp, Hero.Hp);
        Assert.Equal(after, Hero.Hunger.PartialRegen, 5);
        await Resume();
        Assert.Equal(after, Hero.Hunger.PartialRegen, 5);
        Assert.Equal(Math.Max(turns - 1, 0), Floor.Battle!.Value.RegenTurns);
    }

    [Fact]
    public async Task P403_R1_DuplicatePreexistingKeyRejectedBeforeSettlement()
    {
        await Arena();
        Assert.True(Hero.KeyRing.AddKey(5, KeyKind.Worn));
        await Resume();
        var file = new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId);
        var doc = JsonNode.Parse(await File.ReadAllTextAsync(file))!;
        var key = doc["dungeon"]!["hero"]!["keys"]!.AsArray().Single(i => (int?)i!["depth"] == 5)!;
        key["count"] = 2;
        Assert.Equal(SaveErrorCode.ValidationFailed, RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).ErrorCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task P403_R1_PreexistingKeySurvivesKillSaveAndUnlock(bool onRing)
    {
        var goo = await Arena();
        if (onRing) Assert.True(Hero.KeyRing.AddKey(5, KeyKind.Worn));
        else Floor.Items.Add(GroundItemState.FromItemInstance(
            ItemInstance.Create(Dungeon.AllocateItemId(Run), WornKey, 1, 0, true, false), goo.Cell));
        goo.Hp = 1;
        goo.DrMax = 0;
        goo.SawHeroLastTurn = false;
        await Resume();
        await Act(HeroIntent.Step(-1, 0));
        Assert.True(Floor.BossDefeated);
        await Resume();
        if (!onRing) await Act(HeroIntent.Step(-1, 0));
        Assert.Equal(1, Hero.KeyRing.GetCount(5, KeyKind.Worn));
        Hero.Cell = Floor.ExitCell + Floor.Size.Width;
        await Act(HeroIntent.Step(0, -1));
        Assert.Equal(TerrainType.UnlockedExit, Floor.Terrain[Floor.ExitCell]);
        await Resume();
        Assert.Equal(0, Hero.KeyRing.GetCount(5, KeyKind.Worn));
        Assert.DoesNotContain(Floor.Items, i => i.DefinitionId == WornKey);
    }

    [Theory]
    [InlineData("isLocked")]
    [InlineData("bossDefeated")]
    public async Task P403_R1_OrdinaryFloorCannotInheritBossState(string flag)
    {
        await Resume();
        var file = new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId);
        var doc = JsonNode.Parse(await File.ReadAllTextAsync(file))!;
        doc["dungeon"]!["floors"]![0]![flag] = true;
        Assert.Equal(SaveErrorCode.ValidationFailed, RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).ErrorCode);
    }
}
