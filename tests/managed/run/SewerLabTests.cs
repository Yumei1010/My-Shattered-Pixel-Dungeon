using System.Security.Cryptography;
using System.Text.Json;
using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.command;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.command;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.events;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.cqrs.run.command;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.random;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.items;
#if DEBUG
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.dev;
using MyShatteredPixelDungeon.scripts.ui.dev.sewer_lab;
#endif

namespace MyShatteredPixelDungeon.Tests.run;

public sealed class SewerLabTests
{
    private const long Seed = 20260505;

    [Fact]
    public async Task B_DisabledProductionRun()
    {
        var assembly = typeof(ItemCatalog).Assembly;
#if !DEBUG
        Assert.Null(assembly.GetType("MyShatteredPixelDungeon.scripts.cqrs.dungeon.dev.SewerCase"));
        Assert.Null(assembly.GetType("MyShatteredPixelDungeon.scripts.ui.dev.sewer_lab.SewerLab"));
        Assert.Null(assembly.GetType("MyShatteredPixelDungeon.scripts.ui.dev.sewer_lab.SewerLab+PrepareCommand"));
        Assert.DoesNotContain("SewerLab.Catalog", assembly.GetManifestResourceNames());
#endif
        var normal = AtomicFileRunSaveStore.CreateDefault().RootDirectory;
#if DEBUG
        var control = await Replay(new(Seed, 1));
        var injected = await Replay(new(Seed, 1, Id: "armor_plate", Placement: "before"));
#endif
        var arch = RunTestArchitecture.CreateWithProductionModule();
        await arch.InitializeAsync();
        try
        {
            var ctx = arch.Context;
            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: Seed));
            var run = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            RunRequestContext Request() => RunRequestContext.Create(run, RequestId.NewId());
            await ctx.SendCommandAsync(new EnterDungeonCommand(Request(), "warrior"));
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(Request(), HeroIntent.Wait()));
            var snapshot = ctx.GetModel<DungeonModel>()!.BuildViewSnapshot();
            var rng = ctx.GetModel<RandomModel>()!.CaptureForSave(run);
            var bytes = JsonSerializer.SerializeToUtf8Bytes(new
            {
                snapshot.Terrain, snapshot.KnownItems, snapshot.Hero.Backpack, snapshot.FloorSeed,
                rng, Next = ctx.GetModel<RandomModel>()!.NextInt(run)
            });
#if DEBUG
            Assert.Equal(snapshot.Terrain.ToArray(), control.Snapshot.Terrain.ToArray());
            Assert.Equal(snapshot.Hero.Backpack.ToArray(), control.Snapshot.Hero.Backpack.ToArray());
            Assert.Equal(rng, control.Random);
            Assert.Equal(rng, injected.Random);
            Assert.Equal(snapshot.Terrain.ToArray(), injected.Snapshot.Terrain.ToArray());
#endif
            Assert.Equal(normal, AtomicFileRunSaveStore.CreateDefault().RootDirectory);
            Assert.True(Assert.Single(snapshot.Hero.Backpack, i => i.DefinitionId == ItemDefinitionId.VelvetPouch).QuickSlottable);
            var hash = Convert.ToHexString(SHA256.HashData(bytes));
            Assert.True(hash == "493813E3AA950AB39B8914C2D3C44E6808FF14606037FCB52EE97D0EBE3B7F00", $"checksum {hash}");
        }
        finally { await arch.DestroyAsync(); }
    }

#if DEBUG
    private static async Task<SewerResult> Replay(SewerCase plan)
    {
        var result = await SewerLab.ReplayAsync(plan);
        Assert.NotEqual(AtomicFileRunSaveStore.CreateDefault().RootDirectory, result.Directory);
        Assert.Equal(plan, SewerCase.Parse(await File.ReadAllTextAsync(Path.Combine(result.Directory, "case.json"))));
        var arch = RunTestArchitecture.CreateWithProductionModule(new AtomicFileRunSaveStore(result.Directory));
        await arch.InitializeAsync();
        try
        {
            RunLoadCompletedEvent? loaded = null;
            arch.Context.RegisterEvent<RunLoadCompletedEvent>(e => loaded = e);
            await arch.Context.SendCommandAsync(new LoadSavedRunCommand(RequestId.NewId(), "sewer"));
            Assert.NotNull(loaded);
            Assert.True(loaded.Success, loaded.DiagnosticMessage);
            Assert.Equal(plan.Depth, loaded.Snapshot!.Depth);
            Assert.Equal(result.Snapshot.KnownItems.ToArray(), loaded.Snapshot.KnownItems.ToArray());
            Assert.Equal(result.Snapshot.Hero.EquippedArmor, loaded.Snapshot.Hero.EquippedArmor);
            Assert.Equal(result.Snapshot.Hero.EquippedWeapon, loaded.Snapshot.Hero.EquippedWeapon);
            Assert.Equal(result.Snapshot.Hero.EquippedRing1, loaded.Snapshot.Hero.EquippedRing1);
            Assert.Equal(result.Snapshot.Hero.EquippedRing2, loaded.Snapshot.Hero.EquippedRing2);
            Assert.Equal(result.Snapshot.Hero.EquippedArtifact1, loaded.Snapshot.Hero.EquippedArtifact1);
            Assert.Equal(result.Snapshot.Hero.EquippedArtifact2, loaded.Snapshot.Hero.EquippedArtifact2);
            Assert.Equal(result.Snapshot.Hero.QuickSlots.ToArray(), loaded.Snapshot.Hero.QuickSlots.ToArray());
            Assert.Equal(result.Random, arch.Context.GetModel<RandomModel>()!.CaptureForSave(loaded.RunId!.Value));
            Assert.Equal(result.Snapshot.Hero.Backpack.ToArray(), loaded.Snapshot.Hero.Backpack.ToArray());
            Assert.Equal(result.Snapshot.Terrain.ToArray(), loaded.Snapshot.Terrain.ToArray());
            return result;
        }
        finally
        {
            await arch.DestroyAsync();
            Directory.Delete(result.Directory, true);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public async Task A_ConsumeAndReplay(int depth)
    {
        var plan = new SewerCase(Seed, depth, Id: "potion_strength", Quantity: 2, HeroLevel: 7,
            Terrain: TerrainType.Water, Action: "use");
        var a = await Replay(plan);
        var b = await Replay(SewerCase.Parse(plan.ToJson()));
        Assert.Equal(7, a.Snapshot.Hero.Level);
        Assert.Equal(11, a.Snapshot.Hero.Strength);
        Assert.Equal(1, a.Snapshot.Hero.StrengthPotions);
        Assert.Equal(TerrainType.Water, a.Snapshot.Terrain[a.Target]);
        Assert.True(a.Action!.TimeConsumed);
        Assert.Equal(a.Random, b.Random);
        Assert.Equal(a.Target, b.Target);
        Assert.Equal(a.Snapshot.Hero.Backpack.ToArray(), b.Snapshot.Hero.Backpack.ToArray());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public async Task A_PreEquippedAndGroundPickup(int depth)
    {
        var equipped = await Replay(new(Seed, depth, "mage", 5, "armor_plate", "equipped",
            Level: 3, Cursed: true, Identified: true));
        Assert.Equal("mage", equipped.Snapshot.Hero.HeroClassId);
        Assert.True(equipped.Snapshot.Hero.EquippedArmor is { Level: 3, Cursed: true, Identified: true });
        var pickup = await Replay(new(Seed, depth, Id: "wand_magic_missile", Placement: "ground",
            Charges: 0, Action: "move"));
        Assert.Equal(pickup.Target, pickup.Snapshot.Hero.Cell);
        Assert.Contains(pickup.Snapshot.Hero.Backpack, i => i.ItemId == pickup.Item && i.CurCharges == 0);
    }

    [Fact]
    public async Task A_MergedStackAndEquip()
    {
        var stack = await Replay(new(Seed, 2, Id: "ration", Quantity: 3, Action: "drop"));
        Assert.Equal(3, stack.Snapshot.Hero.Rations);
        var armor = await Replay(new(Seed, 2, Id: "armor_plate", Action: "equip"));
        Assert.Equal(armor.Item, armor.Snapshot.Hero.EquippedArmor!.ItemId);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public async Task A_AllMappedItemsRoundTrip(int depth)
    {
        Assert.Equal(328, ItemCatalog.All.Count);
        foreach (var def in ItemCatalog.All.OrderBy(d => d.Id))
        {
            // 0 的五层样本没有自然神器，避免注入第二件同名神器。
            long seed = def.Category == ItemCategory.Artifact ? 0 : Seed;
            var result = await Replay(new(seed, depth, Id: def.Id, Placement: "ground"));
            Assert.Contains(result.Snapshot.KnownItems, i => i.ItemId == result.Item && i.DefinitionId == def.Id);
        }
    }

    [Theory]
    [InlineData(20260505L, 1)]
    [InlineData(20260639L, 2)]
    public async Task LabCannotSaveASecondCopyOfANaturallyGeneratedArtifact(long seed, int count)
    {
        // 实验宿主使用空档案，首次进入炼金房会放置残页。
        var first = SewerFloorGenerator.GenerateNext(seed, 1, null, journalPages: 0);
        var second = SewerFloorGenerator.GenerateNext(seed, 2, first.Generation, journalPages: 0);
        var floor = SewerFloorGenerator.GenerateNext(seed, 3, second.Generation, journalPages: 0);
        var artifacts = floor.GroundItems.Concat(floor.HeapSpawns.SelectMany(h => h.Items))
            .Concat(floor.MobSpawns.Where(m => !m.CarriedLoot.IsDefault).SelectMany(m => m.CarriedLoot))
            .Where(item => ItemCatalog.Get(item.ResolvedDefinitionId).Category == ItemCategory.Artifact)
            .Select(item => item.ResolvedDefinitionId).ToArray();
        Assert.Equal(count, artifacts.Length);
        Assert.Equal(count, artifacts.Distinct().Count());
        foreach (string id in artifacts)
        {
            var failure = await Assert.ThrowsAsync<IOException>(() =>
                SewerLab.ReplayAsync(new(seed, 3, Id: id, Placement: "ground")));
            Assert.Contains("Invalid artifact", failure.Message);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task P306_PairedBeforeGeneration(int level)
    {
        var plan = new SewerCase(301004, 2, Action: "none");
        var control = await Replay(plan);
        var ids = ItemCatalog.All.Where(d => d.Category == ItemCategory.Trinket).Select(d => d.Id).ToArray();
        Assert.Equal(17, ids.Length);
        foreach (var id in ids)
        {
            var result = await Replay(plan with { Placement = "before", Id = id, Level = level });
            var actual = result.Snapshot;
            var item = Assert.Single(actual.Hero.Backpack, i => i.ItemId == result.Item);
            Assert.Equal((id, level, false), (item.DefinitionId, item.Level, item.Upgradable));
            Assert.Equal(control.Snapshot.FloorSeed, actual.FloorSeed);
            Assert.Equal(control.Snapshot.TurnCount, actual.TurnCount);
            Assert.Equal(control.Random, result.Random);
            if (id is not (ItemDefinitionId.MossyClump or ItemDefinitionId.TrapMechanism or ItemDefinitionId.RatSkull
                or ItemDefinitionId.CrackedSpyglass or ItemDefinitionId.ExoticCrystals or ItemDefinitionId.MimicTooth))
            {
                Assert.Equal(control.Snapshot.Terrain.ToArray(), actual.Terrain.ToArray());
                if (id != ItemDefinitionId.EyeOfNewt)
                    Assert.Equal(control.Snapshot.Visible.ToArray(), actual.Visible.ToArray());
            }
        }
    }

    [Fact]
    public async Task P306_CatalogAndGroundActions()
    {
        using var stream = typeof(SewerCase).Assembly.GetManifestResourceStream("SewerLab.Catalog");
        using var doc = JsonDocument.Parse(stream!);
        var ids = doc.RootElement.GetProperty("playable_entries").EnumerateArray()
            .Where(e => e.GetProperty("p3_owner").GetString() == "P3-06")
            .Select(e => e.GetProperty("id").GetString()!).Order().ToArray();
        Assert.Equal(18, ids.Length);
        Assert.Equal(ids, ItemCatalog.All.Where(d => d.Category is ItemCategory.Trinket or ItemCategory.Catalyst)
            .Select(d => d.Id).Order());
        foreach (var id in ids)
        {
            var plan = new SewerCase(301004, 2, Id: id, Placement: "before", Terrain: TerrainType.Empty,
                Level: id == ItemDefinitionId.TrinketCatalyst ? 0 : 3);
            foreach (string action in new[] { "throw", "drop" })
            {
                var result = await Replay(plan with { Action = action });
                Assert.True(result.Action!.TimeConsumed, $"{id} {action}");
                Assert.Contains(result.Snapshot.KnownItems, i => i.ItemId == result.Item && i.DefinitionId == id &&
                    i.Cell == (action == "drop" ? result.Snapshot.Hero.Cell : result.Target));
            }
            await Assert.ThrowsAsync<ArgumentException>(() => SewerLab.ReplayAsync(plan with { Level = plan.Level + 1 }));
        }
    }

    [Fact]
    public async Task ArtifactCatalogMapsEveryOwnerAndRoundTripsActions()
    {
        using var stream = typeof(SewerCase).Assembly.GetManifestResourceStream("SewerLab.Catalog");
        using var doc = JsonDocument.Parse(stream!);
        var entries = doc.RootElement.GetProperty("playable_entries").EnumerateArray()
            .Where(e => e.GetProperty("p3_owner").GetString() == "P3-05").ToArray();
        Assert.Equal(15, entries.Length);
        Assert.Equal(entries.Select(e => e.GetProperty("id").GetString()).Order(), ItemCatalog.All
            .Where(d => d.Category is ItemCategory.Artifact or ItemCategory.ArtifactMaterial).Select(d => d.Id).Order());
        foreach (var entry in entries)
        {
            string id = entry.GetProperty("id").GetString()!;
            bool artifact = ItemCatalog.Get(id).Category == ItemCategory.Artifact;
            int level = artifact ? ArtifactRules.LevelCap(id) : 0;
            if (artifact) Assert.Equal(level, entry.GetProperty("lifecycle").GetProperty("artifact_level_cap").GetInt32());
            var plan = new SewerCase(301004, 1, Id: id, Terrain: TerrainType.Empty, Level: level);
            foreach (var action in new[] { "throw", "drop", artifact ? "equip" : "none" })
            {
                var result = await Replay(plan with { Action = action });
                if (action == "none") continue;
                Assert.True(result.Action!.TimeConsumed, $"{id} {action}");
                if (action == "equip")
                {
                    var worn = result.Snapshot.Hero.EquippedArtifact1!;
                    Assert.Equal((result.Item, level, true, false), (worn.ItemId, worn.Level, worn.Identified, worn.Upgradable));
                    Assert.NotNull(worn.Artifact);
                }
                else Assert.Contains(result.Snapshot.KnownItems, item => item.ItemId == result.Item &&
                    item.Cell == (action == "throw" ? result.Target : result.Snapshot.Hero.Cell));
            }
        }
    }

    [Fact]
    public async Task MagicCatalogMatchesAllActionsAndRoundTrips()
    {
        using var stream = typeof(SewerCase).Assembly.GetManifestResourceStream("SewerLab.Catalog");
        using var doc = JsonDocument.Parse(stream!);
        var entries = doc.RootElement.GetProperty("playable_entries").EnumerateArray()
            .Where(e => e.GetProperty("p3_owner").GetString() == "P3-04")
            .Select(e => e.GetProperty("id").GetString()!).Order().ToArray();
        string[] supported = [.. ItemCatalog.TransmutableWandIds, .. ItemCatalog.AllRingIds,
            ItemDefinitionId.MagesStaff, "mages_staff__imbued"];
        Assert.Equal(27, entries.Length);
        Assert.Equal(entries, supported.Order());
        foreach (string id in entries)
        {
            var plan = new SewerCase(301004, 1, Id: id, Identified: true, Terrain: TerrainType.Empty);
            bool zap = id == "mages_staff__imbued" || ItemCatalog.TransmutableWandIds.Contains(id);
            foreach (var action in new[] { "drop", "throw", zap ? "zap" : "equip" })
            {
                var result = await Replay(plan with { Action = action });
                Assert.True(result.Action!.TimeConsumed, $"{id} {action}");
                var hero = result.Snapshot.Hero;
                if (action == "zap")
                {
                    var wand = Assert.Single(hero.Backpack, it => it.ItemId == result.Item);
                    Assert.True(wand.IsWand && wand.CurChargeKnown && wand.CurCharges < wand.MaxCharges);
                }
                else if (action == "equip")
                    Assert.Equal(result.Item, id == ItemDefinitionId.MagesStaff ? hero.EquippedWeapon!.ItemId : hero.EquippedRing1!.ItemId);
                else
                {
                    Assert.DoesNotContain(hero.Backpack, item => item.ItemId == result.Item);
                    Assert.Contains(result.Snapshot.KnownItems, item => item.ItemId == result.Item
                        && item.Cell == (action == "throw" ? result.Target : hero.Cell));
                }
            }
        }
    }

    [Fact]
    public async Task StaffVariantsShareOneWeaponDefinitionAndOnlyImbuedCanZap()
    {
        var plan = new SewerCase(301004, 1, Id: "mages_staff__imbued", Placement: "equipped", Charges: 4, Action: "zap");
        var result = await Replay(plan);
        var weapon = result.Snapshot.Hero.EquippedWeapon!;
        Assert.Equal(ItemDefinitionId.MagesStaff, weapon.DefinitionId);
        Assert.Equal((true, 3, 4), (weapon.IsWand, weapon.CurCharges, weapon.MaxCharges));
        var plain = plan with { Id = ItemDefinitionId.MagesStaff, Action = "none", Charges = null };
        Assert.False((await Replay(plain)).Snapshot.Hero.EquippedWeapon!.IsWand);
        await Assert.ThrowsAsync<ArgumentException>(() => SewerLab.ReplayAsync(plain with { Charges = 1 }));
        await Assert.ThrowsAsync<ArgumentException>(() => SewerLab.ReplayAsync(plan with { Charges = 5 }));
    }

    [Fact]
    public async Task B_IsolatedDirectoryAndProgress()
    {
        var previous = Environment.GetEnvironmentVariable(SaveFormatConstants.SaveDirectoryEnvVar);
        var normal = Directory.CreateTempSubdirectory("mspd-normal-");
        try
        {
            Environment.SetEnvironmentVariable(SaveFormatConstants.SaveDirectoryEnvVar, normal.FullName);
            var marker = Path.Combine(normal.FullName, "progress.json");
            await File.WriteAllTextAsync(marker, "unchanged");
            var a = await Replay(new(Seed, 1, Id: "ration", Action: "throw"));
            Assert.True(a.Action!.TimeConsumed);
            Assert.Equal(normal.FullName, AtomicFileRunSaveStore.CreateDefault().RootDirectory);
            Assert.Equal(marker, Assert.Single(Directory.GetFiles(normal.FullName)));
            Assert.Equal("unchanged", await File.ReadAllTextAsync(marker));
        }
        finally
        {
            Environment.SetEnvironmentVariable(SaveFormatConstants.SaveDirectoryEnvVar, previous);
            normal.Delete(true);
        }
    }

    [Fact]
    public async Task Review03_DevelopmentSealLevelIsBounded()
    {
        var plan = new SewerCase(Seed, 1, Id: ItemDefinitionId.BrokenSeal, Level: 1);
        var result = await Replay(plan);
        var seal = result.Snapshot.Hero.Backpack.Single(x => x.ItemId == result.Item);
        Assert.Equal(1, seal.Level);
        Assert.False(seal.Upgradable);
        await Assert.ThrowsAsync<ArgumentException>(() => SewerLab.ReplayAsync(plan with { Level = 2 }));
    }

    [Theory]
    [InlineData("huntress", ItemDefinitionId.SpiritBow, "shoot", 4)]
    [InlineData("mage", ItemDefinitionId.MagesStaff, "equip", 3)]
    [InlineData("duelist", ItemDefinitionId.MirrorSword, "equip", 3)]
    public async Task MirrorWeaponReward(string holder, string id, string action, int level)
    {
        var plan = new SewerCase(456, 1, holder, 20, id, "vault_reward", Action: action);
        var result = await Replay(plan);
        var hero = result.Snapshot.Hero;
        Assert.True(result.Action!.TimeConsumed);
        var reward = action == "shoot" ? hero.Backpack.Single(i => i.ItemId == result.Item) : hero.EquippedWeapon!;
        Assert.Equal(result.Item, reward.ItemId);
        Assert.Equal(level, reward.Level);
        Assert.True(reward.Identified);
        Assert.Equal(WeaponModifierRules.Chilling, reward.Modifier?.Id);
        await Assert.ThrowsAsync<ArgumentException>(() => SewerLab.ReplayAsync(plan with { Holder = "warrior" }));
        await Assert.ThrowsAsync<ArgumentException>(() => SewerLab.ReplayAsync(plan with { Level = 3 }));
    }

    [Fact]
    public async Task EquipmentBonusesSurviveControlledEquipAndRejectIllegalTargets()
    {
        var bonuses = new EquipmentBonuses(true, true, true);
        var plan = new SewerCase(Seed, 2, Id: ItemDefinitionId.Greataxe, Placement: "equipped",
            Level: 6, Identified: true, Bonuses: bonuses);
        var result = await Replay(plan);
        var weapon = result.Snapshot.Hero.EquippedWeapon!;
        Assert.Equal(bonuses, weapon.Bonuses);
        Assert.Equal(8, weapon.Level);
        Assert.Equal(15, weapon.StrReq);
        Assert.True(weapon.Cursed);
        await Assert.ThrowsAsync<ArgumentException>(() => SewerLab.ReplayAsync(plan with { Identified = false }));
        await Assert.ThrowsAsync<ArgumentException>(() => SewerLab.ReplayAsync(plan with { Id = ItemDefinitionId.RingMight }));
    }

    [Fact]
    public async Task B_RejectBeforeSave()
    {
        var lab = Path.Combine(Path.GetTempPath(), "mspd-sewer-lab");
        string[] Cases() => Directory.Exists(lab) ? Directory.GetDirectories(lab).Order().ToArray() : [];
        var prior = Cases();
        var plan = new SewerCase(Seed, 1);
        Assert.Throws<JsonException>(() => SewerCase.Parse("""{"seed":1,"depth":1,"garbage":2}"""));
        await Assert.ThrowsAsync<ArgumentException>(() => SewerLab.ReplayAsync(plan with { Id = "reclaim_trap__stored", Placement = "before" }));
        foreach (var bad in new[] { plan with { Depth = 6 }, plan with { Holder = "unknown" },
            plan with { HeroLevel = 31 }, plan with { Id = "missing" }, plan with { Id = "armor_plate", Quantity = 2 },
            plan with { Holder = "rogue", Id = "cloak_of_shadows", Placement = "ground", Action = "none" },
            plan with { Holder = "cleric", Id = "holy_tome", Placement = "backpack" },
            plan with { Id = "guide_page", Page = 2 }, plan with { Id = "guide_page", Placement = "ground", Page = 7 },
            plan with { Id = "ethereal_chains", Charges = 1000001 },
            plan with { Id = "timekeepers_hourglass", Level = 6 }, plan with { Id = "horn_of_plenty", Charges = 6 },
            plan with { Id = "wand_magic_missile", Charges = 99 }, plan with { Terrain = TerrainType.Exit } })
            await Assert.ThrowsAsync<ArgumentException>(() => SewerLab.ReplayAsync(bad));
        await Assert.ThrowsAsync<ArgumentException>(() => SewerLab.ReplayAsync(plan with { Target = int.MaxValue }));
        Assert.Equal(prior, Cases());
    }

    [Fact]
    public void B_RejectCompositeTerrain()
    {
        Assert.Throws<JsonException>(() =>
            SewerCase.Parse("""{"seed":20260505,"depth":1,"terrain":"Chasm, Empty"}"""));
    }

    [Theory]
    [InlineData("before")]
    [InlineData("backpack")]
    [InlineData("ground")]
    public async Task A_MageKeepsInjectedHealingPotionWithoutAStarterStack(string placement)
    {
        var plan = new SewerCase(Seed, 1, Holder: "mage", Id: "potion_healing", Placement: placement, Cursed: true, Identified: true,
            Action: placement == "ground" ? "move" : "none");
        var run = await Replay(plan);
        var potion = Assert.Single(run.Snapshot.Hero.Backpack, i => i.DefinitionId == ItemDefinitionId.PotionHealing);
        Assert.Equal((run.Item, 1, true), (potion.ItemId, potion.Quantity, potion.Cursed));
    }

    [Fact]
    public async Task A_ContinueFromSave()
    {
        var plan = new SewerCase(Seed, 5, Id: "potion_strength", Placement: "before", Quantity: 2, Action: "use");
        var direct = await Replay(plan);
        var setup = await SewerLab.ReplayAsync(plan with { Action = "none" });
        var arch = RunTestArchitecture.CreateWithProductionModule(new AtomicFileRunSaveStore(setup.Directory));
        await arch.InitializeAsync();
        try
        {
            var ctx = arch.Context;
            await ctx.SendCommandAsync(new LoadSavedRunCommand(RequestId.NewId(), "sewer"));
            var run = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(run, RequestId.NewId()),
                HeroIntent.UseItem(setup.Item)));
            var actual = ctx.GetModel<DungeonModel>()!.BuildViewSnapshot();
            Assert.Equal(11, actual.Hero.Strength);
            Assert.Equal(direct.Snapshot.TurnCount, actual.TurnCount);
            Assert.Equal(direct.Snapshot.Hero.Backpack.ToArray(), actual.Hero.Backpack.ToArray());
            Assert.Equal(direct.Snapshot.VisibleMobs.ToArray(), actual.VisibleMobs.ToArray());
            Assert.Equal(direct.Random, ctx.GetModel<RandomModel>()!.CaptureForSave(run));
        }
        finally
        {
            await arch.DestroyAsync();
            Directory.Delete(setup.Directory, true);
        }
    }
#endif
}
