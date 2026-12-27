using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.events;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using Xunit;

namespace MyShatteredPixelDungeon.Tests.dungeon;

public sealed partial class SewerEncounterTests
{
    [Theory]
    [InlineData(40, "multi", 4, 5, 2)]
    [InlineData(0, "shield", 0, 4, 7)]
    [InlineData(0, "overlap", 0, 4, 7)]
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
            else if (variant == "overlap") mob.Hp = mob.MaxHp / 2;
        }
        await Resume();
        Assert.Equal(0, Dungeon.TurnCount);
        Assert.Equal(center, Hero.Cell);
        Assert.Equal(11, Hero.Hp);
        ExportCombatStart(variant);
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

    [Fact]
    public async Task ShieldAbsorbsFirstStepButSecondHitReachesHealth()
    {
        Corridor();
        int start = Hero.Cell, north = start + 1 - Floor.Size.Width;
        Hero.Hp = Hero.MaxHp = 20;
        Hero.Warrior = Hero.Warrior with { Cooldown = 40 };
        WarriorRules.GiveBarrier(Hero, 6);
        Floor.SetTerrain(north, TerrainType.Empty);
        var sight = Floor.Visibility.CaptureVisible().ToArray();
        sight[north] = true;
        Floor.Visibility.ApplyCurrentFov(sight);
        var crab = Spawn(MobKind.Crab, north - start);
        crab.AiState = MobAiState.Hunting;
        crab.TargetCell = start;
        crab.SawHeroLastTurn = true;
        crab.AttackSkill = 10000;
        crab.DamageMin = crab.DamageMax = 5;
        await Resume();
        ExportCombatStart("walk");
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e => _events = [.. e.Snapshot.Feedback]);
        await Act(HeroIntent.WalkTo(start + 3));
        Assert.Equal(start + 1, Hero.Cell);
        Assert.Equal(20, Hero.Hp);
        Assert.Contains(_events, e => e.HeroDamage?.Absorbed > 0 && e.Amount == 0);
        await Act(HeroIntent.WalkTo(start + 3));
        Assert.Equal(start + 2, Hero.Cell);
        Assert.InRange(Hero.Hp, 15, 19);
        Assert.Contains(_events, e => e.HeroDamage != null && e.Amount > 0);
    }

    [Theory]
    [InlineData(HeroIntentKind.Attack)]
    [InlineData(HeroIntentKind.ThrowItem)]
    [InlineData(HeroIntentKind.ZapWand)]
    public async Task GreatCrabReportsParryAtImpact(HeroIntentKind action)
    {
        Corridor();
        var crab = Spawn(MobKind.GreatCrab, action == HeroIntentKind.Attack ? 1 : 3);
        crab.AiState = MobAiState.Hunting;
        crab.SawHeroLastTurn = true;
        crab.TargetCell = Hero.Cell;
        int target = crab.Cell, hp = crab.Hp;
        if (action == HeroIntentKind.ZapWand)
        {
            var wand = ItemInstance.Create(Dungeon.AllocateItemId(Run), ItemDefinitionId.WandMagicMissile, 1, 0, true, false);
            Assert.True(Bag.TryCollect(wand));
            await Act(HeroIntent.Zap(wand.ItemId, target));
        }
        else if (action == HeroIntentKind.ThrowItem)
        {
            var stone = Bag.FindFirstInBackpackByDefinition(ItemDefinitionId.ThrowingStone)!;
            await Act(HeroIntent.Throw(stone.ItemId, target));
        }
        else await Act(HeroIntent.Attack(crab.ActorId, target));

        var parry = Assert.Single(_events, cue => cue.IsParried);
        Assert.Equal((DungeonFeedbackKind.HeroAttackMiss, target, hp), (parry.Kind, parry.TargetCell, crab.Hp));
        Assert.Equal(action == HeroIntentKind.ZapWand, parry.DamageSource == DungeonDamageSource.Magic);
    }

    [Fact]
    public async Task FastWalkerKeepsNoticeBeforeAttackingWithinTheSameTurn()
    {
        Corridor();
        var enemy = Spawn(MobKind.Crab, 2);
        enemy.AiState = MobAiState.Wandering;
        enemy.MoveSpeed = 2;
        DungeonViewSnapshot? turn = null;
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e => turn = e.Snapshot);
        await Act(HeroIntent.Wait());
        var step = Assert.Single(turn!.VisibleWalks);
        Assert.Equal(enemy.ActorId, step.ActorId);
        Assert.Equal(MobEmote.Alert, step.FirstStepEmote);
        var hit = Assert.Single(turn.Feedback, e => e.Kind is DungeonFeedbackKind.MobAttackHit or DungeonFeedbackKind.MobAttackMiss);
        Assert.Equal(MobEmote.None, hit.AttackEmote);
        Assert.Equal(MobEmote.None, Assert.Single(turn.VisibleMobs).Emote);
    }

    [Fact]
    public async Task SavedMagicMissileReportsMagicOnFirstContact()
    {
        Corridor();
        var crab = Spawn(MobKind.Crab, 3);
        crab.AiState = MobAiState.Hunting;
        crab.TargetCell = Hero.Cell;
        var wand = ItemInstance.Create(Dungeon.AllocateItemId(Run), ItemDefinitionId.WandMagicMissile, 1, 0, true, false);
        Assert.True(Bag.TryCollect(wand));
        await Act(HeroIntent.BindQuickSlot(0, wand.ItemId));
        await Resume();
        ExportCombatStart("magic");
        DungeonViewSnapshot? turn = null;
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e => turn = e.Snapshot);
        await Act(HeroIntent.Zap(wand.ItemId, Hero.Cell + 3));
        var hit = Assert.Single(turn!.Feedback, e => e.Kind == DungeonFeedbackKind.HeroAttackHit);
        Assert.Equal(DungeonDamageSource.Magic, hit.DamageSource);
        Assert.Equal(Hero.Cell + 3, hit.TargetCell);
        var path = Assert.Single(turn.VisibleWalks);
        Assert.Equal(crab.ActorId, path.ActorId);
        Assert.Equal(new[] { Hero.Cell + 3, Hero.Cell + 2, Hero.Cell + 1 }, path.Cells);
        Assert.True(Dungeon.BuildViewSnapshot().VisibleWalks.IsDefaultOrEmpty);
    }

    [Fact]
    public async Task P507_TwoPursuersKeepSeparatePathsForOneCommandOnly()
    {
        Corridor();
        // 站在走廊中央，两侧各留一条独立通路，避免前排挡住后排寻路。
        Hero.Cell += 3;
        int start = Hero.Cell;
        var right = Spawn(MobKind.Crab, 3);
        var left = Spawn(MobKind.Crab, -3);
        foreach (var crab in new[] { right, left })
        {
            crab.AiState = MobAiState.Hunting;
            crab.TargetCell = start;
            crab.SawHeroLastTurn = true;
        }

        DungeonViewSnapshot? turn = null;
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e => turn = e.Snapshot);
        await Act(HeroIntent.Wait());
        Assert.Equal(2, turn!.VisibleWalks.Length);
        Assert.Equal(new[] { start + 3, start + 2, start + 1 },
            Assert.Single(turn.VisibleWalks, w => w.ActorId == right.ActorId).Cells);
        Assert.Equal(new[] { start - 3, start - 2, start - 1 },
            Assert.Single(turn.VisibleWalks, w => w.ActorId == left.ActorId).Cells);
        Assert.True(Dungeon.BuildViewSnapshot().VisibleWalks.IsDefaultOrEmpty);
        await Resume();
        Assert.True(Dungeon.BuildViewSnapshot().VisibleWalks.IsDefaultOrEmpty);
    }

    private void ExportCombatStart(string variant)
    {
        if (Environment.GetEnvironmentVariable("SPD_P507_BEATS") is not { Length: > 0 } root) return;
        var folder = Directory.CreateDirectory(Path.Combine(root, variant));
        var save = new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId);
        File.Copy(save, Path.Combine(folder.FullName, "slot_1.json"), true);
    }
}
