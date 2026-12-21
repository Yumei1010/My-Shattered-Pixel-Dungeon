using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.ui.spd;

namespace MyShatteredPixelDungeon.Tests.presentation;

public sealed class TravelInterruptionTests
{
    private static DungeonFeedbackEvent Hit(int before, int after, int absorbed = 0) =>
        new(DungeonFeedbackKind.MobAttackHit, 1, 2, before - after)
        {
            HeroDamage = new(new(before, 20, absorbed), new(after, 20, 0), absorbed, false)
        };

    [Fact]
    public void OrdinaryContactInterruptsEvenWhenShieldedOrHealedInSameTurn()
    {
        var shield = Hit(20, 20, 4);
        var heal = new DungeonFeedbackEvent(DungeonFeedbackKind.HeroHealed, 2, 2, 1);
        Assert.True(TravelInterruption.FromDamage([shield], false, false));
        Assert.True(TravelInterruption.FromDamage([Hit(19, 18), heal], false, false));
        Assert.True(TravelInterruption.FromDamage([Hit(20, 20)], false, false));
        Assert.False(TravelInterruption.FromDamage([new(DungeonFeedbackKind.MobAttackMiss, 1, 2)], false, false));
    }

    [Fact]
    public void ResumeIgnoresMinorHitsButStopsAtFirstSevereHit()
    {
        Assert.False(TravelInterruption.FromDamage([Hit(20, 16), Hit(16, 12)], true, true));
        Assert.True(TravelInterruption.FromDamage([Hit(20, 19), Hit(19, 7)], true, true));
        Assert.True(TravelInterruption.FromDamage([Hit(2, 2, 5)], true, false));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void HungerAndDeferredDamageInterruptOnlyIfSevere(bool hunger)
    {
        DungeonFeedbackEvent Tick(int hp) => new(DungeonFeedbackKind.BuffDamage, 2, 2, 1)
        {
            DamageSource = hunger ? DungeonDamageSource.Unknown : DungeonDamageSource.Deferred,
            HeroDamage = new(new(hp, 20, 0), new(hp - 1, 20, 0), 0, hunger)
        };
        Assert.False(TravelInterruption.FromDamage([Tick(20)], false, true));
        Assert.True(TravelInterruption.FromDamage([Tick(3)], false, true));
        Assert.True(TravelInterruption.FromDamage([Tick(20), Hit(19, 19)], false, true));
    }

    [Fact]
    public void DamageToAnotherActorDoesNotMaskUnattributedHealthLoss()
    {
        var mob = new DungeonFeedbackEvent(DungeonFeedbackKind.BuffDamage, 5, 5, 1);
        Assert.False(TravelInterruption.FromDamage([mob], false, false));
        Assert.True(TravelInterruption.FromDamage([mob], false, true));
    }
}
