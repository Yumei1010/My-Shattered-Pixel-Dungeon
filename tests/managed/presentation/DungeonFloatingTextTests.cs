using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.ui.spd;
using MyShatteredPixelDungeon.scripts.world.generation;

namespace MyShatteredPixelDungeon.Tests.presentation;

public sealed class DungeonFloatingTextTests
{
    [Theory]
    [InlineData(DungeonFeedbackKind.HeroHealed, "healing")]
    [InlineData(DungeonFeedbackKind.MobHealed, "healing")]
    [InlineData(DungeonFeedbackKind.ExperienceGained, "experience")]
    public void PositiveAmountsUseIconsWithoutPlusSigns(DungeonFeedbackKind kind, string icon)
    {
        var popup = DungeonFloatingText.Combat(new(kind, 1, 2, 4), 32, 2, null, MobVariant.None, key => key);
        Assert.Equal(("4", 0x00ff00ffu, icon), (popup.Text, popup.Rgba, popup.Icon));
    }

    [Theory]
    [InlineData(DungeonFeedbackKind.HeroAttackHit, "phys_dmg")]
    [InlineData(DungeonFeedbackKind.HeroSurpriseHit, "hit_supr")]
    [InlineData(DungeonFeedbackKind.MobAttackHit, "phys_dmg")]
    [InlineData(DungeonFeedbackKind.BuffDamage, null)]
    public void HitsUseUnsignedRedAmountAndOnlyKnownIcons(DungeonFeedbackKind kind, string? icon)
    {
        var cue = new DungeonFeedbackEvent(kind, 1, 2, 12, "ignored -12");
        var popup = DungeonFloatingText.Combat(cue, 32, 2, null, MobVariant.None, key => key);
        Assert.Equal("12", popup.Text);
        Assert.Equal(0xff0000ffu, popup.Rgba);
        Assert.Equal(icon, popup.Icon);
    }

    [Fact]
    public void DamageIconsFollowTypedCausesEvenWithIdenticalLabels()
    {
        var cue = new DungeonFeedbackEvent(DungeonFeedbackKind.BuffDamage, 1, 2, 3, "中毒");
        string? Icon(DungeonFeedbackEvent e) => DungeonFloatingText.Combat(e, 32, 2, null, MobVariant.None, key => key).Icon;
        Assert.Null(Icon(cue));
        Assert.Equal("ooze", Icon(cue with { EffectBuff = BuffKind.Ooze }));
        Assert.Equal("burning", Icon(cue with { EffectBuff = BuffKind.Burning }));
        Assert.Equal("magic_dmg", Icon(cue with { DamageSource = DungeonDamageSource.Lightning }));
        Assert.Equal("magic_dmg", Icon(cue with { DamageSource = DungeonDamageSource.Magic }));
        Assert.Equal("phys_dmg", Icon(cue with { DamageSource = DungeonDamageSource.Rockfall }));
        Assert.Equal("burning", Icon(cue with { DamageSource = DungeonDamageSource.Burning }));
        Assert.Equal("shocking", Icon(cue with { DamageSource = DungeonDamageSource.Electricity }));
        Assert.Equal("toxic", Icon(cue with { DamageSource = DungeonDamageSource.ToxicGas }));
        Assert.Equal("phys_dmg_no_block", Icon(cue with { DamageSource = DungeonDamageSource.Fall }));
    }

    [Fact]
    public void FullAbsorptionStillShowsOriginalHitAndHungerUsesItsOwnIcon()
    {
        var cue = new DungeonFeedbackEvent(DungeonFeedbackKind.MobAttackHit, 1, 2)
        {
            HeroDamage = new HeroDamageBeat(new(10, 20, 3), new(10, 20, 0), 3, false)
        };
        var popup = DungeonFloatingText.Combat(cue, 32, 2, null, MobVariant.None, key => key);
        Assert.Equal("3", popup.Text);
        var hunger = cue with
        {
            Kind = DungeonFeedbackKind.BuffDamage, Amount = 1,
            HeroDamage = new HeroDamageBeat(new(10, 20, 0), new(9, 20, 0), 0, true)
        };
        Assert.Equal("hunger", DungeonFloatingText.Combat(hunger, 32, 2, null, MobVariant.None, key => key).Icon);
    }

    [Theory]
    [InlineData(null, MobVariant.None, "actors.char.def_verb")]
    [InlineData(MobKind.Crab, MobVariant.None, "actors.char.def_verb")]
    [InlineData(MobKind.Crab, MobVariant.HermitCrab, "actors.mobs.hermitcrab.def_verb")]
    [InlineData(MobKind.GreatCrab, MobVariant.None, "actors.mobs.greatcrab.def_verb")]
    [InlineData(MobKind.Slime, MobVariant.CausticSlime, "actors.mobs.slime.def_verb")]
    [InlineData(MobKind.Statue, MobVariant.None, "actors.mobs.statue.def_verb")]
    [InlineData(MobKind.Sheep, MobVariant.None, "actors.mobs.npcs.sheep.def_verb")]
    public void YellowDefenseVerbDependsOnDefender(MobKind? kind, MobVariant variant, string expected)
    {
        var miss = kind == null ? DungeonFeedbackKind.MobAttackMiss : DungeonFeedbackKind.HeroAttackMiss;
        var popup = DungeonFloatingText.Combat(new(miss, 1, 2), 32, 2, kind, variant, key => key);
        Assert.Equal(0xffff00ffu, popup.Rgba);
        Assert.Equal(expected, popup.Text);
        Assert.Null(popup.Icon);
    }

    [Fact]
    public void RisesOneTileInOneSecondAndFadesInSecondHalf()
    {
        var popup = new DungeonFloatingText(1, 32, 2, "0", 0);
        Assert.Equal(7, popup.Height);
        Assert.True(popup.Advance(.5f));
        Assert.Equal(1, popup.Alpha);
        Assert.Equal(24, popup.Bottom);
        Assert.True(popup.Advance(.25f));
        Assert.Equal(.5f, popup.Alpha);
        Assert.Equal(20, popup.Bottom);
        Assert.False(popup.Advance(.25f));
        Assert.Equal(0, popup.Alpha);
    }

    [Fact]
    public void SameCellPushesWithFourPixelGapAndExpiresOldestAfterFivePushes()
    {
        List<DungeonFloatingText> active = [];
        new DungeonFloatingText(2, 32, 2, "other", 0).Push(active);
        for (var i = 0; i < 6; i++) new DungeonFloatingText(1, 32, 2, i.ToString(), 0).Push(active);
        Assert.Equal(6, active.Count);
        Assert.Equal(32, active[0].Bottom);
        Assert.Equal(1, active[0].Remaining);
        Assert.Equal("1", active[1].Text);
        for (var i = 1; i <= 5; i++)
        {
            Assert.Equal(32 - 11 * (5 - i), active[i].Bottom);
            Assert.Equal(i / 5f, active[i].Remaining, 5);
        }
    }

    [Fact]
    public void SeparatedLabelsDoNotMoveAndShortLifeIsNeverExtended()
    {
        List<DungeonFloatingText> active = [];
        var old = new DungeonFloatingText(1, 32, 2, "a", 0);
        old.Push(active);
        old.Advance(.75f);
        var recent = new DungeonFloatingText(1, 32, 2, "b", 0);
        recent.Push(active);
        Assert.Equal(20, old.Bottom);
        recent.Advance(.5f);
        new DungeonFloatingText(1, 32, 2, "c", 0).Push(active);
        Assert.Equal(.5f, recent.Remaining);
        Assert.Equal(.25f, old.Remaining);
        Assert.Equal(10, old.Bottom);
    }
}
