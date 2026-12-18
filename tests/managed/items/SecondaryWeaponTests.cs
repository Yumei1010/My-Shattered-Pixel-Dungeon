using System.Security.Cryptography;
using System.Text;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class SecondaryWeaponTests : EquipmentCommandFixture
{
    [Fact]
    public void StaffMeleeProfileMatchesBothOriginalFormsAndPickaxeHasHigherStrengthCost()
    {
        var result = new StringBuilder();
        // 原版分别构造空杖、灌注魔弹的魔杖和镐子。这里只核对两种杖共用的近战属性。
        foreach (string id in new[] { MagesStaff, MagesStaff, Pickaxe })
        for (int level = 0; level <= 12; level++)
        foreach (bool mastery in new[] { false, true })
        foreach (bool infusion in new[] { false, true })
        {
            var hero = new HeroState { ActorId = new(1), HeroClassId = "mage", NameZh = "法师" };
            var item = ItemInstance.Create(1, id, 1, level, true, false);
            if (mastery) Assert.True(EquipmentBonuses.TryApplyMastery(item));
            if (infusion) Assert.True(EquipmentBonuses.TryInfuse(item, new JavaRandomStream(123)));
            Assert.True(hero.Belongings.TryCollect(item));
            Assert.True(hero.Belongings.TryEquipFromBackpack(item.ItemId, out _, out _));
            result.Append($"{item.EquipmentLevel}/{hero.WeaponStrReq}/{hero.WeaponMin}/{hero.WeaponMax}\n");
        }
        Assert.Equal("04D53EBB50298C63CBC69EBFE6CFC617F6B4F20ADA8BCC4D07BF3812664BE44C",
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(result.ToString()))));
    }

    [Fact]
    public async Task PickaxeCanBeTransmutedInTheSewersButIsNeverAResult()
    {
        var item = Give(Pickaxe);
        var scroll = Give(ScrollTransmutation, 16);
        Assert.True(EquipmentBonuses.TryApplyMastery(item));
        for (int i = 0; i < 16; i++)
        {
            var previous = item.DefinitionId;
            await Act(HeroIntent.UseItem(scroll.ItemId, item.ItemId));
            Assert.NotEqual(previous, item.DefinitionId);
            Assert.NotEqual(Pickaxe, item.DefinitionId);
            Assert.Equal(2, item.Definition.Tier);
            Assert.Equal(-2, item.Definition.StrengthOffset);
        }
        await Resume();
        Assert.Equal(item.DefinitionId, Bag.FindInBackpack(item.ItemId)!.DefinitionId);
    }
}
