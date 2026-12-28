using System.Text.Json.Nodes;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.plants;
using MyShatteredPixelDungeon.scripts.world.traps;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class SeedTests : EquipmentCommandFixture
{
    public static IEnumerable<object[]> Seeds =>
        PlantCatalog.SeedPlants.Select(k => new object[] { k, PlantCatalog.ToSeedDefinitionId(k) });

    [Fact]
    public void GardenPlantsUseTheirTerrainFeatureTiles()
    {
        Assert.Equal((12, 7), PlantCatalog.GetAtlasTileCoords(PlantKind.BlandfruitBush));
        Assert.Equal((13, 7), PlantCatalog.GetAtlasTileCoords(PlantKind.Dewcatcher));
        Assert.Equal((14, 7), PlantCatalog.GetAtlasTileCoords(PlantKind.Seedpod));
    }

    private int Adjacent(TerrainType terrain = TerrainType.Empty)
    {
        int cell = Hero.Cell + 1;
        Floor.SetTerrain(cell, terrain);
        return cell;
    }

    private ActorBuffState? Effect(BuffKind kind) => BuffRules.GetBuff(Hero.Buffs, kind);
    private Task Plant(string seed) => Act(HeroIntent.UseItem(Give(seed).ItemId));

#if DEBUG
    [Fact]
    public void P303_SeedsMatchFrozenCatalog()
    {
        var ids = EquipmentCatalogTests.Entries("playable_entries", package: "P3-03")
            .Where(e => e.GetProperty("category").GetString() == "seed")
            .Select(e => e.GetProperty("id").GetString()).Order().ToArray();
        Assert.Equal(12, ids.Length);
        Assert.Equal(ids, PlantCatalog.SeedPlants.Select(PlantCatalog.ToSeedDefinitionId).Order());
        Assert.Equal(ids, ItemCatalog.All.Where(i => i.Category == ItemCategory.Seed).Select(i => i.Id).Order());
    }
#endif

    [Theory]
    [MemberData(nameof(Seeds))]
    public async Task P303_PlantUnderfootWaitResumeAndReplaceWithoutActivation(PlantKind kind, string id)
    {
        int here = Hero.Cell;
        var seed = Give(id, 2);
        await Act(HeroIntent.BindQuickSlot(1, seed.ItemId));
        var view = Dungeon.BuildViewSnapshot().Hero;
        var item = Assert.Single(view.Backpack, i => i.ItemId == seed.ItemId);
        Assert.True(item.Throwable && item.DefaultThrowAction && item.Identified);
        Assert.True(Assert.Single(view.QuickSlots, q => q.ItemId == seed.ItemId).RequiresAim);
        float time = Time;
        await Act(HeroIntent.Throw(seed.ItemId, -1));
        Assert.Equal((time, 2), (Time, seed.Quantity));
        await Act(HeroIntent.UseItem(seed.ItemId));
        Assert.Equal((time + 1, 1), (Time, seed.Quantity));
        Assert.Equal(kind, Floor.Plants[here].Kind);
        await Act(HeroIntent.Wait());
        await Resume();
        Assert.Equal(here, Hero.Cell);
        Assert.Equal(kind, Floor.Plants[here].Kind);
        Assert.Contains(Dungeon.BuildViewSnapshot().KnownPlants, p => p.Cell == here && p.Kind == kind);
        Assert.Equal(1, Bag.FindInBackpack(seed.ItemId)!.Quantity);
        Assert.Empty(Hero.Buffs);
        Assert.Equal(0, Hero.RootArmor);

        var replacement = kind == PlantKind.Starflower ? PlantKind.Sungrass : PlantKind.Starflower;
        await Plant(PlantCatalog.ToSeedDefinitionId(replacement));
        Assert.Equal(time + 3, Time);
        Assert.Equal(replacement, Floor.Plants[here].Kind);
        Assert.Equal(kind == PlantKind.Rotberry ? 1 : 0, Floor.Items.Count(i => i.Cell == here && i.DefinitionId == id));
        Assert.Empty(Floor.ToxicGas);
        Assert.Empty(Hero.Buffs);
        Assert.Equal(0, Hero.RootArmor);
        await Resume();
        Assert.Equal(replacement, Floor.Plants[here].Kind);
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal(here + 1, Hero.Cell);
        Assert.Equal(replacement, Floor.Plants[here].Kind);
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public async Task P303_ThrowResumeStepAndResumeEffect(PlantKind kind, string id)
    {
        int cell = Adjacent(TerrainType.HighGrass);
        var seed = Give(id);
        await Act(HeroIntent.Throw(seed.ItemId, cell));
        Assert.Equal(1, Time);
        Assert.Null(Bag.FindInBackpack(seed.ItemId));
        Assert.Equal(TerrainType.Grass, Floor.Terrain[cell]);
        await Resume();
        Assert.Equal(kind, Floor.Plants[cell].Kind);
        if (kind == PlantKind.Mageroyal)
        {
            BuffRules.ApplyPoison(Hero.Buffs, 7);
            BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Blindness, 9);
            BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Burning, 6);
        }
        await Act(HeroIntent.Step(1, 0));
        Assert.DoesNotContain(cell, Floor.Plants.Keys);
        Assert.DoesNotContain(Dungeon.BuildViewSnapshot().KnownPlants, p => p.Cell == cell);
        if (kind != PlantKind.Firebloom) Assert.Equal(TerrainType.Grass, Floor.Terrain[cell]);
        await Resume();
        Assert.DoesNotContain(cell, Floor.Plants.Keys);
        switch (kind)
        {
            case PlantKind.Sungrass:
                Assert.Equal(100, Effect(BuffKind.Sungrass)!.Remaining);
                Assert.InRange(Effect(BuffKind.Sungrass)!.PartialHeal, 0.93f, 0.94f);
                break;
            case PlantKind.Firebloom:
                Assert.NotNull(Effect(BuffKind.Burning));
                Assert.Equal(TerrainType.Embers, Floor.Terrain[cell]);
                break;
            case PlantKind.Earthroot:
                Assert.Equal(Hero.MaxHp, Hero.RootArmor);
                Assert.Null(Effect(BuffKind.Bless));
                break;
            case PlantKind.Fadeleaf:
                Assert.NotEqual(cell, Hero.Cell);
                break;
            case PlantKind.Swiftthistle:
                Assert.Equal(6, Effect(BuffKind.TimeBubble)!.Remaining);
                Assert.Equal(1, Time);
                break;
            case PlantKind.Starflower:
                Assert.Equal(29, Effect(BuffKind.Bless)!.Remaining);
                Assert.DoesNotContain(Floor.Items, i => i.Cell == cell && i.DefinitionId == id);
                break;
            case PlantKind.Icecap:
                Assert.NotNull(Effect(BuffKind.Frost));
                break;
            case PlantKind.Stormvine:
                Assert.Equal(9, Effect(BuffKind.Vertigo)!.Remaining);
                Assert.Null(Effect(BuffKind.Paralysis));
                break;
            case PlantKind.Blindweed:
                Assert.NotNull(Effect(BuffKind.Blindness));
                Assert.NotNull(Effect(BuffKind.Cripple));
                Assert.Null(Effect(BuffKind.Chill));
                break;
            case PlantKind.Sorrowmoss:
                Assert.Equal(6, Effect(BuffKind.Poison)!.Remaining);
                break;
            case PlantKind.Mageroyal:
                Assert.Null(Effect(BuffKind.Poison));
                Assert.Null(Effect(BuffKind.Blindness));
                Assert.NotNull(Effect(BuffKind.Burning));
                break;
            case PlantKind.Rotberry:
                Assert.Null(Effect(BuffKind.Poison));
                Assert.True(Floor.ToxicGas[cell] > 0);
                Assert.Single(Floor.Items, i => i.Cell == cell && i.DefinitionId == id);
                break;
            default: throw new InvalidOperationException("Missing seed expectation.");
        }
    }

    [Theory]
    [InlineData(TerrainType.Empty, TerrainType.Grass)]
    [InlineData(TerrainType.FurrowedGrass, TerrainType.Grass)]
    [InlineData(TerrainType.EmptyDeco, TerrainType.Grass)]
    [InlineData(TerrainType.Embers, TerrainType.Grass)]
    [InlineData(TerrainType.Grass, TerrainType.Grass)]
    [InlineData(TerrainType.Water, TerrainType.Water)]
    [InlineData(TerrainType.Well, TerrainType.Well)]
    [InlineData(TerrainType.EmptySp, TerrainType.EmptySp)]
    public async Task P303_GroundAfterPlanting(TerrainType before, TerrainType after)
    {
        int cell = Adjacent(before);
        await Act(HeroIntent.Throw(Give(SeedRotberry).ItemId, cell));
        Assert.Equal(after, Floor.Terrain[cell]);
        await Act(HeroIntent.Throw(Give(SeedRotberry).ItemId, cell));
        await Act(HeroIntent.Throw(Give(SeedStarflower).ItemId, cell));
        await Resume();
        Assert.Equal(after, Floor.Terrain[cell]);
        Assert.Equal(PlantKind.Starflower, Floor.Plants[cell].Kind);
        Assert.Equal(2, Assert.Single(Floor.Items, i => i.Cell == cell && i.DefinitionId == SeedRotberry).Quantity);
        Assert.Empty(Floor.ToxicGas);
    }

    [Fact]
    public async Task P303_LandingOnTrapDropsSeedAndPressesOnce()
    {
        int cell = Adjacent(TerrainType.SecretTrap);
        Floor.Traps[cell] = new TrapRuntimeState { Cell = cell, Kind = TrapKind.Alarm, Active = true, Visible = false };
        var seed = Give(SeedFirebloom, 2);
        await Act(HeroIntent.Throw(seed.ItemId, cell));
        Assert.False(Floor.Traps[cell].Active);
        Assert.Equal(TerrainType.InactiveTrap, Floor.Terrain[cell]);
        await Act(HeroIntent.Throw(seed.ItemId, cell));
        await Resume();
        Assert.DoesNotContain(cell, Floor.Plants.Keys);
        Assert.Equal(2, Assert.Single(Floor.Items, i => i.Cell == cell && i.DefinitionId == SeedFirebloom).Quantity);
        Assert.Equal(2, Time);
    }

    [Fact]
    public async Task P303_TimeBubblePersistsPressOrderAndRechecksReplacementAtRelease()
    {
        int cell = Adjacent();
        await Plant(SeedSwiftthistle);
        float start = Time;
        await Act(HeroIntent.MoveTo(Hero.Cell));
        Assert.Equal(start, Time);
        Assert.Equal(6, Effect(BuffKind.TimeBubble)!.Remaining);
        await Act(HeroIntent.Throw(Give(SeedFirebloom).ItemId, cell));
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal(PlantKind.Firebloom, Floor.Plants[cell].Kind);
        await Act(HeroIntent.MoveTo(cell));
        await Plant(SeedStarflower);
        Assert.Equal(PlantKind.Starflower, Floor.Plants[cell].Kind);
        Assert.Equal(2, Effect(BuffKind.TimeBubble)!.Remaining);
        await Resume();
        Assert.Equal(new[] { cell }, Effect(BuffKind.TimeBubble)!.DelayedPresses);
        await Act(HeroIntent.Wait());
        await Act(HeroIntent.Wait());
        Assert.Equal(0, Effect(BuffKind.TimeBubble)!.Remaining);
        await Resume();
        Assert.Equal(start, Time);
        await Act(HeroIntent.Wait());
        Assert.Null(Effect(BuffKind.TimeBubble));
        Assert.Null(Effect(BuffKind.Burning));
        Assert.Equal(30, Effect(BuffKind.Bless)!.Remaining);
        Assert.DoesNotContain(cell, Floor.Plants.Keys);
        await Act(HeroIntent.Wait());
        Assert.Equal(start + 1, Time);
        Assert.Equal(29, Effect(BuffKind.Bless)!.Remaining);
    }

    [Fact]
    public async Task P303_DelayedTrapRevealedNowActivatedOnceAfterResume()
    {
        int cell = Adjacent(TerrainType.SecretTrap);
        Floor.Traps[cell] = new TrapRuntimeState { Cell = cell, Kind = TrapKind.Alarm, Active = true, Visible = false };
        await Plant(SeedSwiftthistle);
        await Act(HeroIntent.MoveTo(Hero.Cell));
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal(TerrainType.Trap, Floor.Terrain[cell]);
        Assert.True(Floor.Traps[cell].Visible && Floor.Traps[cell].Active);
        await Resume();
        Assert.Equal(new[] { cell }, Effect(BuffKind.TimeBubble)!.DelayedPresses);
        for (int i = 0; i < 6; i++) await Act(HeroIntent.Wait());
        Assert.False(Floor.Traps[cell].Active);
        Assert.Equal(TerrainType.InactiveTrap, Floor.Terrain[cell]);
        Assert.Null(Effect(BuffKind.TimeBubble));
    }

    [Fact]
    public async Task P303_SungrassAndEarthrootFollowTheOccupiedCellOnly()
    {
        Adjacent();
        Hero.Hp = 20;
        await Plant(SeedSungrass);
        await Act(HeroIntent.MoveTo(Hero.Cell));
        Assert.Equal(20, Hero.Hp);
        var partial = Effect(BuffKind.Sungrass)!.PartialHeal;
        await Resume();
        Assert.Equal(partial, Effect(BuffKind.Sungrass)!.PartialHeal);
        await Act(HeroIntent.Wait());
        Assert.Equal(21, Hero.Hp);
        Assert.Equal(99, Effect(BuffKind.Sungrass)!.Remaining);
        await Plant(SeedSungrass);
        await Act(HeroIntent.MoveTo(Hero.Cell));
        Assert.True(Effect(BuffKind.Sungrass)!.Remaining > 100);
        await Plant(SeedEarthroot);
        await Act(HeroIntent.MoveTo(Hero.Cell));
        await Resume();
        Assert.Equal(100, Hero.RootArmor);
        Assert.NotNull(Effect(BuffKind.Sungrass));
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal(0, Hero.RootArmor);
        Assert.Null(Effect(BuffKind.Sungrass));
    }

    [Theory]
    [InlineData(BuffKind.Roots)]
    [InlineData(BuffKind.Levitation)]
    public async Task P303_StandingAndBlockedTrampleDoNotActivateButDroppedItemDoes(BuffKind blocked)
    {
        await Plant(SeedStarflower);
        int cell = Hero.Cell;
        BuffRules.ApplyDurationBuff(Hero.Buffs, blocked, 4);
        float start = Time;
        await Act(HeroIntent.MoveTo(cell));
        Assert.Equal(start, Time);
        Assert.True(Floor.Plants.ContainsKey(cell));
        await Act(HeroIntent.Drop(Give(SmallRation).ItemId));
        Assert.False(Floor.Plants.ContainsKey(cell));
        Assert.NotNull(Effect(BuffKind.Bless));
        Assert.Contains(Floor.Items, i => i.DefinitionId == SmallRation && i.Cell == cell);
    }

    [Fact]
    public async Task P303_LevitationDefersTrampleUntilLanding()
    {
        int cell = Adjacent();
        await Act(HeroIntent.Throw(Give(SeedStarflower).ItemId, cell));
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Levitation, 2);
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal(PlantKind.Starflower, Floor.Plants[cell].Kind);
        await Resume();
        await Act(HeroIntent.Wait());
        Assert.DoesNotContain(cell, Floor.Plants.Keys);
        Assert.Equal(30, Effect(BuffKind.Bless)!.Remaining);
    }

    [Fact]
    public async Task P303_MobOccupancyDoesNotActivateUntilPressed()
    {
        var mob = Target();
        int cell = mob.Cell;
        BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Paralysis, 8);
        await Act(HeroIntent.Throw(Give(SeedEarthroot).ItemId, cell));
        Assert.Equal(0, mob.RootArmor);
        Assert.Equal(PlantKind.Earthroot, Floor.Plants[cell].Kind);
        await Act(HeroIntent.Throw(Give(SmallRation).ItemId, cell));
        Assert.DoesNotContain(cell, Floor.Plants.Keys);
        Assert.Equal(mob.MaxHp, mob.RootArmor);
        await Resume();
        mob = Floor.Mobs[mob.ActorId];
        Assert.Equal(mob.MaxHp, mob.RootArmor);
        await Act(HeroIntent.Step(1, 0));
        Assert.InRange(mob.RootArmor, mob.MaxHp - 3, mob.MaxHp - 1);
        mob.Cell++;
        Assert.Equal(0, mob.RootArmor);
    }

    [Fact]
    public async Task P303_StormvineExtendsVertigoAndSurvivesReload()
    {
        await Plant(SeedStormvine);
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Vertigo, 7);
        await Act(HeroIntent.MoveTo(Hero.Cell));
        Assert.Equal(16, Effect(BuffKind.Vertigo)!.Remaining);
        await Resume();
        Assert.Equal(16, Effect(BuffKind.Vertigo)!.Remaining);
    }

    [Theory]
    [InlineData(TerrainType.Water, 29)]
    [InlineData(TerrainType.Empty, 9)]
    public async Task P303_IcecapFreezesLooseFoodButSpareStrength(TerrainType terrain, int duration)
    {
        int cell = Adjacent(terrain);
        var meat = Give(MysteryMeat, 2);
        var strength = Give(PotionStrength);
        await Act(HeroIntent.Throw(Give(SeedIcecap).ItemId, cell));
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal(duration, Effect(BuffKind.Frost)!.Remaining);
        Assert.Null(Effect(BuffKind.Chill));
        Assert.Equal(1, meat.Quantity);
        Assert.NotNull(Bag.FindFirstInBackpackByDefinition(FrozenCarpaccio));
        Assert.NotNull(Bag.FindInBackpack(strength.ItemId));
    }

    [Fact]
    public async Task P303_FireWithersRotberryWithoutActivatingGas()
    {
        int cell = Adjacent();
        Floor.SetTerrain(cell + 1, TerrainType.Empty);
        await Act(HeroIntent.Throw(Give(SeedRotberry).ItemId, cell + 1));
        await Act(HeroIntent.Throw(Give(PotionLiquidFlame).ItemId, cell));
        Assert.False(Floor.Plants.ContainsKey(cell + 1));
        Assert.Empty(Floor.ToxicGas);
        Assert.Single(Floor.Items, i => i.Cell == cell + 1 && i.DefinitionId == SeedRotberry);
    }

    [Fact]
    public async Task P303_FallingSeedSurvivesSaveAndPlantsOnlyOnceBelow()
    {
        int gap = Adjacent(TerrainType.Chasm);
        await Act(HeroIntent.Throw(Give(SeedStarflower).ItemId, gap));
        await Resume();
        Assert.Contains(Floor.FallingItems, i => i.Cell == gap && i.DefinitionId == SeedStarflower);
        Assert.DoesNotContain(gap, Floor.Plants.Keys);
        Hero.Cell = Floor.ExitCell;
        await Act(HeroIntent.Descend());
        Assert.Equal(2, Dungeon.CurrentDepth);
        var first = Floor.Plants.Values.Where(p => p.Kind == PlantKind.Starflower).Select(p => p.Cell).Order().ToArray();
        Assert.NotEmpty(first);
        await Resume();
        await Act(HeroIntent.Ascend());
        Assert.Empty(Floor.FallingItems);
        await Act(HeroIntent.Descend());
        Assert.Equal(first, Floor.Plants.Values.Where(p => p.Kind == PlantKind.Starflower).Select(p => p.Cell).Order());
    }

    [Fact]
    public async Task P303_ChangingFloorDisarmsPendingTrapAndLeavesUntriggeredPlant()
    {
        int cell = Adjacent(TerrainType.SecretTrap);
        Floor.Traps[cell] = new TrapRuntimeState { Cell = cell, Kind = TrapKind.Alarm, Active = true, Visible = false };
        int here = Hero.Cell;
        await Plant(SeedSwiftthistle);
        await Act(HeroIntent.MoveTo(here));
        await Plant(SeedRotberry);
        await Act(HeroIntent.MoveTo(here));
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal(new[] { here, cell }, Effect(BuffKind.TimeBubble)!.DelayedPresses);
        Hero.Cell = Floor.ExitCell;
        await Act(HeroIntent.Descend());
        await Resume();
        Assert.Equal(2, Dungeon.CurrentDepth);
        Assert.Null(Effect(BuffKind.TimeBubble)!.DelayedPresses);
        await Act(HeroIntent.Ascend());
        Assert.False(Floor.Traps[cell].Active);
        Assert.Equal(PlantKind.Rotberry, Floor.Plants[here].Kind);
        Assert.Empty(Floor.ToxicGas);
    }

    [Fact]
    public async Task P303_FadeleafUsesConnectedLandingThenPressesTheDestination()
    {
        int from = Hero.Cell;
        int dest = Adjacent();
        int w = Floor.Size.Width;
        for (int dy = -1; dy <= 1; dy++)
        for (int dx = -1; dx <= 2; dx++)
        {
            int cell = from + dy * w + dx;
            if (cell != from && cell != dest) Floor.SetTerrain(cell, TerrainType.Wall);
        }
        Floor.IsLocked = true;
        await Act(HeroIntent.Throw(Give(SeedStarflower).ItemId, dest));
        await Plant(SeedFadeleaf);
        await Act(HeroIntent.MoveTo(from));
        Assert.Equal(dest, Hero.Cell);
        Assert.DoesNotContain(from, Floor.Plants.Keys);
        Assert.DoesNotContain(dest, Floor.Plants.Keys);
        Assert.NotNull(Effect(BuffKind.Bless));
    }

    [Fact]
    public async Task P303_RejectMalformedPlantsAndPendingEffects()
    {
        await Plant(SeedSwiftthistle);
        await Act(HeroIntent.MoveTo(Hero.Cell));
        await Plant(SeedSungrass);
        await Act(HeroIntent.MoveTo(Hero.Cell));
        await Resume();
        var json = await File.ReadAllTextAsync(new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId));
        Assert.True(RunSaveCodec.DeserializeAndValidate(json).Success);
        void Bad(Action<JsonNode, JsonNode> change)
        {
            var save = JsonNode.Parse(json)!;
            var d = save["dungeon"]!;
            change(d["floors"]![0]!["plants"]!, d["hero"]!["buffs"]![0]!);
            Assert.False(RunSaveCodec.DeserializeAndValidate(save.ToJsonString()).Success);
        }
        Bad((plants, _) => plants.AsArray().Add(plants[0]!.DeepClone()));
        Bad((plants, _) => plants[0]!["cell"] = 0);
        Bad((plants, _) => plants[0]!["kindId"] = "missing");
        Bad((_, b) => b["delayedPresses"] = new JsonArray(Hero.Cell, Hero.Cell));
        Bad((_, b) => b["delayedPresses"] = new JsonArray(-1));
        Bad((_, b) => b["remaining"] = 8);
        Bad((_, b) => b["partialHeal"] = 0.4f);
        Bad((_, b) => b["kindId"] = "sungrass");
    }
}
