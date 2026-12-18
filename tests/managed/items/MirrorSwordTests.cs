using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class MirrorSwordTests : EquipmentCommandFixture
{
    [Fact]
    public void MirrorRewardsAreUniqueAndOnlyConsumeOneOuterRandomDraw()
    {
        var rng = new JavaRandomStream(123);
        var control = new JavaRandomStream(123);
        foreach (var holder in new[] { "duelist", "huntress" })
        {
            var weapon = VaultMirrorRules.CreateWeapon(holder, 100, rng);
            Assert.True(weapon.Definition.IsUniqueWeapon);
            Assert.NotNull(weapon.Modifier);
            Assert.False(WeaponModifierRules.IsCurse(weapon.Modifier));
            control.NextLong();
            Assert.Equal(control.NextLong(), rng.NextLong());
        }
        Assert.Throws<ArgumentException>(() => VaultMirrorRules.CreateWeapon("warrior", 101, rng));
        Assert.Equal(control.NextLong(), rng.NextLong());
        Assert.False(ItemCatalog.Get(Greatsword).IsUniqueWeapon);
        Assert.Equal(ItemCatalog.Get(Greatsword) with { Id = MirrorSword }, ItemCatalog.Get(MirrorSword));
    }

    [Fact]
    public async Task EnchantedGreatswordCanFightUpgradeAndTransmuteButCannotBeRolled()
    {
        await StartHero("duelist");
        var reward = VaultMirrorRules.CreateWeapon("duelist", Dungeon.AllocateItemId(Run), new JavaRandomStream(456));
        int id = reward.ItemId;
        Assert.True(Bag.TryCollect(reward));
        Hero.Strength = 15;
        await Act(HeroIntent.Equip(id));
        var sword = Hero.EquippedWeapon!;
        Assert.Equal(id, sword.ItemId);
        Assert.Equal(1, EquipmentRules.ComputeWeaponEncumbrance(sword.Definition, sword.Level, Hero.EffectiveStrength));
        Hero.Strength = 16;
        Assert.Equal(0, EquipmentRules.ComputeWeaponEncumbrance(sword.Definition, sword.Level, Hero.EffectiveStrength));
        var target = Target();
        await Act(HeroIntent.MoveTo(target.Cell));
        Assert.True(target.Hp < 100);
        await Act(HeroIntent.UseItem(Give(ScrollUpgrade).ItemId, id));
        Assert.Equal(4, sword.Level);
        await Resume();
        Assert.Equal(id, Hero.EquippedWeapon!.ItemId);
        Assert.Equal(MirrorSword, Hero.EquippedWeapon.DefinitionId);
        Assert.Equal(sword.Modifier, Hero.EquippedWeapon.Modifier);
        var scrolls = Give(ScrollTransmutation, 12);
        for (int i = 0; i < 12; i++)
        {
            var previous = Hero.EquippedWeapon.DefinitionId;
            await Act(HeroIntent.UseItem(scrolls.ItemId, id));
            Assert.NotEqual(previous, Hero.EquippedWeapon.DefinitionId);
            Assert.False(Hero.EquippedWeapon.Definition.IsUniqueWeapon);
            Assert.Equal(5, Hero.EquippedWeapon.Definition.Tier);
            Assert.Equal(4, Hero.EquippedWeapon.Level);
        }
    }
}
