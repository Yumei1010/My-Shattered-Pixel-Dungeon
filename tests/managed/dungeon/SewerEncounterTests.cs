using System.Text.Json.Nodes;
using System.Runtime.CompilerServices;
using MyShatteredPixelDungeon.scripts.model.run;
using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.events;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.random;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.simulation;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.system.dungeon;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;
using MyShatteredPixelDungeon.Tests.items;
using Xunit;
using Xunit.Abstractions;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.dungeon;

public sealed partial class SewerEncounterTests(ITestOutputHelper output) : EquipmentCommandFixture
{
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "InitializeVariant")]
    private static extern void InitializeVariant(MobState mob, MobVariant variant);

    // 模拟同一死亡回调再次派发，不为测试增加业务命令。
    [UnsafeAccessor(UnsafeAccessorKind.StaticMethod, Name = "HandleMobDeath")]
    private static extern void NotifyDeath(DungeonGameplaySystem? system, RunId run, DungeonModel dungeon,
        FloorRuntimeState floor, HeroState hero, MobState mob, ActorModel actors, IRandomStream rng,
        List<DungeonFeedbackEvent> feedback, bool heroAttack = false);

    private ActorModel Actors => _arch.Context.GetModel<ActorModel>()!;
    private RandomModel Random => _arch.Context.GetModel<RandomModel>()!;
    private DungeonFeedbackEvent[] _events = [];

    private void Corridor()
    {
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e => _events = [.. e.Snapshot.Feedback]);
        Floor.Mobs.Clear();
        Actors.ClearForFloor(Run);
        Actors.RegisterActor(Run, Hero.ActorId, Time, 0, ActorPriorities.Hero, Dungeon.AllocateRegistrationOrder(Run));
        int w = Floor.Size.Width;
        Hero.Cell = Floor.Size.PointToCell(4, Floor.Size.Height / 2);
        for (int y = -1; y <= 1; y++)
        for (int x = -2; x <= 11; x++)
        {
            int c = Hero.Cell + x + y * w;
            Floor.SetTerrain(c, y == 0 && x is > -2 and < 11 ? TerrainType.Empty : TerrainType.Wall);
            Floor.Items.RemoveAll(i => i.Cell == c);
            Floor.Heaps.Remove(c);
            Floor.Plants.Remove(c);
        }
        var view = new bool[Floor.Size.Length];
        Array.Fill(view, true, Hero.Cell - 1, 10);
        Floor.Visibility.ApplyCurrentFov(view);
    }

    private MobState Spawn(MobKind kind, int dx, MobVariant variant = MobVariant.None)
    {
        var id = Actors.AllocateActorId(Run);
        var mob = MobState.Create(id, kind, Hero.Cell + dx);
        InitializeVariant(mob, variant);
        mob.NextBuffTickTime = Time + 1;
        Floor.Mobs[id] = mob;
        Actors.RegisterActor(Run, id, Time, 0, ActorPriorities.Mob, Dungeon.AllocateRegistrationOrder(Run));
        return mob;
    }

    [Theory]
    [InlineData(BuffKind.Burning, false, false, 1)]
    [InlineData(BuffKind.Burning, true, false, 0)]
    [InlineData(BuffKind.Burning, true, true, 4)]
    [InlineData(BuffKind.Ooze, false, false, 1)]
    [InlineData(BuffKind.Ooze, true, false, 0)]
    [InlineData(BuffKind.Ooze, true, true, 2)]
    public void P507_WaterForecastPreservesBuffsAndRandomStream(BuffKind kind, bool acted, bool flying, int expected)
    {
        Corridor();
        var rat = Spawn(MobKind.Rat, 1);
        Floor.SetTerrain(rat.Cell, TerrainType.Water);
        rat.Flying = flying;
        var buff = new ActorBuffState { Kind = kind, Remaining = 4, Acted = acted };
        rat.Buffs.Add(buff);
        var random = Random.CaptureStack(Run);
        var projected = Assert.Single(Dungeon.BuildViewSnapshot().VisibleMobs);
        Assert.Equal(expected, Assert.Single(projected.Buffs).EstimatedDamage);
        Assert.Equal(projected, Assert.Single(Dungeon.BuildViewSnapshot().VisibleMobs));
        Assert.Equal(random, Random.CaptureStack(Run));
        Assert.Equal((acted, 4f), (buff.Acted, buff.Remaining));
    }

    private async Task Turn(MobState mob, HeroIntent intent)
    {
        await Act(intent);
        output.WriteLine($"t={Time} hero={Hero.Cell}/{Hero.Hp} xp={Hero.Exp} mob={mob.Kind}/{mob.Variant} " +
            $"cell={mob.Cell} hp={mob.Hp} ai={mob.AiState} target={mob.TargetCell} sees={mob.SawHeroLastTurn} " +
            $"visible={Floor.Visibility.IsVisible(mob.Cell)} events={string.Join(',', _events.Select(e => e.Kind))} " +
            $"drops={string.Join(',', Floor.Items.Where(i => Floor.Size.ChebyshevDistance(mob.Cell, i.Cell) <= 1).Select(i => i.DefinitionId))}");
    }

    [Theory]
    [InlineData(MobKind.Rat, MobVariant.None, 1)]
    [InlineData(MobKind.Rat, MobVariant.Albino, 2)]
    [InlineData(MobKind.Snake, MobVariant.None, 2)]
    [InlineData(MobKind.Gnoll, MobVariant.None, 2)]
    [InlineData(MobKind.Gnoll, MobVariant.GnollExile, 2)]
    [InlineData(MobKind.Swarm, MobVariant.None, 3)]
    [InlineData(MobKind.Crab, MobVariant.None, 4)]
    [InlineData(MobKind.Crab, MobVariant.HermitCrab, 4)]
    [InlineData(MobKind.Slime, MobVariant.None, 4)]
    [InlineData(MobKind.Slime, MobVariant.CausticSlime, 4)]
    [InlineData(MobKind.Thief, MobVariant.None, 5)]
    [InlineData(MobKind.Thief, MobVariant.Bandit, 5)]
    public async Task P401_A_DiscoverPursueLoseAndSettleOnce(MobKind kind, MobVariant variant, int xp)
    {
        Corridor();
        var mob = Spawn(kind, 1, variant);
        if (variant == MobVariant.GnollExile)
        {
            await Turn(mob, HeroIntent.Wait());
            Assert.Equal(MobAiState.Passive, mob.AiState);
            Assert.False(mob.SawHeroLastTurn);
            BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Hex, 3);
            mob.Cell = Hero.Cell + 2;
            mob.AttackSkill = 10000;
        }
        float before = Time;
        await Turn(mob, HeroIntent.Wait());
        Assert.Equal(before + 1, Time);
        Assert.Equal(MobAiState.Hunting, mob.AiState);
        Assert.True(mob.SawHeroLastTurn);
        Assert.Equal(Hero.Cell, mob.TargetCell);
        if (variant == MobVariant.GnollExile)
            Assert.Contains(_events, e => e.Kind == DungeonFeedbackKind.MobAttackHit);
        else Assert.Equal(Hero.MaxHp, Hero.Hp);

        mob.Cell = Hero.Cell + 5;
        await Turn(mob, HeroIntent.Wait());
        Assert.Equal(Hero.Cell + (kind == MobKind.Crab && variant == MobVariant.None ? 3 : 4), mob.Cell);
        Floor.SetTerrain(Hero.Cell + 2, TerrainType.Wall);
        await Turn(mob, HeroIntent.Wait());
        Assert.Equal(MobAiState.Wandering, mob.AiState);
        Assert.False(mob.SawHeroLastTurn);
        Assert.False(Floor.Visibility.IsVisible(mob.Cell));
        Floor.SetTerrain(Hero.Cell + 2, TerrainType.Empty);
        mob.Cell = Hero.Cell + 1;
        mob.Hp = 1;
        Hero.EquippedWeapon!.Level = 8;
        Hero.AttackSkill = 10000;
        await Turn(mob, HeroIntent.Step(1, 0));
        Assert.False(mob.IsAlive);
        Assert.Equal(xp, Hero.Exp);
        Assert.Single(_events, e => e.Kind == DungeonFeedbackKind.MobDied);
        var drops = Floor.Items.Where(i => Floor.Size.ChebyshevDistance(i.Cell, mob.Cell) <= 1).ToArray();
        string[] expected = (kind, variant) switch
        {
            (_, MobVariant.Albino) => ["mystery_meat"],
            (_, MobVariant.HermitCrab) => ["mystery_meat", "armor_leather"],
            (_, MobVariant.CausticSlime) => ["sickle", "goo_blob"],
            (_, MobVariant.GnollExile) => ["gold", "scroll_mirror_image", "potion_liquid_flame"],
            (_, MobVariant.Bandit) => ["ring_accuracy"],
            (MobKind.Gnoll, _) => ["gold"],
            (MobKind.Snake, _) => ["seed_mageroyal"],
            (MobKind.Slime, _) => ["sickle"],
            (MobKind.Swarm, _) => ["potion_healing"],
            _ => []
        };
        Assert.Equal(expected, drops.Select(i => i.DefinitionId));
        if (variant == MobVariant.Bandit) Assert.Equal(1, Floor.Drops.Misc);

        var events = new List<DungeonFeedbackEvent>();
        var random = new JavaRandomStream(0);
        var initial = random.Capture();
        int count = Floor.Items.Count;
        NotifyDeath(null, Run, Dungeon, Floor, Hero, mob, Actors, random, events);
        Assert.Empty(events);
        Assert.Equal(initial, random.Capture());
        Assert.Equal(count, Floor.Items.Count);
        Assert.Equal(xp, Hero.Exp);
    }

    [Fact]
    public async Task P401_B_SearchUsesVisibleAdjacentCellsAndMovementRemembersTheDoor()
    {
        Corridor();
        int start = Hero.Cell;
        Floor.SetTerrain(start + 1, TerrainType.SecretDoor);
        Floor.SetTerrain(start + 2, TerrainType.SecretDoor);
        Floor.SetTerrain(start - 1, TerrainType.SecretDoor);
        var view = new bool[Floor.Size.Length];
        view[start] = view[start + 1] = true;
        Floor.Visibility.ApplyCurrentFov(view);
        await Act(HeroIntent.Search());
        Assert.Equal(2, Time);
        Assert.Equal(6, Hero.Hunger.Level);
        Assert.Equal(TerrainType.Door, Floor.Terrain[start + 1]);
        Assert.Equal(TerrainType.SecretDoor, Floor.Terrain[start + 2]);
        Assert.Equal(TerrainType.SecretDoor, Floor.Terrain[start - 1]);
        Assert.Single(_events, e => e.Kind == DungeonFeedbackKind.SecretFound);
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal(start + 1, Hero.Cell);
        Assert.Equal(TerrainType.OpenDoor, Floor.Terrain[Hero.Cell]);
        Assert.True(Floor.Visibility.IsVisited(Hero.Cell));
        Assert.Equal(7, Hero.Hunger.Level);
    }

    [Fact]
    public async Task P401_B_RestAndMovementStopOnStatusAndEnemies()
    {
        Corridor();
        Hero.Hp -= 5;
        var rat = Spawn(MobKind.Rat, 3);
        BuffRules.ApplyDurationBuff(rat.Buffs, BuffKind.Paralysis, 3);
        await Turn(rat, HeroIntent.Rest());
        Assert.Equal(1, Time);
        Assert.Equal(Hero.Cell + 3, rat.Cell);
        Assert.False(rat.SawHeroLastTurn);
        int start = Hero.Cell;
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Roots, 2);
        await Act(HeroIntent.MoveTo(start + 2));
        Assert.Equal(start, Hero.Cell);
        Assert.Equal(1, Time);
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Paralysis, 2);
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal(start, Hero.Cell);
        Assert.False(BuffRules.IsParalyzed(Hero.Buffs));
    }

    private void OnlyItem(string definition, int level, int count)
    {
        var item = ItemInstance.Create(Dungeon.AllocateItemId(Run), definition, count, level, true, false);
        var ids = Bag.Identification;
        Bag.Restore(Hero.EquippedWeapon, Hero.EquippedArmor, [item], ids.KnownTypes.ToArray(),
            potionLabels: ids.PotionLabels.ToDictionary(), scrollLabels: ids.ScrollLabels.ToDictionary(),
            ringLabels: ids.RingLabels.ToDictionary());
    }

    private async Task<JsonNode> SavedMob()
    {
        await Resume();
        var file = new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId);
        var doc = JsonNode.Parse(await File.ReadAllTextAsync(file))!;
        return doc["dungeon"]!["floors"]![0]!["mobs"]![0]!;
    }

    [Theory]
    [InlineData(MobVariant.None)]
    [InlineData(MobVariant.Bandit)]
    public async Task P401_A_TheftSplitsOneThenFleesAndReturnsTheSameInstance(MobVariant variant)
    {
        Corridor();
        OnlyItem(Ration, 0, 2);
        var stack = Bag.Backpack.Single();
        var thief = Spawn(MobKind.Thief, 1, variant);
        thief.AiState = MobAiState.Hunting;
        thief.AttackSkill = 10000;
        await Turn(thief, HeroIntent.Wait());
        var stolen = Assert.Single(thief.LootItems);
        Assert.NotEqual(stack.ItemId, stolen.ItemId);
        Assert.Equal(1, stack.Quantity);
        Assert.Equal(1, stolen.Quantity);
        Assert.Equal(MobAiState.Fleeing, thief.AiState);
        Assert.Equal(Hero.Cell + 2, thief.Cell);
        Assert.True(Actors.TryGetEntry(thief.ActorId, out var entry));
        Assert.Equal(1.7f, entry.Time, 4);
        foreach (var kind in new[] { BuffKind.Blindness, BuffKind.Cripple, BuffKind.Poison })
            Assert.Equal(variant == MobVariant.Bandit, BuffRules.HasBuff(Hero.Buffs, kind));

        var docMob = await SavedMob();
        thief = Floor.Mobs[thief.ActorId];
        Assert.Equal(MobAiState.Fleeing, thief.AiState);
        Assert.Equal(stolen.ItemId, Assert.Single(thief.LootItems).ItemId);
        docMob["lootItems"]![0]!["quantity"] = 2;
        Assert.False(RunSaveCodec.DeserializeAndValidate(docMob.Root.ToJsonString()).Success);
        docMob["lootItems"]!.AsArray().Clear();
        Assert.False(RunSaveCodec.DeserializeAndValidate(docMob.Root.ToJsonString()).Success);

        thief.Cell = Hero.Cell + 1;
        thief.Hp = 1;
        Hero.EquippedWeapon!.Level = 10;
        await Turn(thief, HeroIntent.Step(1, 0));
        Assert.False(thief.IsAlive);
        Assert.Empty(thief.LootItems);
        Assert.Single(Floor.Items, i => i.ItemId == stolen.ItemId && i.Quantity == 1);
        Assert.Contains(Floor.Items, i => i.Cell == thief.Cell && i.DefinitionId == Gold);
        Hero.Cell = Floor.ExitCell;
        await Act(HeroIntent.Descend());
        Assert.Equal(2, Floor.Depth);
        await Act(HeroIntent.Ascend());
        Assert.Equal(1, Floor.Depth);
        await Resume();
        Assert.Single(Floor.Items, i => i.ItemId == stolen.ItemId);
        Assert.False(Actors.TryGetEntry(thief.ActorId, out _));
        Assert.Equal(5, Hero.Exp);
    }

    [Theory]
    [InlineData(ScrollUpgrade, 0)]
    [InlineData(Dagger, 1)]
    public async Task P401_B_FailedTheftDoesNotApplyBanditEffects(string item, int level)
    {
        Corridor();
        OnlyItem(item, level, 1);
        var bandit = Spawn(MobKind.Thief, 1, MobVariant.Bandit);
        bandit.AiState = MobAiState.Hunting;
        bandit.AttackSkill = 10000;
        await Turn(bandit, HeroIntent.Wait());
        Assert.Equal(2, _events.Count(e => e.Kind == DungeonFeedbackKind.MobAttackHit));
        Assert.Empty(bandit.LootItems);
        Assert.Equal(item, Assert.Single(Bag.Backpack).DefinitionId);
        Assert.DoesNotContain(Hero.Buffs, b => b.Kind is BuffKind.Blindness or BuffKind.Poison or BuffKind.Cripple);
    }

    [Fact]
    public async Task P401_B_PassiveExileRestoresLegacyDefenseAndRejectsInvalidIdentities()
    {
        Corridor();
        var exile = Spawn(MobKind.Gnoll, 2, MobVariant.GnollExile);
        var data = await SavedMob();
        Assert.Equal(MobAiState.Passive, Floor.Mobs[exile.ActorId].AiState);
        Assert.Equal("passive", data["aiStateId"]!.GetValue<string>());
        data["aiStateId"] = "sleeping";
        data["drMax"] = 1;
        var result = RunSaveCodec.DeserializeAndValidate(data.Root.ToJsonString());
        Assert.True(result.Success, result.DiagnosticMessage);
        var restored = result.Value!.Floors.Single().Mobs[exile.ActorId];
        Assert.Equal(MobAiState.Passive, restored.AiState);
        Assert.Equal(2, restored.DrMax);
        data["aiStateId"] = "fleeing";
        Assert.False(RunSaveCodec.DeserializeAndValidate(data.Root.ToJsonString()).Success);
        data["aiStateId"] = "passive";
        data.AsObject().Remove("variant");
        Assert.False(RunSaveCodec.DeserializeAndValidate(data.Root.ToJsonString()).Success);
    }

    [Fact]
    public async Task P401_B_ExileCannotStrikeThroughAnOccupiedChoke()
    {
        Corridor();
        var exile = Spawn(MobKind.Gnoll, 2, MobVariant.GnollExile);
        exile.AiState = MobAiState.Hunting;
        var blocker = Spawn(MobKind.Rat, 1);
        BuffRules.ApplyDurationBuff(blocker.Buffs, BuffKind.Paralysis, 3);
        await Turn(exile, HeroIntent.Wait());
        Assert.Equal(Hero.Cell + 2, exile.Cell);
        Assert.True(exile.SawHeroLastTurn);
        Assert.DoesNotContain(_events, e => e.Kind is DungeonFeedbackKind.MobAttackHit or DungeonFeedbackKind.MobAttackMiss);
    }

    [Theory]
    [InlineData(0L, false)]
    [InlineData(4096L, true)]
    public async Task P401_A_SleepingRollAndWanderingCost(long seed, bool noticed)
    {
        Corridor();
        var mob = Spawn(MobKind.Rat, 2);
        using (Random.PushSeed(Run, seed)) await Turn(mob, HeroIntent.Wait());
        Assert.Equal(noticed, mob.SawHeroLastTurn);
        Assert.Equal(Hero.Cell + 2, mob.Cell);
        Assert.Equal(noticed ? MobAiState.Hunting : MobAiState.Sleeping, mob.AiState);
        Assert.Equal(noticed ? MobEmote.Alert : MobEmote.Sleep, Assert.Single(Dungeon.BuildViewSnapshot().VisibleMobs).Emote);
        mob.AiState = MobAiState.Wandering;
        await Turn(mob, HeroIntent.Wait());
        Assert.Equal(MobAiState.Hunting, mob.AiState);
        Assert.Equal(Hero.Cell + 1, mob.Cell);
        Assert.Equal(2, Time);
        Assert.Equal(MobEmote.Alert, Assert.Single(Dungeon.BuildViewSnapshot().VisibleMobs).Emote);
        await Turn(mob, HeroIntent.Wait());
        Assert.Equal(MobEmote.None, Assert.Single(Dungeon.BuildViewSnapshot().VisibleMobs).Emote);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task P401_B_PassiveDoorSearchAfterMovingUsesOneTurn(bool noticed)
    {
        Corridor();
        int seed = Enumerable.Range(0, 10000).First(s =>
        {
            float roll = new JavaRandomStream(s).NextFloat();
            return noticed ? roll is >= .18f and < .19f : roll is >= .19f and < .20f;
        });
        output.WriteLine($"seed={seed}, detection roll={new JavaRandomStream(seed).NextFloat()}");
        int door = Hero.Cell + 2;
        Floor.SetTerrain(door, TerrainType.SecretDoor);
        using (Random.PushSeed(Run, seed)) await Act(HeroIntent.Step(1, 0));
        Assert.Equal(noticed ? TerrainType.Door : TerrainType.SecretDoor, Floor.Terrain[door]);
        Assert.Equal(1, Time);
        Assert.Equal(1, Hero.Hunger.Level);
        Assert.Equal(noticed, _events.Any(e => e.Kind == DungeonFeedbackKind.SecretFound));
    }

    [Theory]
    [InlineData(true, 50)]
    [InlineData(false, 6)]
    [InlineData(false, 50)]
    public async Task P401_B_SwarmChecksRawDamageAndFreeOrthogonalCellBeforeArmor(bool blocked, int hp)
    {
        Corridor();
        var mob = Spawn(MobKind.Swarm, 1);
        mob.Hp = hp;
        mob.RootArmor = 20;
        if (blocked) Floor.SetTerrain(mob.Cell + 1, TerrainType.Wall);
        await Turn(mob, HeroIntent.Step(1, 0));
        // 此种子短剑入伤 5，根系护甲挡 3。按扣甲后伤害分裂会在 HP=6 时错误生成子群。
        Assert.Equal(2, Assert.Single(_events, e => e.Kind == DungeonFeedbackKind.HeroSurpriseHit).Amount);
        Assert.Equal(17, mob.RootArmor);
        if (blocked || hp == 6)
        {
            Assert.Single(Floor.Mobs);
            Assert.Equal(hp - 2, mob.Hp);
            return;
        }
        var clone = Assert.Single(Floor.Mobs.Values, m => m != mob);
        Assert.Equal(mob.Cell + 1, clone.Cell);
        Assert.Equal(1, clone.SplitGeneration);
        Assert.Equal(0, clone.ExpReward);
        Assert.Equal(hp - 2, mob.Hp + clone.Hp);
        Assert.Equal((hp - 5) / 2, clone.Hp);
        Assert.True(Actors.TryGetEntry(clone.ActorId, out var scheduled));
        Assert.Equal(1, scheduled.Time);
        Assert.Equal(DungeonFeedbackKind.MobSplit, _events[0].Kind);
    }

    [Theory]
    [InlineData(MobKind.Rat, MobVariant.Albino, BuffKind.Bleeding)]
    [InlineData(MobKind.Slime, MobVariant.CausticSlime, BuffKind.Ooze)]
    public async Task P401_A_VariantAttackEffect(MobKind kind, MobVariant variant, BuffKind effect)
    {
        Corridor();
        var mob = Spawn(kind, 1, variant);
        mob.AttackSkill = 10000;
        mob.DamageMin = mob.DamageMax = 4;
        mob.AiState = MobAiState.Hunting;
        for (int i = 0; i < 10 && !BuffRules.HasBuff(Hero.Buffs, effect); i++)
            await Turn(mob, HeroIntent.Wait());
        Assert.True(BuffRules.HasBuff(Hero.Buffs, effect));
    }

    [Fact]
    public async Task P401_B_ThiefEscapesOutsideSightOnly()
    {
        Corridor();
        var thief = Spawn(MobKind.Thief, 9);
        thief.AiState = MobAiState.Fleeing;
        thief.TargetCell = Hero.Cell;
        thief.LootItems.Add(ItemInstance.Create(Dungeon.AllocateItemId(Run), Ration, 1, 0, true, false));
        int seed = Enumerable.Range(0, 100).First(s => new JavaRandomStream(s).NextInt(9) >= 5);
        using (Random.PushSeed(Run, seed)) await Turn(thief, HeroIntent.Wait());
        Assert.Empty(thief.LootItems);
        Assert.False(Floor.Visibility.IsVisible(thief.Cell));
        Assert.Equal(MobAiState.Wandering, thief.AiState);
        Assert.Equal(0, Hero.Exp);
    }

    [Fact]
    public async Task P401_B_AboveDropCapStillRecoversStolenItem()
    {
        Corridor();
        Hero.Level = 14;
        var thief = Spawn(MobKind.Thief, 1, MobVariant.Bandit);
        thief.Hp = 1;
        Hero.EquippedWeapon!.Level = 10;
        var stolen = ItemInstance.Create(Dungeon.AllocateItemId(Run), Ration, 1, 0, true, false);
        thief.LootItems.Add(stolen);
        await Turn(thief, HeroIntent.Step(1, 0));
        Assert.False(thief.IsAlive);
        Assert.Single(Floor.Items, i => i.ItemId == stolen.ItemId);
        Assert.Equal(0, Floor.Drops.Misc);
        Assert.Equal(0, Hero.Exp);
    }

    [Fact]
    public async Task P401_A_FourthFloorRespawnsUseSewerRotationOutsideSight()
    {
        while (Floor.Depth < 4)
        {
            Hero.Cell = Floor.ExitCell;
            await Act(HeroIntent.Descend());
        }
        foreach (var mob in Floor.Mobs.Values) Actors.RemoveActor(Run, mob.ActorId);
        Floor.Mobs.Clear();
        var seen = new HashSet<MobKind>();
        for (int i = 0; i < 40 && seen.Count < 4; i++)
        {
            Floor.RespawnProgress = 1;
            await Act(HeroIntent.Wait());
            var mob = Assert.Single(Floor.Mobs.Values);
            Assert.False(Floor.Visibility.IsVisible(mob.Cell));
            Assert.NotEqual(Hero.Cell, mob.Cell);
            Assert.True(Actors.TryGetEntry(mob.ActorId, out _));
            seen.Add(mob.Kind);
            Actors.RemoveActor(Run, mob.ActorId);
            Floor.Mobs.Clear();
        }
        Assert.Contains(MobKind.Slime, seen);
        Assert.Contains(MobKind.Swarm, seen);
        Assert.Contains(MobKind.Gnoll, seen);
        Assert.Contains(MobKind.Crab, seen);
    }

    [Fact]
    public async Task P401_R1_HitBehindGrassDoesNotGiveExileSight()
    {
        Corridor();
        var exile = Spawn(MobKind.Gnoll, 4, MobVariant.GnollExile);
        Floor.SetTerrain(Hero.Cell + 2, TerrainType.HighGrass);
        var stone = Bag.FindFirstInBackpackByDefinition(ThrowingStone)!;
        await Turn(exile, HeroIntent.Throw(stone.ItemId, exile.Cell));
        Assert.True(exile.Hp < exile.MaxHp);
        Assert.False(exile.SawHeroLastTurn);
        Assert.Equal(MobAiState.Passive, exile.AiState);
        Assert.Equal(Hero.Cell + 3, exile.Cell);
        Floor.SetTerrain(Hero.Cell + 2, TerrainType.Empty);
        await Turn(exile, HeroIntent.Wait());
        Assert.False(exile.ExileAlerted);
        Assert.Equal(MobAiState.Passive, exile.AiState);
    }

    [Fact]
    public async Task P401_R1_HunterFollowsLastSeenCellAcrossResumeWithoutTrackingInvisibleHero()
    {
        Corridor();
        var mob = Spawn(MobKind.Gnoll, 4);
        mob.AiState = MobAiState.Hunting;
        int lastSeen = Hero.Cell;
        await Turn(mob, HeroIntent.Wait());
        Assert.Equal(lastSeen + 3, mob.Cell);
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Invisibility, 10);
        await Turn(mob, HeroIntent.Step(-1, 0));
        Assert.Equal(lastSeen - 1, Hero.Cell);
        Assert.Equal(lastSeen, mob.TargetCell);
        Assert.False(mob.SawHeroLastTurn);
        await Resume();
        mob = Floor.Mobs[mob.ActorId];
        for (int dx = 1; dx >= 0; dx--)
        {
            await Turn(mob, HeroIntent.Wait());
            Assert.Equal(lastSeen + dx, mob.Cell);
            Assert.Equal(lastSeen, mob.TargetCell);
            Assert.False(mob.SawHeroLastTurn);
        }
        await Turn(mob, HeroIntent.Wait());
        Assert.Equal(MobAiState.Wandering, mob.AiState);
        Assert.Equal(MobEmote.Lost, Assert.Single(Dungeon.BuildViewSnapshot().VisibleMobs).Emote);
        Assert.Equal(Hero.MaxHp, Hero.Hp);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task P401_R1_StolenHoneypotBeeFollowsThiefAndGuardsRecoveredPot(bool alreadyBroken)
    {
        Corridor();
        OnlyItem(Honeypot, 0, 1);
        int pot = Bag.Backpack.Single().ItemId;
        if (alreadyBroken)
        {
            await Act(HeroIntent.UseItem(pot));
            var guard = Assert.Single(Floor.Mobs.Values, m => m.Kind == MobKind.Bee);
            guard.Cell = Hero.Cell + 4;
            Assert.Equal(-1, guard.PotCell);
        }
        var thief = Spawn(MobKind.Thief, 1);
        thief.AiState = MobAiState.Hunting;
        thief.AttackSkill = 10000;
        await Turn(thief, HeroIntent.Wait());
        Assert.Empty(Bag.Backpack);
        var stolen = Assert.Single(thief.LootItems);
        Assert.Equal(pot, stolen.ItemId);
        Assert.Equal(ShatteredPot, stolen.DefinitionId);
        var bee = Assert.Single(Floor.Mobs.Values, m => m.Kind == MobKind.Bee);
        Assert.Null(bee.PotCell);
        // 新生成的蜜蜂占据唯一退路。已有蜜蜂在更远处，窃贼能先退一格。
        var expected = alreadyBroken ? MobAiState.Fleeing : MobAiState.Hunting;
        Assert.Equal(expected, thief.AiState);
        Assert.Equal(thief.ActorId, bee.PotHolder);
        var root = (await SavedMob()).Root;
        var saved = root["dungeon"]!["floors"]![0]!["mobs"]!.AsArray();
        var guardDto = saved.Single(n => (string?)n!["kindId"] == "bee")!;
        Assert.Equal(thief.ActorId.Value, (int)guardDto["potHolderId"]!);
        guardDto["potHolderId"] = Hero.ActorId.Value;
        Assert.False(RunSaveCodec.DeserializeAndValidate(root.ToJsonString()).Success);
        guardDto["potHolderId"] = thief.ActorId.Value;
        guardDto["potCell"] = -1;
        Assert.False(RunSaveCodec.DeserializeAndValidate(root.ToJsonString()).Success);
        thief = Floor.Mobs[thief.ActorId];
        bee = Floor.Mobs[bee.ActorId];
        Assert.Equal(pot, Assert.Single(thief.LootItems).ItemId);
        Assert.Equal(thief.ActorId, bee.PotHolder);
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e => _events = [.. e.Snapshot.Feedback]);
        // 普通蜂的 1–3 点伤害可能被窃贼的 0–3 点减伤完全抵消。固定防御，只核对追击对象和结算。
        bee.AttackSkill = 10000;
        thief.DrMax = 0;
        int before = thief.Hp;
        // 只检查蜜蜂出手的影响，避免窃贼在单格走廊被堵住后自行转为反击。
        bee.Cell = thief.Cell + 1;
        Actors.UpdateTime(Run, thief.ActorId, Time + 1);
        await Turn(thief, HeroIntent.Wait());
        var sting = Assert.Single(_events, e => e.Kind == DungeonFeedbackKind.MobAttackHit);
        Assert.Equal((bee.Cell, thief.Cell, before - thief.Hp), (sting.SourceCell, sting.TargetCell, sting.Amount));
        Assert.InRange(sting.Amount, bee.DamageMin, bee.DamageMax);
        Assert.Equal(expected, thief.AiState);
        thief.Cell = Hero.Cell + 1;
        bee.Cell = Hero.Cell + 4;
        thief.Hp = 1;
        Hero.EquippedWeapon!.Level = 10;
        await Turn(thief, HeroIntent.Step(1, 0));
        Assert.False(thief.IsAlive);
        Assert.Null(bee.PotHolder);
        Assert.Equal(thief.Cell, bee.PotCell);
        Assert.Single(Floor.Items, i => i.ItemId == pot && i.DefinitionId == ShatteredPot);
        await Resume();
        Assert.Equal(thief.Cell, Floor.Mobs[bee.ActorId].PotCell);
    }

    [Fact]
    public async Task P401_R1_ExileAlertSurvivesResumeUntilNextAction()
    {
        Corridor();
        var exile = Spawn(MobKind.Gnoll, 2, MobVariant.GnollExile);
        Actors.UpdateTime(Run, exile.ActorId, 1);
        var stone = Bag.FindFirstInBackpackByDefinition(ThrowingStone)!;
        await Turn(exile, HeroIntent.Throw(stone.ItemId, exile.Cell));
        Assert.True(exile.ExileAlerted);
        Assert.Equal(MobAiState.Passive, exile.AiState);
        var doc = await SavedMob();
        Assert.True((bool)doc["exileAlerted"]!);
        doc["targetCell"] = -1;
        Assert.False(RunSaveCodec.DeserializeAndValidate(doc.Root.ToJsonString()).Success);
        exile = Floor.Mobs[exile.ActorId];
        Assert.True(exile.ExileAlerted);
        await Turn(exile, HeroIntent.Wait());
        Assert.Equal(MobAiState.Hunting, exile.AiState);
        Assert.False(exile.ExileAlerted);
        Assert.True(exile.SawHeroLastTurn);
        Assert.Equal(Hero.Cell + 2, exile.Cell);
    }

    [Fact]
    public async Task P401_R1_CorneredThiefKeepsUnbrokenPotWhenBeeCannotSpawn()
    {
        Corridor();
        Floor.SetTerrain(Hero.Cell + 2, TerrainType.Wall);
        OnlyItem(Honeypot, 0, 1);
        var thief = Spawn(MobKind.Thief, 1);
        thief.AiState = MobAiState.Hunting;
        thief.AttackSkill = 10000;
        await Turn(thief, HeroIntent.Wait());
        Assert.Equal(Honeypot, Assert.Single(thief.LootItems).DefinitionId);
        Assert.Equal(MobAiState.Hunting, thief.AiState);
        Assert.Single(Floor.Mobs);
        await Resume();
        Assert.Equal(Honeypot, Assert.Single(Floor.Mobs[thief.ActorId].LootItems).DefinitionId);
    }
}
