using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.simulation.combat;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;
using MyShatteredPixelDungeon.Tests.items;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;
using static MyShatteredPixelDungeon.scripts.world.items.WandAndRingRules;

namespace MyShatteredPixelDungeon.Tests.magic;

public sealed class RingLifecycleTests : EquipmentCommandFixture
{
    [Fact]
    public async Task WealthCountersBelongToHeroAndSecondRingHasEquipmentCap()
    {
        var first = await Equip(RingWealth, 6);
        var second = await Equip(RingWealth, 4);
        Assert.Equal(12, ComputeCombinedRingBonus(Bag, RingWealth));
        Assert.Equal(9, WealthProgress.EquipmentBonus(Bag));
        Hero.Wealth = new(1, 0);
        var target = Target();
        target.Hp = 1;
        await Act(HeroIntent.Zap(Give(WandMagicMissile).ItemId, target.Cell));
        Assert.False(target.IsAlive);
        var reward = Assert.Single(Floor.Items, item => item.Cell == target.Cell && item.Level >= 4);
        Assert.True(reward.CursedKnown && !reward.Cursed);
        var progress = Hero.Wealth;
        Assert.NotEqual(new WealthProgress(1, 0), progress);
        await Act(HeroIntent.UnequipRing(1));
        await Act(HeroIntent.UnequipRing(0));
        await Resume();
        Assert.Equal(progress, Hero.Wealth);
        Assert.Contains(Floor.Items, i => i.ItemId == reward.ItemId && i.Level == reward.Level);
        Assert.Same(Hero.Wealth, WealthProgress.Advance(Hero.Wealth, Bag, 1, 15,
            new JavaRandomStream(1), () => throw new InvalidOperationException(), _ => throw new InvalidOperationException()));
        await Act(HeroIntent.Equip(second.ItemId));
        Assert.Equal(progress, Hero.Wealth);
        Assert.Equal(5, WealthProgress.EquipmentBonus(Bag));
        Assert.NotNull(Bag.FindInBackpack(first.ItemId));
    }

    [Fact]
    public async Task WealthRewardsAlwaysUseValidInstances()
    {
        await Equip(RingWealth, 2);
        var drops = new List<ItemInstance>();
        var rng = new JavaRandomStream(1024);
        for (int i = 0; i < 100; i++)
            Hero.Wealth = WealthProgress.Advance(Hero.Wealth, Bag, 1, 15, rng, () => Dungeon.AllocateItemId(Run), drops.Add);
        Assert.Contains(drops, i => i.Definition.Category == ItemCategory.Armor);
        Assert.Contains(drops, i => i.Definition.Category == ItemCategory.Ring);
        Assert.Contains(drops, i => i.Definition.Category == ItemCategory.Weapon);
        Assert.All(drops, i =>
        {
            Assert.True(i.Quantity >= 1 && (i.Definition.Stackable || i.Quantity == 1));
            Assert.False(i.Cursed || WeaponModifierRules.IsCurse(i.Modifier) || i.Glyph?.Grade == GlyphGrade.Curse);
        });
    }

    [Theory]
    [InlineData(false, 21)]
    [InlineData(true, 18)]
    public async Task ResurrectionRestoresKeptMightAfterDispel(bool cursed, int hp)
    {
        var ring = await Equip(RingMight, 0, cursed: cursed);
        Give(Ankh);
        await Act(HeroIntent.UseItem(Give(ScrollAntiMagic).ItemId));
        Assert.True(Hero.MagicImmune);
        Assert.Equal(20, Hero.MaxHp);
        Hero.Hp = 1;
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Bleeding, 15);
        await Act(HeroIntent.Wait());
        Assert.True(Hero.PendingResurrection);
        await Act(HeroIntent.Resurrect(ring.ItemId));
        Assert.False(Hero.MagicImmune);
        Assert.Equal((hp, hp), (Hero.Hp, Hero.MaxHp));
        await Resume();
        Assert.Equal(ring.ItemId, Bag.EquippedRing1!.ItemId);
        Assert.Equal((hp, hp), (Hero.Hp, Hero.MaxHp));
    }

    public static TheoryData<string> Rings => new()
    {
        RingAccuracy, RingArcana, RingElements, RingEnergy, RingEvasion, RingForce,
        RingFuror, RingHaste, RingMight, RingSharpshooting, RingTenacity, RingWealth
    };

    private async Task<ItemInstance> Equip(string id, int level, bool identified = true, bool cursed = false)
    {
        var ring = ItemInstance.Create(Dungeon.AllocateItemId(Run), id, 1, level, identified, cursed);
        Assert.True(Bag.TryCollect(ring));
        await Act(HeroIntent.Equip(ring.ItemId));
        return ring;
    }

    [Theory]
    [MemberData(nameof(Rings))]
    public async Task DualRingEffectsFollowSlotsAcrossResumeAndRemoval(string id)
    {
        Hero.MaxHp = Hero.Hp = 20;
        var first = await Equip(id, 1);
        Check(2);
        var second = await Equip(id, 2);
        Check(5);
        var view = Dungeon.BuildViewSnapshot().Hero;
        Assert.Contains("合计", view.EquippedRing1!.StatSummaryZh);
        Assert.Contains("合计", view.EquippedRing2!.StatSummaryZh);
        await Resume();
        Assert.Equal(first.ItemId, Hero.EquippedRing1!.ItemId);
        Assert.Equal(second.ItemId, Hero.EquippedRing2!.ItemId);
        Check(5);
        await Act(HeroIntent.UnequipRing(0));
        Check(3);
        Assert.DoesNotContain("合计", Dungeon.BuildViewSnapshot().Hero.EquippedRing2!.StatSummaryZh);
        await Act(HeroIntent.UnequipRing(1));
        Check(0);
        Assert.NotNull(Bag.FindInBackpack(second.ItemId));
        Assert.NotNull(Bag.FindInBackpack(first.ItemId));

        void Check(int bonus)
        {
            Assert.Equal(bonus, ComputeCombinedRingBonus(Bag, id));
            static float Power(float factor, int n) => (float)Math.Pow(factor, n);
            switch (id)
            {
                case RingAccuracy: Assert.Equal(Power(1.3f, bonus), ComputeAccuracyMultiplier(Bag)); break;
                case RingArcana: Assert.Equal(Power(1.175f, bonus), ComputeArcanaPowerMultiplier(Bag)); break;
                case RingElements: Assert.Equal(Power(.825f, bonus), ComputeElementsPowerMultiplier(Bag)); break;
                case RingEnergy: Assert.Equal(Power(1.175f, bonus), ComputeEnergyRechargeMultiplier(Bag)); break;
                case RingEvasion: Assert.Equal(Power(1.125f, bonus), ComputeEvasionMultiplier(Bag)); break;
                case RingForce:
                    Assert.Equal((bonus, bonus * 3), ComputeForceArmedBonusRange(Bag, 5));
                    if (bonus > 0) Assert.Equal(4 + bonus, ComputeForceUnarmedRange(Bag, 15).Min);
                    break;
                case RingFuror: Assert.Equal(Power(1.09051f, bonus), ComputeFurorAttackSpeedMultiplier(Bag)); break;
                case RingHaste: Assert.Equal(Power(1.15f, bonus), ComputeHasteSpeedMultiplier(Bag)); break;
                case RingMight:
                    Assert.Equal(15 + bonus, Hero.EffectiveStrength);
                    Assert.Equal((int)MathF.Floor(20 * Power(1.05f, bonus) + .5f), Hero.MaxHp);
                    Assert.Equal(20, Hero.Hp);
                    break;
                case RingSharpshooting:
                    Assert.Equal(bonus, ComputeSharpshootingLevelBonus(Bag));
                    Assert.Equal(Power(1.25f, bonus), ComputeSharpshootingDurabilityMultiplier(Bag));
                    break;
                case RingTenacity:
                    Assert.Equal((float)Math.Pow(.85f, bonus * .5f), ComputeTenacityDamageMultiplier(Bag, 10, 20));
                    break;
                case RingWealth: Assert.Equal(Power(1.2f, bonus), ComputeWealthDropMultiplier(Bag)); break;
                default: Assert.Fail(id); break;
            }
        }
    }

    [Theory]
    [MemberData(nameof(Rings))]
    public async Task BoundPairRejectsReplacementAndRemovalWithoutSpendingTime(string id)
    {
        var first = await Equip(id, 0, cursed: true);
        var second = await Equip(id, 1, cursed: true);
        var time = Time;
        var refused = await Equip(id, 4);
        await Act(HeroIntent.UnequipRing(0));
        await Act(HeroIntent.UnequipRing(1));
        Assert.Equal(time, Time);
        Assert.Same(first, Hero.EquippedRing1);
        Assert.Same(second, Hero.EquippedRing2);
        Assert.Same(refused, Bag.FindInBackpack(refused.ItemId));
        Assert.Equal(-3, ComputeCombinedRingBonus(Bag, id));
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.MagicImmune, 1);
        Assert.Equal(0, ComputeCombinedRingBonus(Bag, id));
        Assert.False(HasEquippedRing(Bag, id));
        await Act(HeroIntent.Wait());
        Assert.Equal(-3, ComputeCombinedRingBonus(Bag, id));
    }

    [Fact]
    public async Task UpgradeKeepsUnknownRingHiddenUntilIdentified()
    {
        var ring = ItemInstance.Create(Dungeon.AllocateItemId(Run), RingAccuracy, 1, 2, false, false);
        Assert.True(Bag.TryCollect(ring));
        var gem = ring.FormatDisplayNameZh(Bag.Identification);
        await Act(HeroIntent.UseItem(Give(ScrollUpgrade).ItemId, ring.ItemId));
        await Resume();
        Assert.Equal(3, Bag.FindInBackpack(ring.ItemId)!.Level);
        Assert.False(Bag.IsTypeIdentified(RingAccuracy));
        var view = Dungeon.BuildViewSnapshot().Hero.Backpack.Single(i => i.ItemId == ring.ItemId);
        Assert.Equal((gem, false, false, 0), (view.DisplayNameZh, view.Identified, view.CursedKnown, view.Level));
        await Act(HeroIntent.UseItem(Give(ScrollIdentify).ItemId, ring.ItemId));
        view = Dungeon.BuildViewSnapshot().Hero.Backpack.Single(i => i.ItemId == ring.ItemId);
        Assert.True(view.TypeIdentified && view.FullyIdentified);
        Assert.Equal(3, view.Level);
    }

    [Fact]
    public async Task ThiefsIntuitionLearnsTypeOnEquipAndOnlyIdentifiesWornInstanceAtHalfALevel()
    {
        Hero.Warrior = Hero.Warrior with
        {
            Replacements = System.Collections.Immutable.ImmutableDictionary<WarriorTalent, string>.Empty
                .Add(WarriorTalent.VeteransIntuition, "thiefs_intuition"),
            Ranks = Hero.Warrior.Ranks.Add(WarriorTalent.VeteransIntuition, 1)
        };
        var other = ItemInstance.Create(Dungeon.AllocateItemId(Run), RingHaste, 1, 4, false, false);
        Assert.True(Bag.TryCollect(other));
        Assert.False(Bag.IsTypeIdentified(RingHaste));
        var ring = await Equip(RingHaste, 2, identified: false);
        Assert.True(Bag.IsTypeIdentified(RingHaste));
        Assert.False(ring.Identified);
        Assert.Contains("典型", Dungeon.BuildViewSnapshot().Hero.EquippedRing1!.StatSummaryZh);
        var mob = Target();
        mob.Hp = 1;
        mob.ExpReward = 5;
        await Act(HeroIntent.Step(1, 0));
        Assert.True(ring.Identified);
        Assert.False(other.Identified);
        Assert.Equal(1, other.UsesLeftToId);
    }

    [Fact]
    public async Task TransmutationResetsDiscoveryAndRemovesMightWhileKeepingTheSlot()
    {
        var ring = await Equip(RingMight, 2);
        Assert.Equal(18, Hero.EffectiveStrength);
        await Act(HeroIntent.UseItem(Give(ScrollTransmutation).ItemId, ring.ItemId));
        Assert.NotEqual(RingMight, ring.DefinitionId);
        Assert.Equal(15, Hero.EffectiveStrength);
        Assert.Equal(20, Hero.MaxHp);
        Assert.False(Bag.IsTypeIdentified(ring.DefinitionId));
        Assert.False(ring.Identified);
        Assert.Equal(1, ring.UsesLeftToId);
        await Resume();
        Assert.Equal(ring.ItemId, Hero.EquippedRing1!.ItemId);
        Assert.False(Dungeon.BuildViewSnapshot().Hero.EquippedRing1!.TypeIdentified);
    }

    [Fact]
    public void ForceIsRoundedSeparatelyBeforeArmorAndCannotBypassIt()
    {
        var rng = new JavaRandomStream(3041);
        var hit = new AttackRoll(100, 2, 2, Force: (3, 3), ForceFactor: 1.5f);
        Assert.Equal(1, CombatRules.RollAttack(rng, hit, new DefenseRoll(0, 6, DrMin: 6)).Damage);
        Assert.Equal(0, CombatRules.RollAttack(rng, hit, new DefenseRoll(0, 8, DrMin: 8)).Damage);
        Assert.Equal(0, CombatRules.RollAttack(rng, hit with { Force = (-2,-2) }, new DefenseRoll(0, 0)).Damage);
    }
}
