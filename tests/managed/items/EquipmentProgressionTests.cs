using MyShatteredPixelDungeon.scripts.world.items;
using Xunit;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class EquipmentProgressionTests
{
    [Theory]
    [InlineData("sickle", 12, 20, 3)]
    [InlineData("pickaxe", 14, 15, 3)]
    [InlineData("scimitar", 14, 16, 4)]
    [InlineData("round_shield", 14, 12, 2)]
    [InlineData("sai", 14, 10, 2)]
    [InlineData("whip", 14, 15, 3)]
    [InlineData("longsword", 16, 25, 5)]
    [InlineData("battle_axe", 16, 20, 5)]
    [InlineData("flail", 16, 35, 8)]
    [InlineData("runic_blade", 16, 20, 6)]
    [InlineData("assassins_blade", 16, 20, 5)]
    [InlineData("crossbow", 16, 20, 4)]
    [InlineData("katana", 16, 20, 5)]
    [InlineData("greatsword", 18, 30, 6)]
    [InlineData("war_hammer", 18, 24, 6)]
    [InlineData("glaive", 18, 40, 8)]
    [InlineData("greataxe", 20, 45, 6)]
    [InlineData("greatshield", 18, 18, 4)]
    [InlineData("gauntlet", 18, 15, 3)]
    [InlineData("war_scythe", 18, 40, 6)]
    public void MeleeThresholdsAndCursedSwap(string id, int strength, int max, int growth)
    {
        var gear = new HeroBelongingsState();
        var item = ItemInstance.Create(1, id, 1, 3, true, true);
        var def = item.Definition;
        Assert.Equal(strength, EquipmentRules.ComputeStrReq(def, 0));
        Assert.Equal(strength - 1, EquipmentRules.ComputeStrReq(def, 2));
        Assert.Equal(strength - 2, EquipmentRules.ComputeStrReq(def, 3));
        Assert.Equal(max, EquipmentRules.ComputeWeaponMax(def, 0));
        Assert.Equal(max + 3 * growth, EquipmentRules.ComputeWeaponMax(def, 3));
        Assert.Equal(def.AccuracyFactor / 1.5f, EquipmentRules.ComputeWeaponAccuracyFactor(def, 3, strength - 3), 5);
        Assert.Equal(def.AccuracyFactor, EquipmentRules.ComputeWeaponAccuracyFactor(def, 3, strength - 2));
        Assert.Equal(id != "flail", EquipmentRules.CanWeaponSurpriseAttack(def, 3, strength));
        Assert.True(gear.TryCollect(item));
        Assert.True(gear.TryEquipFromBackpack(1, out _, out _));
        var spare = ItemInstance.Create(2, "sword", 1, 0, true, false);
        Assert.True(gear.TryCollect(spare));
        Assert.False(gear.TryEquipFromBackpack(2, out _, out _));
        Assert.Same(item, gear.EquippedWeapon);
        Assert.Same(spare, gear.FindInBackpack(2));
        item.Cursed = false;
        Assert.True(gear.TryUnequipWeapon(out var removed, out _));
        Assert.Equal(3, removed!.Level);
    }

    [Theory]
    [InlineData("shuriken", 5, 10, 5)]
    [InlineData("throwing_spear", 7, 18, 8)]
    [InlineData("kunai", 7, 15, 8)]
    [InlineData("bolas", 4, 11, 5)]
    [InlineData("javelin", 9, 24, 8)]
    [InlineData("tomahawk", 7, 19, 5)]
    [InlineData("heavy_boomerang", 9, 19, 5)]
    [InlineData("trident", 11, 30, 8)]
    [InlineData("throwing_hammer", 11, 25, 12)]
    [InlineData("force_cube", 11, 30, 5)]
    public void MissileDamageAndLastUse(string id, int min, int max, int uses)
    {
        var stack = ItemInstance.Create(1, id, 2, 0, true, false);
        Assert.Equal((min, max), EquipmentRules.MissileDamage(stack.Definition, 1, null));
        var wear = EquipmentRules.ComputeMissileDurabilityPerUse(stack.Definition, 0);
        for (var i = 1; i <= uses; i++)
        {
            var thrown = ItemInstance.Create(i + 1, id, 1, 0, true, false);
            Assert.Equal(i < uses, thrown.ApplyMissileWear(stack, wear));
            Assert.Equal(i < uses ? 100f : 0f, thrown.Durability);
        }
        Assert.Equal(100f, stack.Durability);
        stack.Durability = wear;
        Assert.False(stack.ApplyMissileWear(null, wear));
        Assert.Equal(0f, stack.Durability);
    }

    [Fact]
    public void BonusesRoundOnlyAfterCombining()
    {
        var def = ItemCatalog.Get("throwing_stone");
        Assert.Equal(100f / 13 + 0.001f, EquipmentRules.ComputeMissileDurabilityPerUse(def, 0, false, 2.5f));
        Assert.Equal(0f, EquipmentRules.ComputeMissileDurabilityPerUse(def, 6, true, 1.5625f));
        Assert.Equal(7, EquipmentRules.ComputeWeaponDefense(ItemCatalog.Get("round_shield"), 3));
        Assert.Equal(12, EquipmentRules.ComputeWeaponDefense(ItemCatalog.Get("greatshield"), 3));
        var dart = ItemCatalog.Get("dart");
        var bow = ItemInstance.Create(1, "crossbow", 1, 3, true, false);
        Assert.Equal((9, 25), EquipmentRules.MissileDamage(dart, 2, bow));
        Assert.Equal((3, 6), EquipmentRules.MissileDamage(dart, 2, null));
    }
}
