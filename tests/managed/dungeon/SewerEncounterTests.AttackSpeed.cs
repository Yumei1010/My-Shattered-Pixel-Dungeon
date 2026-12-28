using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.items;
using Xunit;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.dungeon;

public sealed partial class SewerEncounterTests
{
    [Fact]
    public void StatueInspectionShowsOnlyVisibleGearAndArmorTier()
    {
        Corridor();
        var statue = Spawn(MobKind.Statue, 2);
        var weapon = ItemInstance.Create(Dungeon.AllocateItemId(Run), Spear, 1, 1, false, false);
        weapon.Modifier = new(WeaponModifierRules.Blazing);
        statue.LootItems.Add(weapon);
        var plain = Assert.Single(Dungeon.BuildViewSnapshot().VisibleMobs);
        Assert.Equal(new StatueGear(Spear, WeaponModifierRules.Blazing, null, null), plain.Statue);
        Assert.Equal(0, plain.Statue!.ArmorTier);

        var armor = ItemInstance.Create(Dungeon.AllocateItemId(Run), ArmorMail, 1, 2, false, false);
        armor.Glyph = new(ArmorGlyphRules.Swiftness, GlyphGrade.Common);
        statue.LootItems.Add(armor);
        var armored = Assert.Single(Dungeon.BuildViewSnapshot().VisibleMobs);
        Assert.NotEqual(plain, armored);
        Assert.Equal(new StatueGear(Spear, WeaponModifierRules.Blazing, ArmorMail, ArmorGlyphRules.Swiftness), armored.Statue);
        Assert.Equal(3, armored.Statue!.ArmorTier);
        Assert.False(weapon.Identified);
        Assert.False(armor.Identified);
    }

    [Theory]
    [InlineData(Spear, 2, false, EquipmentAugment.None, 1, 1.5f)]
    [InlineData(Spear, 2, false, EquipmentAugment.Speed, 1, 1f)]
    [InlineData(Sai, 1, false, EquipmentAugment.None, 2, 1f)]
    [InlineData(Whip, 3, false, EquipmentAugment.None, 1, 1f)]
    [InlineData(Dagger, 2, true, EquipmentAugment.None, 1, 1f)]
    [InlineData(Dagger, 2, false, EquipmentAugment.None, 0, 1f)]
    public async Task StatueUsesOwnReachAndDelay(string weaponId, int distance, bool projecting,
        EquipmentAugment augment, int attacks, float next)
    {
        Corridor();
        Hero.Strength = 8;
        var statue = Spawn(MobKind.Statue, distance);
        statue.IsPassiveNpc = false;
        statue.AiState = MobAiState.Hunting;
        statue.TargetCell = Hero.Cell;
        var weapon = ItemInstance.Create(Dungeon.AllocateItemId(Run), weaponId, 1, 0, true, false);
        weapon.Augment = augment;
        if (projecting) weapon.Modifier = new(WeaponModifierRules.Projecting);
        statue.LootItems.Add(weapon);
        await Act(HeroIntent.RestStep());

        Assert.Equal(attacks, _events.Count(e => e.SourceCell == Hero.Cell + distance && e.TargetCell == Hero.Cell
            && e.Kind is DungeonFeedbackKind.MobAttackHit or DungeonFeedbackKind.MobAttackMiss));
        Assert.Equal(Hero.Cell + (attacks == 0 ? distance - 1 : distance), statue.Cell);
        Assert.True(Actors.TryGetEntry(statue.ActorId, out var entry));
        Assert.Equal(next, entry.Time);
    }

    [Fact]
    public async Task ThiefRetaliatesTwiceAgainstVisibleMirror()
    {
        Corridor();
        var image = Spawn(MobKind.MirrorImage, 1);
        image.MaxHp = image.Hp = 40;
        Actors.UpdateTime(Run, image.ActorId, Time + 2);
        var thief = Spawn(MobKind.Thief, 2);
        thief.AttackSkill = 1000000;
        thief.AiState = MobAiState.Hunting;
        thief.TargetCell = image.Cell;
        await Act(HeroIntent.RestStep());

        Assert.Equal(2, _events.Count(e => e.Kind == DungeonFeedbackKind.MobAttackHit
            && e.SourceCell == thief.Cell && e.TargetCell == image.Cell));
        Assert.Equal(1f, Time);
    }
}
