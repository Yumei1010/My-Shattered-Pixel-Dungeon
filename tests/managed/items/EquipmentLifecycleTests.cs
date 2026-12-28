#if DEBUG
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.items;

// 以清单行为条目为参数，测试报告保留每条 ID。各物品专有触发另见对应专项。
public sealed class EquipmentLifecycleTests : EquipmentCommandFixture
{
    public static IEnumerable<object[]> PrimaryCases =>
        EquipmentCatalogTests.Entries("playable_entries").Select(row => new object[] { row.GetProperty("id").GetString()! });

    private HeroSnapshot View => Dungeon.BuildViewSnapshot().Hero;
    private ItemSnapshot InBag(int id) => Assert.Single(View.Backpack, item => item.ItemId == id);

    [Theory]
    [MemberData(nameof(PrimaryCases))]
    public async Task PrimaryItem(string id)
    {
        switch (id)
        {
            case BrokenSeal:
            case "broken_seal__glyph":
                await Seal(id != BrokenSeal);
                break;
            case SpiritBow:
                await Bow();
                break;
            default:
                if (ItemCatalog.Get(id).Category == ItemCategory.MissileWeapon) await Missile(id);
                else await Wearable(id);
                break;
        }
    }

    public static IEnumerable<object[]> ModifierCases =>
        EquipmentCatalogTests.Entries("equipment_modifiers").Select(row => new object[]
        {
            row.GetProperty("id").GetString()!,
            row.GetProperty("kind").GetString()!.StartsWith("armor_", StringComparison.Ordinal),
            Enum.Parse<GlyphGrade>(row.GetProperty("rarity_tier").GetString()!, true)
        });

    [Theory]
    [MemberData(nameof(ModifierCases))]
    public async Task ModifierVisibilityAndOwnership(string id, bool armor, GlyphGrade grade)
    {
        bool cursed = grade == GlyphGrade.Curse;
        var item = ItemInstance.Create(Dungeon.AllocateItemId(Run), armor ? ArmorPlate : Greatsword, 1, 0, false, cursed);
        if (armor) item.Glyph = new(id, grade);
        else item.Modifier = new(id);
        Assert.True(Bag.TryCollect(item));
        var prefix = armor ? ArmorGlyphRules.Prefix(item.Glyph!) : WeaponModifierRules.Prefix(item.Modifier!);
        var before = InBag(item.ItemId);
        Assert.Equal(!cursed, before.DisplayNameZh.Contains(prefix, StringComparison.Ordinal));
        Assert.Equal(cursed ? null : id, before.Glyph?.Id ?? before.Modifier?.Id);
        await Act(HeroIntent.Equip(item.ItemId));
        ItemSnapshot Worn() => (armor ? View.EquippedArmor : View.EquippedWeapon)!;
        var equipped = Worn();
        Assert.Equal(item.ItemId, equipped.ItemId);
        Assert.Equal(id, equipped.Glyph?.Id ?? equipped.Modifier?.Id);
        Assert.Contains(prefix, equipped.DisplayNameZh);
        await Resume();
        Assert.Equal(equipped, Worn());
        var time = Time;
        await Act(armor ? HeroIntent.UnequipArmor() : HeroIntent.UnequipWeapon());
        if (cursed)
        {
            Assert.Equal(time, Time);
            Assert.Equal(equipped, Worn());
        }
        else
        {
            var returned = InBag(item.ItemId);
            Assert.Equal(id, returned.Glyph?.Id ?? returned.Modifier?.Id);
            Assert.Null(armor ? View.EquippedArmor : View.EquippedWeapon);
        }
    }

    [Theory]
    [InlineData(MagesStaff)]
    [InlineData(Pickaxe)]
    public Task SecondaryMeleeItem(string id) => Wearable(id);

    public static IEnumerable<object[]> UnidentifiedTiming()
    {
        foreach (string id in new[] { Longsword, ArmorScale })
        {
            // 原版 4.0.4 逐档试穿或试砍。需求 16，差 4 点起会跨过两个整回合。
            float[] costs = [1, 1.2f, 1.44f, 1.728f, 2.0736f, 2.48832f, 2.985984f];
            for (int gap = 0; gap < costs.Length; gap++)
                yield return [id, 16 - gap, 0, costs[gap]];
            // 每个降需门槛的前一级仍超力 1 点，装备栏始终显示 16?。
            foreach (var (level, strength) in new[] { (1, 15), (3, 14), (6, 13), (10, 12), (15, 11) })
            {
                if (level > 1) yield return [id, strength, level - 1, 1.2f];
                yield return [id, strength, level, 1f];
            }
        }
    }

    [Theory]
    [MemberData(nameof(UnidentifiedTiming))]
    public async Task UnidentifiedGearUsesActualLevelForActionTime(string id, int strength, int level, float cost)
    {
        Hero.Strength = strength;
        var item = ItemInstance.Create(Dungeon.AllocateItemId(Run), id, 1, level, false, false);
        Assert.True(Bag.TryCollect(item));
        float equipStart = Time;
        await Act(HeroIntent.Equip(item.ItemId));
        Assert.Equal(equipStart + 2, Time);
        Assert.DoesNotContain(Dungeon.BuildViewSnapshot().RecentLogs, line => line.Contains("力量不足"));
        bool weapon = id == Longsword;
        int origin = Hero.Cell;
        if (weapon) Target();
        else Floor.SetTerrain(origin + 1, TerrainType.Empty);

        float start = Time;
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal(weapon ? origin : origin + 1, Hero.Cell);
        Assert.Equal(cost, Time - start, 4);
        var worn = (weapon ? View.EquippedWeapon : View.EquippedArmor)!;
        Assert.Equal(item.ItemId, worn.ItemId);
        Assert.False(worn.Identified);
        Assert.Equal(0, worn.Level);
        Assert.Equal(16, worn.StrReq);
    }

    [Theory]
    [InlineData(Greatsword)]
    [InlineData(ArmorPlate)]
    public async Task ChangingGearPaysForRemovalAndEquipWithoutEncumbrance(string id)
    {
        Hero.Strength = 10;
        var item = Give(id);
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Chill, 3);
        float start = Time;
        await Act(HeroIntent.Equip(item.ItemId));
        Assert.Equal(2f / .7f, Time - start, 5);
        BuffRules.RemoveBuff(Hero.Buffs, BuffKind.Chill);
        start = Time;
        await Act(id == Greatsword ? HeroIntent.UnequipWeapon() : HeroIntent.UnequipArmor());
        Assert.Equal(1f, Time - start, 5);
        await Act(HeroIntent.Equip(item.ItemId));
        Assert.Equal(2f, Time - start, 5);
    }

    [Theory]
    [InlineData(Longsword, 14, 2, 6f)]
    [InlineData(ArmorScale, 14, 2, 6f)]
    [InlineData(Scimitar, 14, 0, 4f)]
    public async Task FiveActionsReachAnExactTurnWithoutRoundingEachStep(string id, int strength, int level, float total)
    {
        Hero.Strength = strength;
        var item = Give(id);
        item.Level = level;
        await Act(HeroIntent.Equip(item.ItemId));
        if (id == ArmorScale) Floor.SetTerrain(Hero.Cell + 1, TerrainType.Empty);
        else
        {
            var target = Target();
            target.MaxHp = target.Hp = 400;
        }
        float start = Time;
        for (var i = 1; i <= 5; i++)
        {
            await Act(HeroIntent.Step(id == ArmorScale && i % 2 == 0 ? -1 : 1, 0));
            Assert.Equal(total * i / 5, Time - start, 5);
        }
        Assert.Equal(0f, Time % 1f);
    }

    private async Task Wearable(string id)
    {
        if (ClassArmorRules.IsClassArmor(id)) await StartHero(id.Split('_')[0]);
        if (id == MirrorSword) await StartHero("duelist");
        var item = id == MirrorSword
            ? VaultMirrorRules.CreateWeapon("duelist", Dungeon.AllocateItemId(Run), new JavaRandomStream(456)) : Give(id);
        if (id == MirrorSword) Assert.True(Bag.TryCollect(item));
        int itemId = item.ItemId;
        bool armor = item.Definition.Category == ItemCategory.Armor;
        var original = armor ? Hero.EquippedArmor! : Hero.EquippedWeapon!;
        var unequip = armor ? HeroIntent.UnequipArmor() : HeroIntent.UnequipWeapon();
        ItemSnapshot Worn() => (armor ? View.EquippedArmor : View.EquippedWeapon)!;
        item.Cursed = true;
        int baseLevel = item.Level;
        var before = InBag(itemId);
        Assert.True(before.Equippable && before.Upgradable);
        Assert.True(before.StrReq > 0 && before.SpriteRect.Width > 0);
        Hero.Strength = before.StrReq - 1;
        await Act(HeroIntent.Equip(itemId));
        Assert.Equal(itemId, Worn().ItemId);
        Assert.True(Worn().Cursed);
        int Encumbrance() => armor
            ? EquipmentRules.ComputeArmorEncumbrance(item.Definition, item.EquipmentLevel, Hero.EffectiveStrength)
            : EquipmentRules.ComputeWeaponEncumbrance(item.Definition, item.EquipmentLevel, Hero.EffectiveStrength);
        Assert.Equal(1, Encumbrance());
        var time = Time;
        await Act(unequip);
        await Act(HeroIntent.Equip(original.ItemId));
        Assert.Equal(time, Time);
        Assert.Equal(itemId, Worn().ItemId);
        await Act(HeroIntent.UseItem(Give(ScrollUpgrade).ItemId, itemId));
        Assert.Equal(baseLevel + 1, Worn().Level);
        Assert.False(Worn().Cursed);
        Hero.Strength = Worn().StrReq;
        Assert.Equal(0, Encumbrance());
        var upgraded = Worn();
        var stats = upgraded.EquipmentStats!;
        Assert.Equal(armor ? Hero.ArmorDrMin : Hero.WeaponMin, stats.Minimum);
        Assert.Equal(armor ? Hero.ArmorDrMax : Hero.WeaponMax, stats.Maximum);
        Assert.True(stats.Maximum > before.EquipmentStats!.Maximum);
        await Resume();
        Assert.Equal(upgraded, Worn());
        if (!armor)
        {
            var mob = Target();
            await Act(HeroIntent.MoveTo(mob.Cell));
            Assert.True(mob.Hp < 100);
        }
        await Act(unequip);
        Assert.Equal(baseLevel + 1, InBag(itemId).Level);
        Assert.Null(armor ? Hero.EquippedArmor : Hero.EquippedWeapon);
    }

    private async Task Missile(string id)
    {
        var stack = id == ThrowingStone ? Bag.Backpack.Single(i => i.DefinitionId == id) : Give(id, 3);
        int itemId = stack.ItemId;
        var before = InBag(itemId);
        Assert.True(before.Throwable && before.QuickSlottable && before.DefaultThrowAction);
        Assert.False(before.Equippable);
        Assert.True(before.StrReq > 0 && before.SpriteRect.Width > 0);
        Hero.Strength = before.StrReq - 1;
        Assert.Equal(1, EquipmentRules.ComputeMissileEncumbrance(stack.Definition, 0, Hero.EffectiveStrength));
        Hero.Strength++;
        Assert.True(EquipmentRules.CanMissileSurpriseAttack(stack.Definition, 0, Hero.EffectiveStrength));
        await Act(HeroIntent.BindQuickSlot(3, itemId));
        Assert.True(View.QuickSlots[3].RequiresAim);
        var time = Time;
        int next = Dungeon.NextItemId;
        await Act(HeroIntent.Throw(itemId, -1));
        Assert.Equal(time, Time);
        Assert.Equal(next, Dungeon.NextItemId);
        Assert.Equal(3, stack.Quantity);
        var mob = Target();
        BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Paralysis, 5);
        float wear = EquipmentRules.MissileWear(stack.Definition, 0, Bag, false);
        await Act(HeroIntent.Throw(itemId, mob.Cell));
        Assert.Equal(2, stack.Quantity);
        Assert.Equal(wear >= 100 ? 100 : 100 - wear, stack.Durability, 3);
        string recovered = DartRules.IsTipped(id) && wear >= 100 ? Dart : id;
        await Resume();
        Assert.Equal(2, InBag(itemId).Quantity);
        Assert.Equal(itemId, View.QuickSlots[3].ItemId);
        Assert.Equal(stack.Durability, Bag.FindInBackpack(itemId)!.Durability);
        var loose = Floor.Items.Select(i => i.ToItemInstance())
            .Concat(Floor.Mobs.Values.SelectMany(m => m.StuckMissiles))
            .Concat(Floor.ReturningBoomerangs.Select(b => b.Item));
        var single = Assert.Single(loose, i => i.ItemId == next);
        Assert.Equal(recovered, single.DefinitionId);
        Assert.Equal(1, single.Quantity);
        Assert.Equal(100f, single.Durability);

        if (id == HeavyBoomerang)
        {
            for (int i = 0; i < ReturningBoomerang.FlightTicks && Floor.ReturningBoomerangs.Count > 0; i++)
                await Act(HeroIntent.Wait());
            Assert.Empty(Floor.ReturningBoomerangs);
        }
        else
        {
            // 位移飞镖会送走敌人。复位到邻格只为构造可击杀的目标，掉落与拾取仍走正式动作。
            var survivor = Floor.Mobs[mob.ActorId];
            survivor.Cell = Hero.Cell + 1;
            survivor.Hp = 1;
            await Act(HeroIntent.MoveTo(survivor.Cell));
            var ground = Assert.Single(Floor.Items, i => i.ItemId == next);
            await Act(HeroIntent.MoveTo(ground.Cell));
            Assert.DoesNotContain(Floor.Items, i => i.ItemId == next);
        }
        Assert.Equal(recovered == id ? 3 : 2, InBag(itemId).Quantity);
        if (recovered != id) Assert.Equal(1, InBag(next).Quantity);
        Assert.Equal(itemId, View.QuickSlots[3].ItemId);
        Assert.Equal(stack.Durability, Bag.FindInBackpack(itemId)!.Durability);
    }

    private async Task Seal(bool inscribed)
    {
        var armor = Hero.EquippedArmor!;
        int sealId = armor.Seal!.ItemId;
        if (inscribed)
        {
            Hero.Level = 8;
            Hero.Warrior = Hero.Warrior with { Ranks = Hero.Warrior.Ranks.Add(WarriorTalent.RunicTransference, 1) };
            armor.Glyph = new(ArmorGlyphRules.Swiftness, GlyphGrade.Common);
        }
        var glyph = armor.Glyph;
        await Act(HeroIntent.Detach(armor.ItemId));
        Assert.Equal(glyph, InBag(sealId).Glyph);
        Assert.Null(armor.Glyph);
        await Act(HeroIntent.UseItem(Give(ScrollUpgrade).ItemId, sealId));
        Assert.False(InBag(sealId).Upgradable);
        await Resume();
        Assert.Equal(glyph, InBag(sealId).Glyph);
        await Act(HeroIntent.Affix(sealId, armor.ItemId));
        Assert.Equal(glyph, View.EquippedArmor!.Glyph);
        Assert.Equal(new SealLink(sealId, 1), View.EquippedArmor.Seal);
        Assert.Null(Bag.FindOwnedAnywhere(sealId));
        float time = Time;
        await Act(HeroIntent.Affix(sealId, armor.ItemId));
        Assert.Equal(time, Time);
    }

    private async Task Bow()
    {
        await StartHero("huntress");
        var bow = Assert.Single(View.Backpack, i => i.CanShoot);
        int next = Dungeon.NextItemId;
        float time = Time;
        await Act(HeroIntent.Shoot(bow.ItemId, Hero.Cell));
        Assert.Equal(time, Time);
        var mob = Target();
        await Act(HeroIntent.Shoot(bow.ItemId, mob.Cell));
        Assert.True(mob.Hp < 100);
        await Resume();
        Assert.Equal(bow, InBag(bow.ItemId));
        Assert.Equal(next, Dungeon.NextItemId);
        Assert.Equal(bow.ItemId, View.QuickSlots[0].ItemId);
    }
}
#endif
