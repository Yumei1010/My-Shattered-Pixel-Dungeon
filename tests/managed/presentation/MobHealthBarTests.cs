using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.simulation.combat;
using MyShatteredPixelDungeon.scripts.world.random;
using MyShatteredPixelDungeon.scripts.ui.spd;
using MyShatteredPixelDungeon.scripts.world.generation;

namespace MyShatteredPixelDungeon.Tests.presentation;

public sealed class MobHealthBarTests
{
    [Theory]
    [InlineData(BuffKind.Poison, 2.1f, 1, 0, 4)]
    [InlineData(BuffKind.Poison, 6, 1, 0, 11)]
    [InlineData(BuffKind.Ooze, 7, 1, 0, 3)]
    [InlineData(BuffKind.Ooze, 7, 5, 0, 7)]
    [InlineData(BuffKind.Ooze, 7, 6, 0, 14)]
    [InlineData(BuffKind.Burning, 4, 2, 0, 9)]
    [InlineData(BuffKind.Corrosion, 3, 1, 6, 10)]
    [InlineData(BuffKind.Bleeding, 1.25f, 1, 0, 5)]
    [InlineData(BuffKind.Healing, 5, 1, 0, 0)]
    public void HeroBarPreviewsIncomingDamageWithoutConsumingTheEffect(
        BuffKind kind, float remaining, int depth, int power, int expected)
    {
        var effect = new ActorBuffState { Kind = kind, Remaining = remaining, FlatPerTick = power };
        Assert.Equal(expected, MobDamageForecast.EstimateHero(effect, depth));
        Assert.Equal((remaining, power, false), (effect.Remaining, effect.FlatPerTick, effect.Acted));
    }

    private static MobSnapshot Rat(int hp = 8, params BuffSnapshot[] buffs) =>
        new(new(3), MobKind.Rat, "", 667, false, hp, 8, false, [.. buffs]);

    private static BuffSnapshot Effect(BuffKind kind, float remaining) => new(kind, "", remaining, "");

    [Fact]
    public void OnlyActiveTargetGetsAFullWidthBarAtFullHealth()
    {
        Assert.Null(MobHealthBar.Project(Rat(), false, 32, 2));
        Assert.Null(MobHealthBar.Project(Rat(8, Effect(BuffKind.Chill, 7)), false, 32, 2));
        Assert.Null(MobHealthBar.Project(Rat(0), true, 32, 2));
        Assert.Null(MobHealthBar.Project(Rat(3) with { IsHiddenMimic = true }, true, 32, 2));
        Assert.Equal(new MobHealthBar(0, 6, 32, 4, 32, 32, 0), MobHealthBar.Project(Rat(), true, 32, 2));
    }

    [Theory]
    [InlineData(2, 1, 3)]
    [InlineData(2, 3, 8)]
    [InlineData(2, 4, 11)]
    [InlineData(3, 4, 16)]
    public void OrdinaryBarUsesTwoThirdsOfSpriteAndCeilsTheFilledPixels(int zoom, int hp, int filled)
    {
        int pixels = 16 * zoom;
        var bar = MobHealthBar.Project(Rat(hp), false, pixels, zoom);
        Assert.Equal(new MobHealthBar(pixels / 6f, 2 * zoom, pixels * 2 / 3f, zoom, filled, filled, 0), bar);
    }

    [Fact]
    public void BarrierExtendsTheScaleAndPredictedDamageIsClippedToTheProtectedPortion()
    {
        var full = Rat(8, Effect(BuffKind.Barrier, 4));
        Assert.Equal(new MobHealthBar(0, 6, 36, 4, 24, 36, 0), MobHealthBar.Project(full, true, 36, 2));
        Assert.NotNull(MobHealthBar.Project(full, false, 36, 2));
        var dying = Rat(2, Effect(BuffKind.Barrier, 1), Effect(BuffKind.Bleeding, 1.25f) with { EstimatedDamage = 5 });
        Assert.Equal(new MobHealthBar(0, 6, 32, 4, 8, 12, 12), MobHealthBar.Project(dying, true, 32, 2));
    }

    [Theory]
    [InlineData(BuffKind.Poison, 2.1f, 1, 0, 3)]
    [InlineData(BuffKind.Poison, 6, 1, 2, 9)]
    [InlineData(BuffKind.Ooze, 5, 1, 0, 2)]
    [InlineData(BuffKind.Ooze, 5, 5, 0, 5)]
    [InlineData(BuffKind.Ooze, 5, 6, 0, 10)]
    [InlineData(BuffKind.Bleeding, 1.125f, 1, 0, 5)]
    [InlineData(BuffKind.Corruption, 50, 1, 0, 20)]
    [InlineData(BuffKind.Burning, 4, 1, 0, 4)]
    [InlineData(BuffKind.Corrosion, 4, 1, 2, 8)]
    public void FullHealthShowsEstimatedDamageWithoutRollingTheNextTick(BuffKind kind, float left, int depth, int power, int expected)
    {
        var rat = MobState.Create(new(3), MobKind.Rat, 667);
        rat.Hp = rat.MaxHp = 20;
        var effect = new ActorBuffState { Kind = kind, Remaining = left, FlatPerTick = power };
        int estimate = MobDamageForecast.Estimate(rat, effect, depth, false);
        Assert.Equal(expected, estimate);
        Assert.Equal((left, power, false), (effect.Remaining, effect.FlatPerTick, effect.Acted));
        var mob = Rat(20, Effect(kind, left) with { EstimatedDamage = estimate }) with { MaxHp = 20 };
        Assert.Equal(expected, MobHealthBar.Project(mob, false, 30, 2)?.DotWidth);
    }

    [Theory]
    [InlineData(MobKind.Rat, BuffKind.Corrosion, 2, 10, false)]
    [InlineData(MobKind.Slime, BuffKind.Corrosion, 16, 5, true)]
    [InlineData(MobKind.Slime, BuffKind.Poison, 1, 18, false)]
    [InlineData(MobKind.Rat, BuffKind.Poison, 3, 8, true)]
    [InlineData(MobKind.Rat, BuffKind.Ooze, 0, 5.25f, false)]
    public void ForecastAgreesWithIndividualHits(MobKind kind, BuffKind source, int power, float turns, bool doom)
    {
        var mob = MobState.Create(new(3), kind, 667);
        mob.Hp = mob.MaxHp = 500;
        if (doom) BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Doom, 50);
        var effect = new ActorBuffState { Kind = source, Remaining = turns, FlatPerTick = power };
        int estimate = MobDamageForecast.Estimate(mob, effect, 1, false);
        var rng = new JavaRandomStream(42);
        while (!effect.IsExpired)
            mob.TakeDamage(BuffRules.TickBuffOneTurn(effect, 1, false, rng).Damage);
        Assert.Equal(mob.MaxHp - mob.Hp, estimate);
    }

    [Theory]
    [InlineData(7, 0, 8)]
    [InlineData(8, 0, 8)]
    [InlineData(7, 2, 10)]
    [InlineData(1000000, 2, 10)]
    public void PoisonStopsAtTheCurrentHealthAndBarrier(int turns, int barrier, int expected)
    {
        var rat = MobState.Create(new(3), MobKind.Rat, 667);
        rat.Hp = rat.MaxHp = 8;
        if (barrier > 0) rat.Buffs.Add(new() { Kind = BuffKind.Barrier, Remaining = barrier });
        var effect = new ActorBuffState { Kind = BuffKind.Poison, Remaining = turns };
        Assert.Equal(expected, MobDamageForecast.Estimate(rat, effect, 1, false));
        Assert.Equal(barrier, BuffRules.GetBuff(rat.Buffs, BuffKind.Barrier)?.Remaining ?? 0);
    }

    [Fact]
    public void ImmuneTargetsAndExpiredEffectsHaveNoDarkSegment()
    {
        var goo = MobState.Create(new(3), MobKind.Goo, 667);
        var ooze = new ActorBuffState { Kind = BuffKind.Ooze, Remaining = 7 };
        Assert.Equal(0, MobDamageForecast.Estimate(goo, ooze, 5, false));
        var acid = new ActorBuffState { Kind = BuffKind.Corrosion, Remaining = 3, FlatPerTick = 6 };
        Assert.Equal(5, MobDamageForecast.Estimate(goo, acid, 5, false));
        BuffRules.ApplyDurationBuff(goo.Buffs, BuffKind.Invulnerability, 10);
        Assert.Equal(0, MobDamageForecast.Estimate(goo, acid, 5, false));
        Assert.Null(MobHealthBar.Project(Rat(8, Effect(BuffKind.Poison, 0) with { EstimatedDamage = 5 }), false, 30, 2));
    }
}
