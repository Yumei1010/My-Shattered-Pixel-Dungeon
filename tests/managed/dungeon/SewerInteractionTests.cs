using System.Text.Json.Nodes;
using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.random;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.events;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.cqrs.persistence;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.command;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.pathfinding;
using MyShatteredPixelDungeon.scripts.world.tiles;
using MyShatteredPixelDungeon.scripts.world.traps;
using MyShatteredPixelDungeon.Tests.items;
using MyShatteredPixelDungeon.scripts.ui.spd;
using Xunit;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.dungeon;

public sealed class SewerInteractionTests : EquipmentCommandFixture
{
    [Theory]
    [InlineData(TerrainType.HighGrass)]
    [InlineData(TerrainType.FurrowedGrass)]
    public async Task SelfTrampleClearsGrassWithoutMoving(TerrainType terrain)
    {
        var cell = Hero.Cell;
        Floor.SetTerrain(cell, terrain);
        var before = Time;
        await Act(HeroIntent.MoveTo(cell));
        Assert.Equal(cell, Hero.Cell);
        Assert.Equal(TerrainType.Grass, Floor.Terrain[cell]);
        Assert.Equal(before + 1, Time);
    }

    private long _seed;
    protected override long RunSeed => _seed;

    private async Task Enter(int seed, int depth)
    {
        _seed = seed;
        await StartHero("warrior");
        for (int i = 1; i < depth; i++)
        {
            Hero.Cell = Floor.ExitCell;
            await Act(HeroIntent.Descend());
            Assert.Equal(i + 1, Floor.Depth);
        }
    }

    [Theory]
    [InlineData(0, SewerFeeling.Chasm)]
    [InlineData(1, SewerFeeling.Normal)]
    [InlineData(3, SewerFeeling.Grass)]
    [InlineData(9, SewerFeeling.Dark)]
    [InlineData(13, SewerFeeling.Water)]
    [InlineData(18, SewerFeeling.Large)]
    [InlineData(26, SewerFeeling.Secrets)]
    [InlineData(36, SewerFeeling.Traps)]
    public async Task FloorArrivalPreservesFeelingInHistoryAndOnResume(int seed, SewerFeeling expected)
    {
        await Enter(seed, 2);
        var view = Dungeon.BuildViewSnapshot();
        Assert.Equal(expected, view.Feeling);
        var arrival = new AdventureMessage(AdventureAction.Descend, Amount: 2, Extra: (int)expected);
        Assert.Contains(arrival, view.LogMessages);
        await Resume();
        var resumed = Dungeon.BuildViewSnapshot();
        Assert.Equal(expected, resumed.Feeling);
        Assert.Equal(0, resumed.LogSequence);
        Assert.Equal(view.LogMessages.ToArray(), resumed.LogMessages.ToArray());
    }

    [Fact]
    public async Task FloorArrivalUsesTheDestinationWhenBacktracking()
    {
        await Enter(9, 3);
        Hero.Cell = Floor.EntranceCell;
        await Act(HeroIntent.Ascend());
        var returning = new AdventureMessage(AdventureAction.Return, Amount: 2, Extra: (int)SewerFeeling.Dark);
        Assert.Contains(returning, Dungeon.CaptureMessages());
        Hero.Cell = Floor.EntranceCell;
        await Act(HeroIntent.Ascend());
        var view = Dungeon.BuildViewSnapshot();
        Assert.Equal(SewerFeeling.Normal, view.Feeling);
        Assert.Equal(SewerFeeling.Dark, view.FeelingAt(2));
        Hero.Cell = Floor.ExitCell;
        await Act(HeroIntent.Descend());
        Assert.Equal(2, Dungeon.CaptureMessages().Count(m => m == returning));
    }

    private int Beside(int cell)
    {
        return Enumerable.Range(0, Floor.Size.Length).First(c => Floor.Size.AreAdjacent(c, cell) &&
            Floor.GetCachedFlags()[c].HasFlag(TerrainFlags.Passable) &&
            !Floor.Mobs.Values.Any(m => m.IsAlive && m.Cell == c));
    }

    [Fact]
    public async Task P510_OpenHeapNextToHeroBeforeWalkingAndPickingUp()
    {
        int start = Hero.Cell, cell = start + 1;
        Floor.SetTerrain(cell, TerrainType.Empty);
        var heap = new GroundHeapState { Cell = cell, Kind = GroundHeapKind.Skeleton };
        var food = ItemInstance.Create(Dungeon.AllocateItemId(Run), Ration, 1, 0, true, false);
        heap.Items.Add(food);
        Floor.Heaps[cell] = heap;
        Floor.Visibility.ApplyCurrentFov(Enumerable.Repeat(true, Floor.Size.Length).ToArray());
        var open = HeroIntent.OpenHeap(Floor.Depth, cell, heap.Kind);
        float before = Time;
        int turn = Dungeon.TurnCount;
        await Act(HeroIntent.OpenHeap(Floor.Depth + 1, cell, heap.Kind));
        await Act(HeroIntent.OpenHeap(Floor.Depth, cell, GroundHeapKind.Chest));
        await Act(HeroIntent.OpenHeap(Floor.Depth, -1, heap.Kind));
        await Act(HeroIntent.OpenHeap(Floor.Depth, cell + 1, heap.Kind));
        Assert.Equal((start, before, turn), (Hero.Cell, Time, Dungeon.TurnCount));
        Assert.Same(heap, Floor.Heaps[cell]);

        var events = new List<DungeonFeedbackEvent>();
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e => events.AddRange(e.Snapshot.Feedback));
        await Act(open);
        Assert.Equal((start, before + 1, turn + 1), (Hero.Cell, Time, Dungeon.TurnCount));
        var opened = Assert.Single(events, f => f.OpenedHeap.HasValue);
        Assert.Equal((cell, GroundHeapKind.Skeleton), (opened.TargetCell, opened.OpenedHeap!.Value));
        Assert.Null(opened.PickedUpItemId);
        Assert.False(Floor.Heaps.ContainsKey(cell));
        await Resume();
        await Act(open);
        Assert.Equal((start, before + 1, turn + 1), (Hero.Cell, Time, Dungeon.TurnCount));
        await Act(HeroIntent.WalkTo(cell));
        Assert.Equal((cell, before + 2), (Hero.Cell, Time));
        var item = Assert.Single(Floor.Items, i => i.Cell == cell && i.DefinitionId == Ration);
        await Act(HeroIntent.PickUp(cell, item.ItemId));
        Assert.Equal((cell, before + 3), (Hero.Cell, Time));
        Assert.DoesNotContain(item, Floor.Items);
    }

    [Theory]
    [InlineData(GroundHeapKind.Chest, 1)]
    [InlineData(GroundHeapKind.LockedChest, 0)]
    [InlineData(GroundHeapKind.CrystalChest, 0)]
    public async Task P510_TransitDoesNotOpenHeapAndMissingKeysCostNoTime(GroundHeapKind kind, int cost)
    {
        int start = Hero.Cell, cell = start + 1;
        Floor.SetTerrain(cell, TerrainType.Empty);
        Floor.Heaps[cell] = new GroundHeapState { Cell = cell, Kind = kind };
        float before = Time;
        var open = HeroIntent.OpenHeap(Floor.Depth, cell, kind);
        await Act(HeroIntent.WalkTo(cell));
        Assert.Equal((cell, before + 1, true), (Hero.Cell, Time, Floor.Heaps.ContainsKey(cell)));
        await Act(open);
        Assert.Equal((cell, before + 1 + cost, cost == 0), (Hero.Cell, Time, Floor.Heaps.ContainsKey(cell)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task P510_ConfirmChasmWithoutSpendingAnExtraTurn(int levitation)
    {
        var start = Hero.Cell;
        int edge = start + 1;
        Floor.SetTerrain(edge, TerrainType.Chasm);
        if (levitation > 0) BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Levitation, levitation);
        float time = Time;
        int turn = Dungeon.TurnCount;
        await Act(HeroIntent.WalkTo(edge));
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal((1, start, time, turn), (Floor.Depth, Hero.Cell, Time, Dungeon.TurnCount));

        var jump = HeroIntent.Jump(1, start, edge);
        await Act(HeroIntent.Jump(2, start, edge));
        await Act(HeroIntent.Jump(1, start - 1, edge));
        await Act(HeroIntent.Jump(1, start, start + 2));
        await Act(HeroIntent.Jump(1, start, -1));
        Floor.SetTerrain(edge, TerrainType.Empty);
        await Act(jump);
        Floor.SetTerrain(edge, TerrainType.Chasm);
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Roots, 3);
        await Act(jump);
        BuffRules.RemoveBuff(Hero.Buffs, BuffKind.Roots);
        Assert.Equal((1, start, time, turn), (Floor.Depth, Hero.Cell, Time, Dungeon.TurnCount));
        await Act(jump);
        Assert.Equal(2, Floor.Depth);
        Assert.Equal(time, Time);
        Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.Levitation));
        Assert.True(BuffRules.HasBuff(Hero.Buffs, BuffKind.Bleeding));
        Assert.True(BuffRules.HasBuff(Hero.Buffs, BuffKind.Cripple));
        Assert.InRange(Hero.Hp, 1, Hero.MaxHp - 1);
        var landing = (Hero.Cell, Hero.Hp, Dungeon.TurnCount);
        await Resume();
        await Act(jump);
        Assert.Equal(2, Floor.Depth);
        Assert.Equal(landing, (Hero.Cell, Hero.Hp, Dungeon.TurnCount));
        Assert.Equal(time, Time);
        await Act(HeroIntent.Wait());
        Assert.Equal(time + 1, Time);
    }

    [Fact]
    public async Task P510_LevitationKeepsTheChasmPassableAndBlocksAStaleJump()
    {
        int start = Hero.Cell;
        Floor.SetTerrain(start + 1, TerrainType.Chasm);
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Levitation, 4);
        await Act(HeroIntent.Jump(1, start, start + 1));
        Assert.Equal((1, start, 0f), (Floor.Depth, Hero.Cell, Time));
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal((1, start + 1, 1f), (Floor.Depth, Hero.Cell, Time));
    }

    [Theory]
    [InlineData(0, 840)]
    [InlineData(1, 840)]
    [InlineData(4, 842)]
    public async Task P510_LaboratoryPlacesTheMissingPageBeforePaintingLaterRooms(int found, int entrance)
    {
        _seed = 494175135946L;
        await StartHero("warrior");
        for (int i = 0; i < found; i++)
        {
            var known = ItemInstance.Create(Dungeon.AllocateItemId(Run), AlchemyPage, 1, 0, true, false);
            Floor.Items.Add(GroundItemState.FromItemInstance(known, Hero.Cell, i));
            await Act(HeroIntent.PickUp(Hero.Cell, known.ItemId));
        }
        for (int i = 2; i <= 4; i++)
        {
            Hero.Cell = Floor.ExitCell;
            await Act(HeroIntent.Descend());
            Assert.Equal(i, Floor.Depth);
        }
        var crystals = Assert.Single(Floor.Items, i => i.DefinitionId == EnergyCrystal);
        Assert.Equal((430, 5), (crystals.Cell, crystals.Quantity));
        Assert.Contains(Floor.Items, i => i.Cell == 587 && i.DefinitionId == PotionPurity);
        Assert.Contains(Floor.Items, i => i.Cell == 642 && i.DefinitionId == PotionToxicGas);
        Assert.Equal((entrance, 1015), (Floor.EntranceCell, Floor.ExitCell));
        if (found == 4)
        {
            Assert.DoesNotContain(Floor.Items, i => i.DefinitionId == AlchemyPage);
            return;
        }

        var page = Assert.Single(Floor.Items, i => i.DefinitionId == AlchemyPage);
        Assert.Equal((432, found), (page.Cell, page.Page));
        await Resume();
        var saved = await Saved();
        var generation = saved["dungeon"]!["floors"]![3]!["generation"]!.AsObject();
        Assert.Equal(found, generation["laboratoryPage"]!.GetValue<int>());
        foreach (int invalid in new[] { -1, found + 1, 4 })
        {
            generation["laboratoryPage"] = invalid;
            Assert.False(RunSaveCodec.DeserializeAndValidate(saved.ToJsonString()).Success);
        }
        generation.Remove("laboratoryPage");
        Assert.False(RunSaveCodec.DeserializeAndValidate(saved.ToJsonString()).Success);
        var restored = Assert.Single(Floor.Items, i => i.DefinitionId == AlchemyPage);
        Assert.Equal((page.Cell, page.Page, page.ItemId), (restored.Cell, restored.Page, restored.ItemId));
        Hero.Cell = restored.Cell;
        await Act(HeroIntent.PickUp(restored.Cell, restored.ItemId));
        Assert.NotEqual(0UL, Hero.Quests.Pages & JournalPages.Unlock(AlchemyPage, found));
        await Resume();
        Assert.Equal(entrance, Floor.EntranceCell);
        Assert.DoesNotContain(Floor.Items, i => i.DefinitionId == AlchemyPage);
        Hero.Cell = Floor.ExitCell;
        await Act(HeroIntent.Descend());
        Assert.Equal(5, Floor.Depth);
        Assert.Null(Floor.Generation!.LaboratoryPage);
        await Resume();
        Assert.Equal(5, Floor.Depth);
    }

    [Theory]
    [InlineData(494175135946L, false)]
    [InlineData(494175135946L, true)]
    [InlineData(2666391431013L, false)]
    public async Task P510_SearchPageControlsNewFloorTwoDoorsOnly(long seed, bool alreadyFound)
    {
        _seed = seed;
        await StartHero("warrior");
        ulong search = JournalPages.Unlock(GuidePage, 0);
        if (alreadyFound)
        {
            var known = ItemInstance.Create(Dungeon.AllocateItemId(Run), GuidePage, 1, 0, true, false);
            Floor.Items.Add(GroundItemState.FromItemInstance(known, Hero.Cell, 0));
            await Act(HeroIntent.PickUp(Hero.Cell, known.ItemId));
        }
        Assert.Equal(alreadyFound, (Hero.Quests.Pages & search) != 0);
        Hero.Cell = Floor.ExitCell;
        await Act(HeroIntent.Descend());
        Assert.Equal(2, Floor.Depth);
        var doors = seed == 494175135946L ? new[] { 147, 339 } : new[] { 756, 820 };
        if (alreadyFound)
        {
            Assert.Equal(TerrainType.Door, Floor.Terrain[147]);
            Assert.DoesNotContain(Floor.Items, i => i.DefinitionId == GuidePage && i.Page == 0);
            return;
        }

        var page = Assert.Single(Floor.Items, i => i.DefinitionId == GuidePage && i.Page == 0);
        if (seed == 2666391431013L) Assert.Equal(TerrainType.Water, Floor.Terrain[page.Cell]);
        Assert.All(doors, door => Assert.Equal(TerrainType.SecretDoor, Floor.Terrain[door]));
        Assert.Null(Hero.Milestones.TutorialDoors);
        Hero.Cell = page.Cell;
        await Act(HeroIntent.PickUp(page.Cell, page.ItemId));
        Assert.NotEqual(0UL, Hero.Quests.Pages & search);
        Assert.DoesNotContain(Floor.Items, i => i.ItemId == page.ItemId);
        await Resume();
        Assert.All(doors, door => Assert.Equal(TerrainType.SecretDoor, Floor.Terrain[door]));
        int target = doors[0];
        Hero.Cell = Beside(target);
        float time = Time;
        await Act(HeroIntent.Search());
        Assert.Equal(time + 2, Time);
        Assert.Equal(TerrainType.Door, Floor.Terrain[target]);
        Assert.Equal(TerrainType.SecretDoor, Floor.Terrain[doors[1]]);
        Hero.Cell = Floor.EntranceCell;
        await Act(HeroIntent.Ascend());
        Assert.Equal(1, Floor.Depth);
        await Act(HeroIntent.Descend());
        Assert.Equal(TerrainType.Door, Floor.Terrain[target]);
        Assert.Equal(TerrainType.SecretDoor, Floor.Terrain[doors[1]]);
        Assert.DoesNotContain(Floor.Items, i => i.DefinitionId == GuidePage && i.Page == 0);
    }

    private MobState Ghost => Floor.Mobs.Values.Single(m => m.Kind == MobKind.SadGhost);
    private MobState Quarry => Floor.Mobs.Values.Single(m => m.IsGhostTarget);

    private async Task Talk()
    {
        Hero.Cell = Beside(Ghost.Cell);
        float time = Time;
        await Act(HeroIntent.MoveTo(Ghost.Cell));
        Assert.Equal(time, Time);
    }

    private async Task<JsonNode> Saved()
    {
        var file = new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId);
        return JsonNode.Parse(await File.ReadAllTextAsync(file))!;
    }

    [Fact]
    public async Task OnlyInactiveFloorCanStoreResidualCooldown()
    {
        await Enter(3, 2);
        await Resume();
        var save = await Saved();
        var floors = save["dungeon"]!["floors"]!.AsArray();
        var previous = floors.Single(f => f!["depth"]!.GetValue<int>() == 1)!["mobs"]![0]!;
        var current = floors.Single(f => f!["depth"]!.GetValue<int>() == 2)!["mobs"]![0]!;
        Assert.Null(previous["offFloorDelay"]);
        Assert.Null(current["offFloorDelay"]);
        previous["offFloorDelay"] = -0.25f;
        Assert.False(RunSaveCodec.DeserializeAndValidate(save.ToJsonString()).Success);
        previous["offFloorDelay"] = .25f;
        Assert.True(RunSaveCodec.DeserializeAndValidate(save.ToJsonString()).Success);
        current["offFloorDelay"] = .25f;
        Assert.False(RunSaveCodec.DeserializeAndValidate(save.ToJsonString()).Success);
    }

    [Fact]
    public async Task P402_QuarryUsesLivePlantsAfterResume()
    {
        await Enter(3, 2);
        await Resume();
        const int cell = 162;
        Assert.True(Floor.Plants.ContainsKey(cell));
        async Task TryOnlyPlantCell()
        {
            var visible = Enumerable.Repeat(true, Floor.Size.Length).ToArray();
            visible[cell] = false;
            Floor.Visibility.ApplyCurrentFov(visible);
            using (_arch.Context.GetModel<RandomModel>()!.PushSeed(Run, 100))
                await Talk();
        }

        await TryOnlyPlantCell();
        Assert.Null(Hero.Quests.Hunt);
        Assert.DoesNotContain(Floor.Mobs.Values, m => m.IsGhostTarget);

        // 移除植物后存读，原格应能作为任务目标，不能沿用初生时的植物清单。
        Assert.True(Floor.Plants.Remove(cell));
        await Resume();
        Assert.False(Floor.Plants.ContainsKey(cell));
        await TryOnlyPlantCell();
        Assert.Equal(cell, Quarry.Cell);
        var id = Quarry.ActorId;
        await Resume();
        Assert.Equal(id, Quarry.ActorId);
        Assert.Equal(new GhostHunt(2, id.Value), Hero.Quests.Hunt);
    }

    [Theory]
    [InlineData(3, 2, MobKind.FetidRat, 0, false)]
    [InlineData(0, 3, MobKind.GnollTrickster, 1, false)]
    [InlineData(1, 4, MobKind.GreatCrab, 0, true)]
    public async Task P402_HuntReturnPreviewAndClaim(int seed, int depth, MobKind kind, int choice, bool full)
    {
        await Enter(seed, depth);
        var prizes = Ghost.LootItems.Select(i => i.ItemId).ToArray();
        await Resume();
        var conversations = new List<DungeonFeedbackEvent>();
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e =>
            conversations.AddRange(e.Snapshot.Feedback.Where(f => f.Kind == DungeonFeedbackKind.GhostSpoke)));
        Floor.Visibility.ApplyCurrentFov(Enumerable.Repeat(true, Floor.Size.Length).ToArray());
        await Talk();
        Assert.Null(Hero.Quests.Hunt);
        Floor.Visibility.ApplyCurrentFov(new bool[Floor.Size.Length]);
        await Talk();
        Assert.Equal(kind, Quarry.Kind);
        var id = Quarry.ActorId;
        Assert.Equal(new GhostHunt(depth, id.Value), Hero.Quests.Hunt);
        await Talk();
        Assert.Equal(id, Quarry.ActorId);
        Assert.Equal(3, conversations.Count);
        Assert.All(conversations, cue => Assert.Equal((Ghost.Cell, Hero.Cell), (cue.SourceCell, cue.TargetCell)));
        var early = new HeroIntent(HeroIntentKind.ClaimGhostReward, TargetCell: Ghost.Cell,
            TargetActor: Ghost.ActorId, TargetItemId: prizes[choice]);
        await Act(early);
        Assert.False(Hero.GhostQuestCompleted);
        Hero.Cell = Floor.EntranceCell;
        await Act(HeroIntent.Ascend());
        Assert.Equal(depth - 1, Floor.Depth);
        await Resume();
        var doc = await Saved();
        doc["dungeon"]!["hero"]!["quests"]!["hunt"]!["processed"] = true;
        Assert.False(RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).Success);
        Hero.Cell = Floor.ExitCell;
        await Act(HeroIntent.Descend());
        Assert.Equal(id, Quarry.ActorId);
        Assert.Equal(prizes, Ghost.LootItems.Select(i => i.ItemId));
        Hero.Cell = Beside(Quarry.Cell);
        Quarry.Hp = 1;
        Quarry.DrMax = 0;
        Quarry.AiState = MobAiState.Sleeping;
        var cell = Quarry.Cell;
        await Act(HeroIntent.MoveTo(cell));
        Assert.False(Quarry.IsAlive);
        Assert.Equal(new GhostHunt(depth, id.Value, 1000, true), Hero.Quests.Hunt);
        if (kind == MobKind.GreatCrab) Assert.Contains(Floor.Items, i => i.DefinitionId == MysteryMeat && i.Quantity == 2);
        if (kind == MobKind.GnollTrickster) Assert.Contains(Floor.Items, i => i.Cell == cell && i.Level == 0 &&
            !i.Cursed && ItemCatalog.Get(i.DefinitionId).Category == ItemCategory.MissileWeapon);
        if (kind == MobKind.FetidRat) Assert.NotEmpty(Floor.StenchGas);
        await Resume();
        for (int i = 0; i < 10 && BuffRules.IsParalyzed(Hero.Buffs); i++) await Act(HeroIntent.Wait());
        Assert.False(BuffRules.IsParalyzed(Hero.Buffs));
        await Talk();
        var options = Dungeon.BuildViewSnapshot().QuestOptions;
        Assert.Equal(prizes, options.Select(o => o.Intent.TargetItemId));
        Assert.Equal(prizes, options.Select(o => o.Reward!.ItemId));
        Assert.Equal(new[] { ItemCategory.Weapon, ItemCategory.Armor }, options.Select(o => o.Reward!.Category));
        Assert.All(options, o =>
        {
            Assert.False(o.Reward!.Identified);
            Assert.Equal(0, o.Reward.Level);
            Assert.Null(o.Reward.Glyph);
            Assert.Null(o.Reward.Modifier);
        });
        await Talk();
        Assert.Equal(options.ToArray(), Dungeon.BuildViewSnapshot().QuestOptions.ToArray());
        await Resume();
        var intent = options[choice].Intent;
        await Act(intent with { TargetItemId = int.MaxValue });
        Assert.False(Hero.GhostQuestCompleted);
        if (full)
            for (int i = 0; i < HeroBelongingsState.BackpackCapacity && !Bag.IsBackpackFull; i++) Give(ArmorLeather);
        float time = Time;
        await Act(intent);
        Assert.Equal(time + (full ? 0 : 1), Time);
        Assert.True(Hero.GhostQuestCompleted);
        Assert.DoesNotContain(Floor.Mobs.Values, m => m.Kind == MobKind.SadGhost);
        await Resume();
        await Act(options[1 - choice].Intent);
        Assert.True(Hero.GhostQuestCompleted);
        Assert.Equal(time + (full ? 0 : 1), Time);
        if (full) Assert.Contains(Floor.Items, i => i.ItemId == prizes[choice] && i.Cell == intent.TargetCell && i.Identified);
        else Assert.True(Bag.FindInBackpack(prizes[choice])!.Identified);
        Assert.Null(Bag.FindInBackpack(prizes[1 - choice]));
        Assert.DoesNotContain(Floor.Items, i => i.ItemId == prizes[1 - choice]);
    }

    private IEnumerable<int> Cells(SewerRoomStyle style)
    {
        SewerGenerationState? prior = null;
        for (int depth = 1; depth < Floor.Depth; depth++)
            prior = SewerFloorGenerator.GenerateNext(_seed, depth, prior).Generation;
        var r = SewerFloorGenerator.GenerateNext(_seed, Floor.Depth, prior).Trace!.Rooms.Single(room => room.Spec.Style == style).Bounds;
        for (int y = r.InnerTop; y <= r.InnerBottom; y++)
        for (int x = r.InnerLeft; x <= r.InnerRight; x++)
            yield return Floor.Size.PointToCell(x, y);
    }

    private async Task StepOn(int cell)
    {
        Hero.Cell = Beside(cell);
        await Act(HeroIntent.MoveTo(cell));
    }

    private async Task Pick(string id)
    {
        var item = Floor.Items.First(i => i.DefinitionId == id);
        Hero.Cell = item.Cell;
        await Act(HeroIntent.MoveTo(item.Cell));
        Assert.DoesNotContain(item, Floor.Items);
    }

    [Fact]
    public void FogDistinguishesMappedMemoryAndBothSidesOfWalls()
    {
        var size = new GridSize(7, 7);
        var terrain = Enumerable.Repeat(TerrainType.Empty, size.Length).ToArray();
        var visible = new bool[size.Length];
        var known = new bool[size.Length];
        var mapped = new bool[size.Length];
        int c = size.PointToCell(3, 3);
        visible[c] = known[c] = known[c - 1] = known[c + 1] = mapped[c + 1] = true;
        DungeonViewSnapshot Snapshot() => Dungeon.BuildViewSnapshot() with
        {
            Size = size, Terrain = [.. terrain], Visible = [.. visible], Visited = [.. known], MappedOnly = [.. mapped]
        };
        byte[] Pixel(int cell, int half = 0, bool bright = false)
        {
            var image = new DungeonFog(Snapshot()).Rasterize(bright);
            int offset = ((cell / size.Width * 2 * size.Width + cell % size.Width) * 2 + half) * 4;
            return image[offset..(offset + 4)];
        }
        Assert.Equal(new byte[] { 0, 0, 0, 0 }, Pixel(c));
        Assert.Equal(new byte[] { 0, 0, 0, 153 }, Pixel(c - 1));
        Assert.Equal(new byte[] { 25, 51, 102, 153 }, Pixel(c + 1));
        Assert.Equal(new byte[] { 25, 51, 136, 119 }, Pixel(c + 1, bright: true));
        Assert.Equal(new byte[] { 0, 0, 0, 255 }, Pixel(c + 2));
        terrain[c] = TerrainType.Wall;
        Assert.Equal(255, Pixel(c)[3]);
        terrain[c + size.Width] = TerrainType.Wall;
        Assert.Equal(Pixel(c - 1), Pixel(c));
        Assert.Equal(Pixel(c + 1), Pixel(c, 1));
        known[c + 1] = mapped[c + 1] = false;
        Assert.Equal(255, Pixel(c, 1)[3]);
        Assert.Equal(0, new DungeonFog(Snapshot()).WallBlock(c));
    }

    [Fact]
    public void FogClearsSolidInteriorsButKeepsTheInwardHalfAtMapEdges()
    {
        var size = new GridSize(7, 7);
        int Block(int floor, int seen, int wall)
        {
            var terrain = Enumerable.Repeat(TerrainType.Wall, size.Length).ToArray();
            terrain[floor] = TerrainType.Empty;
            var known = new bool[size.Length];
            known[seen] = true;
            var fog = new DungeonFog(Dungeon.BuildViewSnapshot() with
            {
                Size = size, Terrain = [.. terrain], Visible = [.. known], Visited = [.. known], MappedOnly = []
            });
            return fog.WallBlock(wall);
        }

        Assert.Equal(-1, Block(11, 18, 24));
        Assert.Equal(0, Block(15, 15, 21));
        Assert.Equal(1, Block(19, 19, 27));
        Assert.Equal(1, Block(33, 33, 41));
    }

    [Fact]
    public void WallShadowsDistinguishCornersPitsAlchemyAndRegionalDoors()
    {
        var size = new GridSize(7, 7);
        var terrain = Enumerable.Repeat(TerrainType.Empty, size.Length).ToArray();
        const int c = 24;
        int Shadow(TerrainType tile, int depth = 1)
        {
            terrain[c] = tile;
            return new DungeonFog(Dungeon.BuildViewSnapshot() with
            {
                Size = size, Terrain = [.. terrain], Depth = depth
            }).Occlusion(c);
        }

        Assert.Equal(0, Shadow(TerrainType.Empty));
        terrain[c - 8] = terrain[c + 6] = terrain[c - 6] = TerrainType.Wall;
        Assert.Equal(4 + 8 * 3, Shadow(TerrainType.Water));
        terrain[c - 7] = TerrainType.Wall;
        Assert.Equal(40 + 1, Shadow(TerrainType.Grass));
        Assert.Equal(4 + 8 * 3, Shadow(TerrainType.Alchemy));
        Assert.Equal(0, Shadow(TerrainType.Chasm));
        Assert.Equal(14, Shadow(TerrainType.Door));
        terrain[c - 1] = terrain[c + 1] = TerrainType.Wall;
        Assert.Equal(40 + 2 + 16, Shadow(TerrainType.Empty));
        Assert.Equal(47, Shadow(TerrainType.OpenDoor, 5));
        Assert.Equal(15, Shadow(TerrainType.LockedDoor, 6));
    }

    [Fact]
    public void VisualGridAlternatesTilesAndUsesDoorOrientation()
    {
        var terrain = Enumerable.Repeat(TerrainType.Empty, 49).ToArray();
        int Tile(int level = 1, int cell = 24) => DungeonTileSheetRules.ResolveGridTile(7, terrain, cell, level);
        Assert.Equal(-1, Tile(0));
        Assert.Equal(-1, Tile(cell: 23));
        Assert.Equal(0, Tile());
        terrain[24] = TerrainType.HighGrass;
        Assert.Equal(2, Tile(3));
        terrain[24] = TerrainType.Water;
        Assert.Equal(1, Tile(2));
        terrain[24] = TerrainType.Wall;
        Assert.Equal(-1, Tile());
        terrain[24] = TerrainType.Door;
        Assert.Equal(4, Tile());
        terrain[24] = TerrainType.OpenDoor;
        Assert.Equal(8, Tile());
        terrain[17] = TerrainType.Wall;
        Assert.Equal(12, Tile());
    }

    [Fact]
    public void FlashResolvesEachHitSeparatelyAndHungerIgnoresShields()
    {
        var first = new HeroDamageBeat(new(20, 20, 0), new(16, 20, 0), 0, false);
        var next = new HeroDamageBeat(first.After, new(12, 20, 0), 0, false);
        Assert.Equal(0f, CombatVisualRules.FlashIntensity(first));
        Assert.Equal(0f, CombatVisualRules.FlashIntensity(next));
        Assert.True(CombatVisualRules.FlashIntensity(first with { After = next.After }) > 0);
        var low = new HeroDamageBeat(new(3, 20, 8), new(2, 20, 8), 0, false);
        Assert.Equal(0f, CombatVisualRules.FlashIntensity(low));
        Assert.Equal(.2777778f, CombatVisualRules.FlashIntensity(low with { IsHunger = true }), 5);
        Assert.Equal(0f, CombatVisualRules.FlashIntensity(new HeroDamageBeat(new(11, 20, 0), new(11, 20, 1), 4, false)));
    }

    [Fact]
    public void CombatVisualsScaleToActualLossAndVictimHealth()
    {
        Assert.Equal(0f, CombatVisualRules.FlashIntensity(40, 39, 40));
        Assert.Equal(.05625f, CombatVisualRules.FlashIntensity(40, 25, 40), 5);
        Assert.Equal(1 / 3f, CombatVisualRules.FlashIntensity(10, 2, 40));
        Assert.Equal(1 / 3f, CombatVisualRules.FlashIntensity(2, 0, 40));
        Assert.Equal(0f, CombatVisualRules.FlashIntensity(0, 0, 40));
        Assert.Equal(0, CombatVisualRules.SplashCount(0, 20));
        Assert.Equal(4, CombatVisualRules.SplashCount(5, 20));
        Assert.Equal(9, CombatVisualRules.SplashCount(40, 20));
    }

    [Fact]
    public void FieldProjectionSharesFirePriorityAndDropsOutOfSightDescriptions()
    {
        var snap = Dungeon.BuildViewSnapshot();
        var visible = new bool[snap.Size.Length];
        visible[1] = visible[2] = true;
        snap = snap with
        {
            Visible = [.. visible], VisibleEternalFire = [1, 3], VisibleLiquidFire = [1, 2, 3],
            VisibleToxicGas = [2, 3]
        };
        var fields = DungeonField.Visible(snap).ToArray();
        Assert.Equal(3, fields.Length);
        var fire = Assert.Single(fields, f => f.Cell == 1).Field;
        Assert.Equal("elmo", fire.Profile);
        Assert.Equal("levels.rooms.special.magicalfireroom$eternalfire.desc", fire.DescriptionKey);
        Assert.Equal(new[] { "actors.blobs.fire.desc", "actors.blobs.toxicgas.desc" },
            fields.Where(f => f.Cell == 2).Select(f => f.Field.DescriptionKey));
        Assert.DoesNotContain(fields, f => f.Cell == 3);
    }

    [Theory]
    [InlineData(1425, true)]  // directly north of 1460
    [InlineData(1426, true)]  // touches one fire orthogonally and two diagonally
    [InlineData(1390, false)] // two cells north
    [InlineData(1424, false)] // diagonal only
    [InlineData(1495, true)]  // inside the room
    public async Task P507_EternalFireReachesCardinalNeighbors(int cell, bool burns)
    {
        await Enter(0, 2);
        await Pick(PotionFrost);
        Assert.Equal(Enumerable.Range(1460, 7), Cells(SewerRoomStyle.MagicalFire).Where(Floor.LiquidFire.ContainsKey).Order());
        if (cell == 1424) Floor.SetTerrain(cell, TerrainType.Empty);
        Hero.Cell = cell;
        await Resume();
        int hp = Hero.Hp;
        await Act(HeroIntent.Wait());
        Assert.Equal(burns, BuffRules.HasBuff(Hero.Buffs, BuffKind.Burning));
        if (burns)
        {
            Assert.InRange(hp - Hero.Hp, 1, 3);
            Assert.Equal(3f, Assert.Single(Hero.Buffs, b => b.Kind == BuffKind.Burning).Remaining);
        }
        else Assert.Equal(hp, Hero.Hp);
        await Resume();
        Assert.Equal(burns, BuffRules.HasBuff(Hero.Buffs, BuffKind.Burning));
        Assert.Equal(cell, Hero.Cell);
    }

    [Theory]
    [InlineData(PotionFrost)]
    [InlineData(PotionPurity)]
    public async Task P507_EternalFireBlocksStepsAndPathsUntilCleared(string potion)
    {
        await Enter(0, 2);
        await Pick(PotionFrost);
        if (potion == PotionPurity) Give(potion);
        Hero.Cell = 1425;
        await Resume();
        float time = Time;
        const TerrainFlags movement = TerrainFlags.Passable | TerrainFlags.Avoid;
        Assert.Equal(TerrainType.EmptySp, Floor.Terrain[1460]);
        Assert.All(Enumerable.Range(1460, 7), n => Assert.Equal(TerrainFlags.None, Floor.GetCachedFlags()[n] & movement));
        Floor.SetTerrain(1460, TerrainType.EmptySp);
        Assert.Equal(TerrainFlags.None, Floor.GetCachedFlags()[1460] & movement);
        await Act(HeroIntent.Step(0, 1));
        await Act(HeroIntent.WalkTo(1460));
        await Act(HeroIntent.WalkTo(1495));
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Levitation, 5);
        await Act(HeroIntent.Step(0, 1));
        await Act(HeroIntent.WalkTo(1495));
        BuffRules.RemoveBuff(Hero.Buffs, BuffKind.Levitation);
        Assert.Equal(1425, Hero.Cell);
        Assert.Equal(time, Time);
        Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.Burning));

        var events = new List<DungeonFeedbackEvent>();
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e => events.AddRange(e.Snapshot.Feedback));
        await Act(HeroIntent.Throw(Bag.FindFirstInBackpackByDefinition(potion)!.ItemId, 1462));
        Assert.Equal(1425, Assert.Single(events, e => e.Kind == DungeonFeedbackKind.ProjectileThrown).TargetCell);
        Assert.Equal(time + 1, Time);
        Assert.All(Enumerable.Range(1460, 7), n => Assert.Equal(TerrainFlags.Passable, Floor.GetCachedFlags()[n] & movement));
        Assert.Equal(potion == PotionFrost, BuffRules.HasBuff(Hero.Buffs, BuffKind.Burning));
        Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.Chill));
        if (potion == PotionFrost)
            Assert.Equal(new[] { 1390, 1391, 1425, 1426 }, Floor.Freezing.Keys.Order());
        await Resume();
        Assert.DoesNotContain(Enumerable.Range(1460, 7), Floor.LiquidFire.ContainsKey);
        await Act(HeroIntent.Step(0, 1));
        Assert.Equal(1460, Hero.Cell);
        Assert.Equal(time + 2, Time);
        if (potion == PotionFrost)
            Assert.Equal(2f, Assert.Single(Hero.Buffs, b => b.Kind == BuffKind.Burning).Remaining);
        else Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.Burning));
    }

    [Fact]
    public async Task P507_EternalFireRespectsBrimstoneAndNormalFireDuration()
    {
        await Enter(0, 2);
        Hero.Cell = 1425;
        Hero.EquippedArmor!.Glyph = new(ArmorGlyphRules.Brimstone, GlyphGrade.Uncommon);
        int hp = Hero.Hp;
        await Act(HeroIntent.Wait());
        Assert.Equal(hp, Hero.Hp);
        Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.Burning));
        Hero.EquippedArmor.Glyph = null;
        Floor.LiquidFire[1425] = 3;
        await Act(HeroIntent.Wait());
        Assert.Equal(7f, Assert.Single(Hero.Buffs, b => b.Kind == BuffKind.Burning).Remaining);
        await Act(HeroIntent.Step(0, -1));
        Assert.Equal(6f, Assert.Single(Hero.Buffs, b => b.Kind == BuffKind.Burning).Remaining);
    }

    [Fact]
    public async Task P507_EternalFireBurnsNeighborOnceAndProtectsInsideLoot()
    {
        await Enter(0, 2);
        Hero.Cell = 1425;
        var mob = Target();
        Assert.Equal(1426, mob.Cell);
        BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Roots, 4);
        var outside = DropScroll(1427);
        var inside = DropScroll(1497);
        Floor.SetTerrain(1428, TerrainType.Water);
        var water = DropScroll(1428);
        Floor.SetTerrain(1429, TerrainType.Grass);
        var events = new List<DungeonFeedbackEvent>();
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e => events.AddRange(e.Snapshot.Feedback));
        await Act(HeroIntent.Wait());
        Assert.Contains(mob.Buffs, b => b.Kind == BuffKind.Burning);
        Assert.Single(events, e => e.Kind == DungeonFeedbackKind.BuffApplied && e.TargetCell == mob.Cell && e.Amount == 4);
        Assert.DoesNotContain(outside, Floor.Items);
        Assert.Contains(inside, Floor.Items);
        Assert.Contains(water, Floor.Items);
        Assert.Equal(4, Floor.LiquidFire[1429]);
        Assert.Equal(TerrainType.Grass, Floor.Terrain[1429]);
        await Act(HeroIntent.Wait());
        Assert.Equal(TerrainType.Grass, Floor.Terrain[1429]);
        Assert.Equal(3, Floor.LiquidFire[1429]);
        Assert.Equal(3f, Assert.Single(Hero.Buffs, b => b.Kind == BuffKind.Burning).Remaining);
        for (int i = 0; i < 3; i++) await Act(HeroIntent.Wait());
        Assert.Equal(TerrainType.Embers, Floor.Terrain[1429]);

        GroundItemState DropScroll(int cell)
        {
            var scroll = ItemInstance.Create(Dungeon.AllocateItemId(Run), ScrollIdentify, 1, 0, true, false);
            var item = GroundItemState.FromItemInstance(scroll, cell);
            Floor.Items.Add(item);
            return item;
        }
    }

    [Fact]
    public async Task P507_EternalFireQuenchesOnDiagonalCold()
    {
        await Enter(0, 2);
        Hero.Cell = 1495;
        Floor.SetTerrain(1424, TerrainType.Empty);
        Floor.Freezing[1424] = 1;
        await Act(HeroIntent.Wait());
        Assert.DoesNotContain(Enumerable.Range(1460, 7), Floor.LiquidFire.ContainsKey);
        Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.Burning));
        Assert.True(Floor.GetCachedFlags()[1460].HasFlag(TerrainFlags.Passable));
    }

    [Theory]
    [InlineData(1, .9f)]
    [InlineData(2, .8f)]
    [InlineData(5, .5f)]
    [InlineData(10, .5f)]
    public void P510_ChillSpeedIsCappedAndDoesNotStackWithSlow(int turns, float multiplier)
    {
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Chill, turns);
        Assert.Equal(multiplier, BuffRules.ComputeChillSpeedMultiplier(Hero.Buffs), 5);
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Slow, 1);
        Assert.Equal(1f, BuffRules.ComputeChillSpeedMultiplier(Hero.Buffs));
    }

    [Fact]
    public async Task P510_ChillingTrapSeedsOnlyOpenCellsAndColdSurvivesTheDoorAndReload()
    {
        Hero.Cell++; // 保留原出生梯，便于用正式存档重载这段走廊。
        int center = Hero.Cell + 1, door = center + 1, width = Floor.Size.Width;
        foreach (int dy in new[] { -width, 0, width })
        foreach (int dx in new[] { -1, 0, 1 })
            Floor.SetTerrain(center + dy + dx, TerrainType.Wall);
        int[] wet = [center - width - 1, center - width];
        foreach (int cell in wet) Floor.SetTerrain(cell, TerrainType.Water);
        Floor.SetTerrain(center - 1, TerrainType.Empty);
        Floor.SetTerrain(center, TerrainType.SecretTrap);
        Floor.Traps[center] = new TrapRuntimeState { Kind = TrapKind.Chilling, Cell = center };
        Floor.SetTerrain(door, TerrainType.Door);
        Floor.SetTerrain(door + 1, TerrainType.Empty);
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal(TerrainType.InactiveTrap, Floor.Terrain[center]);
        Assert.False(Floor.Traps[center].Active);
        Assert.Equal(new[] { wet[0], wet[1], center - 1, center }, Floor.Freezing.Keys.Order());
        Assert.All(Floor.Freezing.Values, v => Assert.Equal(9, v));
        var chill = Assert.Single(Hero.Buffs, b => b.Kind == BuffKind.Chill);
        Assert.Equal(2f, chill.Remaining);
        Assert.Equal(1f, Time);
        await Resume();
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal(door, Hero.Cell);
        Assert.Equal(TerrainType.OpenDoor, Floor.Terrain[door]);
        Assert.Equal(2.25f, Time, 4);
        Assert.False(Floor.Freezing.ContainsKey(door));
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal(door + 1, Hero.Cell);
        Assert.Equal(2.25f + 1f / .925f, Time, 4);
        Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.Chill));
        await Resume();
        int before = Floor.Freezing[center];
        // 结算时刻为 0、1、2、3。3.331 回合已过了第四次寒气作用。
        Assert.Equal(6, before);
        for (int i = 1; i <= 5; i++)
        {
            await Act(HeroIntent.Wait());
            Assert.Equal(before - i, Floor.Freezing[center]);
        }
        await Act(HeroIntent.Step(-1, 0));
        Assert.Equal(door, Hero.Cell);
        Assert.Empty(Floor.Freezing);
        await Resume();
        await Act(HeroIntent.Step(-1, 0));
        Assert.Equal(center, Hero.Cell);
        Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.Chill));
        Assert.Equal(9.25f + 1f / .925f, Time, 4);
    }

    [Fact]
    public async Task P507_FrostHitsInsideEdgeAfterTheBarrierIsScanned()
    {
        await Enter(0, 2);
        await Pick(PotionFrost);
        Hero.Cell = 1495;
        await Act(HeroIntent.Throw(Bag.FindFirstInBackpackByDefinition(PotionFrost)!.ItemId, 1462));
        Assert.DoesNotContain(Enumerable.Range(1460, 7), Floor.LiquidFire.ContainsKey);
        Assert.Equal(new[] { 1495, 1496, 1530, 1531 }, Floor.Freezing.Keys.Order());
        Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.Burning));
        Assert.Equal(2f, Assert.Single(Hero.Buffs, b => b.Kind == BuffKind.Chill).Remaining);
    }

    [Fact]
    public async Task FireWallProjectionTracksSightAndRestoredExtinction()
    {
        await Enter(0, 2);
        var cells = Cells(SewerRoomStyle.MagicalFire).Where(Floor.LiquidFire.ContainsKey).Order().ToArray();
        Assert.True(cells.Length >= 3);
        var view = new bool[Floor.Size.Length];
        view[cells[0]] = true;
        Floor.Visibility.ApplyCurrentFov(view);
        Floor.Visibility.MarkMapped(cells[^1]);
        var snapshot = Dungeon.BuildViewSnapshot();
        Assert.Equal(new[] { cells[0] }, snapshot.VisibleEternalFire.ToArray());
        Assert.Equal("elmo", Assert.Single(DungeonField.Visible(snapshot), p => p.Cell == cells[0]).Field.Profile);
        Assert.True(snapshot.Visited[cells[^1]]);
        Assert.True(snapshot.MappedOnly[cells[^1]]);
        Assert.False(snapshot.MappedOnly[cells[0]]);
        await Pick(PotionFrost);
        Hero.Cell = Beside(cells[0]);
        await Act(HeroIntent.Wait());
        await Resume();
        Assert.Contains(cells[0], Dungeon.BuildViewSnapshot().VisibleEternalFire);
        await ExportRoom("burning");
        await Act(HeroIntent.Throw(Bag.FindFirstInBackpackByDefinition(PotionFrost)!.ItemId, cells[0]));
        await Resume();
        Assert.True(Dungeon.BuildViewSnapshot().VisibleEternalFire.IsDefaultOrEmpty);
        Assert.DoesNotContain(DungeonField.Visible(Dungeon.BuildViewSnapshot()), p => p.Field.Profile == "elmo");
        await ExportRoom("extinguished");

        async Task ExportRoom(string name)
        {
            if (Environment.GetEnvironmentVariable("SPD_P507_FIXTURES") is not { Length: > 0 } root) return;
            var dest = Directory.CreateDirectory(Path.Combine(root, name));
            await File.WriteAllTextAsync(Path.Combine(dest.FullName, "slot_1.json"), (await Saved()).ToJsonString());
        }
    }

    [Fact]
    public async Task P402_FrostClearsEntireBarrierOnce()
    {
        await Enter(0, 2);
        await Pick(PotionFrost);
        int[] cells = Cells(SewerRoomStyle.MagicalFire).Where(Floor.LiquidFire.ContainsKey).ToArray();
        Assert.True(cells.Length >= 3);
        await Resume();
        Assert.All(cells, c => Assert.True(Floor.LiquidFire.ContainsKey(c)));
        int cell = cells[0];
        Hero.Cell = Beside(cell);
        await Act(HeroIntent.Throw(Bag.FindFirstInBackpackByDefinition(PotionFrost)!.ItemId, cell));
        Assert.DoesNotContain(cells, Floor.LiquidFire.ContainsKey);
        await Resume();
        await Act(HeroIntent.Wait());
        Assert.DoesNotContain(cells, Floor.LiquidFire.ContainsKey);
    }

    [Fact]
    public async Task P402_VentsRefillAfterDispersal()
    {
        await Enter(2, 2);
        Assert.NotEmpty(Floor.ToxicGas);
        await Pick(PotionPurity);
        int cell = Floor.Traps.Values.First(t => t.Kind == scripts.world.traps.TrapKind.ToxicVent).Cell;
        Assert.Equal(((int)TrapColor.Black, (int)TrapShape.Grill), TrapCatalog.GetAtlasTileCoords(TrapKind.ToxicVent, false));
        Assert.False(TrapCatalog.Get(TrapKind.ToxicVent).CanBeHidden);
        Hero.Cell = Beside(cell);
        await Act(HeroIntent.Throw(Bag.FindFirstInBackpackByDefinition(PotionPurity)!.ItemId, cell));
        Assert.InRange(Floor.ToxicGas.GetValueOrDefault(cell), 1, 12);
        await Resume();
        await Act(HeroIntent.Wait());
        Assert.True(Floor.ToxicGas.ContainsKey(cell));
    }

    [Fact]
    public async Task AwarenessWellRevealsItemNeighborhoodThenLeavesMemoryAcrossReload()
    {
        await Enter(2, 1);
        int well = Cells(SewerRoomStyle.MagicWell).Single(Floor.Wells.ContainsKey);
        Floor.Wells[well] = WellKind.Awareness;
        int distant = Floor.Items.First(i => Floor.Size.ChebyshevDistance(well, i.Cell) > 12).Cell;
        var mapped = Floor.Visibility.CaptureMapped();
        await StepOn(well);
        Assert.True(BuffRules.HasBuff(Hero.Buffs, BuffKind.Awareness));
        Assert.Equal(mapped.ToArray(), Floor.Visibility.CaptureMapped().ToArray());
        await Resume();
        Assert.True(BuffRules.HasBuff(Hero.Buffs, BuffKind.Awareness));
        foreach (int row in new[] { -Floor.Size.Width, 0, Floor.Size.Width })
        foreach (int dx in new[] { -1, 0, 1 })
            Assert.True(Floor.Visibility.IsVisible(distant + row + dx));
        await Act(HeroIntent.Wait());
        Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.Awareness));
        Assert.False(Floor.Visibility.IsVisible(distant));
        Assert.True(Floor.Visibility.IsVisited(distant));
    }

    [Theory]
    [InlineData(2, 1, SewerRoomStyle.MagicWell)]
    [InlineData(3, 4, SewerRoomStyle.SecretWell)]
    public async Task P402_WellSpentOnce(int seed, int depth, SewerRoomStyle style)
    {
        await Enter(seed, depth);
        int well = Cells(style).Single(Floor.Wells.ContainsKey);
        await StepOn(well);
        Assert.Equal(TerrainType.EmptyWell, Floor.Terrain[well]);
        await Resume();
        Assert.False(Floor.Wells.ContainsKey(well));
        await StepOn(well);
        Assert.Equal(TerrainType.EmptyWell, Floor.Terrain[well]);
    }

    [Theory]
    [InlineData(0, 4, SewerRoomStyle.Laboratory)]
    [InlineData(5, 2, SewerRoomStyle.SecretLaboratory)]
    public async Task P402_LabEnergyAndRecipe(int seed, int depth, SewerRoomStyle style)
    {
        await Enter(seed, depth);
        var cells = Cells(style).ToHashSet();
        int pot = cells.Single(c => Floor.Terrain[c] == TerrainType.Alchemy);
        Floor.Visibility.MarkMapped(pot);
        var known = Dungeon.BuildViewSnapshot();
        var bubble = Assert.Single(DungeonField.Visible(known), e => e.Cell == pot && e.Field.Profile == "bubble");
        Assert.Equal(.33f, bubble.Field.Interval);
        Assert.True(bubble.Field.AlwaysVisible);
        Assert.Empty(bubble.Field.DescriptionKey);
        var crystal = Floor.Items.First(i => cells.Contains(i.Cell) && i.DefinitionId == EnergyCrystal);
        await StepOn(crystal.Cell);
        Assert.True(Hero.AlchemyEnergy >= crystal.Quantity);
        var scroll = Floor.Items.First(i => i.DefinitionId == ScrollUpgrade);
        await Pick(scroll.DefinitionId);
        Hero.Cell = Beside(pot);
        var item = Bag.FindFirstInBackpackByDefinition(ScrollUpgrade)!;
        var recipe = HeroIntent.Brew(0, "scroll_to_stone", item.ItemId, pot: pot);
        await Act(recipe with { TargetCell = -1 });
        Assert.Equal(0, Hero.Alchemy.Sequence);
        await Act(recipe);
        Assert.Equal(1, Hero.Alchemy.Sequence);
        Assert.NotNull(Bag.FindFirstInBackpackByDefinition(StoneOfEnchantment));
        await Resume();
        await Act(recipe);
        Assert.Equal(1, Hero.Alchemy.Sequence);
        Assert.Contains((depth, RoomLandmark.Alchemy), Dungeon.BuildViewSnapshot().RoomLandmarks);
    }

    [Theory]
    [InlineData(1, 4, SewerRoomStyle.CrystalVault)]
    [InlineData(8, 1, SewerRoomStyle.CrystalChoice)]
    [InlineData(1, 1, SewerRoomStyle.CrystalPath)]
    public async Task P402_CrystalChoiceConsumesExactlyOneKey(int seed, int depth, SewerRoomStyle style)
    {
        await Enter(seed, depth);
        bool vault = style == SewerRoomStyle.CrystalVault;
        bool Locked(int c) => vault ? Floor.Heaps.GetValueOrDefault(c)?.Kind == GroundHeapKind.CrystalChest
            : Floor.Terrain[c] == TerrainType.CrystalDoor;
        var locks = Cells(style).Where(Locked).ToArray();
        Assert.NotEmpty(locks);
        await StepOn(locks[0]);
        Assert.True(Locked(locks[0]));
        await Pick(CrystalKey);
        int keys = Hero.KeyRing.GetCount(depth, KeyKind.Crystal);
        Assert.True(keys > 0);
        await StepOn(locks[0]);
        Assert.False(Locked(locks[0]));
        Assert.Equal(keys - 1, Hero.KeyRing.GetCount(depth, KeyKind.Crystal));
        await Resume();
        Assert.False(Locked(locks[0]));
        Assert.All(locks.Skip(1), c => Assert.True(Locked(c)));
    }

    [Fact]
    public async Task P402_SentryChargesResumesAndResets()
    {
        await Enter(7, 3);
        await Pick(PotionHaste);
        var sentry = Floor.Mobs.Values.Single(m => m.Kind == MobKind.Sentry);
        var cells = Cells(SewerRoomStyle.Sentry).ToArray();
        Hero.Cell = cells.First(c => Floor.Terrain[c] == TerrainType.EmptySp && Floor.Size.AreAdjacent(c, sentry.Cell));
        DungeonViewSnapshot? snapshot = null;
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e => snapshot = e.Snapshot);
        await Act(HeroIntent.Wait());
        Assert.Single(snapshot!.Feedback, f => f.Kind == DungeonFeedbackKind.SentryCharging && f.SourceCell == sentry.Cell);
        Assert.True(Assert.Single(snapshot!.VisibleMobs, m => m.ActorId == sentry.ActorId).SentryCharging);
        float charge = sentry.SentryCharge;
        Assert.True(charge > 0);
        await Resume();
        sentry = Floor.Mobs[sentry.ActorId];
        Assert.Equal(charge, sentry.SentryCharge);
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e => snapshot = e.Snapshot);
        await Act(HeroIntent.Wait());
        Assert.True(sentry.SentryCharge < charge);
        Assert.DoesNotContain(snapshot!.Feedback, f => f.Kind == DungeonFeedbackKind.SentryCharging);
        int hp = Hero.Hp;
        for (int n = 0; n < 5 && hp == Hero.Hp; n++) await Act(HeroIntent.Wait());
        Assert.True(Hero.Hp < hp);
        var beam = Assert.Single(snapshot!.Feedback, f => f.SourceCell == sentry.Cell && f.Kind == DungeonFeedbackKind.MobAttackHit);
        Assert.Equal((Hero.Cell, DungeonDamageSource.Magic), (beam.TargetCell, beam.DamageSource));
        Hero.Cell = cells.First(c => Floor.Terrain[c] == TerrainType.Empty);
        await Act(HeroIntent.UseItem(Bag.FindFirstInBackpackByDefinition(PotionHaste)!.ItemId));
        Assert.Equal(0, sentry.SentryCharge);
        Assert.DoesNotContain(snapshot!.VisibleMobs, m => m.SentryCharging);
        Assert.True(BuffRules.HasBuff(Hero.Buffs, BuffKind.Haste));
        Hero.Cell = cells.First(c => Floor.Terrain[c] == TerrainType.EmptySp && Floor.Size.AreAdjacent(c, sentry.Cell));
        await Act(HeroIntent.Step(0, 0));
        Assert.True(sentry.SentryCharge > 0);
        Assert.Single(snapshot!.Feedback, f => f.Kind == DungeonFeedbackKind.SentryCharging && f.SourceCell == sentry.Cell);
    }

    [Theory]
    [InlineData(0, 1, SewerRoomStyle.Runestone)]
    [InlineData(1, 3, SewerRoomStyle.Library)]
    [InlineData(1, 3, SewerRoomStyle.SecretHoard)]
    [InlineData(2, 3, SewerRoomStyle.SecretHoneypot)]
    [InlineData(3, 2, SewerRoomStyle.Treasury)]
    [InlineData(3, 2, SewerRoomStyle.SecretRunestone)]
    [InlineData(6, 2, SewerRoomStyle.SecretArtillery)]
    [InlineData(6, 4, SewerRoomStyle.SecretLarder)]
    [InlineData(7, 1, SewerRoomStyle.Armory)]
    [InlineData(7, 4, SewerRoomStyle.SecretLibrary)]
    [InlineData(0, 4, SewerRoomStyle.Storage)]
    public async Task P402_RoomLootLeavesFloorOnce(int seed, int depth, SewerRoomStyle style)
    {
        await Enter(seed, depth);
        var cells = Cells(style).ToHashSet();
        if (style is SewerRoomStyle.Storage or SewerRoomStyle.SecretRunestone)
        {
            await Pick(PotionLiquidFlame);
            int wall = style == SewerRoomStyle.Storage ? Array.IndexOf(Floor.Terrain, TerrainType.Barricade)
                : cells.First(c => Floor.Terrain[c] == TerrainType.Bookshelf);
            Hero.Cell = Beside(wall);
            await Act(HeroIntent.Throw(Bag.FindFirstInBackpackByDefinition(PotionLiquidFlame)!.ItemId, wall));
            Assert.Equal(4, Floor.LiquidFire[wall]);
            for (int i = 0; i < 4; i++)
            {
                Assert.Equal(style == SewerRoomStyle.Storage ? TerrainType.Barricade : TerrainType.Bookshelf, Floor.Terrain[wall]);
                await Act(HeroIntent.Wait());
            }
            Assert.Equal(TerrainType.Embers, Floor.Terrain[wall]);
        }
        if (style == SewerRoomStyle.SecretHoneypot)
            Assert.Contains(Floor.Mobs.Values, m => m.Kind == MobKind.Bee && cells.Contains(m.Cell));
        var item = Floor.Items.FirstOrDefault(i => cells.Contains(i.Cell) &&
            (style != SewerRoomStyle.SecretHoneypot || i.DefinitionId == Honeypot));
        if (item == null)
        {
            Assert.Equal(SewerRoomStyle.Treasury, style);
            int chest = cells.First(Floor.Heaps.ContainsKey);
            await StepOn(chest);
            Assert.False(Floor.Heaps.ContainsKey(chest));
            return;
        }
        int before = Hero.Gold;
        await StepOn(item.Cell);
        Assert.DoesNotContain(item, Floor.Items);
        if (item.DefinitionId == Gold) Assert.True(Hero.Gold > before);
        else if (item.DefinitionId == DoubleBomb) Assert.Equal(2, Bag.CountByDefinition(Bomb));
        else Assert.True(Bag.CountByDefinition(item.DefinitionId) >= item.Quantity);
        await Resume();
        Assert.DoesNotContain(Floor.Items, i => i.ItemId == item.ItemId);
    }

    [Theory]
    [InlineData(0, 1, SewerRoomStyle.Pool, PotionInvisibility)]
    [InlineData(0, 2, SewerRoomStyle.Crypt, null)]
    [InlineData(0, 3, SewerRoomStyle.Traps, PotionLevitation)]
    [InlineData(2, 4, SewerRoomStyle.SecretSummoning, null)]
    [InlineData(7, 3, SewerRoomStyle.SecretMaze, null)]
    public async Task P402_OpenGeneratedHeap(int seed, int depth, SewerRoomStyle style, string? aid)
    {
        await Enter(seed, depth);
        var cells = Cells(style).ToHashSet();
        if (aid != null)
        {
            await Pick(aid);
            await Act(HeroIntent.UseItem(Bag.FindFirstInBackpackByDefinition(aid)!.ItemId));
            Assert.True(BuffRules.HasBuff(Hero.Buffs, aid == PotionInvisibility ? BuffKind.Invisibility : BuffKind.Levitation));
        }
        int chest = cells.First(Floor.Heaps.ContainsKey);
        Assert.NotEmpty(Floor.Heaps[chest].Items);
        await StepOn(chest);
        Assert.False(Floor.Heaps.ContainsKey(chest));
        if (style == SewerRoomStyle.Crypt) Assert.Contains(Floor.Mobs.Values, m => m.Kind == MobKind.Wraith);
        await Resume();
        Assert.False(Floor.Heaps.ContainsKey(chest));
    }

    [Theory]
    [InlineData(3, 1, SewerRoomStyle.Garden)]
    [InlineData(0, 4, SewerRoomStyle.SecretGarden)]
    public async Task P402_TrampleGarden(int seed, int depth, SewerRoomStyle style)
    {
        await Enter(seed, depth);
        int cell = Cells(style).First(c => Floor.Plants.ContainsKey(c) || Floor.Terrain[c] == TerrainType.HighGrass);
        await StepOn(cell);
        Assert.False(Floor.Plants.ContainsKey(cell));
        Assert.NotEqual(TerrainType.HighGrass, Floor.Terrain[cell]);
    }

    [Theory]
    [InlineData(1228, 1, SewerRoomStyle.Garden)]
    [InlineData(101, 2, SewerRoomStyle.SecretGarden)]
    public async Task GardenShaftsAndShadowsFollowVisibleInteriorAcrossReload(int seed, int depth, SewerRoomStyle style)
    {
        await Enter(seed, depth);
        var cells = Cells(style).ToArray();
        Assert.Equal(49, cells.Length);
        int center = cells[24];
        Floor.Visibility.MarkMapped(center);
        Assert.DoesNotContain((depth, RoomLandmark.Garden), Dungeon.BuildViewSnapshot().RoomLandmarks);
        Hero.Cell = center;
        var events = new List<DungeonFeedbackEvent>();
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e => events.AddRange(e.Snapshot.Feedback));
        float hunger = Hero.Hunger.Level;
        await Act(HeroIntent.Wait());
        await Act(HeroIntent.Wait());
        Assert.Single(events, e => e.Kind == DungeonFeedbackKind.BuffApplied && e.EffectBuff == BuffKind.Shadows);
        Assert.Equal(hunger + 4f / 3, Hero.Hunger.Level, 4);
        await Resume();
        var snap = Dungeon.BuildViewSnapshot();
        Assert.Contains((depth, RoomLandmark.Garden), snap.RoomLandmarks);
        var status = Assert.Single(snap.Hero.Buffs, b => b.Kind == BuffKind.Shadows);
        Assert.Equal(1, status.Remaining);
        Assert.Equal("shadows", BuffIcon.For(status)?.Name);
        Assert.Equal(9, snap.Visible.Count(v => v));
        var shafts = DungeonField.Visible(snap).Where(e => e.Field.Profile == "shaft").ToArray();
        Assert.Equal(9, shafts.Length);
        Assert.All(shafts, entry =>
        {
            Assert.InRange(Floor.Size.ChebyshevDistance(center, entry.Cell), 0, 1);
            Assert.Equal(.9f, entry.Field.Interval);
            Assert.True(entry.Field.Light);
            Assert.Equal("actors.blobs.foliage.desc", entry.Field.DescriptionKey);
        });
        // 走回门格后恢复视野，原有隐形药水不受影响。
        int door = cells[3] - Floor.Size.Width;
        Floor.SetTerrain(door, TerrainType.OpenDoor);
        Hero.Cell = cells[3];
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Invisibility, 5);
        await Act(HeroIntent.Step(0, -1));
        Assert.Equal(door, Hero.Cell);
        Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.Shadows));
        Assert.True(BuffRules.HasBuff(Hero.Buffs, BuffKind.Invisibility));
        Assert.DoesNotContain(door, Dungeon.BuildViewSnapshot().VisibleFoliage);
        Hero.Cell = Floor.EntranceCell;
        await Act(HeroIntent.Wait());
        Assert.Equal(hunger + 3, Hero.Hunger.Level, 4);
        Assert.DoesNotContain(DungeonField.Visible(Dungeon.BuildViewSnapshot()), e => e.Field.Profile == "shaft");
    }

    [Fact]
    public async Task GardenShadowsRequireDistanceFromEnemiesButLightAndGrassRemain()
    {
        await Enter(1228, 1);
        var garden = Cells(SewerRoomStyle.Garden).ToArray();
        Hero.Cell = garden[24];
        var mob = Target();
        BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Paralysis, 10);
        int ashes = garden[9], diagonal = ashes - 1 - Floor.Size.Width;
        Floor.SetTerrain(ashes, TerrainType.Embers);
        Floor.LiquidFire[diagonal] = 3;
        await Act(HeroIntent.Wait());
        Assert.Equal(TerrainType.Embers, Floor.Terrain[ashes]);
        Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.Shadows));
        Assert.Contains(Hero.Cell, Dungeon.BuildViewSnapshot().VisibleFoliage);
        mob.Cell = garden[40];
        Floor.LiquidFire.Clear();
        await Act(HeroIntent.Wait());
        Assert.Equal(TerrainType.Grass, Floor.Terrain[ashes]);
        Assert.True(BuffRules.HasBuff(Hero.Buffs, BuffKind.Shadows));
        mob.Cell = Hero.Cell + 1;
        await Act(HeroIntent.Wait());
        Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.Shadows));
    }

    [Fact]
    public async Task GardenRefreshesBeforeFirstFractionalStepAndAllowsMagicalSight()
    {
        await Enter(1228, 1);
        var garden = Cells(SewerRoomStyle.Garden).ToArray();
        Hero.Cell = garden[24];
        Floor.SetTerrain(Hero.Cell + 1, TerrainType.Grass);
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Haste, 3);
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.MagicalSight, 3);
        float start = Time;
        await Act(HeroIntent.Step(1, 0));
        Assert.InRange(Time - start, .3f, .4f);
        Assert.True(BuffRules.HasBuff(Hero.Buffs, BuffKind.Shadows));
        Assert.Equal(49, Dungeon.BuildViewSnapshot().VisibleFoliage.Length);
    }

    [Fact]
    public async Task P402_StatueKeepsItsOwnEquipmentUntilDeath()
    {
        await Enter(2, 2);
        var statue = Floor.Mobs.Values.Single(m => m.Kind == MobKind.Statue);
        int prize = statue.LootItems.First().ItemId;
        Assert.True(statue.IsPassiveNpc);
        Hero.Cell = Beside(statue.Cell);
        await Act(HeroIntent.Wait());
        Assert.Contains((Floor.Depth, RoomLandmark.Statue), Dungeon.BuildViewSnapshot().RoomLandmarks);
        statue.Hp = 1;
        statue.DrMax = 0;
        await StepOn(statue.Cell);
        Assert.False(statue.IsAlive);
        Assert.Empty(statue.LootItems);
        await Resume();
        Assert.DoesNotContain((Floor.Depth, RoomLandmark.Statue), Dungeon.BuildViewSnapshot().RoomLandmarks);
        Assert.Single(Floor.Items, i => i.ItemId == prize && i.Identified);
    }

    [Fact]
    public async Task P402_SacrificeRespawnsOnlyAfterDiscoveryAndOnlySpendsOnSuccess()
    {
        await Enter(0, 3);
        int altar = Floor.SacrificePrize!.Value.Cell;
        var actors = _arch.Context.GetModel<ActorModel>()!;
        void ClearMobs()
        {
            foreach (var id in Floor.Mobs.Keys) actors.RemoveActor(Run, id);
            Floor.Mobs.Clear();
        }
        ClearMobs();
        Floor.Visibility.MarkMapped(altar);
        await Act(HeroIntent.Wait());
        Assert.Empty(Floor.Mobs);
        Assert.Equal(3, Floor.SacrificeBonusSpawns);

        var seen = new bool[Floor.Size.Length];
        seen[altar] = true;
        Floor.Visibility.ApplyCurrentFov(seen);
        var ring = Enumerable.Range(0, Floor.Size.Length).Where(c => Floor.Size.AreAdjacent(Hero.Cell, c))
            .ToDictionary(c => c, c => Floor.Terrain[c]);
        foreach (int c in ring.Keys) Floor.SetTerrain(c, TerrainType.Wall);
        await Act(HeroIntent.Wait());
        Assert.Empty(Floor.Mobs);
        Assert.Equal(3, Floor.SacrificeBonusSpawns);
        foreach (var (c, terrain) in ring) Floor.SetTerrain(c, terrain);

        var paths = new GridPathfinder().BuildDistanceMap(Floor.Size, Hero.Cell,
            TerrainRules.BuildPassableMask(Floor.GetCachedFlags(), allowAvoid: true));
        for (int left = 2; left >= 0; left--)
        {
            await Act(HeroIntent.Wait());
            var mob = Assert.Single(Floor.Mobs.Values);
            Assert.Equal(left, Floor.SacrificeBonusSpawns);
            Assert.False(Floor.Visibility.IsVisible(mob.Cell));
            Assert.InRange(paths[mob.Cell], 4, GridPathfinder.UnreachableDistance - 1);
            Assert.True(actors.TryGetEntry(mob.ActorId, out _));
            await Act(HeroIntent.Wait());
            Assert.Single(Floor.Mobs);
            Assert.Equal(left, Floor.SacrificeBonusSpawns);
            ClearMobs();
        }
        await Act(HeroIntent.Wait());
        Assert.Empty(Floor.Mobs);
        Assert.Equal(0, Floor.SacrificeBonusSpawns);
    }

    [Fact]
    public async Task P402_SacrificeSpawnsValidateBalanceAndDefaultLegacySaves()
    {
        await Enter(0, 3);
        await Resume();
        Assert.Equal(3, Floor.SacrificeBonusSpawns);
        var saved = await Saved();
        var floor = saved["dungeon"]!["floors"]![2]!.AsObject();
        Assert.Null(floor["sacrificeBonusSpawns"]);
        floor["sacrificeBonusSpawns"] = 0;
        var depleted = RunSaveCodec.DeserializeAndValidate(saved.ToJsonString()).Value!;
        Assert.Equal(0, depleted.Floors.Single(f => f.Depth == 3).SacrificeBonusSpawns);
        foreach (int invalid in new[] { -1, 4 })
        {
            floor["sacrificeBonusSpawns"] = invalid;
            Assert.False(RunSaveCodec.DeserializeAndValidate(saved.ToJsonString()).Success);
        }
        floor.Remove("sacrificeBonusSpawns");
        var legacy = RunSaveCodec.DeserializeAndValidate(saved.ToJsonString()).Value!;
        Assert.Equal(3, legacy.Floors.Single(f => f.Depth == 3).SacrificeBonusSpawns);
    }

    [Fact]
    public async Task P402_SacrificeSurvivesReloadAndPaysOnce()
    {
        await Enter(0, 3);
        var prize = Floor.SacrificePrize!.Value;
        Assert.Equal(18, Floor.SacrificeRemaining);
        int cell = prize.Cell + 1;
        var events = new List<DungeonFeedbackEvent>();
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e => events.AddRange(e.Snapshot.Feedback));
        Hero.Cell = prize.Cell;
        await Act(HeroIntent.Wait());
        await Act(HeroIntent.Wait());
        Assert.Single(events, e => e.Kind == DungeonFeedbackKind.SacrificeMarked && e.TargetCell == prize.Cell);
        var snap = Dungeon.BuildViewSnapshot();
        Assert.Contains((3, RoomLandmark.SacrificialFire), snap.RoomLandmarks);
        var fire = Assert.Single(DungeonField.Visible(snap), e => e.Field.Profile == "sacrifice");
        Assert.Equal(prize.Cell, fire.Cell);
        Assert.Equal(.1f, fire.Field.Interval, 5);
        Assert.Equal("actors.blobs.sacrificialfire.desc", fire.Field.DescriptionKey);
        for (int i = 0; i < 5 && Floor.SacrificeRemaining > 0; i++)
        {
            var mob = Floor.Mobs.Values.First(m => !m.IsPassiveNpc && m.IsAlive && m.ExpReward >= 2 && !m.IsHiddenMimic);
            mob.Cell = cell;
            mob.Hp = 1;
            mob.DrMax = 0;
            mob.AiState = MobAiState.Sleeping;
            Hero.Cell = prize.Cell;
            await Act(HeroIntent.MoveTo(cell));
            Assert.False(mob.IsAlive);
            int remaining = Floor.SacrificeRemaining;
            Assert.Contains(Dungeon.BuildViewSnapshot().LogMessages,
                m => m?.Action == (remaining > 0 ? AdventureAction.SacrificeWorthy : AdventureAction.SacrificeReward));
            await Resume();
            if (remaining > 0)
            {
                Assert.Equal(4 + i, Floor.SacrificeBonusSpawns);
                Assert.True(Assert.Single(DungeonField.Visible(Dungeon.BuildViewSnapshot()),
                    e => e.Field.Profile == "sacrifice").Field.Interval < .1f);
            }
            Assert.Equal(remaining, Floor.SacrificeRemaining);
        }
        Assert.Null(Floor.SacrificePrize);
        Assert.DoesNotContain((3, RoomLandmark.SacrificialFire), Dungeon.BuildViewSnapshot().RoomLandmarks);
        Assert.Null(Dungeon.BuildViewSnapshot().VisibleSacrificialFire);
        Assert.Single(Floor.Items, i => i.Cell == prize.Cell && i.DefinitionId == prize.DefinitionId && i.Cursed);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(Ankh)]
    [InlineData(BlessedAnkh)]
    public async Task P402_SacrificeHeroPaysBeforeOrdinaryResurrectionOnly(string? revival)
    {
        await Enter(0, 3);
        var prize = Floor.SacrificePrize!.Value;
        if (revival != null) Give(revival);
        Hero.Cell = prize.Cell + 1;
        await Act(HeroIntent.Wait());
        await Resume();
        // 和标题页一样加载全局进度，才会发布新徽章提示。
        await _arch.Context.SendCommandAsync(new QueryPlayerProgressCommand(RequestId.NewId()));
        var events = new List<DungeonFeedbackEvent>();
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e => events.AddRange(e.Snapshot.Feedback));
        Hero.Hp = 1;
        Hero.Hunger.Level = 450;
        Hero.Hunger.PartialDamage = .99f;
        await Act(HeroIntent.Wait());
        Assert.DoesNotContain(events, e => e.Kind == DungeonFeedbackKind.SacrificeMarked && e.TargetCell == Hero.Cell);
        bool paid = revival != BlessedAnkh;
        Assert.Equal(paid, events.Any(e => e.Kind == DungeonFeedbackKind.Sacrifice && e.TargetCell == prize.Cell));
        Assert.Equal(revival == null, Dungeon.IsGameOver);
        Assert.Equal(revival == Ankh, Hero.PendingResurrection);
        Assert.Equal(revival == BlessedAnkh, events.Any(e => e.Kind == DungeonFeedbackKind.HeroRevived));
        Assert.Equal(paid, Hero.Milestones.Badges.HasFlag(PlayerBadges.Sacrificed));
        Assert.Equal(paid, _arch.Context.GetModel<PlayerProgressModel>()!.Current!.Has(PlayerBadges.Sacrificed));
        Assert.Equal(paid, Floor.SacrificePrize == null);
        if (paid)
        {
            var logs = Dungeon.BuildViewSnapshot().LogMessages;
            var badge = Assert.Single(logs, m => m is { Action: AdventureAction.Badge, Amount: (int)PlayerBadges.Sacrificed });
            Assert.True(logs.IndexOf(badge) < logs.IndexOf(Assert.Single(logs, m => m?.Action == AdventureAction.SacrificeReward)));
        }
        Assert.Equal(paid ? 1 : 0, Floor.Items.Count(i => i.Cell == prize.Cell && i.DefinitionId == prize.DefinitionId));
        if (revival != Ankh) return;
        await Resume();
        Assert.True(Hero.PendingResurrection);
        Assert.Null(Floor.SacrificePrize);
        Assert.Single(Floor.Items, i => i.Cell == prize.Cell && i.DefinitionId == prize.DefinitionId);
    }

    [Fact]
    public async Task DistantWellProjectionRequiresKnownChasm()
    {
        await Enter(2, 1);
        int well = Assert.IsType<int>(Floor.DistantWellCell);
        var fog = new bool[Floor.Size.Length];
        Floor.Visibility.RestoreState(fog, fog, fog);
        Assert.Null(Dungeon.BuildViewSnapshot().DistantWellCell);
        Floor.Visibility.MarkMapped(well);
        var mapped = Dungeon.BuildViewSnapshot();
        Assert.Equal(well, mapped.DistantWellCell);
        Assert.True(mapped.MappedOnly[well]);
        Assert.DoesNotContain((1, RoomLandmark.DistantWell), mapped.RoomLandmarks);

        Floor.Visibility.RestoreState(fog, fog, fog);
        fog[well] = true;
        Floor.Visibility.ApplyCurrentFov(fog);
        Assert.Equal(well, Dungeon.BuildViewSnapshot().DistantWellCell);
        Floor.Visibility.ClearCurrentVisibility();
        Assert.Contains((1, RoomLandmark.DistantWell), Dungeon.BuildViewSnapshot().RoomLandmarks);
        Assert.Equal(well, Dungeon.BuildViewSnapshot().DistantWellCell);
        Floor.SetTerrain(well, TerrainType.EmptySp);
        Assert.Null(Dungeon.BuildViewSnapshot().DistantWellCell);
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(66, true)]
    public async Task P402_PitKeyOpensExit(int seed, bool usePotion)
    {
        await Enter(seed, 1);
        Assert.NotNull(Floor.WeakFloor);
        var cellsAbove = Cells(SewerRoomStyle.WeakFloor).ToArray();
        var seen = new bool[Floor.Size.Length];
        seen[Floor.DistantWellCell!.Value] = true;
        Floor.Visibility.ApplyCurrentFov(seen);
        Assert.Contains((1, RoomLandmark.DistantWell), Dungeon.BuildViewSnapshot().RoomLandmarks);
        var chasm = cellsAbove.First(c => Floor.Terrain[c] == TerrainType.Chasm &&
            cellsAbove.Any(n => Floor.Size.AreAdjacent(n, c) && Floor.Terrain[n] == TerrainType.EmptySp));
        if (usePotion)
        {
            await Pick(PotionLevitation);
            Hero.Cell = Beside(chasm);
            int edge = Hero.Cell;
            await Act(HeroIntent.MoveTo(chasm));
            Assert.Equal(edge, Hero.Cell);
            await Act(HeroIntent.UseItem(Bag.FindFirstInBackpackByDefinition(PotionLevitation)!.ItemId));
            await Act(HeroIntent.MoveTo(chasm));
            Assert.Equal(chasm, Hero.Cell);
            await Resume();
            Assert.True(BuffRules.HasBuff(Hero.Buffs, BuffKind.Levitation));
            for (int i = 0; i < 40 && Floor.Depth == 1; i++) await Act(HeroIntent.Wait());
        }
        else
        {
            Hero.Cell = chasm;
            await Act(HeroIntent.Wait());
        }
        Assert.Equal(2, Floor.Depth);
        var cells = Cells(SewerRoomStyle.Pit).ToHashSet();
        Assert.Contains(Hero.Cell, cells);
        Assert.DoesNotContain((1, RoomLandmark.DistantWell), Dungeon.BuildViewSnapshot().RoomLandmarks);
        int bones = cells.First(Floor.Heaps.ContainsKey);
        for (int i = 0; i < cells.Count && Floor.Heaps.ContainsKey(bones); i++)
            await Act(Hero.Cell == bones ? HeroIntent.Wait() : HeroIntent.MoveTo(bones));
        Assert.Equal(1, Hero.KeyRing.GetCount(2, KeyKind.Crystal));
        await Resume();
        int door = Enumerable.Range(0, Floor.Size.Length).First(c => Floor.Terrain[c] == TerrainType.CrystalDoor &&
            cells.Any(n => Floor.Size.AreAdjacent(n, c)));
        for (int i = 0; i < cells.Count && Floor.Terrain[door] == TerrainType.CrystalDoor; i++)
            await Act(HeroIntent.MoveTo(door));
        Assert.Equal(TerrainType.Empty, Floor.Terrain[door]);
        Assert.Equal(0, Hero.KeyRing.GetCount(2, KeyKind.Crystal));
    }

    [Fact]
    public async Task P402_SecretChestChasm()
    {
        await Enter(0, 2);
        await Pick(PotionLevitation);
        await Act(HeroIntent.UseItem(Bag.FindFirstInBackpackByDefinition(PotionLevitation)!.ItemId));
        var cells = Cells(SewerRoomStyle.SecretChestChasm).ToHashSet();
        var key = Floor.Items.First(i => cells.Contains(i.Cell) && i.DefinitionId == GoldenKey);
        var chest = cells.First(c => Floor.Heaps.ContainsKey(c));
        Hero.Cell = key.Cell;
        await Act(HeroIntent.MoveTo(key.Cell));
        Assert.Equal(1, Hero.KeyRing.GetCount(2, KeyKind.Golden));
        Hero.Cell = cells.First(c => Floor.Size.AreAdjacent(c, chest) && Floor.Terrain[c] == TerrainType.Chasm);
        await Act(HeroIntent.MoveTo(chest));
        Assert.False(Floor.Heaps.ContainsKey(chest));
        Assert.Equal(0, Hero.KeyRing.GetCount(2, KeyKind.Golden));
        Assert.Equal(2, Floor.Depth);
    }

    // 任务从正式对话创建。用无障碍走廊分别约束视线、退路和追击距离。
    private async Task Encounter(int seed, int depth, int distance)
    {
        await Enter(seed, depth);
        await Talk();
        int start = Floor.Size.PointToCell(4, Floor.Size.Height / 2);
        for (int x = -1; x <= 8; x++)
        for (int y = -1; y <= 1; y++)
        {
            int cell = start + x + y * Floor.Size.Width;
            Floor.SetTerrain(cell, y == 0 ? TerrainType.Empty : TerrainType.Wall);
            Floor.Plants.Remove(cell);
            Floor.Traps.Remove(cell);
        }
        Hero.Cell = start;
        Quarry.Cell = start + distance;
        Quarry.AiState = MobAiState.Hunting;
        Quarry.TargetCell = Hero.Cell;
        Quarry.SawHeroLastTurn = true;
        Quarry.AttackSkill = 1000000;
        _arch.Context.GetModel<ActorModel>()!.UpdateTime(Run, Quarry.ActorId, Time);
    }

    [Fact]
    public async Task P402_CrabPausesBlocksAndLosesGuard()
    {
        await Encounter(1, 4, 5);
        await Act(HeroIntent.Wait());
        Assert.Equal(Hero.Cell + 4, Quarry.Cell);
        await Act(HeroIntent.Wait());
        Assert.Equal(2, Quarry.CrabSteps);
        await Resume();
        await Act(HeroIntent.Wait());
        Assert.Equal(Hero.Cell + 3, Quarry.Cell);
        Assert.Equal(0, Quarry.CrabSteps);
        Quarry.Cell = Hero.Cell + 1;
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal(25, Quarry.Hp);
        Assert.Equal(-50, Hero.Quests.Hunt!.Score);
        BuffRules.ApplyDurationBuff(Quarry.Buffs, BuffKind.Paralysis, 3);
        Quarry.DrMax = 0;
        await Act(HeroIntent.Step(1, 0));
        Assert.True(Quarry.Hp < 25);
        Assert.Equal(-50, Hero.Quests.Hunt.Score);
    }

    [Fact]
    public async Task P402_TricksterResumesComboAndRetreats()
    {
        await Encounter(0, 3, 3);
        await Act(HeroIntent.Wait());
        Assert.Equal(1, Quarry.TricksterCombo);
        await Resume();
        await Act(HeroIntent.Wait());
        Assert.Equal(2, Quarry.TricksterCombo);
        Assert.Equal(-50, Hero.Quests.Hunt!.Score);
        Quarry.Cell = Hero.Cell + 1;
        await Act(HeroIntent.Wait());
        Assert.Equal(0, Quarry.TricksterCombo);
        Assert.Equal(Hero.Cell + 2, Quarry.Cell);
    }

    [Fact]
    public async Task TricksterReportsNewStatusAtTheDartImpact()
    {
        await Encounter(0, 3, 3);
        Hero.Hp = Hero.MaxHp = 100;
        DungeonViewSnapshot? view = null;
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e => view = e.Snapshot);
        // 连续命中时最迟第三镖触发毒或火，取首次实际生效的一击。
        for (int i = 0; i < 3; i++)
        {
            await Act(HeroIntent.Wait());
            if (Hero.Buffs.Any(b => b.Kind is BuffKind.Poison or BuffKind.Burning)) break;
        }
        var impact = Assert.Single(view!.Feedback, f => f.Kind == DungeonFeedbackKind.MobAttackHit && f.SourceCell == Quarry.Cell);
        Assert.True(view.Feedback.IndexOf(impact) > 0);
        var prior = view.Feedback[view.Feedback.IndexOf(impact) - 1];
        Assert.Equal(DungeonFeedbackKind.BuffApplied, prior.Kind);
        Assert.True(prior.EffectBuff is BuffKind.Poison or BuffKind.Burning);
        Assert.Equal((impact.SourceCell, impact.TargetCell), (prior.SourceCell, prior.TargetCell));
    }

    [Fact]
    public async Task P402_RatOozeCostsPointsOnlyOutOfWater()
    {
        await Encounter(3, 2, 1);
        Floor.SetTerrain(Hero.Cell, TerrainType.Water);
        for (int i = 0; i < 5; i++) await Act(HeroIntent.Wait());
        Assert.Equal(0, Hero.Quests.Hunt!.Score);
        Floor.SetTerrain(Hero.Cell, TerrainType.Empty);
        for (int i = 0; i < 12 && Hero.Quests.Hunt.Score == 0; i++) await Act(HeroIntent.Wait());
        Assert.Equal(-50, Hero.Quests.Hunt.Score);
        Assert.True(BuffRules.HasBuff(Hero.Buffs, BuffKind.Ooze));
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 4)]
    public async Task P402_MultiplicityKeepsOnlyTheRegisteredQuarry(bool mirror, int seed)
    {
        await Enter(3, 2);
        var ring = Give(RingArcana);
        ring.Level = 20;
        await Act(HeroIntent.Equip(ring.ItemId));
        await Talk();
        var rat = Quarry;
        Hero.Cell = Beside(rat.Cell);
        rat.AiState = MobAiState.Hunting;
        rat.TargetCell = Hero.Cell;
        rat.AttackSkill = 10000;
        Hero.EquippedArmor!.Glyph = new(ArmorGlyphRules.Multiplicity, GlyphGrade.Curse);
        foreach (var other in Floor.Mobs.Values.Where(m => m != rat && !m.IsPassiveNpc))
            BuffRules.ApplyDurationBuff(other.Buffs, BuffKind.Paralysis, 5);
        // 单独固定复制分支的随机流，避免此前怪物巡逻的随机消耗改变用例。
        var before = Floor.Mobs.Keys.ToHashSet();
        using (_arch.Context.GetModel<RandomModel>()!.PushSeed(Run, seed))
        {
            await Act(HeroIntent.Wait());
            if (Floor.Mobs.Count == before.Count) await Act(HeroIntent.Wait());
        }
        var spawned = Floor.Mobs.Values.Where(m => !before.Contains(m.ActorId)).ToArray();
        Assert.Equal(mirror, Assert.Single(spawned).Kind == MobKind.MirrorImage);
        await Resume();
        Assert.Equal(rat.ActorId, Quarry.ActorId);
        Assert.False(Floor.Mobs[spawned[0].ActorId].IsGhostTarget);
    }

    [Fact]
    public async Task P402_UnclaimedRewardCannotGainMasteryInSave()
    {
        await Enter(3, 2);
        await Resume();
        var doc = await Saved();
        var mobs = doc["dungeon"]!["floors"]!.AsArray().SelectMany(f => f!["mobs"]!.AsArray());
        var ghost = mobs.Single(m => m!["kindId"]!.GetValue<string>() == "sad_ghost");
        ghost!["lootItems"]![0]!["bonuses"] = new JsonObject { ["mastered"] = true };
        Assert.False(RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).Success);
    }

    [Fact]
    public async Task P402_SirensSongReportsResistanceForQuarry()
    {
        await Enter(3, 2);
        await Talk();
        var rat = Quarry;
        Hero.Cell = Beside(rat.Cell);
        await Act(HeroIntent.Wait());
        await Act(HeroIntent.ReadScroll(Give(ScrollSirensSong).ItemId, cell: rat.Cell));
        Assert.True(BuffRules.HasBuff(rat.Buffs, BuffKind.Charm));
        Assert.False(rat.IsHeroAlly);
        Assert.Contains(Dungeon.BuildViewSnapshot().RecentLogs, line => line.Contains("抵抗了沉沦"));
        await Resume();
        Assert.Equal(rat.ActorId.Value, Hero.Quests.Hunt!.ActorId);
    }

    [Fact]
    public async Task P402_HasteCrossesSentryRoomBeforeItFires()
    {
        await Enter(7, 3);
        await Pick(PotionHaste);
        var cells = Cells(SewerRoomStyle.Sentry).ToHashSet();
        int chest = cells.Single(Floor.Heaps.ContainsKey);
        // 右侧入门，宝箱在下半区。原版从外墙下一格到哨兵所在行取中点。
        var sentry = Floor.Size.CellToPoint(Floor.Mobs.Values.Single(m => m.Kind == MobKind.Sentry).Cell);
        var corner = Floor.Size.CellToPoint(cells.Max());
        Assert.Equal(Floor.Size.PointToCell(corner.X, (corner.Y + 2 + sentry.Y) / 2), chest);
        Assert.Equal(1648, chest);
        Assert.Equal(TerrainType.Pedestal, Floor.Terrain[chest]);
        int prize = Assert.Single(Floor.Heaps[chest].Items).ItemId;
        Hero.Cell = 1525;
        await Act(HeroIntent.UseItem(Bag.FindFirstInBackpackByDefinition(PotionHaste)!.ItemId));
        int hp = Hero.Hp;
        // 从入口一侧绕过雕像，进入安全地板再开箱。
        foreach (int step in new[] { 1524, 1523, 1522, 1521, 1561, 1603, 1604, 1605, 1606 })
        {
            await Act(HeroIntent.MoveTo(step));
            Assert.Equal(step, Hero.Cell);
            Assert.Equal(hp, Hero.Hp);
            if (step == 1561) await Resume();
        }
        Assert.True(Floor.Size.AreAdjacent(Hero.Cell, chest));
        await Act(HeroIntent.MoveTo(chest));
        Assert.Equal(hp, Hero.Hp);
        Assert.False(Floor.Heaps.ContainsKey(chest));
        Assert.Equal(0, Floor.Mobs.Values.Single(m => m.Kind == MobKind.Sentry).SentryCharge);
        await Resume();
        Assert.False(Floor.Heaps.ContainsKey(chest));
        Assert.NotNull(Bag.FindInBackpack(prize));
    }

    [Theory]
    [InlineData(3, 2)]
    [InlineData(0, 3)]
    [InlineData(1, 4)]
    public async Task P402_WealthCountsFiveTriesForEachQuestMiniboss(int seed, int depth)
    {
        await Enter(seed, depth);
        await Act(HeroIntent.Equip(Give(RingWealth).ItemId));
        await Talk();
        var target = Quarry;
        Hero.Cell = Beside(target.Cell);
        target.Hp = 1;
        target.DrMax = 0;
        target.AiState = MobAiState.Sleeping;
        Hero.Wealth = new(10, 5);
        await Act(HeroIntent.MoveTo(target.Cell));
        Assert.False(target.IsAlive);
        Assert.Equal(new WealthProgress(5, 5), Hero.Wealth);
        await Resume();
        Assert.Equal(new WealthProgress(5, 5), Hero.Wealth);
        Assert.True(Hero.Quests.Hunt!.Processed);
    }
}
