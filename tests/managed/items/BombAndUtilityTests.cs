using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.events;
using System.Text.Json.Nodes;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.plants;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class BombAndUtilityTests : EquipmentCommandFixture
{
    public static IEnumerable<object[]> Bombs => ItemCatalog.All.Where(d => d.Category == ItemCategory.Bomb && d.Id != DoubleBomb)
        .Select(d => new object[] { d.Id });

    private int Nearby(int dx = 1)
    {
        int n = Hero.Cell + dx;
        Floor.SetTerrain(n, TerrainType.Empty);
        Floor.Plants.Remove(n);
        Floor.Traps.Remove(n);
        return n;
    }

    private GroundItemState Ground(string id, int n)
    {
        var item = ItemInstance.Create(Dungeon.AllocateItemId(Run), id, 1, 0, true, false);
        var ground = GroundItemState.FromItemInstance(item, n);
        Floor.Items.Add(ground);
        return ground;
    }

    private async Task<JsonNode> SaveJson()
    {
        await Resume();
        var path = new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId);
        return JsonNode.Parse(await File.ReadAllTextAsync(path))!;
    }

#if DEBUG
    [Fact]
    public void P303_FinalTwentyMatchFrozenList()
    {
        var entries = EquipmentCatalogTests.Entries("playable_entries", package: "P3-03")
            .Where(e => e.GetProperty("category").GetString() is "bomb" or "misc_equipment" or "misc_consumable")
            .Select(e => e.GetProperty("id").GetString()!).Order().ToArray();
        Assert.Equal(20, entries.Length);
        Assert.Equal(entries, ItemCatalog.All.Where(i => i.Category is ItemCategory.Bomb or ItemCategory.Utility
            or ItemCategory.Stylus or ItemCategory.Waterskin or ItemCategory.Dewdrop).Select(i => i.Id).Order());
    }
#endif

    [Theory]
    [MemberData(nameof(Bombs))]
    public async Task P303_LightThrowContinuesAfterSave(string id)
    {
        int n = Nearby();
        var source = Give(id, 2);
        int hp = Hero.Hp;
        int grass = Nearby(2);
        Floor.SetTerrain(grass, TerrainType.HighGrass);
        await Act(HeroIntent.LightThrow(source.ItemId, n));
        Assert.Equal(1, Time);
        Assert.Equal(1, source.Quantity);
        var bomb = Assert.Single(Floor.Items, i => i.DefinitionId == id && i.Cell == n);
        Assert.Equal(1, bomb.FuseTurns);
        await Resume();
        await Act(HeroIntent.Wait());
        Assert.Equal(2, Time);
        if (id == Noisemaker)
        {
            Assert.Equal(0, Assert.Single(Floor.Items, i => i.ItemId == bomb.ItemId).NoiseCountdown);
            await Resume();
            await Act(HeroIntent.Wait());
            Assert.Equal(6, Assert.Single(Floor.Items, i => i.ItemId == bomb.ItemId).NoiseCountdown);
            await Act(HeroIntent.Step(1, 0));
            Assert.Equal(1, Bag.CountByDefinition(id));
        }
        Assert.DoesNotContain(Floor.Items, i => i.ItemId == bomb.ItemId);
        Assert.Equal(id != RegrowthBomb, Hero.Hp < hp);
        Assert.Equal(ConsumableRules.Destructive(id), Floor.Terrain[grass] == TerrainType.Embers);
        switch (id)
        {
            case Firebomb: Assert.Equal(10, Floor.LiquidFire[n]); break;
            case FrostBomb: Assert.Equal(10, Floor.Freezing[n]); Assert.True(BuffRules.HasBuff(Hero.Buffs, BuffKind.Frost)); break;
            case SmokeBombItem: Assert.Equal(1000, Floor.SmokeScreen.Values.Sum()); break;
            case RegrowthBomb:
                Assert.True(Floor.Plants.Count >= 3);
                Assert.Equal(10, Floor.Regrowth[n]);
                Assert.True(BuffRules.HasBuff(Hero.Buffs, BuffKind.Healing));
                break;
            case FlashBangBomb: Assert.True(BuffRules.HasBuff(Hero.Buffs, BuffKind.Paralysis)); break;
            case WoollyBomb: Assert.Contains(Floor.Mobs.Values, m => m.Kind == MobKind.Sheep
                && BuffRules.GetBuff(m.Buffs, BuffKind.SheepLife)!.Remaining > 190); break;
        }
        await Resume();
        Assert.Equal(1, Bag.CountByDefinition(id));
    }

    [Theory]
    [MemberData(nameof(Bombs))]
    public async Task P303_ThrowUnlitAndCancel(string id)
    {
        var source = Give(id, 2);
        int n = Nearby();
        await Act(HeroIntent.LightThrow(source.ItemId, -1));
        await Act(HeroIntent.LightThrow(source.ItemId, Hero.Cell));
        await Act(HeroIntent.UseItem(source.ItemId));
        Assert.Equal(0, Time);
        Assert.Equal(2, source.Quantity);
        await Act(HeroIntent.Throw(source.ItemId, n));
        await Act(HeroIntent.Wait());
        Assert.False(Assert.Single(Floor.Items, i => i.Cell == n && i.DefinitionId == id).IsLit);
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal(2, Bag.CountByDefinition(id));
        await Resume();
    }

    [Fact]
    public async Task P303_DoublePickupAndSnuffBeforeDetonation()
    {
        int n = Nearby();
        Ground(DoubleBomb, n);
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal(2, Bag.CountByDefinition(Bomb));
        var source = Bag.FindFirstInBackpackByDefinition(Bomb)!;
        await Act(HeroIntent.LightThrow(source.ItemId, n - 1));
        await Act(HeroIntent.Step(-1, 0));
        Assert.Equal(2, Bag.CountByDefinition(Bomb));
        Assert.DoesNotContain(Floor.Items, i => i.IsLit);
        Assert.Equal(100, Hero.Hp);
        await Resume();
    }

    [Fact]
    public async Task P303_IndependentFusesFreezeAndRejectBadSave()
    {
        int n = Nearby();
        var source = Give(Bomb, 2);
        Ground(Bomb, n);
        await Act(HeroIntent.LightThrow(source.ItemId, n));
        Assert.Equal(2, Floor.Items.Count(i => i.Cell == n && i.DefinitionId == Bomb));
        var save = await SaveJson();
        var dto = save["dungeon"]!["floors"]![0]!["items"]!.AsArray().Single(i => (int?)i!["fuseTurns"] == 1)!;
        dto["fuseTurns"] = 3;
        Assert.False(RunSaveCodec.DeserializeAndValidate(save.ToJsonString()).Success);
        dto["fuseTurns"] = 1;
        dto["definitionId"] = Ration;
        Assert.False(RunSaveCodec.DeserializeAndValidate(save.ToJsonString()).Success);
        Floor.Freezing[n] = 2;
        await Act(HeroIntent.Wait());
        Assert.Equal(2, Floor.Items.Count(i => i.Cell == n && i.DefinitionId == Bomb && !i.IsLit));
        await Resume();
    }

    [Fact]
    public async Task P303_FuseWaitsOnInactiveFloorAndDetonatesOnlyOnce()
    {
        int n = Nearby();
        await Act(HeroIntent.LightThrow(Give(SmokeBombItem).ItemId, n));
        Hero.Cell = Floor.ExitCell;
        await Act(HeroIntent.Descend());
        Assert.Equal(2, Floor.Depth);
        await Act(HeroIntent.Wait());
        await Resume();
        await Act(HeroIntent.Ascend());
        Assert.Equal(1, Floor.Depth);
        Assert.Equal(1, Assert.Single(Floor.Items, i => i.IsLit).FuseTurns);
        await Act(HeroIntent.Wait());
        Assert.DoesNotContain(Floor.Items, i => i.IsLit);
        Assert.Equal(1000, Floor.SmokeScreen.Values.Sum());
        await Resume();
        await Act(HeroIntent.Wait());
        Assert.InRange(Floor.SmokeScreen.Values.Sum(), 1, 999);
    }

    [Fact]
    public async Task P303_TriggeredNoiseCannotBeFrozenOrCollected()
    {
        int n = Nearby();
        await Act(HeroIntent.LightThrow(Give(Noisemaker).ItemId, n));
        await Act(HeroIntent.Wait());
        Floor.Freezing[n] = 1;
        await Act(HeroIntent.Wait());
        var save = await SaveJson();
        var dto = save["dungeon"]!["floors"]![0]!["items"]!.AsArray().Single(i => (string?)i!["definitionId"] == Noisemaker)!;
        Assert.Equal(6, (int)dto["noiseCountdown"]!);
        dto["noiseCountdown"] = 7;
        Assert.False(RunSaveCodec.DeserializeAndValidate(save.ToJsonString()).Success);
        dto["noiseCountdown"] = 4;
        dto["fuseTurns"] = 1;
        Assert.False(RunSaveCodec.DeserializeAndValidate(save.ToJsonString()).Success);
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal(0, Bag.CountByDefinition(Noisemaker));
        Assert.DoesNotContain(Floor.Items, i => i.IsLit);
        Assert.True(Hero.Hp < Hero.MaxHp);
    }

    [Fact]
    public async Task P303_ArcaneBlastDoesNotChainAndSealProtectsGround()
    {
        int near = Nearby();
        DungeonViewSnapshot? snapshot = null;
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e => snapshot = e.Snapshot);
        var safe = Ground(Bomb, near);
        await Act(HeroIntent.LightThrow(Give(ArcaneBomb).ItemId, near));
        await Act(HeroIntent.Wait());
        var blast = Assert.Single(snapshot!.Feedback, f => f.SourceCell == near && f.HeroDamage != null);
        Assert.Equal(DungeonDamageSource.Magic, blast.DamageSource);
        Assert.Contains(safe, Floor.Items);
        Assert.False(safe.IsLit);
        Assert.True(Hero.Hp < Hero.MaxHp);
        Floor.Heaps[near] = new GroundHeapState { Cell = near, Kind = GroundHeapKind.LockedChest };
        await Act(HeroIntent.Throw(Give(StoneOfBlast).ItemId, near));
        Assert.Equal(GroundHeapKind.LockedChest, Floor.Heaps[near].Kind);
    }

    [Fact]
    public async Task P303_SealedResurrectionRestartsEncounterWithoutDuplicatingLoot()
    {
        while (Floor.Depth < 5)
        {
            Hero.Cell = Floor.ExitCell;
            int prior = Floor.Depth;
            await Act(HeroIntent.Descend());
            Assert.Equal(prior + 1, Floor.Depth);
        }
        var boss = Assert.Single(Floor.Mobs.Values, m => m.IsBoss);
        boss.Hp = 1;
        Floor.SetTerrain(Floor.EntranceCell, TerrainType.Water);
        Floor.IsLocked = true;
        int gold = Floor.Items.Where(i => i.DefinitionId == Gold).Sum(i => i.Quantity);
        var bomb = Ground(Bomb, boss.Cell);
        bomb.FuseTurns = 2;
        Give(Ankh);
        Hero.Hp = 1;
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Bleeding, 15);
        await Act(HeroIntent.Wait());
        Assert.True(Hero.PendingResurrection);
        await Resume();
        await Act(HeroIntent.Resurrect());
        Assert.False(Floor.IsLocked);
        Assert.False(Hero.PendingResurrection);
        var reset = Assert.Single(Floor.Mobs.Values, m => m.IsBoss);
        Assert.NotEqual(boss.ActorId, reset.ActorId);
        Assert.Equal(reset.MaxHp, reset.Hp);
        Assert.Equal(gold, Floor.Items.Where(i => i.DefinitionId == Gold).Sum(i => i.Quantity));
        Assert.False(Assert.Single(Floor.Items, i => i.ItemId == bomb.ItemId).IsLit);
        Assert.Contains(Floor.Heaps.Values, h => h.Kind == GroundHeapKind.LostBackpack);
        await Resume();
        await Act(HeroIntent.Wait());
        Assert.True(Hero.IsAlive);
    }

    [Theory]
    [InlineData(FrostBomb, BuffKind.Frost)]
    [InlineData(FlashBangBomb, BuffKind.Paralysis)]
    public async Task P303_ProtectionStopsStatusButNotBlast(string id, BuffKind kind)
    {
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.BlobImmunity, 10);
        await Act(HeroIntent.LightThrow(Give(id).ItemId, Nearby()));
        await Act(HeroIntent.Wait());
        Assert.False(BuffRules.HasBuff(Hero.Buffs, kind));
        Assert.True(Hero.Hp < Hero.MaxHp);
        await Resume();
    }

    [Fact]
    public async Task P303_RecoversOnlyValidPendingSelection()
    {
        Hero.Hp = 1;
        var save = await SaveJson();
        save["dungeon"]!["hero"]!["pendingResurrection"] = true;
        Assert.False(RunSaveCodec.DeserializeAndValidate(save.ToJsonString()).Success);
        await Act(HeroIntent.LightThrow(Give(ArcaneBomb).ItemId, Nearby()));
        await Act(HeroIntent.Wait());
        Assert.True(Dungeon.IsGameOver);
        Assert.False(Hero.PendingResurrection);
    }

    [Fact]
    public async Task P303_ResurrectionAfterBleedingKeepsNestedItemAndRecoversGear()
    {
        int death = Hero.Cell, n = Nearby();
        Give(Ankh);
        var stone = Give(StoneOfBlink);
        Assert.NotEqual(0, stone.ContainerId);
        int armor = Hero.EquippedArmor!.ItemId;
        Hero.Hp = 1;
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Bleeding, 15);
        await Act(HeroIntent.Wait());
        Assert.True(Hero.PendingResurrection);
        await Act(HeroIntent.Resurrect(stone.ItemId));
        Assert.Equal(0, stone.ContainerId);
        Assert.True(BuffRules.HasBuff(Hero.Buffs, BuffKind.Invisibility));
        Assert.Null(Hero.EquippedArmor);
        await Resume();
        Hero.Cell = n;
        await Act(HeroIntent.Step(-1, 0));
        Assert.Equal(death, Hero.Cell);
        Assert.NotNull(Bag.FindInBackpack(armor)?.Seal);
        Assert.NotEqual(0, Bag.FindInBackpack(stone.ItemId)!.ContainerId);
        await Resume();
    }

    [Fact]
    public async Task P303_FullSkinUsesSingleRoundedDropAndLeavesSurplus()
    {
        Hero.MaxHp = 50;
        Hero.Hp = 20;
        Hero.DewCharges = 20;
        int n = Nearby();
        Ground(Dewdrop, n);
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal(23, Hero.Hp);
        Assert.Equal(20, Hero.DewCharges);
        Hero.Hp = 50;
        Ground(Dewdrop, Nearby());
        await Act(HeroIntent.Step(1, 0));
        Assert.Contains(Floor.Items, i => i.Cell == Hero.Cell && i.DefinitionId == Dewdrop);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FallingHoneypotSpawnsOneGuardAcrossReloadAndRevisit(bool visited)
    {
        if (visited)
        {
            Hero.Cell = Floor.ExitCell;
            await Act(HeroIntent.Descend());
            Assert.Equal(2, Floor.Depth);
            await Act(HeroIntent.Ascend());
        }

        int gap = Nearby();
        Floor.SetTerrain(gap, TerrainType.Chasm);
        int pot = Give(Honeypot).ItemId;
        await Act(HeroIntent.Throw(pot, gap));
        Assert.Equal(pot, Assert.Single(Floor.FallingItems).ItemId);
        await Resume();
        Hero.Cell = Floor.ExitCell;
        await Act(HeroIntent.Descend());
        var guard = Guard();
        await Resume();
        Assert.Equal(guard, Guard());
        Hero.Cell = Floor.EntranceCell;
        await Act(HeroIntent.Ascend());
        Assert.Equal(1, Floor.Depth);
        Assert.Empty(Floor.FallingItems);
        await Act(HeroIntent.Descend());
        Assert.Equal(guard, Guard());

        (int, int) Guard()
        {
            Assert.Equal(2, Floor.Depth);
            var remains = Assert.Single(Floor.Items, i => i.ItemId == pot);
            Assert.Equal(ShatteredPot, remains.DefinitionId);
            var bee = Assert.Single(Floor.Mobs.Values, m => m.Kind == MobKind.Bee && m.PotCell == remains.Cell);
            Assert.True(bee.IsAlive);
            return (bee.ActorId.Value, remains.Cell);
        }
    }

    [Fact]
    public async Task P303_PotPickupThrowAndBrokenAnchorValidation()
    {
        int n = Nearby();
        var mob = Target();
        BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Paralysis, 8);
        int pot = Give(Honeypot).ItemId;
        await Act(HeroIntent.Throw(pot, n));
        Assert.Equal(n, Assert.Single(Floor.Mobs.Values, m => m.Kind == MobKind.Bee).PotCell);
        mob.Cell = n + 2;
        Floor.SetTerrain(mob.Cell, TerrainType.Empty);
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal(-1, Assert.Single(Floor.Mobs.Values, m => m.Kind == MobKind.Bee).PotCell);
        await Act(HeroIntent.Throw(pot, n - 1));
        var save = await SaveJson();
        Assert.Equal(n - 1, Assert.Single(Floor.Mobs.Values, m => m.Kind == MobKind.Bee).PotCell);
        var dto = save["dungeon"]!["floors"]![0]!["mobs"]!.AsArray().Single(i => (string?)i!["kindId"] == "bee")!;
        dto["potCell"] = -2;
        Assert.False(RunSaveCodec.DeserializeAndValidate(save.ToJsonString()).Success);
    }

    [Fact]
    public async Task P303_StoneChainsBombAndBottleOnce()
    {
        int n = Nearby(), far = Nearby(2);
        Ground(Bomb, n);
        Ground(SmokeBombItem, far);
        Ground(PotionToxicGas, far);
        await Act(HeroIntent.Throw(Give(StoneOfBlast).ItemId, n));
        Assert.NotEmpty(Floor.SmokeScreen);
        Assert.NotEmpty(Floor.ToxicGas);
        Assert.DoesNotContain(Floor.Items, i => i.DefinitionId is Bomb or SmokeBombItem or PotionToxicGas);
        await Resume();
    }

    [Fact]
    public async Task P303_FireDetonatesAndPitNeverLights()
    {
        int n = Nearby();
        Ground(SmokeBombItem, n);
        Floor.LiquidFire[n] = 2;
        await Act(HeroIntent.Wait());
        Assert.NotEmpty(Floor.SmokeScreen);
        Floor.SetTerrain(n, TerrainType.Chasm);
        await Act(HeroIntent.LightThrow(Give(Firebomb).ItemId, n));
        Assert.False(Assert.Single(Floor.FallingItems, i => i.DefinitionId == Firebomb).IsLit);
        await Resume();
    }

    [Theory]
    [InlineData(PlantKind.Dewcatcher)]
    [InlineData(PlantKind.Seedpod)]
    public async Task P303_RegrowthHarvest(PlantKind kind)
    {
        int n = Nearby();
        Floor.Plants[n] = new() { Cell = n, Kind = kind };
        await Resume();
        await Act(HeroIntent.Step(1, 0));
        Assert.DoesNotContain(n, Floor.Plants.Keys);
        Assert.Contains(Floor.Items, i => Floor.Size.ChebyshevDistance(i.Cell, n) == 1 &&
            (kind == PlantKind.Dewcatcher ? i.DefinitionId == Dewdrop : ItemCatalog.Get(i.DefinitionId).Category == ItemCategory.Seed));
    }

    [Fact]
    public async Task P303_TorchAndStylus()
    {
        await Act(HeroIntent.UseItem(Give(Torch).ItemId));
        Assert.Equal(249, BuffRules.GetBuff(Hero.Buffs, BuffKind.Light)!.Remaining);
        var pen = Give(Stylus);
        var armor = Hero.EquippedArmor!;
        armor.CursedKnown = false;
        await Act(HeroIntent.UseItem(pen.ItemId, armor.ItemId));
        Assert.Equal(1, Time);
        armor.CursedKnown = true;
        await Act(HeroIntent.UseItem(pen.ItemId, armor.ItemId));
        Assert.Equal(3, Time);
        await Resume();
        Assert.NotNull(Hero.EquippedArmor!.Glyph);
        Assert.Equal(247, BuffRules.GetBuff(Hero.Buffs, BuffKind.Light)!.Remaining);
    }

    [Theory]
    [InlineData(100, 0)]
    [InlineData(97, 3)]
    public async Task WaterskinOnlyReportsActualHealing(int hp, int expectedHeal)
    {
        Hero.Hp = hp;
        Hero.DewCharges = 5;
        var updates = new List<DungeonStateUpdatedEvent>();
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(updates.Add);
        await Act(HeroIntent.Use(QuickItemKind.Waterskin));

        var snapshot = Assert.Single(updates).Snapshot;
        Assert.Equal(1, Time);
        Assert.Equal(4, snapshot.Hero.DewCharges);
        Assert.Equal(100, snapshot.Hero.Hp);
        var heals = snapshot.Feedback.Where(f => f.Kind == DungeonFeedbackKind.HeroHealed);
        if (expectedHeal == 0)
        {
            Assert.Empty(heals);
            Assert.DoesNotContain(snapshot.RecentLogs, line => line.Contains("恢复了 _0_"));
        }
        else Assert.Equal(expectedHeal, Assert.Single(heals).Amount);
    }

    [Fact]
    public async Task ThrowingEmptyWaterskinOntoFloorAddsNoGenericLog()
    {
        int next = Nearby();
        Hero.DewCharges = 0;
        await Act(HeroIntent.Throw(HeroIntent.WaterskinQuickSlotItemId, next));
        Assert.Contains(Floor.Items, i => i.DefinitionId == Waterskin && i.Cell == next);
        Assert.DoesNotContain(Dungeon.BuildViewSnapshot().RecentLogs, line => line.Contains("掷向了远处"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WaterskinReturnsWithItsDewAfterDropOrThrowAndReload(bool toWell)
    {
        const int water = HeroIntent.WaterskinQuickSlotItemId;
        int next = Nearby();
        Hero.DewCharges = 7;
        Bag.QuickSlots.BindWaterskin(2);
        if (toWell)
        {
            Floor.SetTerrain(next, TerrainType.Well);
            Floor.Wells[next] = WellKind.Health;
            await Act(HeroIntent.Throw(water, next));
            Assert.Equal(TerrainType.EmptyWell, Floor.Terrain[next]);
        }
        else await Act(HeroIntent.Drop(water));

        await Resume();
        Assert.True(Dungeon.BuildViewSnapshot().Hero.WaterskinLost);
        Assert.Equal(QuickSlotBindingKind.Empty, Bag.QuickSlots.GetSlot(2).Kind);
        Hero.Hp = 60;
        await Act(HeroIntent.Use(QuickItemKind.Waterskin));
        await Act(HeroIntent.Drop(water));
        var skin = Assert.Single(Floor.Items, i => i.DefinitionId == Waterskin);
        Assert.Equal(toWell ? next : Hero.Cell, skin.Cell);
        Assert.Equal(toWell ? Hero.MaxDewCharges : 7, Hero.DewCharges);
        if (!toWell) await Act(HeroIntent.Step(1, 0));
        await Act(HeroIntent.Step(toWell ? 1 : -1, 0));
        await Resume();
        Assert.False(Dungeon.BuildViewSnapshot().Hero.WaterskinLost);
        Assert.DoesNotContain(Floor.Items, i => i.DefinitionId == Waterskin);
        Assert.Equal(toWell ? Hero.MaxDewCharges : 7, Hero.DewCharges);
    }

    [Fact]
    public async Task P303_WaterskinCollectHealAndBless()
    {
        Assert.Equal(0, Hero.DewCharges);
        Ground(Dewdrop, Nearby());
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal(1, Hero.DewCharges);
        Hero.Hp = 82;
        Hero.DewCharges = 9;
        await Act(HeroIntent.Use(QuickItemKind.Waterskin));
        Assert.Equal(5, Hero.DewCharges);
        Assert.Equal(100, Hero.Hp);
        var ankh = Give(Ankh);
        await Act(HeroIntent.UseItem(ankh.ItemId));
        Assert.Equal(2, Time);
        Hero.DewCharges = 20;
        await Act(HeroIntent.UseItem(ankh.ItemId));
        Assert.Equal(3, Time);
        await Resume();
        Assert.Equal(0, Hero.DewCharges);
        Assert.Equal(BlessedAnkh, Bag.FindInBackpack(ankh.ItemId)!.DefinitionId);
    }

    [Theory]
    [InlineData(WellKind.Health)]
    [InlineData(WellKind.Awareness)]
    public async Task WellBouncesIdentifiedStoneWithoutSpendingWater(WellKind kind)
    {
        var stone = Bag.FindFirstInBackpackByDefinition(ThrowingStone) ?? Give(ThrowingStone);
        int well = Nearby();
        Floor.SetTerrain(well, TerrainType.Well);
        Floor.Wells[well] = kind;
        var events = new List<DungeonFeedbackEvent>();
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e => events.AddRange(e.Snapshot.Feedback));
        await Act(HeroIntent.Throw(stone.ItemId, well));
        var flight = Assert.Single(events, e => e.Kind == DungeonFeedbackKind.ProjectileThrown);
        Assert.Equal(well, flight.TargetCell);
        int landing = Assert.IsType<int>(flight.ReboundCell);
        Assert.True(Floor.Size.AreAdjacent(well, landing));
        Assert.Contains(Floor.Items, i => i.Cell == landing && i.DefinitionId == ThrowingStone);
        Assert.Equal(kind, Floor.Wells[well]);
        Assert.DoesNotContain(events, e => e.TriggeredWell.HasValue);
    }

    [Fact]
    public async Task P303_WellBlessesAndBlessedResurrectionTakesPriority()
    {
        var plain = Give(Ankh, 1);
        var ankh = Give(Ankh, 1);
        int n = Nearby();
        Floor.SetTerrain(n, TerrainType.Well);
        Floor.Wells[n] = WellKind.Health;
        await Act(HeroIntent.Throw(ankh.ItemId, n));
        Assert.Equal(TerrainType.EmptyWell, Floor.Terrain[n]);
        await Act(HeroIntent.Step(1, 0));
        Hero.Hp = 1;
        await Act(HeroIntent.LightThrow(Give(ArcaneBomb).ItemId, n - 1));
        await Act(HeroIntent.Wait());
        Assert.False(Dungeon.IsGameOver);
        Assert.False(Hero.PendingResurrection);
        Assert.Equal(25, Hero.Hp);
        Assert.True(BuffRules.HasBuff(Hero.Buffs, BuffKind.Invulnerability));
        await Resume();
        Assert.NotNull(Bag.FindInBackpack(plain.ItemId));
        Assert.Equal(0, Bag.CountByDefinition(BlessedAnkh));
        await Act(HeroIntent.Throw(Give(StoneOfBlast).ItemId, n - 1));
        Assert.Equal(25, Hero.Hp);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task P509_ResurrectionRemembersWaterskinUntilCorrectBag(bool keep)
    {
        int n = Nearby(), death = Hero.Cell;
        int armor = Hero.EquippedArmor!.ItemId;
        Give(Ankh);
        Hero.DewCharges = 7;
        Hero.Hp = 1;
        await Act(HeroIntent.LightThrow(Give(ArcaneBomb).ItemId, n));
        await Act(HeroIntent.Wait());
        Assert.True(Hero.PendingResurrection);
        Assert.Equal(0, Dungeon.BuildViewSnapshot().Hero.Vitals.Hp);
        const int water = HeroIntent.WaterskinQuickSlotItemId;
        await Act(HeroIntent.Resurrect(water, water));
        Assert.True(Hero.PendingResurrection);
        await Act(HeroIntent.Resurrect(armor, keep ? water : 0));
        Assert.False(Hero.PendingResurrection);
        await Resume();
        Assert.Equal(!keep, Dungeon.BuildViewSnapshot().Hero.WaterskinLost);
        if (!keep)
        {
            Hero.Hp = 10;
            await Act(HeroIntent.Use(QuickItemKind.Waterskin));
            await Act(HeroIntent.BindQuickSlot(5, water));
            Assert.Equal(2, Time);
            Assert.Equal(7, Hero.DewCharges);
            var doc = await SaveJson();
            var heaps = doc["dungeon"]!["floors"]![0]!["heaps"]!.AsArray();
            var pack = Assert.Single(heaps, h => h!["cell"]!.GetValue<int>() == death)!;
            Assert.True(pack["holdsWaterskin"]!.GetValue<bool>());
            pack["kindId"] = "chest";
            Assert.False(RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).Success);
        }
        Hero.Cell = n;
        await Act(HeroIntent.Step(-1, 0));
        Assert.False(Floor.Heaps.ContainsKey(death));
        await Resume();
        Assert.False(Dungeon.BuildViewSnapshot().Hero.WaterskinLost);
        Assert.Equal(7, Hero.DewCharges);
    }

    [Fact]
    public async Task P303_ResurrectionSelectionAndBagRecovery()
    {
        int n = Nearby(), death = Hero.Cell;
        int weapon = Hero.EquippedWeapon!.ItemId, armor = Hero.EquippedArmor!.ItemId;
        int ankh = Give(Ankh).ItemId;
        int lost = Give(Torch).ItemId;
        Hero.Hp = 1;
        await Act(HeroIntent.LightThrow(Give(ArcaneBomb).ItemId, n));
        await Act(HeroIntent.Wait());
        Assert.True(Hero.PendingResurrection);
        await Resume();
        await Act(HeroIntent.Wait());
        await Act(HeroIntent.Resurrect(ankh, armor));
        await Act(HeroIntent.Resurrect(armor, armor));
        Assert.Equal(2, Time);
        Assert.True(Hero.PendingResurrection);
        await Act(HeroIntent.Resurrect(weapon, armor));
        Assert.Equal(Hero.MaxHp, Hero.Hp);
        Assert.False(Hero.PendingResurrection);
        Assert.NotEqual(death, Hero.Cell);
        Assert.NotNull(Hero.EquippedWeapon);
        Assert.Empty(Bag.Backpack);
        Assert.Contains(Floor.Heaps[death].Items, i => i.ItemId == lost);
        await Resume();
        Hero.Cell = n;
        await Act(HeroIntent.Step(-1, 0));
        Assert.NotNull(Bag.FindInBackpack(lost));
        Assert.False(Floor.Heaps.ContainsKey(death));
        await Resume();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task P510_TricksterRetreatsFromAnAdjacentBeeAndShootsOnlyAtRange(int distance)
    {
        int pot = Hero.Cell + 3;
        for (int i = 1; i <= 6; i++) Floor.SetTerrain(Hero.Cell + i, TerrainType.Empty);
        var target = Target();
        target.Cell = pot + 1;
        target.DefenseSkill = 0;
        await Act(HeroIntent.Throw(Give(Honeypot).ItemId, pot));
        var bee = Assert.Single(Floor.Mobs.Values, m => m.Kind == MobKind.Bee);
        Assert.Equal(pot, target.TargetCell);
        // 使用已在队列中的反击者，放在守罐蜂贴身和隔一格的位置。
        var rival = Floor.Mobs[target.ActorId] = new MobState
        {
            ActorId = target.ActorId, NameZh = "豺狼诡术师", Kind = MobKind.GnollTrickster,
            Cell = pot + distance, AiState = MobAiState.Hunting, TargetCell = pot,
            AttackSkill = 10000, DamageMin = 1, DamageMax = 1, Hp = 20, MaxHp = 20
        };
        bee.TargetCell = rival.Cell;
        bee.DefenseSkill = 0;
        int hp = bee.Hp, heroHp = Hero.Hp;
        var hits = new List<DungeonFeedbackEvent>();
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e => hits.AddRange(e.Snapshot.Feedback));
        await Act(HeroIntent.Wait());
        Assert.Equal(heroHp, Hero.Hp);
        Assert.DoesNotContain(Hero.Buffs, b => b.Kind is BuffKind.Poison or BuffKind.Burning);
        if (distance == 1)
        {
            Assert.Equal(0, rival.TricksterCombo);
            Assert.True(Floor.Size.ChebyshevDistance(pot, rival.Cell) > 1);
            Assert.Equal(hp, bee.Hp);
            Assert.DoesNotContain(hits, e => e.SourceCell == pot + 1 && e.TargetCell == pot);
        }
        else
        {
            // 头两次命中未必触发，中毒或燃烧最迟从第三次连击开始。
            for (int count = 1; count <= 3; count++)
            {
                if (count != 1)
                {
                    bee.Cell = pot;
                    rival.TargetCell = pot;
                    bee.TargetCell = rival.Cell;
                    await Act(HeroIntent.Wait());
                }
                Assert.Equal(count, rival.TricksterCombo);
            }
            Assert.DoesNotContain(Hero.Buffs, b => b.Kind is BuffKind.Poison or BuffKind.Burning);
            Assert.Contains(bee.Buffs, b => b.Kind is BuffKind.Poison or BuffKind.Burning);
            Assert.Contains(hits, e => e.Kind == DungeonFeedbackKind.MobAttackHit && e.SourceCell == pot + 2 && e.TargetCell == pot);
        }
    }

    [Fact]
    public async Task P510_ThrownPotBeeAttacksAtOnceAndDrawsRetaliationAfterResume()
    {
        int start = Hero.Cell, pot = start + 3;
        for (int i = 1; i <= 4; i++) Floor.SetTerrain(start + i, TerrainType.Empty);
        var rival = Target();
        rival.Cell = pot + 1;
        rival.DefenseSkill = 0;
        rival.AttackSkill = 10000;
        rival.DamageMin = rival.DamageMax = 1;
        int initialHp = Hero.Hp;
        var hits = new List<DungeonFeedbackEvent>();
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e => hits.AddRange(e.Snapshot.Feedback));
        await Act(HeroIntent.Throw(Give(Honeypot).ItemId, pot));
        Assert.Equal(1, Time);
        var bee = Assert.Single(Floor.Mobs.Values, m => m.Kind == MobKind.Bee);
        Assert.Equal((pot, rival.Cell, MobAiState.Hunting), (bee.Cell, bee.TargetCell, bee.AiState));
        Assert.Equal((pot + 1, pot, MobAiState.Hunting), (rival.Cell, rival.TargetCell, rival.AiState));
        Assert.InRange(rival.Hp, 97, 99);
        Assert.Single(hits, e => e.Kind == DungeonFeedbackKind.MobAttackHit && e.SourceCell == pot && e.TargetCell == pot + 1);
        int beeHp = bee.Hp;
        await Resume();
        await Act(HeroIntent.Wait());
        Assert.Equal(2, Time);
        Assert.Equal(initialHp, Hero.Hp);
        Assert.Equal(pot + 1, Floor.Mobs[rival.ActorId].Cell);
        Assert.Equal(beeHp - 1, Floor.Mobs[bee.ActorId].Hp);
        Assert.Single(Floor.Items, i => i.DefinitionId == ShatteredPot && i.Cell == pot);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task P303_BeeFollowsPot(bool carried)
    {
        int n = Nearby();
        var pot = Give(Honeypot);
        await Act(carried ? HeroIntent.UseItem(pot.ItemId) : HeroIntent.Throw(pot.ItemId, n));
        Assert.Equal(carried ? 0 : 1, Time);
        var bee = Assert.Single(Floor.Mobs.Values, m => m.Kind == MobKind.Bee);
        Assert.Equal(carried ? -1 : n, bee.PotCell);
        await Resume();
        if (carried)
        {
            await Act(HeroIntent.Drop(Bag.FindFirstInBackpackByDefinition(ShatteredPot)!.ItemId));
            Assert.Equal(Hero.Cell, Floor.Mobs[bee.ActorId].PotCell);
        }
        else
        {
            await Act(HeroIntent.Throw(Give(StoneOfBlast).ItemId, n));
            Assert.Null(Floor.Mobs[bee.ActorId].PotCell);
        }
        await Resume();
    }
}
