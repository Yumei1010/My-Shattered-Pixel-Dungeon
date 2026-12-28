using System.Text.Json.Nodes;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.simulation.combat;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;
using Xunit;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class AugmentationTests : EquipmentCommandFixture
{
    [Fact]
    public async Task EquippedWeaponSwitchAndRemovalCostOneEach()
    {
        var weapon = Hero.EquippedWeapon!;
        weapon.Cursed = true;
        var stone = Give(ItemDefinitionId.StoneOfAugmentation, 3);
        var start = Time;
        var max = Hero.WeaponMax;
        await Act(HeroIntent.AugmentEquipment(stone.ItemId, weapon.ItemId, EquipmentAugment.Speed));
        var snapshot = Dungeon.BuildViewSnapshot().Hero;
        Assert.Equal(EquipmentAugment.Speed, snapshot.EquippedWeapon!.Augment);
        Assert.Equal((int)MathF.Floor(max * 0.7f + 0.5f), snapshot.WeaponMax);
        Assert.Equal(start + 1, Time);
        Assert.Equal(2, stone.Quantity);
        await Act(HeroIntent.AugmentEquipment(stone.ItemId, weapon.ItemId, EquipmentAugment.Damage));
        Assert.Equal(EquipmentAugment.Damage, weapon.Augment);
        await Resume();
        Assert.True(Hero.EquippedWeapon!.Cursed);
        Assert.Equal(EquipmentAugment.Damage, Hero.EquippedWeapon.Augment);
        await Act(HeroIntent.AugmentEquipment(stone.ItemId, weapon.ItemId, EquipmentAugment.None));
        Assert.Equal(EquipmentAugment.None, Hero.EquippedWeapon.Augment);
        Assert.Equal(max, Dungeon.BuildViewSnapshot().Hero.WeaponMax);
        Assert.Null(Bag.FindInBackpack(stone.ItemId));
        Assert.Equal(start + 3, Time);
    }

    [Fact]
    public async Task InvalidChoicesDoNotConsumeItemsOrTime()
    {
        var stone = Give(ItemDefinitionId.StoneOfAugmentation);
        var dart = Give(ItemDefinitionId.Dart);
        int id = stone.ItemId, weapon = Hero.EquippedWeapon!.ItemId;
        var start = Time;
        foreach (var intent in new[] {
            HeroIntent.AugmentEquipment(id, weapon, EquipmentAugment.None),
            HeroIntent.AugmentEquipment(id, weapon, EquipmentAugment.Defense),
            HeroIntent.AugmentEquipment(id, weapon, (EquipmentAugment)99),
            HeroIntent.AugmentEquipment(id, Hero.EquippedArmor!.ItemId, EquipmentAugment.Speed),
            HeroIntent.AugmentEquipment(id, dart.ItemId, EquipmentAugment.Damage),
            HeroIntent.AugmentEquipment(id, 99999, EquipmentAugment.Damage),
            HeroIntent.AugmentEquipment(dart.ItemId, weapon, EquipmentAugment.Speed) })
            await Act(intent);
        Assert.Equal(start, Time);
        Assert.Equal(EquipmentAugment.None, Hero.EquippedWeapon.Augment);
        Assert.Same(stone, Bag.FindInBackpack(id));
        Assert.Same(dart, Bag.FindInBackpack(dart.ItemId));
    }

    [Fact]
    public async Task ClothArmorKeepsSealAndUsesLowTierDrFallback()
    {
        var armor = Hero.EquippedArmor!;
        var seal = armor.Seal;
        Assert.NotNull(seal);
        var stone = Give(ItemDefinitionId.StoneOfAugmentation, 2);
        await Act(HeroIntent.AugmentEquipment(stone.ItemId, armor.ItemId, EquipmentAugment.Defense));
        Assert.Equal(4, Hero.ArmorDrMax);
        Assert.Equal(-4, EquipmentRules.ArmorEvasionBonus(0, armor.Augment));
        await Act(HeroIntent.AugmentEquipment(stone.ItemId, armor.ItemId, EquipmentAugment.Evasion));
        Assert.Equal(0, Hero.ArmorDrMax);
        armor.Level = 3;
        Assert.Equal((1, 2), (Hero.ArmorDrMin, Hero.ArmorDrMax));
        Assert.Equal(10, EquipmentRules.ArmorEvasionBonus(3, armor.Augment));
        await Resume();
        Assert.Equal(seal, Hero.EquippedArmor!.Seal);
        Assert.Equal((1, 2), (Hero.ArmorDrMin, Hero.ArmorDrMax));
    }

    [Theory]
    [InlineData(ItemDefinitionId.Kunai, 2, TerrainType.Empty, 1f)]
    [InlineData(ItemDefinitionId.Kunai, 2, TerrainType.Chasm, 1f)]
    [InlineData(ItemDefinitionId.ForceCube, 2, TerrainType.Empty, 3.5831808f)]
    [InlineData(ItemDefinitionId.ForceCube, 2, TerrainType.Chasm, 1f)]
    [InlineData(ItemDefinitionId.ForceCube, 0, TerrainType.Empty, 1f)]
    [InlineData(ItemDefinitionId.Shuriken, 2, TerrainType.Empty, 0f)]
    public async Task EmptyThrowUsesItemDelayUnlessSpecial(string id, int offset, TerrainType tile, float cost)
    {
        Hero.Strength = 10;
        Floor.SetTerrain(Hero.Cell + 1, TerrainType.Empty);
        if (offset > 0) Floor.SetTerrain(Hero.Cell + offset, tile);
        var start = Time;
        var stack = Give(id, 3);
        await Act(HeroIntent.Throw(stack.ItemId, Hero.Cell + offset));
        Assert.Equal(2, stack.Quantity);
        Assert.Equal(cost, Time - start, 5);
    }

    [Theory]
    [InlineData(false, false, 1.728f)]
    [InlineData(true, false, 1f)]
    [InlineData(false, true, 3.456f)]
    [InlineData(true, true, 2f)]
    public async Task KunaiDelayFollowsFirstCollision(bool wall, bool chilled, float cost)
    {
        Hero.Strength = 10;
        var target = Target();
        target.Cell = Hero.Cell + 2;
        Floor.SetTerrain(target.Cell, TerrainType.Empty);
        Floor.SetTerrain(Hero.Cell + 1, wall ? TerrainType.Wall : TerrainType.Empty);
        if (chilled) BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Chill, 8);
        var start = Time;
        // 有墙时点敌人，无遮挡时点其身后。
        await Act(HeroIntent.Throw(Give(ItemDefinitionId.Kunai, 3).ItemId, target.Cell + (wall ? 0 : 1)));
        Assert.Equal(cost, Time - start, 5);
    }

    [Fact]
    public async Task DamageAugmentAndOneMissingStrengthCostTwoWholeTurns()
    {
        Hero.Strength = 15;
        var blade = Give(ItemDefinitionId.Longsword);
        blade.Augment = EquipmentAugment.Damage;
        blade.Identified = false;
        await Act(HeroIntent.Equip(blade.ItemId));
        Target();
        float start = Time;
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal(start + 2f, Time);
        Assert.False(blade.Identified);
    }

    [Fact]
    public async Task FastWeaponRetainsTheStrengthPenaltyWithSpeedAugmentAndFuror()
    {
        Hero.Strength = 13;
        var sai = Give(ItemDefinitionId.Sai);
        sai.Augment = EquipmentAugment.Speed;
        await Act(HeroIntent.Equip(sai.ItemId));
        var ring = Give(ItemDefinitionId.RingFuror);
        ring.Level = 8;
        await Act(HeroIntent.Equip(ring.ItemId));
        Target();
        float start = Time;
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal(.5f * (2f / 3f) * 1.2f / MathF.Pow(1.09051f, 9), Time - start, 5);
    }

    [Fact]
    public async Task FastMovementRetainsTheArmorPenaltyBelowOneSixthOfATurn()
    {
        Hero.Strength = 15;
        await Act(HeroIntent.Equip(Give(ItemDefinitionId.ArmorScale).ItemId));
        var ring = Give(ItemDefinitionId.RingHaste);
        ring.Level = 4;
        await Act(HeroIntent.Equip(ring.ItemId));
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Haste, 10);
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Stamina, 10);
        Floor.SetTerrain(Hero.Cell + 1, TerrainType.Empty);
        float start = Time;
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal(1.2f / (4.5f * MathF.Pow(1.15f, 5)), Time - start, 5);
    }

    [Fact]
    public async Task MissileSplitKeepsAugmentAndChangesTimeAndWear()
    {
        var stack = Bag.FindFirstInBackpackByDefinition(ItemDefinitionId.ThrowingStone)!;
        var stone = Give(ItemDefinitionId.StoneOfAugmentation);
        await Act(HeroIntent.AugmentEquipment(stone.ItemId, stack.ItemId, EquipmentAugment.Speed));
        var mob = Target();
        var start = Time;
        await Act(HeroIntent.Throw(stack.ItemId, mob.Cell));
        Assert.Equal(2f / 3f, Time - start, 4);
        Assert.Equal(100f - (100f / 8f + 0.001f), stack.Durability, 3);
        await Resume();
        Assert.Equal(EquipmentAugment.Speed, Bag.FindInBackpack(stack.ItemId)!.Augment);
        var dropped = Assert.Single(Floor.Items, i => i.MissileSetId == stack.MissileSetId);
        Assert.Equal(EquipmentAugment.Speed, dropped.Augment);
        var path = new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId);
        var doc = JsonNode.Parse(await File.ReadAllTextAsync(path))!;
        var ground = doc["dungeon"]!["floors"]![0]!["items"]!.AsArray().Single(i => (int)i!["itemId"]! == dropped.ItemId)!;
        ground["augment"] = (int)EquipmentAugment.Defense;
        Assert.False(RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).Success);
    }

    [Fact]
    public async Task UpgradeAndTransmutationKeepMissileAugment()
    {
        var stack = Bag.FindFirstInBackpackByDefinition(ItemDefinitionId.ThrowingStone)!;
        await Act(HeroIntent.AugmentEquipment(Give(ItemDefinitionId.StoneOfAugmentation).ItemId,
            stack.ItemId, EquipmentAugment.Damage));
        await Act(HeroIntent.UseItem(Give(ItemDefinitionId.ScrollUpgrade).ItemId, stack.ItemId));
        Assert.Equal(1, stack.Level);
        Assert.Equal(EquipmentAugment.Damage, stack.Augment);
        await Act(HeroIntent.UseItem(Give(ItemDefinitionId.ScrollTransmutation).ItemId, stack.ItemId));
        await Resume();
        var changed = Bag.FindInBackpack(stack.ItemId)!;
        Assert.NotEqual(ItemDefinitionId.ThrowingStone, changed.DefinitionId);
        Assert.Equal(1, changed.Level);
        Assert.Equal(EquipmentAugment.Damage, changed.Augment);
    }

    [Fact]
    public async Task SaveRejectsInvalidValuesAndDefaultsMissingField()
    {
        var item = Give(ItemDefinitionId.ArmorLeather);
        await Act(HeroIntent.AugmentEquipment(Give(ItemDefinitionId.StoneOfAugmentation).ItemId,
            item.ItemId, EquipmentAugment.Defense));
        await Resume();
        var path = new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId);
        var doc = JsonNode.Parse(await File.ReadAllTextAsync(path))!;
        var armor = doc["dungeon"]!["hero"]!["backpack"]!.AsArray().Single(i => (int)i!["itemId"]! == item.ItemId)!;
        Assert.Equal(EquipmentAugment.Defense, Bag.FindInBackpack(item.ItemId)!.Augment);
        foreach (int invalid in new[] { 1, 2, -1, 99 })
        {
            armor["augment"] = invalid;
            Assert.False(RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).Success);
        }
        armor.AsObject().Remove("augment");
        Assert.True(RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).Success);
    }

    [Theory]
    [InlineData(EquipmentAugment.Speed, 2f / 3f)]
    [InlineData(EquipmentAugment.Damage, 5f / 3f)]
    public async Task MeleeDelayUsesEquippedAugment(EquipmentAugment choice, float delay)
    {
        var stone = Give(ItemDefinitionId.StoneOfAugmentation);
        await Act(HeroIntent.AugmentEquipment(stone.ItemId, Hero.EquippedWeapon!.ItemId, choice));
        var enemy = Target();
        var start = Time;
        await Act(HeroIntent.Step(1, 0));
        Assert.True(enemy.Hp < 100);
        Assert.Equal(delay, Time - start, 4);
    }

    [Fact]
    public void ZeroDrArmorStillDrawsItsOwnRoll()
    {
        var rng = new JavaRandomStream(92);
        var reference = new JavaRandomStream(92);
        var hit = CombatRules.RollAttack(rng, new AttackRoll(10, 1, 9, Surprise: true, Invisible: true),
            new DefenseRoll(1, 0, HasArmor: true));
        reference.NormalIntRange(0, 0);
        reference.NormalIntRange(0, 0);
        Assert.Equal(reference.NormalIntRange(1, 9), hit.Damage);
        Assert.Equal(reference.NextFloat(), rng.NextFloat());
    }

    [Fact]
    public void DamageRoundsAfterSurpriseBeforeStrengthWithoutExtraDraws()
    {
        var rng = new JavaRandomStream(123);
        var reference = new JavaRandomStream(123);
        var result = CombatRules.RollAttack(rng, new AttackRoll(10, 1, 5, Hero: true, Surprise: true,
            Invisible: true, ExcessStrength: 5, SurpriseFloor: 1, DamageFactor: 1.5f), new DefenseRoll(1, 0));
        reference.NormalIntRange(0, 0);
        reference.NextFloat();
        reference.NormalIntRange(5, 5);
        reference.NextFloat();
        Assert.Equal(8 + reference.NormalIntRange(0, 5), result.Damage);
        Assert.Equal(reference.NextFloat(), rng.NextFloat());
    }
}
