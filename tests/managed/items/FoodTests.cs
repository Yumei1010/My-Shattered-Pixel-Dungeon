using System.Text.Json.Nodes;
using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.model.random;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class FoodTests : EquipmentCommandFixture
{
    private float Left(BuffKind kind) => BuffRules.GetBuff(Hero.Buffs, kind)?.Remaining ?? 0;
    private Task Eat(string id) => Act(HeroIntent.UseItem(Give(id).ItemId));

#if DEBUG
    [Fact]
    public void P303_FoodMatchesFrozenCatalog()
    {
        var entries = EquipmentCatalogTests.Entries("playable_entries", package: "P3-03");
        Assert.Equal(127, entries.Length);
        var food = entries.Where(e => e.GetProperty("category").GetString() == "food").ToArray();
        Assert.Equal(35, food.Length);
        Assert.Equal(food.Select(e => e.GetProperty("id").GetString()).Order(),
            ItemCatalog.All.Where(d => d.Category == ItemCategory.Food).Select(d => d.Id).Order());
        foreach (var entry in food)
        {
            var id = entry.GetProperty("id").GetString()!;
            var def = ItemCatalog.Get(id);
            Assert.True(def.Stackable && !def.Upgradable && def.DefaultIdentified, id);
            Assert.Equal(id != Blandfruit, def.QuickSlottable);
            // 清单记录构造时的能量。未烹饪时拒吃，春节鱼在 satisfy 时拆分。
            int energy = id switch
            {
                Blandfruit => 0,
                LunarFish => 300,
                _ => entry.GetProperty("lifecycle").GetProperty("food_energy").GetInt32()
            };
            Assert.Equal(energy, FoodRules.Energy(id));
        }
    }
#endif

    public static IEnumerable<object[]> Foods => ItemCatalog.All
        .Where(d => d.Category == ItemCategory.Food).Select(d => new object[] { d.Id });

    [Theory]
    [MemberData(nameof(Foods))]
    public async Task P303_ConsumeOrRejectAndResume(string id)
    {
        Hero.Hunger.Level = 450;
        if (id == Ration) Give(id);
        else Give(id, 2);
        var item = Bag.FindFirstInBackpackByDefinition(id)!;
        var snap = Dungeon.BuildViewSnapshot().Hero.Backpack.Single(i => i.ItemId == item.ItemId);
        Assert.True(snap.Identified && snap.TypeIdentified);
        Assert.Equal(id is Firefruit or Icefruit or Sorrowfruit or Earthfruit, snap.DefaultThrowAction);
        Assert.Equal(snap.DefaultThrowAction || id is Stormfruit or Dreamfruit, snap.Throwable);
        var known = Bag.Identification.KnownTypes.Order().ToArray();
        float start = Time;
        await Act(HeroIntent.Throw(item.ItemId, -1));
        Assert.Equal(start, Time);
        Assert.Equal(2, item.Quantity);
        await Act(HeroIntent.UseItem(item.ItemId));
        var elapsed = Time - start;
        var expected = id switch
        {
            Blandfruit => 0,
            SupplyRation or Berry => 1,
            MysteryMeat when Left(BuffKind.Slow) > 0 => 6,
            _ => 3
        };
        Assert.Equal(expected, elapsed);
        if (SeedRules.PotionInFruit(id) is { } potion)
            Assert.DoesNotContain(Dungeon.CaptureLogs(), line => line.Contains(ItemCatalog.Get(potion).NameZh));
        if (id == Earthfruit) Assert.True(Left(BuffKind.Paralysis) > 0);
        Assert.Equal(id == Blandfruit ? 2 : 1, item.Quantity);
        Assert.Equal(id == MeatPie ? 0 : Math.Max(0, 450 - FoodRules.Energy(id)) + elapsed, Hero.Hunger.Level);
        Assert.Equal(known, Bag.Identification.KnownTypes.Order());
        var remaining = Hero.Buffs.Select(b => (b.Kind, b.Remaining)).ToArray();
        await Resume();
        Assert.Equal(item.Quantity, Bag.FindInBackpack(item.ItemId)!.Quantity);
        Assert.Equal(remaining, Hero.Buffs.Select(b => (b.Kind, b.Remaining)));
        Assert.Equal(known, Bag.Identification.KnownTypes.Order());
    }

    [Theory]
    [InlineData(SeedRotberry, Rotfruit, PotionStrength, false)]
    [InlineData(SeedSungrass, Sunfruit, PotionHealing, false)]
    [InlineData(SeedFadeleaf, Fadefruit, PotionMindVision, false)]
    [InlineData(SeedIcecap, Icefruit, PotionFrost, true)]
    [InlineData(SeedFirebloom, Firefruit, PotionLiquidFlame, true)]
    [InlineData(SeedSorrowmoss, Sorrowfruit, PotionToxicGas, true)]
    [InlineData(SeedSwiftthistle, Swiftfruit, PotionHaste, false)]
    [InlineData(SeedBlindweed, Blindfruit, PotionInvisibility, false)]
    [InlineData(SeedStormvine, Stormfruit, PotionLevitation, true)]
    [InlineData(SeedEarthroot, Earthfruit, PotionParalyticGas, true)]
    [InlineData(SeedMageroyal, Dreamfruit, PotionPurity, true)]
    [InlineData(SeedStarflower, Starfruit, PotionExperience, false)]
    public async Task P303_ThrowFruitWithoutLearningPotion(string seed, string fruit, string potion, bool shatters)
    {
        Assert.Equal(fruit, SeedRules.CookedFruit(seed));
        Assert.Equal(potion, SeedRules.PotionInFruit(fruit));
        var cell = Hero.Cell + 1;
        Floor.SetTerrain(cell, TerrainType.Grass);
        var prior = Floor.Items.Where(i => i.Cell == cell).Select(i => i.ItemId).ToHashSet();
        var item = Give(fruit, 2);
        var known = Bag.IsTypeIdentified(potion);
        var start = Time;
        await Act(HeroIntent.Throw(item.ItemId, cell));
        Assert.True(Time > start);
        Assert.Equal(1, item.Quantity);
        var result = Assert.Single(Floor.Items, i => i.Cell == cell && !prior.Contains(i.ItemId));
        Assert.Equal(shatters ? BlandfruitChunks : fruit, result.DefinitionId);
        Assert.NotEqual(item.ItemId, result.ItemId);
        Assert.Equal(known, Bag.IsTypeIdentified(potion));
        Assert.DoesNotContain(Dungeon.CaptureLogs(), line => line.Contains(ItemCatalog.Get(potion).NameZh));
        if (fruit == Firefruit)
        {
            Assert.Equal(TerrainType.Grass, Floor.Terrain[cell]);
            Assert.Equal(1, Floor.LiquidFire[cell]);
            await Act(HeroIntent.Wait());
            Assert.Equal(TerrainType.Embers, Floor.Terrain[cell]);
        }
        await Resume();
        Assert.Equal(known, Bag.IsTypeIdentified(potion));
        Assert.All(prior, id => Assert.Contains(Floor.Items, i => i.Cell == cell && i.ItemId == id));
        Assert.Equal(result.ItemId, Assert.Single(Floor.Items, i => i.Cell == cell && !prior.Contains(i.ItemId)).ItemId);
    }

    [Fact]
    public async Task P303_BerryPersistsUntilSecondSnackAndOldSaveDefaultsToNone()
    {
        await Eat(Berry);
        Assert.True(Hero.Hunger.BerrySeedPending);
        await Resume();
        Assert.True(Hero.Hunger.BerrySeedPending);
        var doc = await SaveDocument();
        doc["dungeon"]!["hero"]!.AsObject().Remove("berrySeedPending");
        Assert.True(RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).Success);
        await Eat(Berry);
        Assert.False(Hero.Hunger.BerrySeedPending);
        var drop = Assert.Single(Floor.Items, i => i.Cell == Hero.Cell);
        Assert.Contains(drop.DefinitionId, ItemCatalog.AllSeedIds);
        Assert.NotEqual(SeedRotberry, drop.DefinitionId);
        await Resume();
        await Eat(Berry);
        Assert.True(Hero.Hunger.BerrySeedPending);
        Assert.Equal(1, Assert.Single(Floor.Items, i => i.Cell == Hero.Cell).Quantity);
    }

    [Theory]
    [InlineData(SupplyRation, true, 0, 1, .25f + 1f / 43)]
    [InlineData(SupplyRation, true, 2, 3, 0f)]
    [InlineData(SupplyRation, true, 3, 3, 0f)]
    [InlineData(SupplyRation, false, 1, 2, .25f)]
    [InlineData(SupplyRation, false, 2, 3, 0f)]
    [InlineData(Berry, true, 0, 0, .25f + 1f / 42)]
    public async Task P303_SupplyRationChargesOwnedCloakOnce(string food, bool equipped, int initial,
        int expected, float partial)
    {
        await StartHero("rogue");
        var cloak = Bag.Artifact(CloakOfShadows)!;
        if (!equipped) await Act(HeroIntent.UnequipArtifact(cloak.ItemId));
        Assert.Equal(equipped, Bag.Artifact(CloakOfShadows) != null);
        cloak.CurCharges = initial;
        cloak.PartialCharge = initial == cloak.MaxCharges ? 0 : .25f;
        var snack = Give(food);
        float start = Time;
        await Act(HeroIntent.UseItem(snack.ItemId));
        Assert.Equal(start + 1, Time);
        Assert.Null(Bag.FindInBackpack(snack.ItemId));
        Assert.Equal(expected, cloak.CurCharges);
        Assert.Equal(partial, cloak.PartialCharge, 6);

        await Resume();
        cloak = Bag.FindOwnedAnywhere(cloak.ItemId)!;
        Assert.Equal(expected, cloak.CurCharges);
        Assert.Equal(partial, cloak.PartialCharge, 6);
        await Act(HeroIntent.UseItem(snack.ItemId));
        Assert.Equal(start + 1, Time);
        Assert.Equal(expected, cloak.CurCharges);
        Assert.Equal(partial, cloak.PartialCharge, 6);
    }

    [Theory]
    [InlineData(Berry)]
    [InlineData(SupplyRation)]
    public async Task P303_IronStomachSnacksSpendZeroAndGrantNoFreeProtection(string id)
    {
        Hero.Hp = 10;
        Hero.Hunger.Level = 400;
        Hero.Warrior = Hero.Warrior with { Ranks = Hero.Warrior.Ranks.Add(WarriorTalent.IronStomach, 1)
            .Add(WarriorTalent.HeartyMeal, 2) };
        float start = Time;
        var snack = Give(id);
        await Act(HeroIntent.UseItem(snack.ItemId));
        Assert.Equal(start, Time);
        Assert.Equal(400 - FoodRules.Energy(id), Hero.Hunger.Level);
        Assert.Equal(0, Hero.Warrior.Protection);
        Assert.Equal(id == Berry ? 16 : 21, Hero.Hp);
        Assert.Null(Bag.FindInBackpack(snack.ItemId));
        await Act(HeroIntent.UseItem(snack.ItemId));
        Assert.Equal(start, Time);
        Assert.Equal(id == Berry ? 16 : 21, Hero.Hp);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task P303_FishCreatesOneLeftoverAfterDetachment(bool full)
    {
        var fish = Give(LunarFish, 2);
        if (full) while (!Bag.IsBackpackFull) Give(Sword);
        await Act(HeroIntent.UseItem(fish.ItemId));
        await Resume();
        Assert.Equal(1, Bag.CountByDefinition(LunarFish));
        Assert.Equal(full ? 0 : 1, Bag.CountByDefinition(FishLeftover));
        Assert.Equal(full ? 1 : 0, Floor.Items.Count(i => i.Cell == Hero.Cell && i.DefinitionId == FishLeftover));
    }

    [Fact]
    public async Task P303_WellFedSpendsSearchEnergyHealsAndRejectsInvalidSaves()
    {
        Hero.Hp = 40;
        await Eat(MeatPie);
        Assert.Equal(447, Left(BuffKind.WellFed));
        await Act(HeroIntent.Search());
        Assert.Equal(447 - (Time - 3) - 4, Left(BuffKind.WellFed));
        await Resume();
        var doc = await SaveDocument();
        var effects = doc["dungeon"]!["hero"]!["buffs"]!.AsArray();
        var fed = effects.Single(n => (string?)n!["kindId"] == "well_fed")!;
        effects.Add(fed.DeepClone());
        Assert.False(RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).Success);
        effects.RemoveAt(effects.Count - 1);
        foreach (var value in new[] { 0f, 451f, 12.5f })
        {
            fed["remaining"] = value;
            Assert.False(RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).Success);
        }
        while (Left(BuffKind.WellFed) > 432) await Act(HeroIntent.Wait());
        Assert.Equal(42, Hero.Hp); // 自然回血与饱腹各一次
        Assert.Equal(0, Hero.Hunger.Level);
        await Eat(MeatPie);
        Assert.Equal(447, Left(BuffKind.WellFed));
        BuffRules.GetBuff(Hero.Buffs, BuffKind.WellFed)!.Remaining = 1;
        await Act(HeroIntent.Wait());
        Assert.Equal(0, Hero.Hunger.Level);
        await Act(HeroIntent.Wait());
        Assert.Equal(1, Hero.Hunger.Level);
    }

    [Fact]
    public async Task P303_MeatAndFruitUseSharedEffectsOnlyOnce()
    {
        Hero.Hp = 10;
        foreach (var kind in new[] { BuffKind.Slow, BuffKind.Poison, BuffKind.Cripple, BuffKind.Blindness })
            BuffRules.ApplyDurationBuff(Hero.Buffs, kind, 10);
        await Eat(PhantomMeat);
        Assert.Equal(35, Hero.Hp);
        Assert.Equal(22, Left(BuffKind.Barkskin));
        Assert.Equal(17, Left(BuffKind.Invisibility));
        Assert.Equal(2, Hero.Buffs.Count);
        await Resume();
        var start = Time;
        int old = Hero.Strength;
        await Eat(Rotfruit);
        Assert.Equal(old + 1, Hero.Strength);
        Assert.Equal(start + 3, Time);
        Assert.False(Bag.IsTypeIdentified(PotionStrength));
        Assert.Equal(19, Left(BuffKind.Barkskin));
    }

    [Fact]
    public async Task P303_HolidayEffectsAndNonWarriorBarrierResume()
    {
        await StartHero("mage");
        Hero.Hp = 20;
        await Eat(PumpkinPie);
        Assert.Equal(25, Hero.Hp);
        await Eat(ShatteredCake);
        await Eat(VanillaCake);
        Assert.Equal(4, Hero.Exp);
        var wand = Give(WandFrost);
        wand.CurCharges = 0;
        await Eat(CandyCane);
        Assert.InRange(wand.PartialCharge, 0.5f, 0.65f);
        await Eat(SparklingPotion);
        Assert.Equal(9, Hero.Warrior.Barrier);
        await Resume();
        Assert.Equal(9, Hero.Warrior.Barrier);
    }

    private void SelectMeatRoll(int roll)
    {
        var model = _arch.Context.GetModel<RandomModel>()!;
        for (int i = 0; i < 100; i++)
        {
            var state = model.CaptureForSave(Run);
            if (model.NextInt(Run, 5) != roll) continue;
            model.RestoreForRun(Run, state);
            return;
        }
        throw new InvalidOperationException("Cannot find a matching food roll.");
    }

    [Theory]
    [InlineData(0, BuffKind.Burning, 5)]
    [InlineData(1, BuffKind.Roots, 7)]
    [InlineData(2, BuffKind.Poison, 4)]
    [InlineData(3, BuffKind.Slow, 4)]
    [InlineData(4, null, 0)]
    public async Task P303_RawMeatPenaltiesSpendTimeAndPersist(int roll, BuffKind? kind, int left)
    {
        Hero.Level = 6;
        SelectMeatRoll(roll);
        await Eat(MysteryMeat);
        if (kind == null)
        {
            Assert.Empty(Hero.Buffs);
            return;
        }
        Assert.Equal(left, Left(kind.Value));
        await Resume();
        Assert.Equal(left, Left(kind.Value));
        float start = Time;
        if (kind == BuffKind.Roots)
        {
            int from = Hero.Cell;
            Floor.SetTerrain(from + 1, TerrainType.Empty);
            await Act(HeroIntent.Step(1, 0));
            Assert.Equal(from, Hero.Cell);
            Assert.Equal(start, Time);
        }
        await Act(HeroIntent.Wait());
        Assert.Equal(start + (kind == BuffKind.Slow ? 2 : 1), Time);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public async Task P303_FrozenMeatHasFourBenefitsAndOneNeutralRoll(int roll)
    {
        Hero.Hp = 20;
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Blindness, 10);
        SelectMeatRoll(roll);
        await Eat(FrozenCarpaccio);
        Assert.Equal(roll == 0 ? 17 : 0, Left(BuffKind.Invisibility));
        Assert.Equal(roll == 1 ? 22 : 0, Left(BuffKind.Barkskin));
        Assert.Equal(roll == 2 ? 0 : 7, Left(BuffKind.Blindness));
        Assert.Equal(roll == 3 ? 45 : 20, Hero.Hp);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task P303_CharmOnlyAdjacentNonBoss(bool boss)
    {
        var target = Target();
        target.IsBoss = boss;
        await Eat(RainbowPotion);
        Assert.Equal(!boss, BuffRules.IsCharmedBy(target.Buffs, Hero.ActorId.Value));
    }

    private async Task<JsonNode> SaveDocument() =>
        JsonNode.Parse(await File.ReadAllTextAsync(new AtomicFileRunSaveStore(_dir)
            .GetPrimaryPath(SaveFormatConstants.DefaultSlotId)))!;
}
