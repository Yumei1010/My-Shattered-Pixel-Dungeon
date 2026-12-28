using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.random;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;
using MyShatteredPixelDungeon.scripts.world.plants;
using Xunit.Abstractions;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.items;

// TRX 只输出实际取得的 ID。期望集合由离线审计器从 P1-02 独立读取。
public sealed class AcquisitionAuditTests(ITestOutputHelper output) : EquipmentCommandFixture
{
    private void Observed(string route, string id, string sample) =>
        output.WriteLine($"P309 {route} {id} {sample}");

    [Theory]
    [InlineData("warrior", WornShortsword, ThrowingStone, null, 3, PotionHealing, ScrollRage)]
    [InlineData("mage", MagesStaff, MagesStaff, null, 0, PotionLiquidFlame, ScrollUpgrade)]
    [InlineData("rogue", Dagger, CloakOfShadows, ThrowingKnife, 3, PotionInvisibility, ScrollMagicMapping)]
    [InlineData("huntress", Gloves, SpiritBow, null, 0, PotionMindVision, ScrollLullaby)]
    [InlineData("duelist", Rapier, Rapier, ThrowingSpike, 2, PotionStrength, ScrollMirrorImage)]
    [InlineData("cleric", Cudgel, HolyTome, null, 0, PotionPurity, ScrollRemoveCurse)]
    public async Task Starter(string holder, string weapon, string first, string? second, int missiles,
        string potion, string scroll)
    {
        await StartHero(holder);
        await Resume();
        string[] expected = second == null ? [first] : [first, second];
        var slots = Dungeon.BuildViewSnapshot().Hero.QuickSlots;
        Assert.Equal(6, slots.Length);
        for (int i = 0; i < expected.Length; i++)
        {
            var item = Assert.Single(Bag.EnumerateAllOwned(), item => item.DefinitionId == expected[i]);
            Assert.Equal((QuickSlotBindingKind.Item, expected[i], item.ItemId), (slots[i].Kind, slots[i].DefinitionId, slots[i].ItemId));
            if (item.Definition.Category == ItemCategory.MissileWeapon)
                Assert.Equal((missiles, true), (item.Quantity, slots[i].RequiresAim));
        }
        Assert.Equal(QuickSlotBindingKind.Waterskin, slots[expected.Length].Kind);
        Assert.All(slots.Skip(expected.Length + 1), slot => Assert.Equal(QuickSlotBindingKind.Empty, slot.Kind));
        // 开局已知药剂和卷轴的外观，背包里没有这些消耗品。
        Assert.Equal(new[] { ScrollIdentify, scroll, potion }.Order(),
            Bag.IdentifiedTypes.Where(id => ItemCatalog.Get(id).UsesAppearanceTable).Order());
        Assert.DoesNotContain(Bag.Backpack, i => i.Definition.UsesAppearanceTable);
        Assert.Equal(weapon, Bag.EquippedWeapon!.DefinitionId);
        Assert.Equal(ArmorCloth, Bag.EquippedArmor!.DefinitionId);
        Assert.Equal(holder == "warrior", Bag.EquippedArmor.Seal != null);
        Assert.All(Bag.EnumerateAllOwned(), i => Assert.True(i.Identified));
        Assert.Equal(1, Bag.CountByDefinition(VelvetPouch));
        Assert.Equal(1, Bag.CountByDefinition(Ration));
        var ids = Bag.EnumerateAllOwned().Select(i => i.DefinitionId).ToHashSet();
        ids.UnionWith(["backpack", Waterskin]);
        if (Bag.EquippedArmor.Seal != null) ids.Add(BrokenSeal);
        if (Bag.EquippedWeapon?.ImbuedWandId == WandMagicMissile) ids.Add("mages_staff__imbued");
        foreach (var id in ids.Order()) Observed("starter", id, holder);
    }

    [Fact]
    public async Task StarterWeaponKeepsDuelistBindingAfterTransmutationAndReload()
    {
        await Act(HeroIntent.BindQuickSlot(4, Give(Rapier).ItemId));
        Assert.Equal(QuickSlotBinding.Empty, Bag.QuickSlots.GetSlot(4));
        await StartHero("duelist");
        int id = Bag.EquippedWeapon!.ItemId;
        await Act(HeroIntent.BindQuickSlot(4, id));
        await Act(HeroIntent.UseItem(Give(ScrollTransmutation).ItemId, id));
        await Resume();
        var weapon = Dungeon.BuildViewSnapshot().Hero.EquippedWeapon!;
        Assert.NotEqual(Rapier, weapon.DefinitionId);
        Assert.True(weapon.QuickSlottable);
        Assert.Equal(QuickSlotBinding.Empty, Bag.QuickSlots.GetSlot(0));
        Assert.Equal(QuickSlotBinding.LiveItem(id, weapon.DefinitionId), Bag.QuickSlots.GetSlot(4));
    }

    [Fact]
    public async Task WealthSources()
    {
        await Act(HeroIntent.Equip(Give(RingWealth).ItemId));
        var rng = new JavaRandomStream(305);
        var results = new List<ItemInstance>();
        for (int i = 0; i < 600; i++)
            Hero.Wealth = WealthProgress.Advance(Hero.Wealth, Bag, 2, 15, rng,
                () => Dungeon.AllocateItemId(Run), results.Add, results.Select(i => i.DefinitionId));
        Assert.Contains(results, i => i.DefinitionId == StoneOfEnchantment);
        var artifacts = results.Where(i => i.Definition.Category == ItemCategory.Artifact).ToArray();
        Assert.Equal(11, artifacts.Length);
        Assert.Equal(11, artifacts.Select(i => i.DefinitionId).Distinct().Count());
        Assert.All(artifacts, i => Assert.True(!i.Cursed && i.CursedKnown && i.Artifact != null));
    }

    [Fact]
    public async Task EntranceAndVariants()
    {
        var book = Assert.Single(Floor.Items, i => i.DefinitionId == Guidebook);
        await Resume();
        Assert.Contains(Floor.Items, i => i.ItemId == book.ItemId && i.DefinitionId == Guidebook);
        Assert.NotNull(Bag.EquippedArmor!.Seal);
        Assert.Null(Bag.EquippedArmor.Glyph);
        var staff = VaultMirrorRules.CreateReward("mage", 500, new JavaRandomStream(19));
        Assert.Equal(MagesStaff, staff.DefinitionId);
        Assert.Equal(3, staff.Level);
        Assert.Null(staff.ImbuedWandId);
        Hero.Cell = Floor.ExitCell;
        await Act(HeroIntent.Descend());
        Assert.Contains(Floor.Items, i => i.DefinitionId == GuidePage && i.Page == 0);
    }

    [Fact]
    public void FloorSources()
    {
        var seen = new HashSet<string>();
        for (int seed = 0; seed < 256; seed++)
        for (int depth = 1; depth <= 4; depth++)
        {
            var floor = SewerFloorGenerator.Generate(seed, depth);
            foreach (var bush in floor.PlantSpawns.Where(p => p.Kind == PlantKind.BlandfruitBush))
                if (seen.Add(Blandfruit)) Observed("floor", Blandfruit, $"{seed}/{depth}/{bush.Cell}/BlandfruitBush");
            if (!floor.HeapSpawns.IsDefault)
                foreach (var heap in floor.HeapSpawns)
                foreach (var prize in heap.Items)
                    Assert.True(prize.Quantity > 0);
            foreach (var spec in floor.GroundItems.Concat(floor.HeapSpawns.SelectMany(h => h.Items))
                         .Concat(floor.MobSpawns.Where(m => !m.CarriedLoot.IsDefault).SelectMany(m => m.CarriedLoot)))
            {
                var id = spec.ResolvedDefinitionId;
                var point = floor.Size.CellToPoint(spec.Cell);
                if (id is StoneOfEnchantment or Honeypot && floor.Trace!.Rooms.Any(r =>
                    r.Spec.Style == (id == Honeypot ? SewerRoomStyle.SecretHoneypot : SewerRoomStyle.SecretRunestone) &&
                    r.Bounds.ContainsInterior(point.X, point.Y)) && seen.Add("secret/" + id))
                {
                    Assert.Equal(1, spec.Quantity);
                    Observed("secret", id, $"{seed}/{depth}/{spec.Cell}");
                }
                if (!seen.Add(id)) continue;
                var item = spec.CreateInstance(17);
                Assert.Equal(id, item.DefinitionId);
                Assert.True(item.Quantity > 0 && floor.Size.IsInteriorCell(spec.Cell));
                if (item.Definition.Category is ItemCategory.Wand or ItemCategory.Ring)
                    Assert.InRange(spec.Level, 0, 2);
                Observed("floor", id, $"{seed}/{depth}/{spec.Cell}");
            }
        }
        Assert.Contains(ScrollUpgrade, seen);
        Assert.Contains(PotionStrength, seen);
        Assert.Contains(TrinketCatalyst, seen);
        Assert.Contains(Blandfruit, seen);
        Assert.Contains(Stylus, seen);
        Assert.Contains("secret/" + StoneOfEnchantment, seen);
        Assert.Contains("secret/" + Honeypot, seen);
        Assert.All(ItemCatalog.AllWandIds, id => Assert.Contains(id, seen));
    }

    [Theory]
    [InlineData(6)]
    [InlineData(10)]
    [InlineData(11)]
    [InlineData(15)]
    [InlineData(16)]
    [InlineData(20)]
    [InlineData(21)]
    [InlineData(26)]
    public void LaterFloor(int depth)
    {
        var floor = SewerFloorGenerator.Generate(301004, depth);
        Assert.Equal(depth, floor.Depth);
        Assert.NotEmpty(floor.GroundItems);
        foreach (var spec in floor.GroundItems)
        {
            var item = spec.CreateInstance(17);
            Assert.True(item.Quantity > 0);
            Observed("later", item.DefinitionId, $"{depth}/{spec.Cell}");
        }
    }

    [Fact]
    public async Task GooLoot()
    {
        for (int depth = 2; depth <= 5; depth++)
        {
            Hero.Cell = Floor.ExitCell;
            await Act(HeroIntent.Descend());
            Assert.Equal(depth, Floor.Depth);
        }
        var goo = Assert.Single(Floor.Mobs.Values, m => m.Kind == MobKind.Goo);
        goo.Cell = Hero.Cell + 1;
        Floor.SetTerrain(goo.Cell, TerrainType.Empty);
        goo.Hp = 1;
        goo.DrMax = goo.DefenseSkill = 0;
        int next = Dungeon.NextItemId;
        await Act(HeroIntent.MoveTo(goo.Cell));
        Assert.False(goo.IsAlive);
        // 原版黏咕球落在相邻可通行格，不能只看死亡格。
        var drops = Floor.Items.Where(i => i.ItemId >= next).ToArray();
        int cell = goo.Cell;
        Assert.Single(drops, x => x.DefinitionId == WornKey && x.Cell == cell);
        var blobs = drops.Where(x => x.DefinitionId == GooBlob).ToArray();
        Assert.InRange(blobs.Sum(i => i.Quantity), 2, 4);
        Assert.All(blobs, x => Assert.True(Floor.Size.AreAdjacent(x.Cell, cell)));
        Assert.Equal(TerrainType.LockedExit, Floor.Terrain[Floor.ExitCell]);
        foreach (var item in drops) Observed("goo", item.DefinitionId, $"{item.Quantity}/{item.Cell}");
        await Resume();
        await Act(HeroIntent.MoveTo(cell));
        Assert.Equal(1, Hero.KeyRing.GetCount(5, KeyKind.Worn));
        await Resume();
        Hero.Cell = Floor.ExitCell + Floor.Size.Width;
        await Act(HeroIntent.MoveTo(Floor.ExitCell));
        Assert.Equal(0, Hero.KeyRing.GetCount(5, KeyKind.Worn));
        Assert.Equal(TerrainType.UnlockedExit, Floor.Terrain[Floor.ExitCell]);
        await Resume();
        Assert.Equal(TerrainType.UnlockedExit, Floor.Terrain[Floor.ExitCell]);
    }

    [Fact]
    public async Task ArtifactExhaustion()
    {
        var first = Give(TimekeepersHourglass);
        var item = first;
        for (int i = 0; i < 11; i++)
        {
            int scroll = Give(ScrollTransmutation).ItemId;
            int next = Dungeon.NextItemId;
            await Act(HeroIntent.UseItem(scroll, item.ItemId));
            Assert.Null(Bag.FindInBackpack(scroll));
            Assert.Null(Bag.FindInBackpack(item.ItemId));
            item = Bag.FindInBackpack(next)!;
            Assert.NotNull(item);
            Assert.Equal(i < 10 ? ItemCategory.Artifact : ItemCategory.Ring, item.Definition.Category);
            Observed("artifact", item.DefinitionId, $"{first.DefinitionId}/{i}");
        }
        await StartHero("warrior");
        var other = Give(DriedRose);
        foreach (var def in ItemCatalog.All.Where(d => d.Category == ItemCategory.Artifact &&
                     d.Id is not (TimekeepersHourglass or DriedRose or CloakOfShadows or HolyTome)))
            Floor.Items.Add(GroundItemState.FromItemInstance(
                ItemInstance.Create(Dungeon.AllocateItemId(Run), def.Id, 1, 0, true, false), Hero.Cell));
        await Act(HeroIntent.UseItem(Give(ScrollTransmutation).ItemId, other.ItemId));
        Assert.NotNull(Bag.FindFirstInBackpackByDefinition(TimekeepersHourglass));
        Observed("artifact", TimekeepersHourglass, DriedRose);
    }

    [Fact]
    public async Task TrampleGrass()
    {
        int origin = Hero.Cell;
        int target = origin + 1;
        for (int i = 0; i < 64; i++)
        {
            Floor.SetTerrain(target, TerrainType.HighGrass);
            int next = Dungeon.NextItemId;
            await Act(HeroIntent.MoveTo(target));
            Assert.Equal(target, Hero.Cell);
            Assert.Equal(TerrainType.Grass, Floor.Terrain[target]);
            if (Floor.Items.Any(x => x.Cell == target && x.ItemId >= next && x.DefinitionId == Dewdrop)
                || Hero.DewCharges > 0)
            {
                Observed("grass", Dewdrop, i.ToString());
                return;
            }
            (origin, target) = (target, origin);
        }
        Assert.Fail("No dewdrop from grass.");
    }

    [Fact]
    public async Task PetrifiedSeedPool()
    {
        Give(PetrifiedSeed).Level = 3;
        var random = _arch.Context.GetModel<RandomModel>()!;
        var seen = new HashSet<string>();
        int dx = 1;
        for (int i = 0; i < 10000 && seen.Count < 10; i++)
        {
            var state = random.CaptureForSave(Run);
            if (random.NextFloat(Run) >= .05f || random.NextFloat(Run) >= .8f) continue;
            random.RestoreForRun(Run, state);
            var before = Bag.Backpack.Where(x => x.Definition.Category == ItemCategory.Runestone)
                .ToDictionary(x => x.DefinitionId, x => x.Quantity);
            Floor.SetTerrain(Hero.Cell + dx, TerrainType.HighGrass);
            await Act(HeroIntent.Step(dx, 0));
            dx = -dx;
            var stone = Assert.Single(Bag.Backpack, x => x.Definition.Category == ItemCategory.Runestone &&
                x.Quantity == before.GetValueOrDefault(x.DefinitionId) + 1);
            if (seen.Add(stone.DefinitionId)) Observed("stone", stone.DefinitionId, i.ToString());
        }
        Assert.Equal(10, seen.Count);
    }

    [Fact]
    public async Task ExhaustedArtifactsGiveRings()
    {
        var seen = new HashSet<string>();
        for (int i = 0; i < 96 && seen.Count < 12; i++)
        {
            await StartHero("warrior");
            var source = Give(DriedRose);
            foreach (var def in ItemCatalog.All.Where(d => d.Category == ItemCategory.Artifact &&
                         d.Id is not (DriedRose or CloakOfShadows or HolyTome)))
                Floor.Items.Add(GroundItemState.FromItemInstance(
                    ItemInstance.Create(Dungeon.AllocateItemId(Run), def.Id, 1, 0, true, false), Hero.Cell));
            var random = _arch.Context.GetModel<RandomModel>()!;
            for (int skip = 0; skip < i; skip++) random.NextInt(Run);
            await Act(HeroIntent.UseItem(Give(ScrollTransmutation).ItemId, source.ItemId));
            Assert.Null(Bag.FindInBackpack(source.ItemId));
            var ring = Assert.Single(Bag.Backpack, x => x.Definition.Category == ItemCategory.Ring);
            if (seen.Add(ring.DefinitionId)) Observed("artifact", ring.DefinitionId, $"skip/{i}");
        }
        Assert.Equal(12, seen.Count);
    }

    [Fact]
    public async Task TrinketScroll()
    {
        var target = Give(SaltCube);
        target.Level = 3;
        target.Cursed = target.CursedKnown = true;
        var seen = new HashSet<string>();
        int scroll = Give(ScrollTransmutation, 160).ItemId;
        for (int i = 0; i < 160 && seen.Count < 17; i++)
        {
            string prior = target.DefinitionId;
            await Act(HeroIntent.UseItem(scroll, target.ItemId));
            Assert.NotEqual(prior, target.DefinitionId);
            Assert.Equal(0, Bag.Rank(prior));
            Assert.Equal(4, Bag.Rank(target.DefinitionId));
            Assert.True(target.Cursed && target.CursedKnown && target.Identified);
            Assert.Equal(159 - i, Bag.CountByDefinition(ScrollTransmutation));
            if (seen.Add(target.DefinitionId)) Observed("trinket_scroll", target.DefinitionId, i.ToString());
        }
        Assert.Equal(17, seen.Count);
        await Resume();
        Assert.Equal(target.DefinitionId, Bag.FindInBackpack(target.ItemId)!.DefinitionId);
    }

    [Theory]
    [InlineData(PotionHaste)]
    [InlineData(PotionStamina)]
    [InlineData(ScrollRage)]
    [InlineData(ScrollForesight)]
    [InlineData(StoneOfShock)]
    [InlineData(ChillingDart)]
    [InlineData(SeedIcecap)]
    public async Task RecyclePool(string first)
    {
        var target = Give(first);
        var seen = new HashSet<string>();
        int spell = Give(Recycle, 160).ItemId;
        for (int i = 0; i < 160; i++)
        {
            int next = Dungeon.NextItemId;
            await Act(HeroIntent.UseItem(spell, target.ItemId));
            Assert.Null(Bag.FindInBackpack(target.ItemId));
            var result = Bag.FindInBackpack(next)!;
            Assert.NotNull(result);
            Assert.NotEqual(target.DefinitionId, result.DefinitionId);
            Assert.Equal(target.Definition.Category, result.Definition.Category);
            if (seen.Add(result.DefinitionId)) Observed("recycle", result.DefinitionId, $"{first}/{i}");
            target = result;
        }
        Assert.Null(Bag.FindInBackpack(spell));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(6)]
    [InlineData(11)]
    [InlineData(16)]
    [InlineData(21)]
    public void RegionalEquipment(int depth)
    {
        var deck = new EquipmentGenerator(new JavaRandomStream(123));
        var rng = new JavaRandomStream(456);
        var seen = new HashSet<string>();
        int region = (depth - 1) / 5;
        for (int i = 0; i < 2000; i++)
        foreach (var category in new[] { ItemCategory.Weapon, ItemCategory.Armor, ItemCategory.MissileWeapon })
        {
            var roll = deck.Roll(category, region, rng);
            var def = ItemCatalog.Get(roll.DefinitionId);
            Assert.Equal(category, def.Category);
            Assert.InRange(def.Tier, region switch { 4 => 4, >= 2 => 3, _ => 2 }, 5);
            if (seen.Add(def.Id)) Observed("gear", def.Id, $"{depth}/{i}");
        }
    }

    [Fact]
    public void StandardSeeds()
    {
        var rng = new JavaRandomStream(456);
        var seen = new HashSet<string>();
        for (int i = 0; i < 512; i++)
        {
            var id = SeedRules.RollDefault(rng);
            Assert.NotEqual(SeedRotberry, id);
            if (seen.Add(id)) Observed("seed", id, i.ToString());
        }
        Assert.Equal(11, seen.Count);
    }

    [Fact]
    public async Task CatalystChoices()
    {
        var seen = new HashSet<string>();
        for (int i = 0; i < 96 && seen.Count < 17; i++)
        {
            int pot = Hero.Cell - 1;
            Floor.SetTerrain(pot, TerrainType.Alchemy);
            Hero.AlchemyEnergy = 6;
            int token = Give(TrinketCatalyst).ItemId;
            var seq = Hero.Alchemy.Sequence;
            await Act(HeroIntent.Brew(seq, "trinket_catalyst", token, pot: pot));
            var options = Hero.Alchemy.Choice!.Options;
            Assert.Equal(4, options.Distinct().Count());
            int index = Math.Max(0, Array.FindIndex(options, id => !seen.Contains(id)));
            await Act(HeroIntent.ChooseTrinket(seq + 1, token, index));
            string id = options[index];
            var item = Assert.Single(Bag.Backpack, x => x.DefinitionId == id);
            Assert.Equal(0, Hero.AlchemyEnergy);
            Assert.Null(Bag.FindInBackpack(token));
            if (seen.Add(id)) Observed("catalyst", id, $"{i}/{index}");
            Assert.True(Bag.TryConsumeOneFromBackpack(item.ItemId, out _));
        }
        Assert.Equal(17, seen.Count);
    }

    [Theory]
    [InlineData(Shortsword)]
    [InlineData(Sword)]
    [InlineData(Longsword)]
    [InlineData(Greatsword)]
    [InlineData(Dagger)]
    [InlineData(ThrowingKnife)]
    [InlineData(FishingSpear)]
    [InlineData(ThrowingSpear)]
    [InlineData(Javelin)]
    [InlineData(Trident)]
    [InlineData(WandFrost)]
    [InlineData(RingAccuracy)]
    [InlineData(SeedIcecap)]
    [InlineData(StoneOfShock)]
    [InlineData(ChillingDart)]
    public async Task TransmutePool(string first)
    {
        var target = Give(first);
        var def = target.Definition;
        var seen = new HashSet<string>();
        int scroll = Give(ScrollTransmutation, 110).ItemId;
        for (int i = 0; i < 110; i++)
        {
            var old = target.DefinitionId;
            int next = Dungeon.NextItemId;
            await Act(HeroIntent.UseItem(scroll, target.ItemId));
            if (Bag.FindInBackpack(target.ItemId) == null)
                target = Bag.FindInBackpack(next)!;
            Assert.NotNull(target);
            Assert.NotEqual(old, target.DefinitionId);
            Assert.Equal(def.Category, target.Definition.Category);
            if (def.Category is ItemCategory.Weapon or ItemCategory.MissileWeapon)
                Assert.Equal(def.Tier, target.Definition.Tier);
            if (seen.Add(target.DefinitionId)) Observed("transmute", target.DefinitionId, $"{first}/{i}");
        }
        Assert.Null(Bag.FindInBackpack(scroll));
    }
}
