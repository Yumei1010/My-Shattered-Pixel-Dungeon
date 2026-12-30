using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.events;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.query;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed partial class AlchemyTests
{
#if DEBUG
    [Fact]
    public void Review_CatalogEnergyAndSale()
    {
        var differences = new List<string>();
        for (int package = 1; package <= 8; package++)
        foreach (var entry in EquipmentCatalogTests.Entries("playable_entries", package: $"P3-{package:00}"))
        {
            string id = entry.GetProperty("id").GetString()!;
            if (!ItemCatalog.TryGet(id, out var def) || def.Category == ItemCategory.Key) continue;
            int quantity = def.Category == ItemCategory.MissileWeapon && def.Upgradable ? 3 : 1;
            var item = ItemInstance.Create(1, id, quantity, 0, true, false);
            var lifecycle = entry.GetProperty("lifecycle");
            int price = id == Alchemize || lifecycle.GetProperty("unique").GetBoolean() && !lifecycle.GetProperty("stackable").GetBoolean()
                ? 0 : lifecycle.GetProperty("value").GetInt32();
            var actual = (AlchemyEnergy.Value(item, quantity), AlchemySale.Price(item, quantity));
            var expected = (lifecycle.GetProperty("energy_val").GetInt32(), price);
            if (actual != expected) differences.Add($"{id} expected {expected}, got {actual}");
        }
        Assert.True(differences.Count == 0, string.Join(Environment.NewLine, differences));
    }
#endif

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    public async Task Review_StaffInheritsOnlyPermanentWandLevels(int upgrades, int expected)
    {
        await StartHero("mage");
        var staff = Bag.EquippedWeapon!;
        int wand = Give(WandFrost).ItemId;
        int resin = Give(ArcaneResin, 3).ItemId;
        await Act(HeroIntent.UseItem(resin, wand));
        await Act(HeroIntent.UseItem(resin, wand));
        if (upgrades > 0) await Act(HeroIntent.UseItem(Give(MagicalInfusion).ItemId, wand));
        await Resume();
        Assert.Equal(2, Held(WandFrost).EquipmentLevel);
        Assert.Equal(225, AlchemySale.Price(Held(WandFrost), 1));
        Assert.Equal((upgrades + 1) * 2, Assert.Single(AlchemyRecipes.Find(Bag, wand)).Quantity);
        await Act(HeroIntent.Imbue(staff.ItemId, wand));
        await Resume();
        Assert.Null(Held(WandFrost));
        Assert.Equal((WandFrost, expected, 3 + expected),
            (Bag.EquippedWeapon!.ImbuedWandId, Bag.EquippedWeapon.Level, Bag.EquippedWeapon.MaxCharges));
    }

    [Theory]
    [InlineData(Dagger)]
    [InlineData(ArmorLeather)]
    public async Task Review_OutfittedRoseCannotBeSold(string gear)
    {
        Hero.GhostQuestCompleted = true;
        int rose = Give(DriedRose).ItemId;
        await Act(HeroIntent.Equip(rose));
        int nested = Give(gear).ItemId;
        await Act(HeroIntent.Artifact(rose, ArtifactAction.Outfit, nested));
        await Act(HeroIntent.UnequipArtifact(rose));
        await Resume();
        int? Nested() => (Held(DriedRose)?.GhostWeapon ?? Held(DriedRose)?.GhostArmor)?.ItemId;
        Assert.Equal(nested, Nested());
        int spell = Give(Alchemize).ItemId;
        var before = (Hero.Gold, Time);
        await Act(HeroIntent.AlchemizeItem(spell, rose, sell: true));
        Assert.Equal(before, (Hero.Gold, Time));
        await Resume();
        Assert.Equal(nested, Nested());
        Assert.Equal(spell, Held(Alchemize).ItemId);
    }

    [Fact]
    public async Task Review_StoneSaleHalvesFinalSetPrice()
    {
        var stones = Held(ThrowingStone);
        Assert.Equal(3, stones.Quantity);
        int gold = Hero.Gold;
        long collected = Hero.GoldCollected;
        int spell = Give(Alchemize).ItemId;
        await Act(HeroIntent.AlchemizeItem(spell, stones.ItemId, sell: true));
        Assert.Equal(gold, Hero.Gold);
        await Act(HeroIntent.AlchemizeItem(spell, stones.ItemId, 3, sell: true));
        await Resume();
        Assert.Equal(gold + 8, Hero.Gold);
        Assert.Equal(collected + 8, Hero.GoldCollected);
        Assert.Null(Held(ThrowingStone));
    }

    [Fact]
    public async Task Review_LastRecycleFreesSlotBeforeDelivery()
    {
        int source = Give(Recycle).ItemId;
        int target = Give(PotionStamina, 2).ItemId;
        while (!Bag.IsBackpackFull) Give(Dagger);
        int next = Dungeon.NextItemId;
        await Act(HeroIntent.UseItem(source, target));
        await Resume();
        Assert.Null(Held(Recycle));
        Assert.Equal(1, Held(PotionStamina).Quantity);
        Assert.DoesNotContain(Floor.Items, i => i.ItemId == next);
        Assert.Equal(ItemCategory.Potion, Bag.FindInBackpack(next)!.Definition.Category);
    }

    [Theory]
    [InlineData(PhaseShift)]
    [InlineData(MagicalInfusion)]
    [InlineData(CurseInfusion)]
    [InlineData(Recycle)]
    public async Task Review_OnlySuccessfulCastDispelsStealth(string spell)
    {
        int id = Give(spell).ItemId;
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Invisibility, 20);
        await Act(HeroIntent.UseItem(id));
        Assert.True(BuffRules.HasBuff(Hero.Buffs, BuffKind.Invisibility));
        Assert.Equal(0, Time);
        await Act(spell == PhaseShift ? HeroIntent.CastAt(id, Target().Cell) :
            HeroIntent.UseItem(id, spell == Recycle ? Give(SeedIcecap).ItemId : Hero.EquippedWeapon!.ItemId));
        Assert.Null(Held(spell));
        Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.Invisibility));
    }

    [Fact]
    public async Task LiquidMetalQuickSlotSurvivesPartialRepairAndReloadUntilExhausted()
    {
        int id = Give(LiquidMetal, 7).ItemId;
        int stone = Held(ThrowingStone).ItemId;
        Held(ThrowingStone).Durability = 50;
        await Act(HeroIntent.BindQuickSlot(4, id));
        Assert.Equal(0, Time);
        var hero = Dungeon.BuildViewSnapshot().Hero;
        var metal = Assert.Single(hero.Backpack, i => i.ItemId == id);
        Assert.True(metal.QuickSlottable && metal.RequiresTargetToUse);
        var slot = hero.QuickSlots[4];
        Assert.Equal(id, slot.ItemId);
        Assert.True(slot.Available && slot.RequiresItemTarget && !slot.RequiresAim);

        await Act(HeroIntent.UseItem(id, stone));
        Assert.Equal(0, Time);
        Assert.Equal(0, Dungeon.TurnCount);
        Assert.Equal(100, Held(ThrowingStone).Durability);
        await Resume();
        Assert.Equal(0, Time);
        Assert.Equal(0, Dungeon.TurnCount);
        Assert.Equal(2, Held(LiquidMetal).Quantity);
        slot = Dungeon.BuildViewSnapshot().Hero.QuickSlots[4];
        Assert.Equal(id, slot.ItemId);
        Assert.Equal("2", slot.BadgeText);

        Held(ThrowingStone).Durability = 50;
        await Act(HeroIntent.UseItem(id, stone));
        Assert.Equal(0, Time);
        Assert.Equal(0, Dungeon.TurnCount);
        Assert.Null(Held(LiquidMetal));
        Assert.Equal(QuickSlotBindingKind.Empty, Bag.QuickSlots.GetSlot(4).Kind);
    }

    [Fact]
    public async Task Review_LiquidMetalShattersOnOrdinaryFloor()
    {
        int cell = Hero.Cell + 1;
        Floor.SetTerrain(cell, TerrainType.Empty);
        var metal = Give(LiquidMetal, 2);
        await Act(HeroIntent.Throw(metal.ItemId, cell));
        await Resume();
        Assert.Equal(1, Held(LiquidMetal).Quantity);
        Assert.DoesNotContain(Floor.Items, i => i.DefinitionId == LiquidMetal);
    }

    [Theory, MemberData(nameof(Recipes))]
    public async Task Review_RejectEveryMissingSlotThenBrewReversed(string recipe, int energy,
        string output, int quantity, string inputs)
    {
        int pot = Pot();
        Hero.AlchemyEnergy = energy;
        var ids = inputs.Split(' ');
        foreach (var group in ids.GroupBy(id => id))
            if (Held(group.Key) == null) Material(group.Key, group.Key == LiquidMetal ? 10 : group.Count());
        int[] slots = ids.Reverse().Select(id => Held(id).ItemId).ToArray();
        var before = Bag.Backpack.Select(i => (i.ItemId, i.Quantity)).ToArray();
        int next = Dungeon.NextItemId;
        HeroIntent Command(int[] items) => HeroIntent.Brew(0, recipe, items[0],
            items.ElementAtOrDefault(1), items.ElementAtOrDefault(2), pot);
        for (int n = 0; n < slots.Length; n++)
        {
            int[] missing = [.. slots];
            missing[n] = 0;
            await Act(Command(missing));
            Assert.Equal(before, Bag.Backpack.Select(i => (i.ItemId, i.Quantity)));
            Assert.Equal((0L, energy, next, 0f), (Hero.Alchemy.Sequence, Hero.AlchemyEnergy, Dungeon.NextItemId, Time));
        }
        var preview = await _arch.Context.SendQueryAsync(new GetAlchemyRecipesQuery(Run, slots[0],
            slots.ElementAtOrDefault(1), slots.ElementAtOrDefault(2)));
        var offer = Assert.Single(preview.Recipes, r => r.Recipe == recipe);
        Assert.Equal((0L, energy), (preview.Sequence, offer.Energy));
        if (offer.Product != null) Assert.Equal((output, quantity), (offer.Product, offer.Quantity));
        await Act(Command(slots));
        Assert.Equal((1L, 0, 0f), (Hero.Alchemy.Sequence, Hero.AlchemyEnergy, Time));
        Assert.Equal(quantity, Held(output).Quantity);
    }

    [Fact]
    public async Task Review_EventsAndReplayPreservePaidChoice()
    {
        int pot = Pot();
        int id = Give(TrinketCatalyst).ItemId;
        Hero.AlchemyEnergy = 12;
        var query = new GetAlchemyRecipesQuery(Run, id);
        var offer = await _arch.Context.SendQueryAsync(query);
        var command = HeroIntent.Brew(offer.Sequence, Assert.Single(offer.Recipes).Recipe, id, pot: pot);
        DungeonStateUpdatedEvent? last = null;
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e => last = e);
        await Act(command);
        var paid = last!.Snapshot.Hero;
        Assert.Equal((6, 1L), (paid.AlchemyEnergy, paid.Alchemy.Sequence));
        Assert.NotNull(paid.Alchemy.Choice);
        await Resume();
        await Act(command);
        Assert.Equal(paid.Alchemy, Hero.Alchemy);
        Assert.Equal(6, Hero.AlchemyEnergy);
        Assert.Empty((await _arch.Context.SendQueryAsync(new GetAlchemyRecipesQuery(Run, id))).Recipes);
        await Act(HeroIntent.ChooseTrinket(1, id, 3));
        await Resume();
        Assert.Equal(1, Bag.CountByDefinition(paid.Alchemy.Choice.Fourth));
        Assert.Equal(2, Hero.Alchemy.Sequence);
    }
}
