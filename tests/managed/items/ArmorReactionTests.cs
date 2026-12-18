using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.simulation.combat;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;
using Xunit;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class ArmorReactionTests : EquipmentCommandFixture
{
    private ItemInstance Armor => Hero.EquippedArmor!;

    private async Task EquipArcana()
    {
        var ring = Give(ItemDefinitionId.RingArcana);
        ring.Level = 11;
        await Act(HeroIntent.Equip(ring.ItemId));
        Assert.Same(ring, Hero.EquippedRing1);
    }

    [Theory]
    [InlineData(ArmorGlyphRules.Potential, 1, 6)]
    [InlineData(ArmorGlyphRules.Affection, 2, 10)]
    [InlineData(ArmorGlyphRules.Thorns, 2, 12)]
    public void OnHitMatchesChanceAndDrawsOnce(string id, int numerator, int denominator)
    {
        var mob = Target();
        var wand = Give(ItemDefinitionId.WandMagicMissile);
        var rng = new JavaRandomStream(30207);
        var reference = new JavaRandomStream(30207);
        Armor.Glyph = new(id, id == ArmorGlyphRules.Potential ? GlyphGrade.Common : GlyphGrade.Rare);
        foreach (int level in new[] { 0, 2, 8 })
        {
            Armor.Level = level;
            for (int i = 0; i < 128; i++)
            {
                wand.CurCharges = 0;
                mob.Buffs.Clear();
                var expected = reference.NextFloat() < (level + numerator) / (float)(level + denominator);
                Assert.Equal(7, ArmorGlyphEffects.OnHit(rng, Hero, mob, default, default, 7));
                var triggered = id switch
                {
                    ArmorGlyphRules.Potential => wand.CurCharges == 1,
                    ArmorGlyphRules.Affection => BuffRules.IsCharmedBy(mob.Buffs, Hero.ActorId.Value),
                    _ => BuffRules.GetBuff(mob.Buffs, BuffKind.Bleeding)?.Remaining == 4 + level
                };
                Assert.Equal(expected, triggered);
            }
        }
        Assert.Equal(reference.NextFloat(), rng.NextFloat());
    }

    [Fact]
    public async Task PotentialChargesAllWandsWithFractionAndCap()
    {
        await EquipArcana();
        var a = Give(ItemDefinitionId.WandMagicMissile);
        var b = Give(ItemDefinitionId.WandFireblast);
        a.CurCharges = 0;
        b.CurCharges = b.MaxCharges - 1;
        Armor.Glyph = new(ArmorGlyphRules.Potential, GlyphGrade.Common);
        var rng = new JavaRandomStream(1);
        ArmorGlyphEffects.OnHit(rng, Hero, Target(), default, default, 0);
        Assert.Equal(1, a.CurCharges);
        Assert.Equal(MathF.Pow(1.175f, 12) / 6f - 1f, a.PartialCharge, 5);
        Assert.Equal(b.MaxCharges, b.CurCharges);
        Assert.Equal(0f, b.PartialCharge);
        await Resume();
        Assert.Equal(a.PartialCharge, Bag.FindInBackpack(a.ItemId)!.PartialCharge);
    }

    [Theory]
    [InlineData(0, 20, 5)]
    [InlineData(10, 20, 9)]
    [InlineData(20, 20, 13)]
    [InlineData(40, 20, 17)]
    public void StoneCannotMissAndReducesBeforeArmor(int accuracy, int evasion, int expected)
    {
        Armor.Glyph = new(ArmorGlyphRules.Stone, GlyphGrade.Uncommon);
        var rng = new JavaRandomStream(30208);
        var result = ArmorGlyphEffects.RollAgainstHero(rng, Hero, Target(),
            new AttackRoll(accuracy, 20, 20), new DefenseRoll(evasion, 3, DrMin: 3));
        Assert.True(result.Hit);
        Assert.Equal(expected - 3, result.Damage);
    }

    [Fact]
    public void MissDoesNotTriggerAndStoneRespectsCombatMultipliers()
    {
        var mob = Target();
        Armor.Glyph = new(ArmorGlyphRules.Thorns, GlyphGrade.Rare);
        var rng = new JavaRandomStream(123);
        var reference = new JavaRandomStream(123);
        Assert.False(ArmorGlyphEffects.RollAgainstHero(rng, Hero, mob,
            new AttackRoll(0, 5, 5), new DefenseRoll(10, 0)).Hit);
        reference.NextFloat(0);
        reference.NextFloat(10);
        Assert.Equal(reference.NextFloat(), rng.NextFloat());
        Armor.Glyph = new(ArmorGlyphRules.Stone, GlyphGrade.Uncommon);
        Assert.Equal(9, ArmorGlyphEffects.OnHit(rng, Hero, mob,
            new AttackRoll(10, 20, 20, 1.25f), new DefenseRoll(20, 0, 1.25f), 20));
    }

    [Theory]
    [InlineData(ArmorGlyphRules.Affection, BuffKind.Charm)]
    [InlineData(ArmorGlyphRules.Thorns, BuffKind.Bleeding)]
    public async Task EnemyAttackAppliesAndPersistsReaction(string glyph, BuffKind kind)
    {
        await EquipArcana();
        Armor.Glyph = new(glyph, GlyphGrade.Rare);
        var mob = Target();
        mob.AiState = MobAiState.Hunting;
        mob.TargetCell = Hero.Cell;
        mob.AttackSkill = 10000;
        mob.IsPassiveNpc = mob.IsHiddenMimic = false;
        await Act(HeroIntent.Wait());
        var effect = BuffRules.GetBuff(mob.Buffs, kind);
        Assert.NotNull(effect);
        await Resume();
        var restored = Floor.Mobs[mob.ActorId];
        Assert.Equal(effect.Remaining, BuffRules.GetBuff(restored.Buffs, kind)!.Remaining);
        if (kind != BuffKind.Charm) return;
        Assert.True(BuffRules.IsCharmedBy(restored.Buffs, Hero.ActorId.Value));
        var before = effect.Remaining;
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal(before - 6f, BuffRules.GetBuff(restored.Buffs, kind)!.Remaining);
    }

    [Fact]
    public async Task CamouflageRoundsHalfUpAndDoesNotShortenExistingInvisibility()
    {
        Armor.Glyph = new(ArmorGlyphRules.Camouflage, GlyphGrade.Uncommon);
        Armor.Level = 1;
        Floor.SetTerrain(Hero.Cell + 1, TerrainType.HighGrass);
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal(3f, BuffRules.GetBuff(Hero.Buffs, BuffKind.Invisibility)!.Remaining);
        await Resume();
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Invisibility, 12);
        Floor.SetTerrain(Hero.Cell + 1, TerrainType.HighGrass);
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal(11f, BuffRules.GetBuff(Hero.Buffs, BuffKind.Invisibility)!.Remaining);
    }

    [Fact]
    public async Task BrimstoneStopsIgnitionAndExistingBurns()
    {
        Armor.Glyph = new(ArmorGlyphRules.Brimstone, GlyphGrade.Uncommon);
        var hp = Hero.Hp;
        BuffRules.ApplyBurning(Hero.Buffs);
        await Act(HeroIntent.Wait());
        Assert.Equal(hp, Hero.Hp);
        Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.Burning));
        var potion = Give(ItemDefinitionId.PotionLiquidFlame);
        await Act(HeroIntent.Throw(potion.ItemId, Hero.Cell + 1));
        Assert.Null(Bag.FindInBackpack(potion.ItemId));
        Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.Burning));
        Assert.Equal(0, Hero.Warrior.Barrier);
        Armor.Glyph = null;
        await Act(HeroIntent.Throw(Give(ItemDefinitionId.PotionLiquidFlame).ItemId, Hero.Cell + 1));
        Assert.True(BuffRules.HasBuff(Hero.Buffs, BuffKind.Burning));
    }

    [Fact]
    public async Task CharmExpiresOnSecondHitAndBurningShieldDecays()
    {
        var mob = Target();
        BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Charm, 10f, Hero.ActorId.Value);
        BuffRules.RecoverCharm(mob.Buffs);
        Assert.Equal(5f, BuffRules.GetBuff(mob.Buffs, BuffKind.Charm)!.Remaining);
        BuffRules.RecoverCharm(mob.Buffs);
        Assert.False(BuffRules.IsCharmedBy(mob.Buffs, Hero.ActorId.Value));
        Hero.Warrior = Hero.Warrior with { BarrierFromGlyph = true, Barrier = 1, Decay = 0.96f };
        WarriorRules.Tick(Hero, false, true);
        Assert.Equal(0, Hero.Warrior.Barrier);
        Assert.False(Hero.Warrior.BarrierFromGlyph);
        await Resume();
        Assert.Equal(0f, Hero.Warrior.Decay);
    }

    [Fact]
    public async Task BrimstoneArcanaBarrierCapsAndSurvivesSave()
    {
        await EquipArcana();
        Armor.Glyph = new(ArmorGlyphRules.Brimstone, GlyphGrade.Uncommon);
        var rng = new JavaRandomStream(5);
        for (int i = 0; i < 8; i++)
            Assert.False(ArmorGlyphEffects.TryIgnite(Hero, rng));
        var cap = (int)MathF.Floor(8f * (MathF.Pow(1.175f, 12) - 1f) + 0.5f);
        Assert.Equal(cap, Hero.Warrior.Barrier);
        Assert.False((Hero.Warrior with { BarrierFromGlyph = false }).Valid(Hero.Level));
        await Resume();
        Assert.Equal(cap, Hero.Warrior.Barrier);
        Assert.True(Hero.Warrior.BarrierFromGlyph);
        Hero.Warrior = Hero.Warrior with { Cooldown = 10 };
        Assert.Equal(0, WarriorRules.Absorb(Hero, cap));
        Assert.False(Hero.Warrior.BarrierFromGlyph);
        await Resume();
        Assert.Equal(0, Hero.Warrior.Barrier);
    }
}
