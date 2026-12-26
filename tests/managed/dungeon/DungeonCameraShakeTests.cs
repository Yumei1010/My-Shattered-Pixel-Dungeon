using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.ui.spd;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.traps;

namespace MyShatteredPixelDungeon.Tests.dungeon;

public sealed class DungeonCameraShakeTests
{
    private static readonly DungeonFeedbackEvent Slam = new(DungeonFeedbackKind.MobAttackHit, 5, 6) { IsGooSlam = true };
    private static readonly DungeonFeedbackEvent Trap = new(DungeonFeedbackKind.TrapTriggered, 6, 6);
    private static readonly DungeonFeedbackEvent Arc = new(DungeonFeedbackKind.WandZapped, 5, 6, Label: ItemDefinitionId.WandLightning);

    [Theory]
    [InlineData(0, 0)]
    [InlineData(2, 6)]
    [InlineData(4, 12)]
    public void VisibleRockfallScalesWithSettingsAndDecaysOverSevenTenths(int strength, float magnitude)
    {
        var shake = new DungeonCameraShake();
        shake.Observe(Trap, 6, TrapKind.Rockfall, strength);
        Assert.Equal(magnitude, shake.Amplitude);
        shake.Advance(.35f);
        Assert.Equal(magnitude / 2, shake.Amplitude);
        Assert.InRange(MathF.Abs(shake.Offset.X), 0f, shake.Amplitude);
        Assert.InRange(MathF.Abs(shake.Offset.Y), 0f, shake.Amplitude);
        shake.Advance(.35f);
        Assert.Equal(0f, shake.Amplitude);
        Assert.Equal((0f, 0f), shake.Offset);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(18)]
    public void GooConsumesTheChargeBeforeAttackProc(int amount)
    {
        var shake = new DungeonCameraShake();
        shake.Observe(Slam with { Amount = amount }, 6, null, 4);
        Assert.Equal(0f, shake.Amplitude);
        shake.Observe(Trap, 6, TrapKind.Rockfall, 2);
        shake.Advance(.35f);
        shake.Observe(Slam with { Amount = amount }, 6, null, 2);
        Assert.Equal(3f, shake.Amplitude);
    }

    [Fact]
    public void MissesOrdinaryHitsMinesAndOutgoingArcsDoNotShake()
    {
        var shake = new DungeonCameraShake();
        shake.Observe(Slam with { Kind = DungeonFeedbackKind.MobAttackMiss }, 6, null, 2);
        shake.Observe(Slam with { IsGooSlam = false, Amount = 30 }, 6, null, 2);
        shake.Observe(Trap, 6, TrapKind.Explosive, 2);
        shake.Observe(Trap, 6, null, 2);
        shake.Observe(Arc, 5, null, 2);
        Assert.Equal(0f, shake.Amplitude);
    }

    [Fact]
    public void ReturningArcReplacesVisibleRockfallAndClearDropsTheOffset()
    {
        var shake = new DungeonCameraShake();
        shake.Observe(Trap, 6, TrapKind.Rockfall, 2);
        shake.Advance(.35f);
        Assert.Equal(3f, shake.Amplitude);
        shake.Observe(Arc, 6, null, 2);
        Assert.Equal(4f, shake.Amplitude);
        shake.Advance(.15f);
        Assert.Equal(2f, shake.Amplitude);
        shake.Advance(.15f);
        Assert.Equal(0f, shake.Amplitude);
        shake.Observe(Trap, 6, TrapKind.Rockfall, 2);
        shake.Advance(.025f);
        shake.Clear();
        Assert.Equal(0f, shake.Amplitude);
        Assert.Equal((0f, 0f), shake.Offset);
    }
}
