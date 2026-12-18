using System.Text.Json.Nodes;
using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.simulation.combat;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;
using Xunit;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class ArmorDefenseTests : EquipmentCommandFixture
{
    private ItemInstance Armor => Hero.EquippedArmor!;

    private async Task BoostArcana()
    {
        var ring = Give(ItemDefinitionId.RingArcana);
        ring.Level = 11;
        await Act(HeroIntent.Equip(ring.ItemId));
    }

    private MobState Attacker()
    {
        var mob = Target();
        mob.AiState = MobAiState.Hunting;
        mob.TargetCell = Hero.Cell;
        mob.AttackSkill = 10000;
        mob.DamageMin = mob.DamageMax = 12;
        mob.IsHiddenMimic = mob.IsPassiveNpc = false;
        return mob;
    }

    [Fact]
    public async Task ObfuscationReducesSleepingAndWanderingDetectionButDoesNotHideFromHunter()
    {
        Armor.Glyph = new(ArmorGlyphRules.Obfuscation, GlyphGrade.Common);
        Armor.Level = 3;
        Assert.Equal(1f / 6f, ArmorGlyphEffects.DetectionChance(Hero, 4, true));
        Assert.Equal(1f / 4f, ArmorGlyphEffects.DetectionChance(Hero, 4, false));
        var mob = Attacker();
        Assert.True(_arch.Context.GetModel<ActorModel>()!.TryGetEntry(mob.ActorId, out var entry));
        var next = entry.Time;
        await Act(HeroIntent.Wait());
        if (Time <= next) await Act(HeroIntent.Wait());
        Assert.True(Time > next);
        Assert.True(Hero.Hp < 100, $"First attack at {next}, clock {Time}, saw hero {mob.SawHeroLastTurn}.");
        Assert.True(mob.SawHeroLastTurn);
    }

    [Fact]
    public async Task ObfuscationCanKeepAdjacentMobAsleep()
    {
        await BoostArcana();
        Armor.Glyph = new(ArmorGlyphRules.Obfuscation, GlyphGrade.Common);
        Armor.Level = 12;
        var mob = Target();
        await Act(HeroIntent.Wait());
        Assert.Equal(MobAiState.Sleeping, mob.AiState);
        Assert.False(mob.SawHeroLastTurn);
    }

    [Fact]
    public async Task EntanglementBlocksTriggeringBlowAndEndsOnMovement()
    {
        await BoostArcana();
        Armor.Glyph = new(ArmorGlyphRules.Entanglement, GlyphGrade.Uncommon);
        var rng = new JavaRandomStream(123);
        var result = ArmorGlyphEffects.RollAgainstHero(rng, Hero, Target(),
            new AttackRoll(10, 12, 12, Surprise: true, Invisible: true), new DefenseRoll(0, 2, DrMin: 2), depth: 3);
        Assert.Equal(6, result.Damage);
        Assert.Equal(5, Hero.RootArmor);
        await Resume();
        Assert.Equal(5, Dungeon.BuildViewSnapshot().Hero.RootArmor);
        Armor.Glyph = null;
        Assert.Equal(8, ArmorGlyphEffects.OnHit(rng, Hero, null, default, default, 12, 3));
        Assert.Equal(1, Hero.RootArmor);
        Assert.Equal(8, ArmorGlyphEffects.OnHit(rng, Hero, null, default, default, 12, 3));
        Assert.Equal(0, Hero.RootArmor);
        Hero.RootArmor = 5;
        Floor.SetTerrain(Hero.Cell - 1, TerrainType.Empty);
        await Act(HeroIntent.Step(-1, 0));
        Assert.Equal(0, Hero.RootArmor);
    }

    [Theory]
    [InlineData(0, 3)]
    [InlineData(1, 4)]
    [InlineData(2, 5)]
    public void ViscosityUsesPostArmorDamageBeforeAttackProc(int level, int deferred)
    {
        Armor.Glyph = new(ArmorGlyphRules.Viscosity, GlyphGrade.Common);
        Armor.Level = level;
        var result = ArmorGlyphEffects.RollAgainstHero(new JavaRandomStream(35), Hero, null,
            new AttackRoll(10, 13, 13, Surprise: true, Invisible: true),
            new DefenseRoll(0, 3, DrMin: 3), attackProc: value => value * 2, now: 0.25f);
        Assert.Equal(deferred, Hero.DeferredDamage);
        Assert.Equal((10 - deferred) * 2, result.Damage);
        Assert.Equal(1.25f, Hero.DeferredAt);
        Assert.Equal(0, ArmorGlyphEffects.Defer(Hero, 1, 0.9f));
        Assert.Equal(1.25f, Hero.DeferredAt);
        Assert.Equal(deferred + 1, Hero.DeferredDamage);
        Hero.Warrior = Hero.Warrior with { Protection = 1 };
        Assert.Equal(10, ArmorGlyphEffects.Defer(Hero, 10, 1f));
        Assert.Equal(deferred + 1, Hero.DeferredDamage);
    }

    [Fact]
    public async Task DeferredDamageSurvivesSwitchAndFractionalClock()
    {
        Armor.Glyph = new(ArmorGlyphRules.Viscosity, GlyphGrade.Common);
        ArmorGlyphEffects.Defer(Hero, 84, Time);
        Armor.Glyph = new(ArmorGlyphRules.Flow, GlyphGrade.Uncommon);
        Floor.SetTerrain(Hero.Cell + 1, TerrainType.Water);
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal(21, Hero.DeferredDamage);
        Assert.Equal(0.5f, Hero.DeferredAt - Time);
        await Resume();
        Assert.Equal(21, Dungeon.BuildViewSnapshot().Hero.DeferredDamage);
        var hp = Hero.Hp;
        await Act(HeroIntent.Wait());
        Assert.Equal(hp - 2, Hero.Hp);
        Assert.Equal(19, Hero.DeferredDamage);
        Assert.Equal(0.5f, Hero.DeferredAt - Time);
        await Act(HeroIntent.Wait());
        Assert.Equal(18, Hero.DeferredDamage);
    }

    [Fact]
    public async Task ViscosityAboveFullDeferralReducesDebt()
    {
        await BoostArcana();
        Armor.Glyph = new(ArmorGlyphRules.Viscosity, GlyphGrade.Common);
        Assert.Equal(0, ArmorGlyphEffects.Defer(Hero, 30, Time));
        Assert.Equal((int)MathF.Floor(120f / MathF.Pow(1.175f, 12) + 0.5f), Hero.DeferredDamage);
    }

    [Fact]
    public async Task DeferredDamageCanEndRun()
    {
        Hero.Hp = 1;
        Hero.Warrior = Hero.Warrior with { Cooldown = 100 };
        Hero.DeferredDamage = 1;
        Hero.DeferredAt = Time + 0.5f;
        await Act(HeroIntent.Wait());
        Assert.False(Hero.IsAlive);
        Assert.Equal(0, Hero.DeferredDamage);
        Assert.Equal(0f, Hero.DeferredAt);
    }

    [Fact]
    public async Task SaveRejectsImpossibleDebtAndRootValues()
    {
        await Resume();
        var file = new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId);
        var doc = JsonNode.Parse(await File.ReadAllTextAsync(file))!;
        var hero = doc["dungeon"]!["hero"]!;
        foreach (var (amount, due, root) in new[] { (0, 1, 0), (-1, 1, 0), (3, 0, 0), (3, 2, 0), (0, 0, -1) })
        {
            hero["deferredDamage"] = amount;
            hero["deferredAt"] = due;
            hero["rootArmor"] = root;
            Assert.False(RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).Success);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AntiMagicReducesLightningFeedback(bool protectedByGlyph)
    {
        var wand = Give(ItemDefinitionId.WandLightning);
        var mob = Target();
        mob.DamageMin = mob.DamageMax = 0;
        if (protectedByGlyph) Armor.Glyph = new(ArmorGlyphRules.AntiMagic, GlyphGrade.Rare);
        Armor.Level = 12;
        int before = wand.CurCharges;
        await Act(HeroIntent.Zap(wand.ItemId, mob.Cell));
        Assert.Equal(before - 1, wand.CurCharges);
        Assert.Equal(protectedByGlyph, Hero.Hp == 100);
        Assert.True(mob.Hp < 100);
    }

    [Fact]
    public void AntiMagicUsesRoundedNormalRangeAndNoDrawWithoutGlyph()
    {
        var rng = new JavaRandomStream(30212);
        var reference = new JavaRandomStream(30212);
        Assert.Equal(20, ArmorGlyphEffects.ResistMagic(Hero, 20, rng));
        Armor.Glyph = new(ArmorGlyphRules.AntiMagic, GlyphGrade.Rare);
        Armor.Level = 3;
        for (int i = 0; i < 64; i++)
            Assert.Equal(20 - reference.NormalIntRange(3, 8), ArmorGlyphEffects.ResistMagic(Hero, 20, rng));
        Assert.Equal(reference.NextFloat(), rng.NextFloat());
    }

    [Fact]
    public async Task RepulsionIntoChasmRemovesActorAndDropsStuckMissiles()
    {
        await BoostArcana();
        Armor.Glyph = new(ArmorGlyphRules.Repulsion, GlyphGrade.Uncommon);
        var mob = Attacker();
        var dart = ItemInstance.Create(Dungeon.AllocateItemId(Run), ItemDefinitionId.Dart, 1, 0, true, false);
        mob.StuckMissiles.Add(dart);
        mob.Flying = false;
        for (int step = 1; step <= 4; step++) Floor.SetTerrain(mob.Cell + step, TerrainType.Empty);
        Floor.SetTerrain(mob.Cell + 3, TerrainType.Chasm);
        await Act(HeroIntent.Wait());
        Assert.False(mob.IsAlive);
        Assert.Empty(mob.StuckMissiles);
        await Resume();
        Assert.False(_arch.Context.GetModel<ActorModel>()!.TryGetEntry(mob.ActorId, out _));
        Assert.Single(Floor.FallingItems, item => item.ItemId == dart.ItemId);
    }

    [Fact]
    public async Task MobHitAppliesViscosityToCurrentClock()
    {
        await Act(HeroIntent.Wait());
        Armor.Glyph = new(ArmorGlyphRules.Viscosity, GlyphGrade.Common);
        Attacker();
        await Act(HeroIntent.Wait());
        Assert.True(Hero.DeferredDamage > 0);
        Assert.InRange(Hero.DeferredAt - Time, float.Epsilon, 1f);
        var debt = Hero.DeferredDamage;
        await Resume();
        Assert.Equal(debt, Hero.DeferredDamage);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(1, true)]
    [InlineData(4, false)]
    public async Task RepulsionCollidesAndResolvesDeathOnce(int wall, bool lethal)
    {
        await BoostArcana();
        Armor.Glyph = new(ArmorGlyphRules.Repulsion, GlyphGrade.Uncommon);
        var mob = Attacker();
        int start = mob.Cell;
        if (lethal) mob.Hp = 1;
        for (int i = 1; i <= wall; i++) Floor.SetTerrain(start + i, TerrainType.Empty);
        Floor.SetTerrain(start + wall + 1, TerrainType.Wall);
        await Act(HeroIntent.Wait());
        Assert.Equal(start + Math.Min(3, wall), mob.Cell);
        if (wall == 1)
        {
            Assert.Equal(!lethal, mob.IsAlive);
            if (!lethal)
            {
                Assert.InRange(mob.Hp, 98, 99);
                Assert.True(BuffRules.HasBuff(mob.Buffs, BuffKind.Paralysis));
            }
        }
        else Assert.Equal(100, mob.Hp);
        await Resume();
        Assert.Equal(!lethal, Floor.Mobs[mob.ActorId].IsAlive);
        Assert.Equal(!lethal, _arch.Context.GetModel<ActorModel>()!.TryGetEntry(mob.ActorId, out _));
    }
}
