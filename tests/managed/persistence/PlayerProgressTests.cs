using System.Text.Json;
using System.Text.Json.Nodes;
using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.command;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.events;
using MyShatteredPixelDungeon.scripts.cqrs.persistence;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.command;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.events;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.cqrs.run.command;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.random;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.Tests.run;
using Xunit;

namespace MyShatteredPixelDungeon.Tests.persistence;

public sealed class PlayerProgressTests : IAsyncLifetime
{
    private readonly string _root = Directory.CreateTempSubdirectory("p509_").FullName;
    private RunTestArchitecture _host = null!;
    private string FilePath => Path.Combine(_root, "profile", "progress.json");
    private AtomicFileRunSaveStore Store => new(_root);
    private DungeonModel Dungeon => _host.Context.GetModel<DungeonModel>()!;
    private HeroState Hero => Dungeon.Hero!;
    private RunRequestContext Request() => RunRequestContext.Create(Dungeon.BoundRunId!.Value, RequestId.NewId());
    private PlayerProgressReadyEvent? _last;
    private PlayerProgress Profile => _last!.Progress;

    public async Task InitializeAsync()
    {
        _host = RunTestArchitecture.CreateWithProductionModule(Store);
        await _host.InitializeAsync();
        _host.Context.RegisterEvent<PlayerProgressReadyEvent>(e => _last = e);
    }

    public async Task DisposeAsync()
    {
        await _host.DestroyAsync();
        Directory.Delete(_root, true);
    }

    private async Task Start(long seed = 11, bool custom = false, bool tutorial = true)
    {
        var ctx = _host.Context;
        await ctx.SendCommandAsync(new QueryPlayerProgressCommand(RequestId.NewId()));
        await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: seed));
        var run = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
        await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(run, RequestId.NewId()), "warrior",
            customSeed: custom ? seed.ToString() : null, tutorial: tutorial));
        Assert.True(Dungeon.HasActiveDungeon);
    }

    private async Task Submit(HeroIntent intent) =>
        await _host.Context.SendCommandAsync(new SubmitHeroIntentCommand(Request(), intent));

    private async Task CollectGuide()
    {
        var book = Assert.Single(Dungeon.CurrentFloor.Items, i => i.DefinitionId == ItemDefinitionId.Guidebook);
        book.Cell = Hero.Cell;
        await Submit(HeroIntent.PickUp(Hero.Cell, book.ItemId));
        Assert.Equal(127UL, Hero.Quests.Pages);
        Assert.Equal(127UL, Profile.Pages);
    }

    private async Task Reload()
    {
        await _host.DestroyAsync();
        _last = null;
        await InitializeAsync();
        await _host.Context.SendCommandAsync(new QueryPlayerProgressCommand(RequestId.NewId()));
        await _host.Context.SendCommandAsync(new LoadSavedRunCommand(RequestId.NewId()));
        Assert.True(Dungeon.HasActiveDungeon);
    }

    [Theory]
    [InlineData(4, false, PlayerBadges.None)]
    [InlineData(5, false, PlayerBadges.Level6)]
    [InlineData(5, true, PlayerBadges.Level6)]
    [InlineData(11, false, PlayerBadges.Level12)]
    [InlineData(17, false, PlayerBadges.Level18)]
    [InlineData(23, false, PlayerBadges.Level24)]
    [InlineData(29, false, PlayerBadges.Level30)]
    public async Task P509_LevelBadgesUnlockPreviewsOnlyForNaturalRuns(int level, bool custom, PlayerBadges highest)
    {
        await Start(custom: custom, tutorial: false);
        Hero.Level = level;
        Hero.UpdateMaxHpForRingsAndLevel(boostHp: true);
        var potion = ItemInstance.Create(Dungeon.AllocateItemId(Request().RunId), ItemDefinitionId.PotionExperience, 1, 0, true, false);
        Assert.True(Hero.Belongings.TryCollect(potion));
        await Submit(HeroIntent.UseItem(potion.ItemId));
        Assert.Equal(level + 1, Hero.Level);
        PlayerBadges[] series = [PlayerBadges.Level6, PlayerBadges.Level12, PlayerBadges.Level18, PlayerBadges.Level24, PlayerBadges.Level30];
        var earned = series.Take(Array.IndexOf(series, highest) + 1).Aggregate(PlayerBadges.None, (a, b) => a | b);
        Assert.Equal(earned, Hero.Milestones.Badges);
        Assert.Equal(custom ? PlayerBadges.None : earned, Profile.Badges);
        var logs = Dungeon.BuildViewSnapshot().LogMessages.Where(m => m?.Action == AdventureAction.Badge);
        if (custom || highest == PlayerBadges.None) Assert.Empty(logs);
        else Assert.Equal((int)highest, Assert.Single(logs)!.Amount);
        await _host.Context.SendCommandAsync(new SaveActiveRunCommand(Request()));
        await Reload();
        Assert.Equal(earned, Hero.Milestones.Badges);
        Assert.Equal(!custom && level >= 5, Profile.Has(PlayerBadges.Level6));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task P509_OnlyIdentifiedEquipmentEntersTheCatalog(bool custom)
    {
        await Start(custom: custom, tutorial: false);
        // 4.0.4 空档战士的 journal.dat 记录六种装备和四种消耗品。
        Assert.Equal(10, Profile.Discoveries.Count);
        Assert.True(Profile.Discoveries.SetEquals(["worn_shortsword", "armor_cloth", "throwing_stone",
            "broken_seal", "waterskin", "velvet_pouch", "potion_healing", "scroll_identify", "scroll_rage", "ration"]));
        Assert.Equal(0UL, Profile.SlainKinds);
        var before = Profile;
        var sword = ItemInstance.Create(Dungeon.AllocateItemId(Request().RunId), "sword", 1, 0, false, false);
        sword.Modifier = new(WeaponModifierRules.Chilling);
        Assert.True(Hero.Belongings.TryCollect(sword));
        await Submit(HeroIntent.Wait());
        Assert.Same(before, Profile);
        sword.Identified = true;
        await Submit(HeroIntent.Wait());
        Assert.Contains("sword", Profile.Discoveries);
        Assert.Contains(WeaponModifierRules.Chilling, Profile.Discoveries);
        await _host.Context.SendCommandAsync(new SaveActiveRunCommand(Request()));
        await Reload();
        Assert.Equal(12, Profile.Discoveries.Count);
        Assert.Equal(0UL, Profile.SlainKinds);
        Assert.False(Hero.Belongings.IsTypeIdentified("potion_experience"));
    }

    [Theory]
    [InlineData(269831108627L)]
    [InlineData(48L)]
    [InlineData(646L)]
    [InlineData(791L)]
    [InlineData(1789L)]
    [InlineData(3496L)]
    [InlineData(500L)]
    [InlineData(696L)]
    [InlineData(1436L)]
    [InlineData(1697L)]
    [InlineData(2615L)]
    [InlineData(2758L)]
    [InlineData(3087L)]
    [InlineData(3398L)]
    [InlineData(3610L)]
    public async Task P509_EntranceGuideCanBeReachedInWetAndOvergrownRooms(long seed)
    {
        await Start(seed);
        var floor = Dungeon.CurrentFloor;
        var book = Assert.Single(floor.Items, i => i.DefinitionId == ItemDefinitionId.Guidebook);
        Assert.NotNull(Hero.Milestones.TutorialDoors);
        Assert.NotEqual(Hero.Cell, book.Cell);
        Assert.True(floor.Visibility.IsVisible(book.Cell));
        var pickups = new List<DungeonFeedbackEvent>();
        using var watch = _host.Context.RegisterEvent<DungeonStateUpdatedEvent>(message =>
            pickups.AddRange(message.Snapshot.Feedback.Where(cue => cue.Kind == DungeonFeedbackKind.ItemPickedUp)));
        for (int n = 0; n < 16 && Hero.Cell != book.Cell; n++)
        {
            int start = Hero.Cell;
            await Submit(HeroIntent.WalkTo(book.Cell));
            Assert.NotEqual(start, Hero.Cell);
        }
        Assert.Equal(book.Cell, Hero.Cell);
        if (Hero.Quests.Pages == 0) await Submit(HeroIntent.PickUp(book.Cell, book.ItemId));
        Assert.Equal(127UL, Hero.Quests.Pages);
        var pickup = Assert.Single(pickups);
        Assert.Equal(book.ItemId, pickup.PickedUpItemId);
        Assert.Equal(book.Cell, pickup.SourceCell);
        int picked = Dungeon.TurnCount;
        await Submit(HeroIntent.ReadJournalPage(0));
        Assert.Equal(picked, Dungeon.TurnCount);
        Assert.False(Dungeon.BuildViewSnapshot().Hero.Tutorial);
    }

    [Theory]
    [InlineData(11)]
    [InlineData(7)]
    [InlineData(20260401)]
    [InlineData(335)]
    [InlineData(5236)]
    [InlineData(328885)]
    public async Task P509_TutorialSurvivesSavePickUpReadAndReloadWithoutATurn(int seed)
    {
        await Start(seed);
        Assert.True(File.Exists(FilePath));
        Assert.Equal(0UL, Profile.Pages | Profile.ReadPages);
        var doors = Hero.Milestones.TutorialDoors!.Value;
        Assert.NotEmpty(doors);
        Assert.All(doors, d => Assert.Equal(TerrainType.SecretDoor, Dungeon.CurrentFloor.Terrain[d]));
        await Submit(HeroIntent.ReadJournalPage(0));
        Assert.Equal(0UL, Hero.Milestones.ReadPages);
        await _host.Context.SendCommandAsync(new SaveActiveRunCommand(Request()));
        await Reload();
        Assert.True(Dungeon.BuildViewSnapshot().Hero.Tutorial);
        await CollectGuide();
        await _host.Context.SendCommandAsync(new SaveActiveRunCommand(Request()));
        string before = await File.ReadAllTextAsync(Store.GetPrimaryPath("slot_1"));
        await Reload();
        Assert.True(Dungeon.BuildViewSnapshot().Hero.Tutorial);
        Assert.Equal(0UL, Profile.ReadPages);
        var rng = _host.Context.GetModel<RandomModel>()!;
        var initial = rng.CaptureForSave(Request().RunId);
        int turn = Dungeon.TurnCount;
        foreach (int page in new[] { -1, 7, 53, 64, 2, 2 })
            await Submit(HeroIntent.ReadJournalPage(page));
        Assert.Equal(4UL, Hero.Milestones.ReadPages);
        Assert.All(doors, d => Assert.Equal(TerrainType.SecretDoor, Dungeon.CurrentFloor.Terrain[d]));
        await Submit(HeroIntent.ReadJournalPage(0));
        Assert.Equal(5UL, Profile.ReadPages);
        Assert.Equal(turn, Dungeon.TurnCount);
        Assert.Equal(initial.Frames.ToArray(), rng.CaptureForSave(Request().RunId).Frames.ToArray());
        Assert.False(Dungeon.BuildViewSnapshot().Hero.Tutorial);
        Assert.All(doors, d => Assert.Equal(TerrainType.Door, Dungeon.CurrentFloor.Terrain[d]));
        // 旧的局内存档不得覆盖已经读过的长期进度。
        Assert.Equal(before, await File.ReadAllTextAsync(Store.GetPrimaryPath("slot_1")));
        await Reload();
        Assert.Equal(5UL, Hero.Milestones.ReadPages);
        Assert.False(Dungeon.BuildViewSnapshot().Hero.Tutorial);
        Assert.All(doors, d => Assert.Equal(TerrainType.Door, Dungeon.CurrentFloor.Terrain[d]));
        await _host.Context.SendCommandAsync(new DeleteSaveSlotCommand(RequestId.NewId()));
        Assert.False(File.Exists(Store.GetPrimaryPath("slot_1")));
        Assert.True(File.Exists(FilePath));
        await _host.DestroyAsync();
        await InitializeAsync();
        await Start(seed + 1);
        Assert.False(Dungeon.BuildViewSnapshot().Hero.Tutorial);
        Assert.DoesNotContain(Dungeon.CurrentFloor.Items, i => i.DefinitionId == ItemDefinitionId.Guidebook);
        Assert.Equal(5UL, Hero.Milestones.ReadPages);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task P509_SeededGameStoresJournalAndRankingButExcludesUnlocksAndGameCount(bool custom)
    {
        await Start(custom: custom, tutorial: custom);
        Assert.False(Dungeon.BuildViewSnapshot().Hero.Tutorial);
        await CollectGuide();
        await Submit(HeroIntent.ReadJournalPage(0));
        var gear = Hero.Belongings;
        var scroll = ItemInstance.Create(Dungeon.AllocateItemId(Request().RunId), ItemDefinitionId.ScrollUpgrade, 1, 0, true, false);
        Assert.True(gear.TryCollect(scroll));
        await Submit(HeroIntent.UseItem(scroll.ItemId, 999999));
        Assert.False(Profile.Has(PlayerBadges.Mage));
        await Submit(HeroIntent.UseItem(scroll.ItemId, Hero.EquippedWeapon!.ItemId));
        Assert.Null(gear.FindOwnedAnywhere(scroll.ItemId));
        Assert.Equal(!custom, Profile.Has(PlayerBadges.Mage));
        await _host.Context.SendCommandAsync(new SaveActiveRunCommand(Request()));
        await Reload();
        Assert.Equal(!custom, Profile.Has(PlayerBadges.Mage));
        Hero.Hp = 1;
        Hero.Hunger.Level = 449;
        for (int i = 0; i < 20 && !Dungeon.IsGameOver; i++) await Submit(HeroIntent.Wait());
        Assert.True(Dungeon.IsGameOver);
        await Submit(HeroIntent.Wait());
        var data = JsonSerializer.Deserialize<PlayerProgress>(await File.ReadAllTextAsync(FilePath))!;
        Assert.Equal(custom ? 0 : 1, data.Games);
        Assert.Equal(1UL, data.ReadPages);
        var entry = Assert.Single(data.Rankings);
        Assert.Equal(entry.Id, data.LastGame);
        Assert.Equal(custom ? "11" : null, entry.CustomSeed);
        Assert.Equal(65, entry.Progress);
    }

    [Theory]
    [InlineData("{")]
    [InlineData("{\"Version\": 3}")]
    [InlineData("{\"ReadPages\": 1}")]
    [InlineData("{\"Rankings\":[null]}")]
    [InlineData("{\"Discoveries\":null}")]
    [InlineData("{\"Discoveries\":[\"unknown_item\"]}")]
    [InlineData("{\"SlainKinds\":9223372036854775808}")]
    public async Task P509_BadProfileIsReportedAndNeverOverwritten(string contents)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        await File.WriteAllTextAsync(FilePath, contents);
        await Start();
        Assert.Contains("read-only", _last!.Diagnostic);
        await CollectGuide();
        await Submit(HeroIntent.ReadJournalPage(0));
        Assert.Equal(1UL, Profile.ReadPages);
        Assert.Equal(contents, await File.ReadAllTextAsync(FilePath));
    }

    [Fact]
    public async Task P509_LibraryRejectsLockedPagesAndMergesIntoEarlierSlot()
    {
        await Start();
        await CollectGuide();
        await _host.Context.SendCommandAsync(new SaveActiveRunCommand(Request()));
        await _host.DestroyAsync();
        await InitializeAsync();
        var ctx = _host.Context;
        await ctx.SendCommandAsync(new QueryPlayerProgressCommand(RequestId.NewId()));
        foreach (int index in new[] { 14, -1, 53, 64 })
        {
            await ctx.SendCommandAsync(new ReadLibraryPageCommand(RequestId.NewId(), index));
            Assert.NotNull(_last!.Diagnostic);
            Assert.Equal(0UL, Profile.ReadPages);
        }
        var request = RequestId.NewId();
        await ctx.SendCommandAsync(new ReadLibraryPageCommand(request, 0));
        Assert.Null(_last!.Diagnostic);
        Assert.Null(_last.RunId);
        Assert.Equal(request, _last.RequestId);
        await ctx.SendCommandAsync(new ReadLibraryPageCommand(RequestId.NewId(), 2));
        await Reload();
        Assert.Equal(5UL, Hero.Milestones.ReadPages);
        Assert.False(Dungeon.BuildViewSnapshot().Hero.Tutorial);
    }

    [Fact]
    public async Task P509_FatalHungerMatchesTheFirstFloorScoreAndRetainsDetails()
    {
        await Start(tutorial: false);
        Hero.Hp = 1;
        Hero.Hunger.Level = 450;
        Hero.Hunger.PartialDamage = .99f;
        await Submit(HeroIntent.Wait());
        Assert.True(Dungeon.IsGameOver);
        var final = JsonSerializer.Deserialize<PlayerProgress>(await File.ReadAllTextAsync(FilePath))!;
        Assert.True(final.Has(PlayerBadges.Starved));
        var entry = Assert.Single(final.Rankings);
        var details = Assert.IsType<RankingDetails>(entry.Details);
        Assert.Equal((65, 68, 0, 133), (entry.Progress, entry.Treasure, entry.Exploration, entry.Score));
        Assert.Equal(10, details.Strength);
        Assert.Equal(0, details.Kills);
        Assert.False(details.PartialTotals);
        Assert.Contains(details.Items, i => i.Definition == ItemDefinitionId.WornShortsword && i.Slot == 0);
        Assert.Contains(details.Items, i => i.Definition == ItemDefinitionId.ThrowingStone && i.Quantity == 3 && i.Slot == 1);
        Assert.Contains(details.Items, i => i.Definition == ItemDefinitionId.Waterskin && i.Slot == 2);
        await _host.DestroyAsync();
        await InitializeAsync();
        await _host.Context.SendCommandAsync(new QueryPlayerProgressCommand(RequestId.NewId()));
        Assert.Equal(133, Assert.Single(Profile.Rankings).Score);
        Assert.Equal(1, Profile.Games);
    }

    [Fact]
    public async Task P509_ExplorationChargesOncePerRoomAndIgnoresLostBackpack()
    {
        await Start(tutorial: false);
        var floor = Dungeon.CurrentFloor;
        floor.Mobs.Clear();
        floor.Items.Clear();
        floor.Heaps.Clear();
        for (int i = 0; i < floor.Size.Length; i++)
            if (floor.Terrain[i] is TerrainType.LockedDoor or TerrainType.SecretDoor or TerrainType.Barricade)
                floor.SetTerrain(i, TerrainType.Empty);
        int Score() => RankingScore.Exploration(floor, Hero.KeyRing, 2);
        Assert.Equal(100, Score());
        void Put(int cell, GroundHeapKind kind = GroundHeapKind.Chest) =>
            floor.Heaps[cell] = new GroundHeapState { Kind = kind, Cell = cell };
        Put(floor.EntranceCell);
        Assert.Equal(50, Score());
        Put(floor.EntranceCell + 1);
        Assert.Equal(50, Score());
        Put(floor.ExitCell);
        Assert.Equal(20, Score());
        Put(floor.ExitCell, GroundHeapKind.LostBackpack);
        Assert.Equal(50, Score());
    }

    [Fact]
    public async Task P509_LogsStayPairedAcrossTrimReloadAndLegacySave()
    {
        await Start();
        await CollectGuide();
        Assert.Equal(AdventureAction.Journal, Dungeon.BuildViewSnapshot().LogMessages[^1]!.Action);
        for (int i = 1; i <= 41; i++)
            Dungeon.AppendLog(Request().RunId, $"item {i}", new(AdventureAction.Gold, Amount: i));
        Dungeon.AppendLog(Request().RunId, "plain");
        await _host.Context.SendCommandAsync(new SaveActiveRunCommand(Request()));
        await Reload();
        var snap = Dungeon.BuildViewSnapshot();
        Assert.Equal(0, snap.LogSequence);
        Assert.Equal(40, snap.LogMessages.Length);
        Assert.Equal("item 3", snap.RecentLogs[0]);
        Assert.Equal(3, snap.LogMessages[0]!.Amount);
        Assert.Equal(41, snap.LogMessages[^2]!.Amount);
        Assert.Null(snap.LogMessages[^1]);
        Dungeon.AppendLog(Request().RunId, "plain");
        Assert.Equal(1, Dungeon.BuildViewSnapshot().LogSequence);
        Assert.Equal(0, snap.LogSequence);
        var json = JsonNode.Parse(await File.ReadAllTextAsync(Store.GetPrimaryPath("slot_1")))!;
        var saved = json["dungeon"]!.AsObject();
        saved["logMessages"]![0]!["amount"] = -1;
        Assert.False(RunSaveCodec.DeserializeAndValidate(json.ToJsonString()).Success);
        saved["logMessages"] = new JsonArray();
        Assert.False(RunSaveCodec.DeserializeAndValidate(json.ToJsonString()).Success);
        saved.Remove("logMessages");
        Assert.True(RunSaveCodec.DeserializeAndValidate(json.ToJsonString()).Success);
    }

    [Fact]
    public async Task P509_RejectsUnownedReadPagesAndOutOfMapTutorialDoors()
    {
        await Start();
        await _host.Context.SendCommandAsync(new SaveActiveRunCommand(Request()));
        var json = JsonNode.Parse(await File.ReadAllTextAsync(Store.GetPrimaryPath("slot_1")))!;
        var progress = json["dungeon"]!["hero"]!["milestones"]!;
        progress["readPages"] = 4;
        Assert.False(RunSaveCodec.DeserializeAndValidate(json.ToJsonString()).Success);
        progress["readPages"] = 0;
        progress["tutorialDoors"]![0] = -1;
        Assert.False(RunSaveCodec.DeserializeAndValidate(json.ToJsonString()).Success);
    }
}
