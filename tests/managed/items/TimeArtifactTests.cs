using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.events;
using MyShatteredPixelDungeon.scripts.cqrs.run.events;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.traps;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class TimeArtifactTests : EquipmentCommandFixture
{
    private async Task<ItemInstance> Wear(string id)
    {
        var item = Give(id);
        await Act(HeroIntent.Equip(item.ItemId));
        Assert.Equal(item.ItemId, Bag.Artifact(id)?.ItemId);
        return Bag.Artifact(id)!;
    }

    private Task Use(ItemInstance item, ArtifactAction action, int cell = -1) =>
        Act(HeroIntent.Artifact(item.ItemId, action, cell: cell));

    private void SetTrap(int cell)
    {
        Floor.SetTerrain(cell, TerrainType.SecretTrap);
        Floor.Traps[cell] = new TrapRuntimeState { Kind = TrapKind.Alarm, Cell = cell };
    }

    [Theory]
    [InlineData(CloakOfShadows, ArtifactAction.Stealth)]
    [InlineData(TimekeepersHourglass, ArtifactAction.Freeze)]
    [InlineData(TimekeepersHourglass, ArtifactAction.Stasis)]
    [InlineData(MasterThievesArmband, ArtifactAction.Steal)]
    [InlineData(EtherealChains, ArtifactAction.Chains)]
    [InlineData(TalismanOfForesight, ArtifactAction.Scry)]
    public async Task P305_B_InvalidActionDepletedCursedImmuneAndUnequipped(string id, ArtifactAction action)
    {
        var item = await Wear(id);
        int cell = action is ArtifactAction.Stealth or ArtifactAction.Freeze or ArtifactAction.Stasis
            ? -1 : Hero.Cell + 1;
        if (id == MasterThievesArmband) Target();
        if (id == EtherealChains)
        {
            Floor.SetTerrain(cell, TerrainType.Empty);
            Floor.SetTerrain(cell + 1, TerrainType.Wall);
            Floor.Visibility.MarkMapped(cell);
        }
        float now = Time;
        item.CurCharges = 0;
        await Use(item, action, cell);
        Assert.Equal((0, now), (item.CurCharges, Time));
        item.CurCharges = item.MaxCharges;
        item.Cursed = true;
        await Use(item, action, cell);
        item.Cursed = false;
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.MagicImmune, 2);
        await Use(item, action, cell);
        BuffRules.RemoveBuff(Hero.Buffs, BuffKind.MagicImmune);
        await Use(item, ArtifactAction.Prick);
        await Act(HeroIntent.Artifact(item.ItemId, action, item.ItemId, cell));
        Assert.Equal((item.MaxCharges, now, false), (item.CurCharges, Time, item.Artifact!.Active));
        Assert.False(Hero.InStasis);
        await Act(HeroIntent.UnequipArtifact(item.ItemId));
        now = Time;
        await Use(item, action, cell);
        Assert.Equal((item.MaxCharges, now, false), (Bag.FindInBackpack(item.ItemId)!.CurCharges, Time, item.Artifact.Active));
        Assert.False(Hero.InStasis);
    }

    [Theory]
    [InlineData(1, 5)]
    [InlineData(2, 10)]
    [InlineData(5, 10)]
    public async Task P305_A_StasisResumesWithoutRepaymentOrNegativeEffects(int charges, int turns)
    {
        var glass = await Wear(TimekeepersHourglass);
        glass.CurCharges = charges;
        float start = Time, hunger = Hero.Hunger.Level;
        await Use(glass, ArtifactAction.Stasis);
        Assert.Equal(start, Time);
        Assert.Equal(charges - Math.Min(2, charges), glass.CurCharges);
        Assert.Equal(turns, BuffRules.GetBuff(Hero.Buffs, BuffKind.TimeStasis)!.Remaining);
        Hero.Hp -= 5;
        BuffRules.ApplyBurning(Hero.Buffs);
        BuffRules.SetBleeding(Hero.Buffs, 8);
        Assert.Equal(100, Hero.Hp);
        Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.Burning));
        Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.Bleeding));
        await Resume();
        await Act(HeroIntent.Wait());
        Assert.Equal(start + turns, Time);
        Assert.Equal(hunger, Hero.Hunger.Level);
        Assert.False(Hero.InStasis);
        Assert.Equal(glass.CurCharges, Bag.Artifact(TimekeepersHourglass)!.CurCharges);
    }

    [Fact]
    public async Task P305_A_FreezeOnlyPaysAtStartAndWhenTimeCrossesZero()
    {
        var glass = await Wear(TimekeepersHourglass);
        glass.CurCharges = 2;
        float start = Time;
        int cell = Hero.Cell + 1;
        SetTrap(cell);
        await Use(glass, ArtifactAction.Freeze);
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal(cell, Hero.Cell);
        Assert.True(Floor.Traps[cell].Active);
        await Act(HeroIntent.Wait());
        Assert.Equal((start, 1, 0f), (Time, glass.CurCharges, glass.Artifact!.Timer));
        Assert.True(glass.Artifact.Active);
        await Resume();
        glass = Bag.Artifact(TimekeepersHourglass)!;
        Assert.Equal(cell, Assert.Single(glass.Artifact!.DelayedPresses));
        await Act(HeroIntent.Wait());
        Assert.Equal((start, 0, 1f, true), (Time, glass.CurCharges, glass.Artifact.Timer, glass.Artifact.Active));
        await Act(HeroIntent.Wait());
        Assert.Equal((start, 0, false, false), (Time, glass.CurCharges, glass.Artifact.Active, Floor.Traps[cell].Active));
        Assert.True(glass.Artifact.DelayedPresses.IsDefaultOrEmpty);
        await Act(HeroIntent.Wait());
        Assert.Equal(start + 1, Time);
    }

    [Theory]
    [InlineData("cancel")]
    [InlineData("unequip")]
    [InlineData("drop")]
    public async Task P305_B_ReleaseDelayedPressOnCancelOrRemoval(string mode)
    {
        var glass = await Wear(TimekeepersHourglass);
        int cell = Hero.Cell + 1;
        SetTrap(cell);
        await Use(glass, ArtifactAction.Freeze);
        await Act(HeroIntent.Step(1, 0));
        Assert.True(Floor.Traps[cell].Active);
        await Act(mode switch
        {
            "drop" => HeroIntent.Drop(glass.ItemId),
            "unequip" => HeroIntent.UnequipArtifact(glass.ItemId),
            _ => HeroIntent.Artifact(glass.ItemId, ArtifactAction.Freeze)
        });
        await Resume();
        Assert.False(Floor.Traps[cell].Active);
        var saved = mode == "drop"
            ? Floor.Items.Single(i => i.ItemId == glass.ItemId).ToItemInstance().Artifact!
            : Bag.FindOwnedAnywhere(glass.ItemId)!.Artifact!;
        Assert.False(saved.Active);
        Assert.True(saved.DelayedPresses.IsDefaultOrEmpty);
    }

    [Fact]
    public async Task P305_B_FreezeDisarmsOutgoingFloorAndKeepsPaidTime()
    {
        var glass = await Wear(TimekeepersHourglass);
        int cell = Hero.Cell + 1;
        SetTrap(cell);
        await Use(glass, ArtifactAction.Freeze);
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal(cell, Assert.Single(glass.Artifact!.DelayedPresses));
        Hero.Cell = Floor.ExitCell;
        await Act(HeroIntent.Descend());
        await Resume();
        Assert.Equal(2, Floor.Depth);
        glass = Bag.Artifact(TimekeepersHourglass)!;
        Assert.True(glass.Artifact!.DelayedPresses.IsDefaultOrEmpty);
        Assert.Equal((true, 1f, 4), (glass.Artifact.Active, glass.Artifact.Timer, glass.CurCharges));
        await Act(HeroIntent.Ascend());
        Assert.Equal(1, Floor.Depth);
        Assert.False(Floor.Traps[cell].Active);
        await Use(glass, ArtifactAction.Freeze);
        Assert.False(glass.Artifact.Active);
    }

    [Fact]
    public async Task P305_B_FreezeEndsBeforeAttackTimeAndReleasesPendingTrapOnlyOnce()
    {
        var glass = await Wear(TimekeepersHourglass);
        int cell = Hero.Cell + 1;
        SetTrap(cell);
        float start = Time;
        await Use(glass, ArtifactAction.Freeze);
        await Act(HeroIntent.Step(1, 0));
        var mob = Target();
        await Act(HeroIntent.Step(1, 0));
        Assert.True(mob.Hp < 100);
        Assert.False(glass.Artifact!.Active);
        Assert.True(glass.Artifact.DelayedPresses.IsDefaultOrEmpty);
        Assert.False(Floor.Traps[cell].Active);
        Assert.True(Time > start);
    }

    [Fact]
    public async Task P305_A_CloakExpendsLastChargeForFourTicksAndLevelsExactlyOnce()
    {
        var cloak = await Wear(CloakOfShadows);
        ArtifactRules.GainCastExperience(cloak, 1, 4);
        cloak.CurCharges = 1;
        float start = Time;
        await Use(cloak, ArtifactAction.Stealth);
        Assert.Equal((start + 1, 1, 0, 4), (Time, cloak.Level, cloak.CurCharges, cloak.MaxCharges));
        Assert.Equal((true, 4f, 0), (cloak.Artifact!.Active, cloak.Artifact.Timer, cloak.Artifact.Exp));
        await Act(HeroIntent.Wait());
        await Resume();
        cloak = Bag.Artifact(CloakOfShadows)!;
        await Act(HeroIntent.Search());
        Assert.Equal((true, 1f, 0), (cloak.Artifact!.Active, cloak.Artifact.Timer, cloak.CurCharges));
        await Act(HeroIntent.Wait());
        Assert.Equal((false, 0f, 0, 0f), (cloak.Artifact.Active, cloak.Artifact.Timer, cloak.CurCharges, cloak.PartialCharge));
        await Act(HeroIntent.Wait());
        Assert.True(cloak.PartialCharge > 0);
    }

    [Fact]
    public async Task P305_B_CloakTogglePreservesOrdinaryInvisibilityButAttackDispelsBoth()
    {
        var cloak = await Wear(CloakOfShadows);
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Invisibility, 20);
        await Use(cloak, ArtifactAction.Stealth);
        float now = Time;
        await Use(cloak, ArtifactAction.Stealth);
        Assert.Equal(now, Time);
        Assert.True(BuffRules.HasBuff(Hero.Buffs, BuffKind.Invisibility));
        Assert.False(cloak.Artifact!.Active);
        await Use(cloak, ArtifactAction.Stealth);
        var mob = Target();
        await Act(HeroIntent.Step(1, 0));
        Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.Invisibility));
        Assert.False(cloak.Artifact.Active);
        Assert.True(mob.Hp < 100);
        Assert.Equal(1, cloak.CurCharges);
    }

    [Fact]
    public async Task P305_A_ChainPullPassesAnIntermediateWallButNeedsAConnectedDestination()
    {
        var chains = await Wear(EtherealChains);
        List<DungeonFeedbackEvent> cues = [];
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e => cues.AddRange(e.Snapshot.Feedback));
        List<RunRequestResultEvent> results = [];
        _arch.Context.RegisterEvent<RunRequestResultEvent>(results.Add);
        int w = Floor.Size.Width;
        int start = Hero.Cell, landing = start - 2 * w;
        Floor.SetTerrain(start - w, TerrainType.Wall);
        for (int y = -1; y <= 1; y++)
        for (int x = -1; x <= 1; x++)
            Floor.SetTerrain(landing + y * w + x, TerrainType.Wall);
        Floor.SetTerrain(landing, TerrainType.Empty);
        Floor.Visibility.MarkMapped(landing);
        float time = Time;
        await Use(chains, ArtifactAction.Chains, landing);
        Assert.Equal((start, time, 5), (Hero.Cell, Time, chains.CurCharges));
        Floor.SetTerrain(start - w + 1, TerrainType.Empty);
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Roots, 1);
        await Use(chains, ArtifactAction.Chains, landing);
        BuffRules.RemoveBuff(Hero.Buffs, BuffKind.Roots);
        chains.CurCharges = 1;
        await Use(chains, ArtifactAction.Chains, landing);
        Assert.Equal((start, time, 1), (Hero.Cell, Time, chains.CurCharges));
        Assert.Empty(cues);
        Assert.Equal(new[] { "cant_reach", "rooted", "no_charge" }.Select(k => "items.artifacts.etherealchains." + k),
            results.Select(r => r.DiagnosticMessage));
        chains.CurCharges = 5;
        SetTrap(landing);
        await Use(chains, ArtifactAction.Chains, landing);
        Assert.Equal((landing, time + 1, 3), (Hero.Cell, Time, chains.CurCharges));
        Assert.False(Floor.Traps[landing].Active);
        Assert.Equal(new DungeonFeedbackEvent(DungeonFeedbackKind.ChainCast, start, landing, 2)
            { PullLanding = landing }, cues[0]);
        Assert.Contains(cues.Skip(1), c => c.Kind == DungeonFeedbackKind.TrapTriggered);
        await Resume();
        Assert.Equal(landing, Hero.Cell);
        Assert.Equal(3, Bag.Artifact(EtherealChains)!.CurCharges);
    }

    [Fact]
    public async Task P305_A_ChainPullsMobToFirstOpenCellEvenIfHeroRooted()
    {
        var chains = await Wear(EtherealChains);
        List<DungeonFeedbackEvent> cues = [];
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e => cues.AddRange(e.Snapshot.Feedback));
        var enemy = Target();
        int w = Floor.Size.Width, start = Hero.Cell;
        enemy.Cell = start - 3 * w;
        for (var i = 1; i <= 3; i++) Floor.SetTerrain(start - i * w, TerrainType.Empty);
        Floor.Visibility.MarkMapped(enemy.Cell);
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Roots, 3);
        BuffRules.ApplyDurationBuff(enemy.Buffs, BuffKind.Paralysis, 10);
        await Use(chains, ArtifactAction.Chains, enemy.Cell);
        Assert.Equal((start, start - w, 3), (Hero.Cell, enemy.Cell, chains.CurCharges));
        float now = Time;
        await Use(chains, ArtifactAction.Chains, enemy.Cell);
        Assert.Equal((start - w, 3, now), (enemy.Cell, chains.CurCharges, Time));
        Assert.Equal(new DungeonFeedbackEvent(DungeonFeedbackKind.ChainCast, start, start - 3 * w, 2)
            { PullLanding = start - w }, Assert.Single(cues, c => c.Kind == DungeonFeedbackKind.ChainCast));
    }

    [Fact]
    public async Task P305_A_StealDebuffsInstantlyAndCannotDuplicateLootAfterResumeOrDeath()
    {
        var arm = await Wear(MasterThievesArmband);
        arm.CurCharges = 2;
        int cell = Hero.Cell + 1;
        var old = Target();
        var fish = MobState.Create(old.ActorId, MobKind.Piranha, cell);
        fish.NextBuffTickTime = old.NextBuffTickTime;
        Floor.Mobs[fish.ActorId] = fish;
        Floor.SetTerrain(cell, TerrainType.Water);
        float time = Time;
        await Use(arm, ArtifactAction.Steal, cell);
        Assert.Equal((1, time, 2, 1), (arm.CurCharges, Time, fish.Theft, Bag.CountByDefinition(MysteryMeat)));
        foreach (var kind in new[] { BuffKind.Blindness, BuffKind.Cripple, BuffKind.Weakness })
            Assert.Equal(5, BuffRules.GetBuff(fish.Buffs, kind)!.Remaining);
        await Resume();
        arm = Bag.Artifact(MasterThievesArmband)!;
        fish = Floor.Mobs[fish.ActorId];
        Assert.Equal(2, fish.Theft);
        await Use(arm, ArtifactAction.Steal, cell);
        Assert.Equal((0, 1, 0), (arm.CurCharges, arm.Level, arm.Artifact!.Exp));
        Floor.SetTerrain(cell, TerrainType.Empty);
        await Act(HeroIntent.Search());
        Assert.False(fish.IsAlive);
        Assert.Equal(1, Bag.CountByDefinition(MysteryMeat));
        Assert.DoesNotContain(Floor.Items, i => i.Cell == cell && i.DefinitionId == MysteryMeat);
    }

    [Fact]
    public async Task P305_B_StolenLootFallsAtHeroWhenPackFullAndDoesNotRollAgain()
    {
        var arm = await Wear(MasterThievesArmband);
        arm.CurCharges = 2;
        while (!Bag.IsBackpackFull) Give(Dagger);
        var old = Target();
        var fish = MobState.Create(old.ActorId, MobKind.Piranha, old.Cell);
        fish.NextBuffTickTime = old.NextBuffTickTime;
        Floor.Mobs[fish.ActorId] = fish;
        Floor.SetTerrain(fish.Cell, TerrainType.Water);
        await Use(arm, ArtifactAction.Steal, fish.Cell);
        int nextId = Dungeon.NextItemId;
        await Use(arm, ArtifactAction.Steal, fish.Cell);
        Assert.Equal(nextId, Dungeon.NextItemId);
        Assert.Equal(0, Bag.CountByDefinition(MysteryMeat));
        Assert.Equal(1, Assert.Single(Floor.Items, i => i.Cell == Hero.Cell && i.DefinitionId == MysteryMeat).Quantity);
    }

    [Fact]
    public async Task P305_B_ArmbandInvalidCellAndOverlevelDoNotRollLoot()
    {
        var arm = await Wear(MasterThievesArmband);
        arm.CurCharges = 1;
        float now = Time;
        await Use(arm, ArtifactAction.Steal, Hero.Cell);
        await Use(arm, ArtifactAction.Steal, Hero.Cell + 2);
        Assert.Equal((1, 0), (arm.CurCharges, arm.Artifact!.Exp));
        var old = Target();
        var gnoll = MobState.Create(old.ActorId, MobKind.Gnoll, old.Cell);
        Floor.Mobs[gnoll.ActorId] = gnoll;
        Hero.Level = gnoll.MaxExpLevel + 3;
        gnoll.SawHeroLastTurn = true;
        gnoll.AiState = MobAiState.Hunting;
        await Use(arm, ArtifactAction.Steal, gnoll.Cell);
        Assert.Equal((now, 0, 3, 0), (Time, arm.CurCharges, arm.Artifact.Exp, gnoll.Theft));
        Assert.Equal(3, BuffRules.GetBuff(gnoll.Buffs, BuffKind.Blindness)!.Remaining);
        Assert.False(BuffRules.HasBuff(gnoll.Buffs, BuffKind.Weakness));
    }

    [Fact]
    public async Task P305_B_CursedTalismanSuppressesWarningAndDoublesSearchHunger()
    {
        var charm = Give(TalismanOfForesight);
        charm.Cursed = true;
        SetTrap(Hero.Cell + 1);
        await Act(HeroIntent.Equip(charm.ItemId));
        Assert.False(charm.Artifact!.Warning);
        float hunger = Hero.Hunger.Level;
        await Act(HeroIntent.Search());
        Assert.Equal(hunger + 12, Hero.Hunger.Level);
        Assert.Equal((0, 0f), (charm.CurCharges, charm.PartialCharge));
    }

    [Fact]
    public async Task P305_A_TalismanWarnsOnceAndChargesFromSearch()
    {
        int cell = Hero.Cell + 1;
        SetTrap(cell);
        Floor.SetTerrain(Hero.Cell - 1, TerrainType.SecretDoor);
        var charm = await Wear(TalismanOfForesight);
        Assert.True(charm.Artifact!.Warning);
        await Resume();
        charm = Bag.Artifact(TalismanOfForesight)!;
        Assert.True(charm.Artifact!.Warning);
        await Act(HeroIntent.Search());
        Assert.False(charm.Artifact.Warning);
        Assert.Equal(TerrainType.Trap, Floor.Terrain[cell]);
        Assert.True(charm.CurCharges >= 12);
    }

    [Fact]
    public async Task P305_A_TalismanExtendsShortAimAndTracksEnemyBehindWall()
    {
        var charm = await Wear(TalismanOfForesight);
        int start = Hero.Cell, w = Floor.Size.Width;
        // 入口指南会单独被标记，避开它及周围八格。
        int target = start - w * 4 + 1;
        var enemy = Target();
        enemy.Cell = target;
        // 确保发现暗门前后都无法从两侧看到目标。
        for (int dx = -3; dx <= 3; dx++)
            Floor.SetTerrain(start - w + dx, TerrainType.Wall);
        Floor.SetTerrain(start - 2 * w, TerrainType.SecretDoor);
        Floor.SetTerrain(target, TerrainType.Empty);
        BuffRules.ApplyDurationBuff(enemy.Buffs, BuffKind.Paralysis, 20);
        await Act(HeroIntent.Wait());
        Assert.False(Floor.Visibility.IsVisible(target));
        float now = Time;
        List<DungeonFeedbackEvent> cues = [];
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e => cues.AddRange(e.Snapshot.Feedback));
        charm.CurCharges = 4;
        await Use(charm, ArtifactAction.Scry, start - w);
        Assert.Equal(now, Time);
        charm.CurCharges = 5;
        await Use(charm, ArtifactAction.Scry, start - w);
        Assert.Equal((now + 1, 0, 1), (Time, charm.CurCharges, charm.Level));
        var scan = Assert.Single(cues, c => c.Kind == DungeonFeedbackKind.TalismanScan);
        Assert.Equal((start, start - 5 * w), (scan.SourceCell, scan.TargetCell));
        Assert.Contains(target, scan.ScannedCells);
        Assert.DoesNotContain(start + w, scan.ScannedCells);
        Assert.Contains(cues, c => c.Kind == DungeonFeedbackKind.SecretFound && c.TargetCell == start - 2 * w);
        Assert.Contains(Dungeon.BuildViewSnapshot().LogMessages, m => m?.Action == AdventureAction.TalismanStronger);
        Assert.True(enemy.Detected);
        Assert.True(Floor.Visibility.IsVisible(target));
        Assert.Equal(TerrainType.Door, Floor.Terrain[start - 2 * w]);
        await Resume();
        enemy = Floor.Mobs[enemy.ActorId];
        Assert.True(enemy.Detected);
        enemy.Cell = target - 2 * w;
        Floor.SetTerrain(enemy.Cell, TerrainType.Empty);
        await Act(HeroIntent.Wait());
        Assert.True(Floor.Visibility.IsVisible(enemy.Cell));
        Assert.False(Floor.Visibility.IsVisible(target), $"target {target} hero {Hero.Cell} enemy {enemy.Cell} remembered {string.Join(",", Bag.Artifact(TalismanOfForesight)!.Artifact!.Awareness)}");
        for (int i = 0; i < 3; i++) await Act(HeroIntent.Wait());
        Assert.False(Floor.Visibility.IsVisible(enemy.Cell));
    }
}
