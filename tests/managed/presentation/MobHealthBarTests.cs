using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.ui.spd;
using MyShatteredPixelDungeon.scripts.world.generation;

namespace MyShatteredPixelDungeon.Tests.presentation;

public sealed class MobHealthBarTests
{
    private static MobSnapshot Rat(int hp = 8, params BuffSnapshot[] buffs) =>
        new(new(3), MobKind.Rat, "", 667, false, hp, 8, false, [.. buffs]);

    private static BuffSnapshot Effect(BuffKind kind, float remaining) => new(kind, "", remaining, "");

    [Fact]
    public void OnlyActiveTargetGetsAFullWidthBarAtFullHealth()
    {
        Assert.Null(MobHealthBar.Project(Rat(), 1, false, 32, 2));
        Assert.Null(MobHealthBar.Project(Rat(8, Effect(BuffKind.Chill, 7)), 1, false, 32, 2));
        Assert.Null(MobHealthBar.Project(Rat(0), 1, true, 32, 2));
        Assert.Null(MobHealthBar.Project(Rat(3) with { IsHiddenMimic = true }, 1, true, 32, 2));
        Assert.Equal(new MobHealthBar(0, 6, 32, 4, 32, 32, 0), MobHealthBar.Project(Rat(), 1, true, 32, 2));
    }

    [Theory]
    [InlineData(2, 1, 3)]
    [InlineData(2, 3, 8)]
    [InlineData(2, 4, 11)]
    [InlineData(3, 4, 16)]
    public void OrdinaryBarUsesTwoThirdsOfSpriteAndCeilsTheFilledPixels(int zoom, int hp, int filled)
    {
        int pixels = 16 * zoom;
        var bar = MobHealthBar.Project(Rat(hp), 1, false, pixels, zoom);
        Assert.Equal(new MobHealthBar(pixels / 6f, 2 * zoom, pixels * 2 / 3f, zoom, filled, filled, 0), bar);
    }

    [Fact]
    public void BarrierExtendsTheScaleAndPredictedDamageIsClippedToTheProtectedPortion()
    {
        var full = Rat(8, Effect(BuffKind.Barrier, 4));
        Assert.Equal(new MobHealthBar(0, 6, 36, 4, 24, 36, 0), MobHealthBar.Project(full, 1, true, 36, 2));
        Assert.NotNull(MobHealthBar.Project(full, 1, false, 36, 2));
        var dying = Rat(2, Effect(BuffKind.Barrier, 1), Effect(BuffKind.Bleeding, 1.25f));
        Assert.Equal(new MobHealthBar(0, 6, 32, 4, 8, 12, 12), MobHealthBar.Project(dying, 1, true, 32, 2));
    }

    [Theory]
    [InlineData(BuffKind.Poison, 2.1f, 1, 4)]
    [InlineData(BuffKind.Poison, 6, 1, 11)]
    [InlineData(BuffKind.Ooze, 5, 1, 2)]
    [InlineData(BuffKind.Ooze, 5, 5, 5)]
    [InlineData(BuffKind.Ooze, 5, 6, 10)]
    [InlineData(BuffKind.Bleeding, 1.125f, 1, 5)]
    [InlineData(BuffKind.Corruption, 50, 1, 20)]
    [InlineData(BuffKind.Burning, 4, 1, 0)]
    [InlineData(BuffKind.Corrosion, 4, 1, 0)]
    public void FullHealthShowsKnownIncomingDamageWithoutRollingTheNextTick(BuffKind kind, float left, int depth, int expected)
    {
        var mob = Rat(8, Effect(kind, left)) with { MaxHp = 20, Hp = 20 };
        Assert.Equal(expected, MobHealthBar.Project(mob, depth, false, 30, 2)?.DotWidth);
    }
}
