using System.Text.Json;
using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.command;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.command;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.events;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;
using MyShatteredPixelDungeon.Tests.run;
#if DEBUG
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.dev;
using MyShatteredPixelDungeon.scripts.ui.dev.sewer_lab;
#endif

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class ItemAuditTests
{
    private static readonly JsonElement[] Entries = ReadEntries();

    private static JsonElement[] ReadEntries()
    {
        using var file = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "fixtures/items/catalog.json"));
        using var catalog = JsonDocument.Parse(file);
        return catalog.RootElement.GetProperty("playable_entries").EnumerateArray().Select(x => x.Clone()).ToArray();
    }

    // 根容器和遗包分别由角色和地面堆持有。三个状态需要先有宿主再触发动作。
    private static bool Direct(string id) => id is not ("backpack" or "lost_backpack" or
        "broken_seal__glyph" or "beacon_of_returning__set" or "reclaim_trap__stored");

    private static string RuntimeId(string id) => id == "mages_staff__imbued" ? "mages_staff" : id;

    public static IEnumerable<object[]> Items => Entries.Select(row => row.GetProperty("id").GetString()!)
        .Where(Direct).Select(id => new object[] { id });

    [Fact]
    public void DefinitionsAreBidirectional()
    {
        Assert.Equal(334, Entries.Length);
        var ids = Items.Select(args => RuntimeId((string)args[0])).Distinct().Order();
        Assert.Equal(ids, ItemCatalog.All.Select(d => d.Id).Order());
    }

    [Fact]
    public void CounterpartPairs()
    {
        using var file = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "fixtures/items/catalog.json"));
        using var catalog = JsonDocument.Parse(file);
        var ids = Entries.Where(x => !x.GetProperty("is_variant").GetBoolean())
            .ToDictionary(x => x.GetProperty("class_name").GetString()!, x => x.GetProperty("id").GetString()!);
        Check("exotic_scrolls", ScrollRules.Counterpart);
        Check("exotic_potions", PotionRules.Counterpart);

        void Check(string table, Func<string, string> convert)
        {
            var pairs = catalog.RootElement.GetProperty("static_maps").GetProperty(table);
            Assert.Equal(12, pairs.EnumerateObject().Count());
            foreach (var pair in pairs.EnumerateObject())
            {
                string normal = ids[pair.Name], exotic = ids[pair.Value.GetString()!];
                Assert.Equal(exotic, convert(normal));
                Assert.Equal(normal, convert(exotic));
            }
        }
    }

    [Theory, MemberData(nameof(Items))]
    public void FactoryAndGroundRoundTrip(string id)
    {
        var key = RuntimeId(id);
        var def = ItemCatalog.Get(key);
        var item = ItemInstance.Create(17, key, 1, 0, def.DefaultIdentified, false, new JavaRandomStream(314));
        if (id == "mages_staff__imbued")
        {
            var bag = new HeroBelongingsState();
            int next = 17;
            bag.InitializeStarterLoadout("mage", () => next++, new JavaRandomStream(314));
            item = bag.EquippedWeapon!;
            Assert.Equal(ItemDefinitionId.WandMagicMissile, item.ImbuedWandId);
        }
        var copy = GroundItemState.FromItemInstance(item, 12).ToItemInstance();
        Assert.Equal((17, key, 1, item.ImbuedWandId), (copy.ItemId, copy.DefinitionId, copy.Quantity, copy.ImbuedWandId));
        Assert.Same(def, copy.Definition);
        Assert.False(string.IsNullOrWhiteSpace(def.NameZh));
        Assert.True(def.SpriteRect is { Width: > 0, Height: > 0 });
    }

#if DEBUG
    [Theory]
    [InlineData("backpack")]
    [InlineData("lost_backpack")]
    [InlineData("broken_seal__glyph")]
    [InlineData("beacon_of_returning__set")]
    [InlineData("reclaim_trap__stored")]
    public async Task LabHostedState(string id)
    {
        Assert.False(Direct(id));
        var plan = new SewerCase(301004, 1, Id: id, Placement: id == "backpack" ? "backpack" : "ground", Action: "none");
        var result = await SewerLab.ReplayAsync(plan);
        var host = RunTestArchitecture.CreateWithProductionModule(new AtomicFileRunSaveStore(result.Directory));
        await host.InitializeAsync();
        try
        {
            var ctx = host.Context;
            RunLoadCompletedEvent? loaded = null;
            ctx.RegisterEvent<RunLoadCompletedEvent>(e => loaded = e);
            await ctx.SendCommandAsync(new LoadSavedRunCommand(RequestId.NewId(), "sewer"));
            Assert.True(loaded!.Success, loaded.DiagnosticMessage);
            var model = ctx.GetModel<DungeonModel>()!;
            var hero = model.Hero!;
            var bag = hero.Belongings;
            async Task Act(HeroIntent intent) => await ctx.SendCommandAsync(new SubmitHeroIntentCommand(
                RunRequestContext.Create(loaded.RunId!.Value, RequestId.NewId()), intent));
            if (id == "backpack")
            {
                var ration = bag.FindFirstInBackpackByDefinition(ItemDefinitionId.Ration)!;
                await Act(HeroIntent.Drop(ration.ItemId));
                Assert.Equal(0, bag.CountByDefinition(ItemDefinitionId.Ration));
                return;
            }
            if (id == "lost_backpack")
            {
                var heap = model.CurrentFloor.Heaps[result.Target];
                Assert.Equal(GroundHeapKind.LostBackpack, heap.Kind);
                Assert.Equal(0, bag.CountByDefinition(ItemDefinitionId.Ration));
                await Act(HeroIntent.MoveTo(result.Target));
                Assert.False(model.CurrentFloor.Heaps.ContainsKey(result.Target));
                Assert.Equal(1, bag.CountByDefinition(ItemDefinitionId.Ration));
                return;
            }
            int start = hero.Cell;
            await Act(HeroIntent.MoveTo(result.Target));
            var item = bag.FindInBackpack(result.Item)!;
            Assert.NotNull(item);
            if (id == "broken_seal__glyph")
            {
                Assert.Equal(ItemDefinitionId.BrokenSeal, item.DefinitionId);
                Assert.NotNull(item.Glyph);
            }
            else if (id == ItemDefinitionId.BeaconOfReturningSet)
            {
                Assert.Equal(start, hero.Alchemy.Beacon!.Cell);
                await Act(HeroIntent.ReturnToBeacon(result.Item));
                Assert.Equal(start, hero.Cell);
                Assert.Null(hero.Alchemy.Beacon);
            }
            else
            {
                Assert.NotNull(hero.Alchemy.Trap);
                await Act(HeroIntent.CastAt(result.Item, start));
                Assert.Null(hero.Alchemy.Trap);
            }
        }
        finally
        {
            await host.DestroyAsync();
            Directory.Delete(result.Directory, true);
        }
    }

    [Theory, MemberData(nameof(Items))]
    public async Task LabLoadAndPickup(string id)
    {
        var plan = new SewerCase(301004, 1, Id: id, Placement: "ground", Action: "none");
        var result = await SewerLab.ReplayAsync(plan);
        var host = RunTestArchitecture.CreateWithProductionModule(new AtomicFileRunSaveStore(result.Directory));
        await host.InitializeAsync();
        try
        {
            var projected = Assert.Single(result.Snapshot.KnownItems, x => x.ItemId == result.Item);
            Assert.Equal((RuntimeId(id), result.Target, 1), (projected.DefinitionId, projected.Cell, projected.Quantity));
            Assert.False(string.IsNullOrWhiteSpace(projected.DisplayNameZh));
            var ctx = host.Context;
            RunLoadCompletedEvent? loaded = null;
            ctx.RegisterEvent<RunLoadCompletedEvent>(e => loaded = e);
            await ctx.SendCommandAsync(new LoadSavedRunCommand(RequestId.NewId(), "sewer"));
            Assert.True(loaded!.Success, loaded.DiagnosticMessage);
            Assert.Contains(projected, loaded.Snapshot!.KnownItems);
            var model = ctx.GetModel<DungeonModel>()!;
            var actual = Assert.Single(model.CurrentFloor.Items, x => x.ItemId == result.Item);
            Assert.Equal(id == "mages_staff__imbued" ? ItemDefinitionId.WandMagicMissile : null, actual.ImbuedWandId);
            var request = RunRequestContext.Create(loaded.RunId!.Value, RequestId.NewId());
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(request, HeroIntent.MoveTo(result.Target)));
            Assert.Equal(result.Target, model.Hero!.Cell);
            // 战士已有绒布袋，且未持有玫瑰和沙漏。
            if (id is "velvet_pouch" or "rose_petal" or "hourglass_sand_bag")
            {
                Assert.Contains(projected, model.BuildViewSnapshot().KnownItems);
                Assert.Null(model.Hero.Belongings.FindOwnedAnywhere(result.Item));
            }
            else
                Assert.DoesNotContain(model.CurrentFloor.Items, x => x.ItemId == result.Item);
        }
        finally
        {
            await host.DestroyAsync();
            Directory.Delete(result.Directory, true);
        }
    }
#endif
}
