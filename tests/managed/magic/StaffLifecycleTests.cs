using System.Text.Json.Nodes;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;
using MyShatteredPixelDungeon.Tests.items;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.magic;

public sealed class StaffLifecycleTests : EquipmentCommandFixture
{
    [Theory]
    [MemberData(nameof(WandLifecycleTests.Wands), MemberType = typeof(WandLifecycleTests))]
    public async Task ReplacementKeepsWeaponIdentityAndCastsWithStaffRecharge(string id)
    {
        await StartHero("mage");
        var staff = Bag.EquippedWeapon!;
        var source = ItemInstance.Create(Dungeon.AllocateItemId(Run), id, 1, 2, false, false);
        Assert.True(Bag.TryCollect(source));
        staff.Level = 1;
        staff.CurCharges = source.CurCharges = 2;
        staff.PartialCharge = .8f;
        source.PartialCharge = .25f;
        await Act(HeroIntent.BindQuickSlot(4, source.ItemId));
        await Act(HeroIntent.Imbue(staff.ItemId, source.ItemId));
        Assert.Equal(0, Time);
        Assert.Equal((id, 3, 4, .25f), (staff.ImbuedWandId, staff.Level, staff.CurCharges, staff.PartialCharge));
        Assert.Equal(id == WandMagicMissile ? 7 : 6, staff.MaxCharges);
        Assert.Equal(0, Bag.QuickSlots.FindSlotForItem(staff.ItemId));
        Assert.Equal(QuickSlotBindingKind.Empty, Bag.QuickSlots.GetSlot(4).Kind);
        Assert.Null(Bag.FindOwnedAnywhere(source.ItemId));
        Assert.False(Bag.TryCollect(source));
        await Act(HeroIntent.Imbue(staff.ItemId, source.ItemId));
        Assert.Equal((0f, 3, 4), (Time, staff.Level, staff.CurCharges));
        await Act(HeroIntent.BindQuickSlot(4, staff.ItemId));
        await Resume();
        var restored = Bag.EquippedWeapon!;
        var hero = Dungeon.BuildViewSnapshot().Hero;
        var weapon = hero.EquippedWeapon!;
        var slot = hero.QuickSlots[4];
        var info = Assert.IsType<WandInfoSnapshot>(weapon.WandInfo);
        Assert.Equal((id, 3), (info.DefinitionId, info.Power));
        Assert.True(weapon.IsWand && weapon.Equippable && weapon.QuickSlottable && slot.IsWand && slot.RequiresAim);
        Assert.Equal((staff.ItemId, 4), (slot.ItemId, weapon.BoundQuickSlot));
        Assert.Equal(QuickSlotBindingKind.Empty, hero.QuickSlots[0].Kind);
        Assert.Equal(WandAndRingRules.GetWandCollisionFlags(id, false), slot.AimCollisionFlags);
        Assert.Equal(slot.AimCollisionFlags, weapon.AimCollisionFlags);
        Assert.Equal(id switch { WandFireblast => 7, WandRegrowth => 6, WandDisintegration => 12, _ => 0 }, weapon.Aim.Range);
        Assert.Equal((staff.ItemId, id, .25f), (restored.ItemId, restored.ImbuedWandId, restored.PartialCharge));
        var cell = Hero.Cell + 1;
        Floor.SetTerrain(cell, TerrainType.Empty);
        await Act(HeroIntent.Zap(restored.ItemId, cell));
        int cost = id is WandFireblast or WandRegrowth ? 2 : 1;
        Assert.Equal((1f, 4 - cost), (Time, restored.CurCharges));
        var gain = 1 / (10 + 40 * Math.Pow(.75, restored.MaxCharges - restored.CurCharges));
        Assert.Equal(.25 + gain, restored.PartialCharge, 6);
    }

    [Fact]
    public async Task UnimbuedStaffRejectsBindingAndCastingThenAcceptsOnlyOwnedWand()
    {
        var staff = Give(MagesStaff);
        var ration = Bag.Backpack.First(i => i.DefinitionId == Ration);
        var wand = Give(WandFrost);
        await Act(HeroIntent.BindQuickSlot(4, staff.ItemId));
        await Act(HeroIntent.Zap(staff.ItemId, Hero.Cell + 1));
        await Act(HeroIntent.Imbue(staff.ItemId, ration.ItemId));
        await Act(HeroIntent.Imbue(ration.ItemId, wand.ItemId));
        Assert.Null(staff.ImbuedWandId);
        Assert.Equal(-1, Bag.QuickSlots.FindSlotForItem(staff.ItemId));
        Assert.Same(wand, Bag.FindInBackpack(wand.ItemId));
        Assert.Same(ration, Bag.FindInBackpack(ration.ItemId));
        await Act(HeroIntent.Imbue(staff.ItemId, wand.ItemId));
        Assert.Equal((0f, 2, 3), (Time, staff.CurCharges, staff.MaxCharges));
        await Act(HeroIntent.BindQuickSlot(4, staff.ItemId));
        await Act(HeroIntent.Equip(staff.ItemId));
        await Act(HeroIntent.UnequipWeapon());
        await Resume();
        Assert.Equal(staff.ItemId, Dungeon.BuildViewSnapshot().Hero.QuickSlots[4].ItemId);
        await Act(HeroIntent.Equip(staff.ItemId));
        await Act(HeroIntent.Drop(staff.ItemId));
        Assert.Equal(QuickSlotBindingKind.Empty, Bag.QuickSlots.GetSlot(4).Kind);
        await Resume();
        var dropped = Assert.Single(Floor.Items, i => i.ItemId == staff.ItemId);
        Assert.Equal((WandFrost, 2, 3), (dropped.ImbuedWandId, dropped.CurCharges, dropped.MaxCharges));
        Assert.True(dropped.PartialCharge > 0);
        var time = Time;
        await Act(HeroIntent.Zap(staff.ItemId, Hero.Cell + 1));
        Assert.Equal(time, Time);
    }

    [Fact]
    public async Task CursedSourceAndUpgradeFollowWeaponCapacityAndSingleChargeWildZap()
    {
        await StartHero("mage");
        var staff = Bag.EquippedWeapon!;
        var wand = Give(WandFireblast);
        wand.Cursed = true;
        staff.Level = 4;
        staff.CurCharges = 5;
        await Act(HeroIntent.Imbue(staff.ItemId, wand.ItemId));
        Assert.True(staff.Cursed && staff.CursedKnown && WeaponModifierRules.IsCurse(staff.Modifier));
        Assert.Equal((4, 7, 7), (staff.Level, staff.CurCharges, staff.MaxCharges));
        Floor.SetTerrain(Hero.Cell + 1, TerrainType.Empty);
        await Act(HeroIntent.Zap(staff.ItemId, Hero.Cell + 1));
        Assert.Equal(6, staff.CurCharges);
        var rng = new JavaRandomStream(42);
        Bag.UpgradeEquipment(staff, rng);
        Assert.Equal((5, 7, 8), (staff.Level, staff.CurCharges, staff.MaxCharges));
        Assert.True(EquipmentBonuses.TryInfuse(staff, rng));
        Assert.Equal(9, staff.MaxCharges);
        await Resume();
        Assert.Equal((WandFireblast, 7, 9), (Bag.EquippedWeapon!.ImbuedWandId, Bag.EquippedWeapon.CurCharges, Bag.EquippedWeapon.MaxCharges));
    }

    [Fact]
    public async Task TransmutationReplacesSpellNotWeaponAndKeepsSlot()
    {
        await StartHero("mage");
        var weapon = Bag.EquippedWeapon!;
        await Act(HeroIntent.UseItem(Give(ScrollTransmutation).ItemId, weapon.ItemId));
        Assert.Equal(MagesStaff, weapon.DefinitionId);
        Assert.NotEqual(WandMagicMissile, weapon.ImbuedWandId);
        Assert.Equal((3, 3), (weapon.MaxCharges, weapon.CurCharges));
        await Resume();
        Assert.Equal(weapon.ImbuedWandId, Bag.EquippedWeapon!.ImbuedWandId);
        Assert.Equal(weapon.ItemId, Bag.QuickSlots.GetSlot(0).ItemId);
    }

    [Fact]
    public async Task ValidateTypeCapacityAndSlotWithoutSilentlyMergingLegacyWand()
    {
        await StartHero("mage");
        var loose = Give(WandMagicMissile);
        await Resume();
        var path = new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId);
        var doc = JsonNode.Parse(await File.ReadAllTextAsync(path))!;
        var hero = doc["dungeon"]!["hero"]!;
        var staff = hero["equippedWeapon"]!;
        void Reject() => Assert.Equal(SaveErrorCode.ValidationFailed, RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).ErrorCode);
        foreach (var value in new[] { "missing", RingEnergy, MagesStaff, WandFrost })
        {
            staff["imbuedWandId"] = value;
            Reject();
        }
        staff["imbuedWandId"] = WandMagicMissile;
        staff["partialCharge"] = .1f;
        Reject();
        staff["partialCharge"] = 0;
        var armor = hero["equippedArmor"]!;
        armor["imbuedWandId"] = WandFrost;
        Reject();
        armor.AsObject().Remove("imbuedWandId");
        staff.AsObject().Remove("imbuedWandId");
        Reject();
        staff["curCharges"] = 0;
        staff["maxCharges"] = 0;
        staff["curChargeKnown"] = false;
        Reject();
        var slot = hero["quickSlots"]![0]!;
        slot["itemId"] = loose.ItemId;
        slot["definitionId"] = loose.DefinitionId;
        var restored = RunSaveCodec.DeserializeAndValidate(doc.ToJsonString());
        Assert.True(restored.Success);
        var bag = restored.Value!.Hero.Belongings;
        Assert.Null(bag.EquippedWeapon!.ImbuedWandId);
        Assert.Equal(3, bag.FindInBackpack(loose.ItemId)!.CurCharges);
        Assert.Equal(0, bag.QuickSlots.FindSlotForItem(loose.ItemId));
    }
}
