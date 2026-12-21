using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.events;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using Xunit;

namespace MyShatteredPixelDungeon.Tests.dungeon;

public sealed partial class SewerEncounterTests
{
    [Theory]
    [InlineData(40, "multi", 4, 5, 2)]
    [InlineData(0, "shield", 0, 4, 7)]
    public async Task OneWaitKeepsThreeAttacksInTheirActualOrder(int cooldown, string variant,
        int firstDamage, int lastDamage, int finalHp)
    {
        Corridor();
        int center = Hero.Cell, north = center - Floor.Size.Width;
        Hero.MaxHp = 20;
        Hero.Hp = 11;
        Hero.Warrior = Hero.Warrior with { Cooldown = cooldown };
        Floor.SetTerrain(north, TerrainType.Empty);
        var sight = Floor.Visibility.CaptureVisible().ToArray();
        sight[north] = true;
        Floor.Visibility.ApplyCurrentFov(sight);
        // 固定注册顺序与攻防样本，命中判定、护甲掷骰和纹章结算仍走正式回合。
        foreach (int cell in new[] { center - 1, north, center + 1 })
        {
            var mob = Spawn(cell == north ? MobKind.Rat : MobKind.Crab, cell - center);
            mob.AiState = MobAiState.Hunting;
            mob.TargetCell = center;
            mob.SawHeroLastTurn = true;
            mob.AttackSkill = cell == north ? 0 : 10000;
            if (cell != north) mob.DamageMin = mob.DamageMax = 5;
        }
        await Resume();
        Assert.Equal(0, Dungeon.TurnCount);
        Assert.Equal(center, Hero.Cell);
        Assert.Equal(11, Hero.Hp);
        if (Environment.GetEnvironmentVariable("SPD_P507_BEATS") is { Length: > 0 } root)
        {
            var folder = Directory.CreateDirectory(Path.Combine(root, variant));
            var save = new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId);
            File.Copy(save, Path.Combine(folder.FullName, "slot_1.json"), true);
        }
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e => _events = [.. e.Snapshot.Feedback]);
        await Act(HeroIntent.Wait());
        Assert.Equal(1, Dungeon.TurnCount);
        Assert.Equal(center, Hero.Cell);
        Assert.Equal(finalHp, Hero.Hp);
        Assert.Equal(0, Hero.Warrior.Shield);
        var strikes = _events.Where(e => e.Kind is DungeonFeedbackKind.MobAttackHit or DungeonFeedbackKind.MobAttackMiss)
            .Select(e => (e.Kind, e.SourceCell, e.TargetCell, e.Amount));
        Assert.Equal(new[]
        {
            (DungeonFeedbackKind.MobAttackHit, center - 1, center, firstDamage),
            (DungeonFeedbackKind.MobAttackMiss, north, center, 0),
            (DungeonFeedbackKind.MobAttackHit, center + 1, center, lastDamage)
        }, strikes);
        var hits = _events.Where(e => e.Kind is DungeonFeedbackKind.MobAttackHit or DungeonFeedbackKind.MobAttackMiss).ToArray();
        Assert.Equal(new[] { 4, 0, 5 }, hits.Select(e => e.DisplayAmount));
        Assert.Null(hits[1].HeroDamage);
        var first = Assert.IsType<HeroDamageBeat>(hits[0].HeroDamage);
        var last = Assert.IsType<HeroDamageBeat>(hits[2].HeroDamage);
        Assert.Equal(new HeroVitals(11, 20, 0), first.Before);
        Assert.Equal(new HeroVitals(11 - firstDamage, 20, cooldown == 0 ? 1 : 0), first.After);
        Assert.Equal(first.After, last.Before);
        Assert.Equal(new HeroVitals(finalHp, 20, 0), last.After);
        Assert.Equal(4 - firstDamage, first.Absorbed);
        Assert.Equal(5 - lastDamage, last.Absorbed);
        Assert.Equal(cooldown == 0 ? 5L : 0L, first.ShieldGranted);
        Assert.Equal(0L, last.ShieldGranted);
    }
}
