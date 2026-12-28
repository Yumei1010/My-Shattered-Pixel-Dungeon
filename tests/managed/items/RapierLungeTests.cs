using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.events;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.grid;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class RapierLungeTests : EquipmentCommandFixture
{
    private HeroIntent Lunge(int cell) => HeroIntent.RapierLunge(Hero.EquippedWeapon!.ItemId, cell);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task JumpThenAttackCostsOneChargeAndOneAttackDelay(bool blockedCenter)
    {
        await StartHero("duelist");
        Hero.Strength = 10;
        Hero.AttackSkill = 1;
        var enemy = Target();
        int start = Hero.Cell, center = start + 1, target = start + 2;
        enemy.Cell = target;
        enemy.AiState = MobAiState.Hunting;
        enemy.SawHeroLastTurn = true;
        enemy.DefenseSkill = 10000;
        Floor.SetTerrain(target, TerrainType.Empty);
        int north = center - Floor.Size.Width;
        Floor.SetTerrain(center, blockedCenter ? TerrainType.Wall : TerrainType.Empty);
        Floor.SetTerrain(north, TerrainType.Empty);
        Floor.SetTerrain(center + Floor.Size.Width, TerrainType.Empty);
        int landing = blockedCenter ? north : center;
        var before = Dungeon.BuildViewSnapshot().Hero;
        Assert.Equal((2, 2), (before.WeaponCharges, before.WeaponChargeCap));
        List<DungeonFeedbackEvent> cues = [];
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e => cues.AddRange(e.Snapshot.Feedback));
        await Act(Lunge(target));
        Assert.Equal((landing, 1f), (Hero.Cell, Time));
        var lunge = cues.Where(c => c.IsRapierLunge).ToArray();
        Assert.Equal(2, lunge.Length);
        Assert.Equal((DungeonFeedbackKind.HeroMoved, start, landing), (lunge[0].Kind, lunge[0].SourceCell, lunge[0].TargetCell));
        Assert.Equal((DungeonFeedbackKind.HeroAttackHit, landing, target), (lunge[1].Kind, lunge[1].SourceCell, lunge[1].TargetCell));
        Assert.InRange(lunge[1].Amount, 6, 13);
        var charge = Hero.Quests.WeaponCharge;
        Assert.InRange(charge, 1f, 1.1f);
        await Resume();
        Assert.Equal((landing, charge), (Hero.Cell, Hero.Quests.WeaponCharge));
        Assert.Equal(1, Dungeon.BuildViewSnapshot().Hero.WeaponCharges);
    }

    [Fact]
    public async Task VisibleEmptyCellCancelsButBlindLungeSpendsCharge()
    {
        await StartHero("duelist");
        int start = Hero.Cell;
        Floor.SetTerrain(start + 1, TerrainType.Empty);
        Floor.SetTerrain(start + 2, TerrainType.Empty);
        var sight = new bool[Floor.Size.Length];
        sight[start + 2] = true;
        Floor.Visibility.ApplyCurrentFov(sight);
        await Act(Lunge(start + 2));
        Assert.Equal((start, 0f, 2f), (Hero.Cell, Time, Hero.Quests.WeaponCharge));
        Floor.Visibility.ClearCurrentVisibility();
        await Act(Lunge(start + 2));
        Assert.Equal((start + 1, 1f, 1), (Hero.Cell, Time, Dungeon.BuildViewSnapshot().Hero.WeaponCharges));
        Assert.Contains(Dungeon.CaptureMessages(), m => m?.Action == AdventureAction.LungeNoTarget);
    }

    [Fact]
    public async Task ThirdBlindLungeWithoutChargeDoesNotMoveOrSpendTime()
    {
        await StartHero("duelist");
        int start = Hero.Cell;
        foreach (int offset in new[] { -1, 1, 2 }) Floor.SetTerrain(start + offset, TerrainType.Empty);
        foreach (int target in new[] { start + 2, start - 1, start + 2 })
        {
            Floor.Visibility.ClearCurrentVisibility();
            await Act(Lunge(target));
        }
        Assert.Equal((start, 2f, 0), (Hero.Cell, Time, Dungeon.BuildViewSnapshot().Hero.WeaponCharges));
    }

    [Theory]
    [InlineData("adjacent")]
    [InlineData("distant")]
    [InlineData("rooted")]
    [InlineData("weak")]
    [InlineData("blocked")]
    [InlineData("stale")]
    public async Task InvalidLungeHasNoSideEffects(string kind)
    {
        await StartHero("duelist");
        int start = Hero.Cell;
        var enemy = Target();
        enemy.Cell = start + (kind == "adjacent" ? 1 : kind == "distant" ? 3 : 2);
        Floor.SetTerrain(enemy.Cell, TerrainType.Empty);
        if (kind == "rooted") BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Roots, 5);
        if (kind == "weak") Hero.Strength = 9;
        if (kind == "blocked")
            for (int row = -1; row <= 1; row++)
                Floor.SetTerrain(start + 1 + row * Floor.Size.Width, TerrainType.Wall);
        var charge = Hero.Quests.WeaponCharge;
        var intent = Lunge(enemy.Cell);
        await Act(kind == "stale" ? intent with { ItemId = int.MaxValue } : intent);
        Assert.Equal((start, 0f, charge, 100), (Hero.Cell, Time, Hero.Quests.WeaponCharge, enemy.Hp));
    }
}
