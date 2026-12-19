using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class SourceBoundaryTests : EquipmentCommandFixture
{
    [Theory]
    [InlineData(0, 1, 288, IronKey)]
    [InlineData(0, 2, 115, GoldenKey)]
    [InlineData(1, 1, 155, CrystalKey)]
    public void KeyAndLock(int seed, int depth, int cell, string id)
    {
        var floor = SewerFloorGenerator.Generate(seed, depth);
        Assert.Contains(floor.GroundItems, item => item.DefinitionId == id && item.Cell == cell);
        if (id == GoldenKey)
        {
            Assert.Equal(4, floor.GroundItems.Count(x => x.DefinitionId == id));
            Assert.True(floor.HeapSpawns.Count(x => x.Kind == GroundHeapKind.LockedChest) >= 4);
        }
        else if (id == IronKey)
            Assert.Contains(TerrainType.LockedDoor, floor.Terrain);
        else
            Assert.True(floor.Terrain.Contains(TerrainType.CrystalDoor) ||
                        floor.HeapSpawns.Any(x => x.Kind == GroundHeapKind.CrystalChest));
    }

    [Fact]
    public void WarriorMirrorInscription()
    {
        var reward = VaultMirrorRules.CreateReward("warrior", 87, new JavaRandomStream(301004));
        Assert.Equal(BrokenSeal, reward.DefinitionId);
        Assert.Equal(1, reward.Level);
        Assert.NotNull(reward.Glyph);
        Assert.NotEqual(GlyphGrade.Curse, reward.Glyph.Grade);
    }

    [Theory]
    [InlineData(Greatsword)]
    [InlineData(ArmorPlate)]
    [InlineData(Trident)]
    public async Task UseHighTierEquipment(string id)
    {
        Hero.Strength = 30;
        int instance = Give(id).ItemId;
        if (id == Trident)
        {
            var mob = Target();
            await Act(HeroIntent.Throw(instance, mob.Cell));
            Assert.Null(Bag.FindInBackpack(instance));
            Assert.True(mob.Hp < 100);
        }
        else
        {
            await Act(HeroIntent.Equip(instance));
            Assert.Null(Bag.FindInBackpack(instance));
            Assert.Equal(instance, (id == ArmorPlate ? Bag.EquippedArmor : Bag.EquippedWeapon)!.ItemId);
        }
        Assert.True(Time > 0);
        await Resume();
        Assert.Null(Bag.FindInBackpack(instance));
    }
}
