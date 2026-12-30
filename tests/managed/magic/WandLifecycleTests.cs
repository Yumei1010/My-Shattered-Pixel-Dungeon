using System.Text.Json.Nodes;
using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.model.random;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.events;
using MyShatteredPixelDungeon.scripts.cqrs.run.events;
using MyShatteredPixelDungeon.scripts.world.mechanics;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.plants;
using MyShatteredPixelDungeon.scripts.world.traps;
using MyShatteredPixelDungeon.scripts.world.random;
using MyShatteredPixelDungeon.Tests.items;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.magic;

public sealed class WandLifecycleTests : EquipmentCommandFixture
{
    public static TheoryData<string> Wands => new()
    {
        WandMagicMissile, WandFrost, WandLightning, WandDisintegration,
        WandFireblast, WandBlastWave, WandPrismaticLight, WandCorrosion, WandTransfusion, WandCorruption,
        WandLivingEarth, WandWarding, WandRegrowth
    };

    private ItemInstance Wand(string id, int level = 0, bool known = false, bool cursed = false)
    {
        var wand = ItemInstance.Create(Dungeon.AllocateItemId(Run), id, 1, level, known, cursed);
        Assert.True(Bag.TryCollect(wand));
        return wand;
    }

    private int Lane()
    {
        var size = Floor.Size;
        Hero.Cell = size.PointToCell(size.Width / 2, size.Height / 2);
        for (int y = -3; y <= 3; y++)
        for (int x = -4; x <= 6; x++)
        {
            int cell = Hero.Cell + x + y * size.Width;
            Floor.SetTerrain(cell, TerrainType.Empty);
            Floor.Traps.Remove(cell);
            Floor.Plants.Remove(cell);
        }
        int outside = size.PointToCell(1, 1);
        foreach (var mob in Floor.Mobs.Values)
        {
            Floor.SetTerrain(outside, TerrainType.Empty);
            mob.Cell = outside++;
            BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Paralysis, 20);
        }
        Floor.SetTerrain(Hero.Cell + 5, TerrainType.Wall);
        return Hero.Cell + 3;
    }

    [Theory]
    [InlineData(WandMagicMissile)]
    [InlineData(WandFrost)]
    [InlineData(WandLivingEarth)]
    [InlineData(WandCorruption)]
    public async Task EmptyImpactPressesOnlyTheCollisionCell(string id)
    {
        int aim = Lane();
        int impact = aim + 1;
        foreach (var cell in new[] { aim, impact })
            Floor.Plants[cell] = new() { Cell = cell, Kind = PlantKind.Starflower };
        var wand = Wand(id);
        int charges = wand.CurCharges;
        DungeonViewSnapshot? after = null;
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e => after = e.Snapshot);
        await Act(HeroIntent.Zap(wand.ItemId, aim));
        Assert.Equal(WandImpactKind.None, Assert.Single(after!.Feedback, f => f.Kind == DungeonFeedbackKind.WandZapped).WandImpact);
        Assert.False(Floor.Plants.ContainsKey(impact));
        Assert.True(Floor.Plants.ContainsKey(aim));
        Assert.Equal(charges - 1, wand.CurCharges);
        Assert.Equal(1, Time);
    }

    [Theory]
    [InlineData(WandMagicMissile, false)]
    [InlineData(WandFrost, false)]
    [InlineData(WandFrost, true)]
    [InlineData(WandLivingEarth, false)]
    [InlineData(WandCorruption, false)]
    public async Task BlindWandContactDoesNotGrantPhysicalSurprise(string id, bool frozen)
    {
        int impact = Lane();
        var mob = At(impact);
        if (frozen) BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Frost, 5);
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Blindness, 5);
        var sight = new bool[Floor.Size.Length];
        sight[Hero.Cell] = true;
        Floor.Visibility.RestoreState(sight, sight.ToArray(), new bool[sight.Length]);
        Assert.False(Dungeon.BuildViewSnapshot().Visible[impact]);
        DungeonViewSnapshot? after = null;
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e => after = e.Snapshot);
        await Act(HeroIntent.Zap(Wand(id).ItemId, impact + 1));
        var zap = Assert.Single(after!.Feedback, f => f.Kind == DungeonFeedbackKind.WandZapped);
        Assert.Equal(impact, zap.TargetCell);
        Assert.Equal(frozen ? WandImpactKind.None : WandImpactKind.Hit, zap.WandImpact);
        Assert.DoesNotContain(after.Feedback, f => f.Kind == DungeonFeedbackKind.HeroSurpriseHit);
        Assert.False(after.Visible[impact]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GuardianOccupiesAndPressesItsLandingCell(bool occupied)
    {
        int aim = Lane();
        int impact = aim + 1;
        int landing = occupied ? aim : impact;
        var enemy = At(occupied ? impact : impact + Floor.Size.Width);
        enemy.AiState = MobAiState.Hunting;
        Floor.Plants[landing] = new() { Cell = landing, Kind = PlantKind.Starflower };
        Hero.Buffs.Add(new ActorBuffState { Kind = BuffKind.RockArmor, Remaining = 8 });
        await Act(HeroIntent.Zap(Wand(WandLivingEarth).ItemId, aim));
        var guardian = Assert.Single(Floor.Mobs.Values, m => m.Kind == MobKind.EarthGuardian);
        Assert.Equal(landing, guardian.Cell);
        Assert.False(Floor.Plants.ContainsKey(landing));
        Assert.True(BuffRules.HasBuff(guardian.Buffs, BuffKind.Bless));
        Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.RockArmor));
        await Resume();
        Assert.True(BuffRules.HasBuff(Floor.Mobs[guardian.ActorId].Buffs, BuffKind.Bless));
    }

    [Theory]
    [InlineData(TerrainType.HighGrass, TerrainType.Grass)]
    [InlineData(TerrainType.FurrowedGrass, TerrainType.Grass)]
    [InlineData(TerrainType.Door, TerrainType.OpenDoor)]
    public async Task EmptyImpactChangesTerrain(TerrainType before, TerrainType after)
    {
        int aim = Lane();
        Floor.SetTerrain(aim + 1, before);
        await Act(HeroIntent.Zap(Wand(WandMagicMissile).ItemId, aim));
        Assert.Equal(after, Floor.Terrain[aim + 1]);
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    public async Task OnlyGuardianFootstepsIgnoreHiddenTraps(bool summon, bool visible, bool stillActive)
    {
        int aim = Lane();
        int impact = aim + 1;
        if (summon)
        {
            At(impact + Floor.Size.Width).AiState = MobAiState.Hunting;
            Hero.Buffs.Add(new ActorBuffState { Kind = BuffKind.RockArmor, Remaining = 8 });
        }
        Floor.SetTerrain(impact, visible ? TerrainType.Trap : TerrainType.SecretTrap);
        Floor.Traps[impact] = new() { Cell = impact, Kind = TrapKind.Alarm, Visible = visible };
        await Act(HeroIntent.Zap(Wand(WandLivingEarth).ItemId, aim));
        Assert.Equal(stillActive, Floor.Traps[impact].Active);
        if (summon)
        {
            var guardian = Assert.Single(Floor.Mobs.Values, m => m.Kind == MobKind.EarthGuardian);
            Assert.Equal(impact, guardian.Cell);
            await Resume();
            Assert.Equal(stillActive, Floor.Traps[impact].Active);
        }
    }

    [Fact]
    public async Task FullWandRejectsBankedFraction()
    {
        var wand = Wand(WandFrost);
        await Resume();
        var path = new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId);
        var doc = JsonNode.Parse(await File.ReadAllTextAsync(path))!;
        var item = doc["dungeon"]!["hero"]!["backpack"]!.AsArray().Single(i => (int)i!["itemId"]! == wand.ItemId)!;
        item["partialCharge"] = .99f;
        Assert.Equal(SaveErrorCode.ValidationFailed, RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).ErrorCode);
        item["curCharges"] = wand.MaxCharges - 1;
        Assert.True(RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).Success);
    }

    [Theory]
    [MemberData(nameof(Wands))]
    public async Task OneCastOneDebitAndOneTickThenRestore(string id)
    {
        int target = Lane();
        var wand = Wand(id, 2);
        var starting = id == WandMagicMissile ? 5 : 4;
        int cost = id is WandFireblast or WandRegrowth ? 2 : 1;
        Assert.Equal(starting, wand.CurCharges);
        var unknown = Dungeon.BuildViewSnapshot().Hero.Backpack.Single(i => i.ItemId == wand.ItemId);
        Assert.Equal(wand.Definition.NameZh, unknown.DisplayNameZh);
        Assert.Equal((0, 0, 0), (unknown.CurCharges, unknown.MaxCharges, unknown.Level));
        var details = Assert.IsType<WandInfoSnapshot>(unknown.WandInfo);
        Assert.Equal((0, 0, cost), (details.Power, details.BaseLevel, details.ChargesPerCast));
        if (id is WandFireblast or WandRegrowth)
            Assert.Equal(id == WandFireblast ? 7 : 6, unknown.Aim.Range);
        await Act(HeroIntent.Zap(wand.ItemId, target));
        Assert.Equal(1, Time);
        Assert.Equal(starting - cost, wand.CurCharges);
        Assert.Equal(1f / (float)(10 + 40 * Math.Pow(.875f, cost)), wand.PartialCharge, 6);
        Assert.Equal((9f, 4f, true, false), (wand.UsesLeftToId, wand.AvailableUsesToId, wand.CursedKnown, wand.CurChargeKnown));
        var projected = Dungeon.BuildViewSnapshot().Hero.Backpack.Single(i => i.ItemId == wand.ItemId);
        Assert.Equal((0, 0, 0), (projected.CurCharges, projected.MaxCharges, projected.Level));
        var info = Assert.IsType<WandInfoSnapshot>(projected.WandInfo);
        Assert.Equal((id, 0, true), (info.DefinitionId, info.Power, projected.CursedKnown));
        Assert.Null(info.RegrowthRemaining);
        Assert.Equal(1, info.ChargesPerCast);
        Assert.Equal(id switch { WandFireblast => 5, WandRegrowth => 4, WandDisintegration => 6, _ => 0 }, projected.Aim.Range);
        await Resume();
        var restored = Bag.FindInBackpack(wand.ItemId)!;
        Assert.Equal(wand.PartialCharge, restored.PartialCharge);
        Assert.Equal(wand.CurCharges, restored.CurCharges);
        Assert.Equal(4, restored.AvailableUsesToId);
        await Act(HeroIntent.Zap(wand.ItemId, target));
        Assert.Equal(2, Time);
        Assert.Equal(starting - cost - 1, restored.CurCharges);
        Assert.Equal((8f, 3f), (restored.UsesLeftToId, restored.AvailableUsesToId));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    public async Task UpgradeKeepsUnknownWandPropertiesAndIdentificationProgress(int roll, bool staysCursed)
    {
        var wand = Wand(WandWarding, 2, cursed: true);
        wand.UsesLeftToId = 7;
        var scroll = Give(ScrollUpgrade);
        var random = _arch.Context.GetModel<RandomModel>()!;
        var state = random.CaptureForSave(Run);
        for (int i = 0; random.NextInt(Run, 3) != roll; i++)
        {
            Assert.True(i < 100);
            state = random.CaptureForSave(Run);
        }
        random.RestoreForRun(Run, state);
        await Act(HeroIntent.UseItem(scroll.ItemId, wand.ItemId));
        Assert.Equal((3, 5, 5, staysCursed), (wand.Level, wand.CurCharges, wand.MaxCharges, wand.Cursed));
        Assert.Equal((false, false, false, 7f), (wand.Identified, wand.CurChargeKnown, wand.CursedKnown, wand.UsesLeftToId));
        var snap = Dungeon.BuildViewSnapshot();
        var shown = snap.Hero.Backpack.Single(i => i.ItemId == wand.ItemId);
        Assert.Equal(("哨卫法杖", 0, 0, false), (shown.DisplayNameZh, shown.Level, shown.MaxCharges, shown.Cursed));
        Assert.DoesNotContain(snap.RecentLogs, line => line.Contains("强化了") || line.Contains("哨卫法杖 +3"));
        Assert.DoesNotContain(snap.LogMessages, msg => msg?.Action == AdventureAction.UpgradeRemovedCurse);

        await Act(HeroIntent.UseItem(Give(ScrollIdentify).ItemId, wand.ItemId));
        var identified = Dungeon.BuildViewSnapshot();
        Assert.Contains("你的物品已被鉴定为：哨卫法杖 +3。", identified.RecentLogs);
        Assert.Contains(new AdventureMessage(AdventureAction.ScrollIdentifiedItem, "哨卫法杖 +3"), identified.LogMessages);
    }

    [Theory]
    [InlineData(false, false, "")]
    [InlineData(false, true, "")]
    [InlineData(true, false, "?/4")]
    [InlineData(true, true, "4/4")]
    public async Task WandLevelAndChargeAreShownIndependently(bool level, bool charge, string status)
    {
        var wand = Wand(WandRegrowth, 2, known: level);
        wand.CurChargeKnown = charge;
        wand.CursedKnown = true;
        await Act(HeroIntent.BindQuickSlot(4, wand.ItemId));
        var hero = Dungeon.BuildViewSnapshot().Hero;
        var shown = hero.Backpack.Single(i => i.ItemId == wand.ItemId);
        Assert.Equal(status, hero.QuickSlots[4].BadgeText);
        Assert.Equal(level ? 4 : 0, shown.MaxCharges);
        Assert.Equal(level && charge, shown.FullyIdentified);
        Assert.Equal(level && charge ? 24 : (int?)null, shown.WandInfo!.RegrowthRemaining);
    }

    [Theory]
    [InlineData(WandFireblast)]
    [InlineData(WandRegrowth)]
    public void HiddenCurseOnlyAffectsNextCastCost(string id)
    {
        var wand = Wand(id, 5, cursed: true);
        var item = Dungeon.BuildViewSnapshot().Hero.Backpack.Single(i => i.ItemId == wand.ItemId);
        Assert.Equal(1, item.WandInfo!.ChargesPerCast);
        Assert.False(item.CursedKnown);
        Assert.False(item.Cursed);
        Assert.Equal(wand.Definition.NameZh, item.DisplayNameZh);
    }

    [Theory]
    [MemberData(nameof(Wands))]
    public async Task ProjectedLaneAndCastFeedbackFollowEachSpell(string id)
    {
        int target = Lane();
        int origin = Hero.Cell;
        At(origin + 2);
        await Act(HeroIntent.Wait());
        var wand = Wand(id, 2, known: true);
        var item = Dungeon.BuildViewSnapshot().Hero.Backpack.Single(i => i.ItemId == wand.ItemId);
        var occupied = new bool[Floor.Size.Length];
        occupied[origin + 2] = true;
        var trace = Ballistica.Cast(Floor.Size, Floor.Terrain, occupied, origin, target, item.AimCollisionFlags);
        int range = id switch
        {
            WandFireblast => 7, WandRegrowth => 6, WandDisintegration => 10,
            WandCorrosion or WandWarding => 3, _ => 2
        };
        Assert.Equal(Enumerable.Range(origin, range + 1), item.Aim.Path(trace).ToArray());
        if (id is WandFireblast or WandRegrowth)
        {
            var area = item.Aim.Area(Floor.Size, Floor.Terrain, trace);
            Assert.Contains(origin + 2, area);
            Assert.DoesNotContain(origin + 6, area);
        }

        DungeonViewSnapshot? after = null;
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e => after = e.Snapshot);
        await Act(HeroIntent.Zap(wand.ItemId, target));
        var zap = Assert.Single(after!.Feedback, f => f.Kind == DungeonFeedbackKind.WandZapped && f.Label == id);
        Assert.Equal((origin, id == WandRegrowth ? target : origin + range), (zap.SourceCell, zap.TargetCell));
        if (id is WandMagicMissile or WandFrost or WandFireblast or WandDisintegration or WandLightning
            or WandPrismaticLight or WandLivingEarth or WandBlastWave)
        {
            var hit = Assert.Single(after.Feedback, f => f.Kind == DungeonFeedbackKind.HeroAttackHit && f.TargetCell == origin + 2);
            Assert.Equal(id == WandLightning ? DungeonDamageSource.Lightning : DungeonDamageSource.Magic, hit.DamageSource);
        }
        Assert.Equal(2, Time);
    }

    [Theory]
    [MemberData(nameof(Wands))]
    public async Task RefusalAndStaleReferenceDoNotAlterTimeOrProgress(string id)
    {
        int target = Lane();
        var wand = Wand(id);
        var initial = wand.CurCharges;
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Invisibility, 10);
        await Act(HeroIntent.Zap(wand.ItemId, Hero.Cell));
        await Act(HeroIntent.Zap(wand.ItemId, Floor.Size.Length));
        await Act(HeroIntent.Zap(int.MaxValue, target));
        Assert.Equal(initial, wand.CurCharges);
        wand.CurCharges = 0;
        wand.PartialCharge = .95f;
        await Act(HeroIntent.Zap(wand.ItemId, target));
        Assert.Equal(0, Time);
        Assert.Equal((0, .95f, false, 10f), (wand.CurCharges, wand.PartialCharge, wand.CursedKnown, wand.UsesLeftToId));
        Assert.True(BuffRules.HasBuff(Hero.Buffs, BuffKind.Invisibility));
        await Act(HeroIntent.Drop(wand.ItemId));
        var dropped = Assert.Single(Floor.Items, i => i.ItemId == wand.ItemId);
        var view = Assert.Single(Dungeon.BuildViewSnapshot().KnownItems, i => i.ItemId == wand.ItemId);
        Assert.Equal(id, view.WandDetails?.WandInfo?.DefinitionId);
        Assert.False(view.WandDetails!.CurChargeKnown);
        var time = Time;
        await Act(HeroIntent.Zap(wand.ItemId, target));
        Assert.Equal(time, Time);
        Assert.Equal((0, .95f), (dropped.CurCharges, dropped.PartialCharge));
    }

    [Theory]
    [InlineData(WandFrost, false)]
    [InlineData(WandBlastWave, false)]
    [InlineData(WandDisintegration, true)]
    [InlineData(WandFireblast, true)]
    public async Task CollisionAtOriginLeavesCasterUntouched(string id, bool cursed)
    {
        int target = Lane();
        var wand = Wand(id, cursed: cursed);
        Hero.FacingLeft = true;
        Floor.SetTerrain(Hero.Cell + 1, TerrainType.Wall);
        await Act(HeroIntent.Zap(wand.ItemId, target));
        Assert.True(Hero.FacingLeft);
        Assert.Equal(0, Time);
        Assert.Equal((2, false, 10f, 5f), (wand.CurCharges, wand.CursedKnown, wand.UsesLeftToId, wand.AvailableUsesToId));
    }

    [Fact]
    public async Task SixthCastNeedsExperienceAndBudgetSurvivesSaveAndPickup()
    {
        var wand = Wand(WandFrost, 8);
        var cell = Hero.Cell + 1;
        Floor.SetTerrain(cell, TerrainType.Empty);
        for (int i = 0; i < 6; i++) await Act(HeroIntent.Zap(wand.ItemId, cell));
        Assert.Equal((5f, 0f, false), (wand.UsesLeftToId, wand.AvailableUsesToId, wand.CurChargeKnown));
        await Act(HeroIntent.Drop(wand.ItemId));
        await Resume();
        await Act(HeroIntent.Wait());
        wand = Bag.FindInBackpack(wand.ItemId)!;
        Assert.Equal((5f, 0f), (wand.UsesLeftToId, wand.AvailableUsesToId));
        var mob = Target();
        mob.ExpReward = 10;
        mob.Hp = 1;
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal((5f, 5f), (wand.UsesLeftToId, wand.AvailableUsesToId));
        WandAndRingRules.AddWandCharge(wand, 5);
        for (int i = 0; i < 5; i++) await Act(HeroIntent.Zap(wand.ItemId, cell));
        Assert.Equal((true, true, 0f, 0f), (wand.Identified, wand.CurChargeKnown, wand.UsesLeftToId, wand.AvailableUsesToId));
        Assert.Single(Dungeon.BuildViewSnapshot().LogMessages, m => m?.Action == AdventureAction.WandIdentified);
    }

    [Fact]
    public async Task HolsterEnergyHungerLockAndFractionalRechargingHaveDistinctEffects()
    {
        var wand = Wand(WandLightning, 1);
        await Act(HeroIntent.Equip(Give(RingEnergy).ItemId));
        Give(MagicalHolster);
        Assert.NotEqual(0, wand.ContainerId);
        Hero.Hunger.Level = HeroHungerState.StarvingThreshold;
        wand.CurCharges = 0;
        await Act(HeroIntent.Wait());
        var gain = 1.175f / (float)(10 + 40 * Math.Pow(.85f, 3));
        Assert.Equal(gain, wand.PartialCharge, 6);
        Floor.IsLocked = true;
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Recharging, .5f);
        await Act(HeroIntent.Wait());
        Assert.Equal(gain + .125f, wand.PartialCharge, 6);
        Floor.IsLocked = false;
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.MagicImmune, 1);
        await Act(HeroIntent.Wait());
        Assert.Equal(gain + .125f, wand.PartialCharge, 6);
        await Act(HeroIntent.Wait());
        Assert.Equal(2 * gain + .125f, wand.PartialCharge, 6);
    }

    [Fact]
    public async Task KnownEmptyWandRemainsEmptyAfterTransmutation()
    {
        var wand = Wand(WandMagicMissile, 1, known: true);
        wand.CurCharges = 0;
        await Act(HeroIntent.UseItem(Give(ScrollTransmutation).ItemId, wand.ItemId));
        Assert.NotEqual(WandMagicMissile, wand.DefinitionId);
        Assert.Equal(0, wand.CurCharges);
        Assert.Equal(3, wand.MaxCharges);
        await Resume();
        Assert.Equal(0, Bag.FindInBackpack(wand.ItemId)!.CurCharges);
    }

    [Fact]
    public async Task InvalidProgressOrCapacityRejectedAndLegacyZeroBudgetRestored()
    {
        var wand = Wand(WandFireblast);
        await Resume();
        var path = new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId);
        var doc = JsonNode.Parse(await File.ReadAllTextAsync(path))!;
        var item = doc["dungeon"]!["hero"]!["backpack"]!.AsArray().Single(i => (int)i!["itemId"]! == wand.ItemId)!;
        foreach (var (key, value) in new[] { ("partialCharge", 1f), ("availableUsesToId", 5.1f), ("usesLeftToId", 10.1f), ("maxCharges", 5f) })
        {
            var old = item[key]?.DeepClone();
            item[key] = value;
            Assert.Equal(SaveErrorCode.ValidationFailed, RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).ErrorCode);
            item[key] = old;
        }
        item["availableUsesToId"] = 0;
        item["usesLeftToId"] = 9;
        var result = RunSaveCodec.DeserializeAndValidate(doc.ToJsonString());
        Assert.True(result.Success);
        Assert.Equal(4, result.Value!.Hero.Belongings.FindInBackpack(wand.ItemId)!.AvailableUsesToId);
    }

    [Fact]
    public async Task TransfusionCharmsThenConsumesShieldAndSharesOverflowWithTarget()
    {
        var mob = At(Lane());
        var wand = Wand(WandTransfusion, 2);
        await Act(HeroIntent.Zap(wand.ItemId, mob.Cell));
        Assert.True(BuffRules.IsCharmedBy(mob.Buffs, Hero.ActorId.Value));
        Assert.Equal(7, Hero.Warrior.Barrier);
        DungeonViewSnapshot? snapshot = null;
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e => snapshot = e.Snapshot);
        mob.Hp -= 4;
        await Act(HeroIntent.Zap(wand.ItemId, mob.Cell));
        Assert.Equal(2, Hero.Warrior.Barrier);
        var cost = Assert.Single(snapshot!.Feedback, f => f.HeroDamage != null);
        Assert.Equal(DungeonDamageSource.Magic, cost.DamageSource);
        Assert.Equal(mob.MaxHp, mob.Hp);
        var barrier = BuffRules.GetBuff(mob.Buffs, BuffKind.Barrier)!;
        Assert.Equal(7, barrier.Remaining);
        await Resume();
        var restored = Floor.Mobs[mob.ActorId];
        Assert.Equal(barrier.PercentPerTick, BuffRules.GetBuff(restored.Buffs, BuffKind.Barrier)!.PercentPerTick);
        Assert.Equal(3, restored.TakeDamage(10));
        Assert.Equal(197, restored.Hp);
        Assert.False(BuffRules.HasBuff(restored.Buffs, BuffKind.Barrier));
    }

    [Fact]
    public async Task CorruptionHealsCleansesAndPaysExperienceOnlyOnce()
    {
        var mob = At(Lane());
        mob.Hp = 1;
        mob.ExpReward = 2;
        BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Cripple, 5);
        var wand = Wand(WandCorruption, 4);
        await Act(HeroIntent.Zap(wand.ItemId, mob.Cell));
        Assert.True(mob.IsHeroAlly);
        Assert.False(BuffRules.HasBuff(mob.Buffs, BuffKind.Cripple));
        Assert.InRange(mob.Hp, 198, 200);
        Assert.Equal(0, mob.ExpReward);
        await Resume();
        var ally = Floor.Mobs[mob.ActorId];
        Assert.True(ally.IsHeroAlly);
        Assert.Equal(0, ally.ExpReward);
        await Act(HeroIntent.Zap(wand.ItemId, ally.Cell));
        Assert.Single(ally.Buffs, b => b.Kind == BuffKind.Corruption);
        await Resume();
    }

    [Fact]
    public async Task UnknownWardSeparatesBadLocationFromEnergyAndChargeRefusals()
    {
        int cell = Lane() - 2;
        var wand = Wand(WandWarding);
        var results = new List<RunRequestResultEvent>();
        _arch.Context.RegisterEvent<RunRequestResultEvent>(results.Add);
        await Act(HeroIntent.Zap(wand.ItemId, cell));
        await Act(HeroIntent.Zap(wand.ItemId, cell));
        Assert.False(wand.Identified);
        Assert.Equal(0, wand.CurCharges);
        await Act(HeroIntent.Zap(wand.ItemId, cell + 1));
        Assert.Equal(WandRefusal.WardLimit, results[^1].DiagnosticMessage);
        Assert.Equal(2, Time);
        var ward = Assert.Single(Floor.Mobs.Values, m => m.Kind == MobKind.Ward);
        await Act(HeroIntent.DismissWard(ward.ActorId, cell));
        await Act(HeroIntent.Zap(wand.ItemId, cell));
        Assert.Equal(WandRefusal.Empty, results[^1].DiagnosticMessage);
        Assert.Equal(2, Time);
        WandAndRingRules.AddWandCharge(wand, 1);
        At(cell);
        await Act(HeroIntent.Zap(wand.ItemId, cell));
        Assert.Equal(3, Time);
        Assert.Single(Dungeon.BuildViewSnapshot().LogMessages, m => m?.Action == AdventureAction.WardBadLocation);
    }

    [Fact]
    public async Task WardRefusesOverBudgetAndFiresOnlyAtReachableEnemies()
    {
        int cell = Lane() - 2;
        var wand = Wand(WandWarding, known: true);
        await Act(HeroIntent.Zap(wand.ItemId, cell));
        await Act(HeroIntent.Zap(wand.ItemId, cell));
        var ward = Assert.Single(Floor.Mobs.Values, m => m.Kind == MobKind.Ward);
        Assert.Equal(new WandSummon(0, 2), ward.Summon);
        wand.CurCharges = 1;
        await Act(HeroIntent.Zap(wand.ItemId, cell + 1));
        await Act(HeroIntent.Zap(wand.ItemId, cell));
        await Act(HeroIntent.MoveTo(cell));
        Assert.Equal((2f, 1), (Time, wand.CurCharges));
        var enemy = At(cell + 2);
        Floor.SetTerrain(cell + 1, TerrainType.Wall);
        await Act(HeroIntent.Wait());
        Assert.Equal(200, enemy.Hp);
        DungeonViewSnapshot? snapshot = null;
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e => snapshot = e.Snapshot);
        Floor.SetTerrain(cell + 1, TerrainType.Empty);
        await Act(HeroIntent.Wait());
        Assert.InRange(enemy.Hp, 192, 198);
        var shot = Assert.Single(snapshot!.Feedback, f => f.Kind == DungeonFeedbackKind.MobAttackHit && f.SourceCell == ward.Cell);
        Assert.Equal((enemy.Cell, DungeonDamageSource.Magic), (shot.TargetCell, shot.DamageSource));
        Assert.Equal(1, ward.Summon!.Shots);
        await Resume();
        Assert.Equal(ward.Summon, Floor.Mobs[ward.ActorId].Summon);
        await Act(HeroIntent.Wait());
        await Act(HeroIntent.Wait());
        Assert.False(Floor.Mobs.ContainsKey(ward.ActorId));
        await Act(HeroIntent.Zap(wand.ItemId, cell));
        Assert.Equal(1, Assert.Single(Floor.Mobs.Values, m => m.Kind == MobKind.Ward).Summon!.Tier);
    }

    [Theory]
    [InlineData(4, 35, 9)]
    [InlineData(5, 54, 12)]
    [InlineData(6, 84, 16)]
    public async Task SentriesRepairAtCapacityAndRejectInvalidSavedTier(int tier, int health, int repair)
    {
        int cell = Lane();
        var wand = Wand(WandWarding, tier - 2);
        for (int i = 0; i < tier; i++) await Act(HeroIntent.Zap(wand.ItemId, cell));
        var ward = Assert.Single(Floor.Mobs.Values, m => m.Kind == MobKind.Ward);
        Assert.Equal((tier, health, health), (ward.Summon!.Tier, ward.Hp, ward.MaxHp));
        var placed = Assert.Single(Dungeon.BuildViewSnapshot().VisibleMobs, m => m.Kind == MobKind.Ward);
        Assert.Equal((tier, tier - 2), (placed.WardTier, placed.WardLevel));
        ward.Hp = 2;
        wand.CurCharges = 1;
        await Act(HeroIntent.Zap(wand.ItemId, cell));
        Assert.Equal(2 + repair, ward.Hp);
        await Resume();
        Assert.Equal((tier, ward.Hp), (Floor.Mobs[ward.ActorId].Summon!.Tier, Floor.Mobs[ward.ActorId].Hp));
        var path = new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId);
        var doc = JsonNode.Parse(await File.ReadAllTextAsync(path))!;
        var saved = doc["dungeon"]!["floors"]![0]!["mobs"]!.AsArray().Single(m => (string?)m!["kindId"] == "ward")!;
        saved["summon"]!["tier"] = 7;
        Assert.Equal(SaveErrorCode.ValidationFailed, RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).ErrorCode);
    }

    [Fact]
    public async Task EarthArmorBecomesOneGuardianAndReturnsOnLosingTarget()
    {
        var enemy = At(Lane());
        var wand = Wand(WandLivingEarth);
        await Act(HeroIntent.Zap(wand.ItemId, enemy.Cell));
        var rock = BuffRules.GetBuff(Hero.Buffs, BuffKind.RockArmor)!;
        Assert.Equal(200 - enemy.Hp, rock.Remaining);
        await Resume();
        enemy = Floor.Mobs[enemy.ActorId];
        await Act(HeroIntent.Zap(wand.ItemId, enemy.Cell));
        var guardian = Assert.Single(Floor.Mobs.Values, m => m.Kind == MobKind.EarthGuardian);
        Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.RockArmor));
        Assert.InRange(guardian.Hp, 8, 12);
        guardian.Hp = 3;
        await Act(HeroIntent.Zap(Wand(WandLivingEarth, 2).ItemId, guardian.Cell));
        Assert.Equal((2, 32), (guardian.Summon!.Level, guardian.MaxHp));
        Assert.InRange(guardian.Hp, 7, 13);
        await Resume();
        var path = new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId);
        var doc = JsonNode.Parse(await File.ReadAllTextAsync(path))!;
        var saved = doc["dungeon"]!["floors"]![0]!["mobs"]!.AsArray().Single(m => (string?)m!["kindId"] == "earth_guardian")!;
        Assert.Equal(9, (int)saved["drMax"]!);
        saved["drMax"] = 1;
        Assert.Equal(SaveErrorCode.ValidationFailed, RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).ErrorCode);
        Floor.Mobs[enemy.ActorId].Cell = Floor.Size.PointToCell(2, 2);
        await Act(HeroIntent.Wait());
        Assert.False(Floor.Mobs.ContainsKey(guardian.ActorId));
        Assert.Equal(guardian.Hp, BuffRules.GetBuff(Hero.Buffs, BuffKind.RockArmor)!.Remaining);
        await Resume();
    }

    [Fact]
    public async Task RegrowthPreservesLotusRootsAndChargesThroughImbuementAndDrop()
    {
        var cell = Lane();
        var enemy = At(cell - 1);
        var wand = Wand(WandRegrowth, 5);
        await Act(HeroIntent.Zap(wand.ItemId, cell));
        Assert.Equal((4, new RegrowthUsage(3)), (wand.CurCharges, wand.Regrowth));
        var lotus = Assert.Single(Floor.Mobs.Values, m => m.Kind == MobKind.Lotus);
        Assert.Equal((cell, 40), (lotus.Cell, lotus.MaxHp));
        Assert.InRange(BuffRules.GetBuff(enemy.Buffs, BuffKind.Roots)!.Remaining, 11, 12);
        Assert.Contains(TerrainType.HighGrass, Floor.Terrain);
        await Resume();
        Assert.Equal(lotus.Hp, Floor.Mobs[lotus.ActorId].Hp);
        var staff = Give(MagesStaff);
        await Act(HeroIntent.Imbue(staff.ItemId, wand.ItemId));
        Assert.Equal(wand.Regrowth, staff.Regrowth);
        await Act(HeroIntent.Drop(staff.ItemId));
        await Resume();
        Assert.Equal(wand.Regrowth, Assert.Single(Floor.Items, i => i.ItemId == staff.ItemId).Regrowth);
        Assert.True(Floor.Mobs[lotus.ActorId].Hp < lotus.Hp);
        Assert.Equal(22, RegrowthUsage.Limit(1, 0));
        var over = new RegrowthUsage(21).Spend(3, 22);
        Assert.Equal(new RegrowthUsage(22, 2), over);
        Assert.Equal(.6f, over.FurrowedChance(22));
        Assert.Equal(new RegrowthUsage(23, 0), over.Spend(1, 24));
    }

    // 原版 0fbf411d 的 BlindingDart.durabilityPerUse，0 级一行表示没有莲花保护，次数 0 表示无限耐久。
    public static TheoryData<int, bool, string, int> LotusDartUses
    {
        get
        {
            var cases = new TheoryData<int, bool, string, int>();
            foreach (var (level, loose, stored) in new[]
            {
                (0, 1, 1), (5, 3, 3), (6, 3, 3), (7, 3, 4), (8, 4, 4), (9, 4, 5),
                (10, 5, 6), (11, 6, 8), (12, 8, 10), (13, 12, 15), (14, 25, 30), (15, 0, 0)
            })
            {
                cases.Add(level, false, BlindingDart, loose);
                cases.Add(level, true, BlindingDart, stored);
                cases.Add(level, false, RotDart, 5);
                cases.Add(level, true, RotDart, 5);
            }
            return cases;
        }
    }

    [Theory]
    [InlineData(5)]
    [InlineData(6)]
    public async Task P304_LotusDetailsTrackRemainingUsesAndPosition(int level)
    {
        int center = Lane();
        await Act(HeroIntent.Zap(Wand(WandRegrowth, level).ItemId, center));
        var id = Give(BlindingDart, 4).ItemId;
        void Check(int left, int max)
        {
            var info = Dungeon.BuildViewSnapshot().Hero.Backpack.Single(i => i.ItemId == id).EquipmentStats!;
            Assert.Equal((left, max), (info.RemainingUses, info.MaxUses));
        }
        Check(3, 3);
        foreach (int left in new[] { 2, 1, 3 })
        {
            await Act(HeroIntent.Throw(id, Target().Cell));
            await Resume();
            Check(left, 3);
        }
        var lotus = Assert.Single(Floor.Mobs.Values, m => m.Kind == MobKind.Lotus);
        lotus.Hp = 0;
        Check(1, 1);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(4, true)]
    [InlineData(4, false)]
    public async Task P304_LotusDestinationProtectsFirstCheckOnly(int count, bool ringEquipped)
    {
        int center = Lane();
        if (ringEquipped)
        {
            var ring = ItemInstance.Create(Dungeon.AllocateItemId(Run), RingSharpshooting, 1, 5, true, false);
            Assert.True(Bag.TryCollect(ring));
            await Act(HeroIntent.Equip(ring.ItemId));
        }
        await Act(HeroIntent.Zap(Wand(WandRegrowth, 5).ItemId, center));
        var lotus = Assert.Single(Floor.Mobs.Values, m => m.Kind == MobKind.Lotus);
        lotus.Cell = Hero.Cell + 6;
        var id = Give(BlindingDart, count).ItemId;
        if (count == 1)
        {
            var mob = Target();
            await Act(HeroIntent.Throw(id, mob.Cell));
            await Resume();
            Assert.Equal(89.999f, Assert.Single(Floor.Mobs[mob.ActorId].StuckMissiles).Durability, 3);
            return;
        }

        for (int hit = 1; hit <= 3; hit++)
        {
            var enemy = Target();
            int prior = enemy.StuckMissiles.Count;
            await Act(HeroIntent.Throw(id, enemy.Cell));
            await Resume();
            var remaining = Bag.FindInBackpack(id)!;
            var stuck = Floor.Mobs[enemy.ActorId].StuckMissiles;
            Assert.Equal(prior + 1, stuck.Count);
            Assert.Equal(!ringEquipped && hit == 2 ? Dart : BlindingDart, stuck[^1].DefinitionId);
            Assert.Equal(count - hit, remaining.Quantity);
            if (ringEquipped)
                Assert.Equal(100f - hit * 25.001f, remaining.Durability, 3);
            else if (hit == 2)
                Assert.Equal(100f, remaining.Durability);
            else
                Assert.InRange(remaining.Durability, float.Epsilon, .001f);
        }
    }

    // +15 莲花到目标为 15 格（12, 9），到英雄超过 15 格（13, 9）。
    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public async Task P304_LotusFullProtectionDoesNotRestoreSpentTip(int count)
    {
        int center = Lane();
        await Act(HeroIntent.Zap(Wand(WandRegrowth, 15).ItemId, center));
        var lotus = Assert.Single(Floor.Mobs.Values, m => m.Kind == MobKind.Lotus);
        lotus.Cell = Hero.Cell + 13 + Floor.Size.Width * 9;
        Floor.SetTerrain(lotus.Cell, TerrainType.Empty);
        var id = Give(BlindingDart, count).ItemId;
        var victim = Target();
        await Act(HeroIntent.Throw(id, victim.Cell));
        Assert.Equal(BlindingDart, Assert.Single(victim.StuckMissiles).DefinitionId);
        await Resume();
        Assert.InRange(Bag.FindInBackpack(id)!.Durability, float.Epsilon, .001f);
        var info = Dungeon.BuildViewSnapshot().Hero.Backpack.Single(i => i.ItemId == id).EquipmentStats!;
        Assert.Equal((0, 1), (info.RemainingUses, info.MaxUses));

        var next = Target();
        await Act(HeroIntent.Throw(id, next.Cell));
        await Resume();
        Assert.Equal(Dart, Floor.Mobs[next.ActorId].StuckMissiles[^1].DefinitionId);
        if (count == 2)
            Assert.Null(Bag.FindInBackpack(id));
        else
            Assert.Equal(100f, Bag.FindInBackpack(id)!.Durability);
    }

    [Theory]
    [MemberData(nameof(LotusDartUses))]
    public async Task P304_LotusDartWearKeepsStackAndProjectileAcrossReload(int level, bool stored, string tip, int uses)
    {
        int center = Lane();
        if (level > 0)
        {
            await Act(HeroIntent.Zap(Wand(WandRegrowth, level).ItemId, center));
            var lotus = Assert.Single(Floor.Mobs.Values, m => m.Kind == MobKind.Lotus);
            Assert.Equal((level, center), (lotus.Summon!.Level, lotus.Cell));
        }
        if (stored) Give(MagicalHolster);
        var stack = Give(tip, 2);
        Assert.Equal(stored, stack.ContainerId != 0);
        var mob = Target();
        await Act(HeroIntent.Throw(stack.ItemId, mob.Cell));
        var child = Assert.Single(mob.StuckMissiles);
        Assert.Equal(uses == 1 ? Dart : tip, child.DefinitionId);
        Assert.Equal(1, stack.Quantity);
        Assert.Equal(100f, child.Durability);
        await Resume();
        var restored = Bag.FindInBackpack(stack.ItemId)!;
        Assert.Equal((stack.ContainerId, stack.Durability), (restored.ContainerId, restored.Durability));
        Assert.Equal(child.ItemId, Assert.Single(Floor.Mobs[mob.ActorId].StuckMissiles).ItemId);
        float expected = uses switch { 0 or 1 => 100f, _ when tip == RotDart => 80f, _ => 100f - (100f / uses + .001f) };
        Assert.Equal(expected, restored.Durability);
    }

    [Theory]
    [InlineData(5, 0, 4)]
    [InlineData(14, 6, 0)]
    public async Task P304_LotusDartCombinesRingAndHolsterBeforeRounding(int level, int ringLevel, int uses)
    {
        int center = Lane();
        var ring = ItemInstance.Create(Dungeon.AllocateItemId(Run), RingSharpshooting, 1, ringLevel, true, false);
        Assert.True(Bag.TryCollect(ring));
        await Act(HeroIntent.Equip(ring.ItemId));
        Assert.Equal(ringLevel + 1, WandAndRingRules.ComputeSharpshootingLevelBonus(Bag));
        await Act(HeroIntent.Zap(Wand(WandRegrowth, level).ItemId, center));
        Give(MagicalHolster);
        var stack = Give(ChillingDart, 2);
        var enemy = Target();
        await Act(HeroIntent.Throw(stack.ItemId, enemy.Cell));
        Assert.Equal(ChillingDart, Assert.Single(enemy.StuckMissiles).DefinitionId);
        Assert.Equal(uses == 0 ? 100f : 100f - (100f / uses + .001f), stack.Durability);
    }

    // 直接传入倍率探测舍入边界。普通投掷物在舍入前判断无限，涂药镖还要检查舍入后的次数。
    [Theory]
    [InlineData(BlindingDart, 1.2f, 1)]
    [InlineData(BlindingDart, 1.5f, 2)]
    [InlineData(BlindingDart, 99.49f, 99)]
    [InlineData(BlindingDart, 99.5f, 0)]
    [InlineData(BlindingDart, 99.9f, 0)]
    [InlineData(BlindingDart, 100f, 0)]
    [InlineData(ThrowingStone, 19.9f, 100)]
    [InlineData(ThrowingStone, 20f, 0)]
    public void P304_LotusDartRoundingBoundaryWithoutLotus(string id, float factor, int uses)
    {
        float cost = EquipmentRules.ComputeMissileDurabilityPerUse(ItemCatalog.Get(id), 0, ringMultiplier: factor);
        Assert.Equal(uses == 0 ? 0 : 100f / uses + .001f, cost);
    }

    [Fact]
    public async Task LotusDoesNotSwallowProjectilesWhenItExpires()
    {
        int cell = Lane();
        await Act(HeroIntent.Zap(Wand(WandRegrowth, 5).ItemId, cell));
        var lotus = Assert.Single(Floor.Mobs.Values, m => m.Kind == MobKind.Lotus);
        var dart = Give(Dart);
        await Act(HeroIntent.Throw(dart.ItemId, cell));
        Assert.Empty(lotus.StuckMissiles);
        Assert.Contains(Floor.Items, i => i.Cell == cell && i.DefinitionId == Dart);
        lotus.Hp = 1;
        await Act(HeroIntent.Wait());
        await Resume();
        Assert.DoesNotContain(lotus.ActorId, Floor.Mobs.Keys);
        Assert.Single(Floor.Items, i => i.Cell == cell && i.DefinitionId == Dart);
    }

    [Fact]
    public async Task WardCannotShootThroughCaster()
    {
        var enemy = At(Lane());
        int cell = Hero.Cell - 1;
        await Act(HeroIntent.Zap(Wand(WandWarding).ItemId, cell));
        await Act(HeroIntent.Wait());
        Assert.Equal(200, enemy.Hp);
        var ward = Assert.Single(Floor.Mobs.Values, m => m.Kind == MobKind.Ward);
        Assert.Equal(0, ward.Summon!.Shots);
        Hero.Cell += Floor.Size.Width;
        await Act(HeroIntent.Wait());
        Assert.True(enemy.Hp < 200);
        Assert.DoesNotContain(ward.ActorId, Floor.Mobs.Keys);
    }

    [Fact]
    public async Task DismissWardFreesStairsWithoutTimeAndRejectsStaleActor()
    {
        int cell = Floor.ExitCell;
        int near = cell + 1;
        Floor.SetTerrain(near, TerrainType.Empty);
        Hero.Cell = near;
        var wand = Wand(WandWarding);
        await Act(HeroIntent.Wait());
        await Act(HeroIntent.Zap(wand.ItemId, cell));
        var ward = Assert.Single(Floor.Mobs.Values, m => m.Kind == MobKind.Ward);
        var dismiss = HeroIntent.DismissWard(ward.ActorId, cell);
        await Resume();
        float before = Time;
        await Act(HeroIntent.DismissWard(ward.ActorId, near));
        Assert.Contains(ward.ActorId, Floor.Mobs.Keys);
        await Act(dismiss);
        Assert.DoesNotContain(ward.ActorId, Floor.Mobs.Keys);
        Assert.Equal(before, Time);
        await Act(HeroIntent.Zap(wand.ItemId, cell));
        await Act(dismiss);
        var replacement = Assert.Single(Floor.Mobs.Values, m => m.Kind == MobKind.Ward);
        Assert.NotEqual(ward.ActorId, replacement.ActorId);
        await Act(HeroIntent.DismissWard(replacement.ActorId, cell));
        await Act(HeroIntent.MoveTo(cell));
        Assert.Equal(cell, Hero.Cell);
        await Resume();
        Assert.DoesNotContain(Floor.Mobs.Values, m => m.Kind == MobKind.Ward);
    }

    [Fact]
    public async Task ExtendedCorruptionWeaknessOnMonsterSurvivesResume()
    {
        var enemy = At(Lane());
        BuffRules.ApplyDurationBuff(enemy.Buffs, BuffKind.Weakness, 6 + 3 * 32);
        await Act(HeroIntent.Wait());
        await Resume();
        Assert.Equal(101, BuffRules.GetBuff(Floor.Mobs[enemy.ActorId].Buffs, BuffKind.Weakness)!.Remaining);
    }

    [Fact]
    public void WildEffectsRespectSourceOwnershipAndBlockedTargets()
    {
        var random = new JavaRandomStream(301004);
        foreach (var origin in Enum.GetValues<CurseOrigin>())
        {
            var outcomes = Enumerable.Range(0, 20000)
                .Select(_ => CursedWandRules.Roll(random, false, false, false, origin, false)).ToHashSet();
            Assert.Equal(origin == CurseOrigin.Wand, outcomes.Contains(CursedEffect.Transmogrify));
            Assert.Equal(origin != CurseOrigin.WeaponProc, outcomes.Contains(CursedEffect.RandomWand));
            Assert.DoesNotContain(CursedEffect.SinkHole, outcomes);
            Assert.DoesNotContain(CursedEffect.SheepPolymorph, outcomes);
            Assert.DoesNotContain(CursedEffect.Plant, outcomes);
            Assert.DoesNotContain(CursedEffect.Transfer, outcomes);
            Assert.DoesNotContain(CursedEffect.Levitate, outcomes);
        }
    }

    private void SelectCurse(CursedEffect expected)
    {
        var random = _arch.Context.GetModel<RandomModel>()!;
        for (int i = 0; ; i++)
        {
            Assert.True(i < 20000);
            var state = random.CaptureForSave(Run);
            float roll = random.NextFloat(Run, 100);
            var effect = roll < 60 ? CursedEffect.BurnAndFreeze + random.NextInt(Run, 8)
                : roll < 90 ? CursedEffect.Plant + random.NextInt(Run, 8)
                : roll < 99 ? CursedEffect.SheepPolymorph + random.NextInt(Run, 8)
                : CursedEffect.ForestFire + random.NextInt(Run, 8);
            if (effect != expected) continue;
            random.RestoreForRun(Run, state);
            break;
        }
    }

    [Theory]
    [InlineData(CursedEffect.Lightning, DungeonDamageSource.Electricity)]
    [InlineData(CursedEffect.FireBall, DungeonDamageSource.Burning)]
    public async Task CursedWandCarriesTheActualElementOnImpact(CursedEffect effect, DungeonDamageSource expected)
    {
        var enemy = At(Lane());
        var wand = Wand(WandFrost, known: true, cursed: true);
        DungeonViewSnapshot? snapshot = null;
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e => snapshot = e.Snapshot);
        SelectCurse(effect);
        await Act(HeroIntent.Zap(wand.ItemId, enemy.Cell));
        var hit = Assert.Single(snapshot!.Feedback, f => f.Kind == DungeonFeedbackKind.HeroAttackHit && f.TargetCell == enemy.Cell);
        Assert.Equal(expected, hit.DamageSource);
        Assert.Equal(1, Time);
    }

    [Fact]
    public async Task InterFloorCurseReturnsToExistingFloorAndSpendsOnce()
    {
        Hero.Cell = Floor.ExitCell;
        await Act(HeroIntent.Descend());
        Assert.Equal(2, Dungeon.CurrentDepth);
        var enemy = At(Lane());
        var wand = Wand(WandFrost, known: true, cursed: true);
        SelectCurse(CursedEffect.InterFloorTeleport);
        await Act(HeroIntent.Zap(wand.ItemId, enemy.Cell));
        Assert.Equal(1, Dungeon.CurrentDepth);
        Assert.Equal(1, wand.CurCharges);
        await Resume();
        Assert.Equal(1, Dungeon.CurrentDepth);
        Assert.Equal(1, Bag.FindInBackpack(wand.ItemId)!.CurCharges);
        var time = Time;
        await Act(HeroIntent.Wait());
        Assert.True(Time > time);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SinkholeAfterReloadCarriesItemsAndOnlyGroundedHero(bool airborne)
    {
        int cell = Lane();
        var item = Give(WandLightning);
        // 等待会拾取脚下物品，把样本掷到邻格，独立核对跨层归属。
        await Act(HeroIntent.Throw(item.ItemId, Hero.Cell - 1));
        Assert.Contains(Floor.Items, i => i.ItemId == item.ItemId && i.Cell == Hero.Cell - 1);
        if (airborne) BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Levitation, 10);
        var source = Wand(WandFrost, known: true, cursed: true);
        SelectCurse(CursedEffect.SinkHole);
        await Act(HeroIntent.Zap(source.ItemId, cell));
        await Resume();
        Assert.Equal(1, Floor.Sinkhole!.Remaining);
        await Act(HeroIntent.Wait());
        if (airborne)
        {
            Assert.Equal(1, Dungeon.CurrentDepth);
            Assert.Contains(Floor.FallingItems, i => i.ItemId == item.ItemId && i.FellThroughPit);
            await Resume();
            Hero.Cell = Floor.ExitCell;
            await Act(HeroIntent.Descend());
        }
        Assert.Equal(2, Dungeon.CurrentDepth);
        await Resume();
        Assert.Single(Floor.Items, i => i.ItemId == item.ItemId && !i.FellThroughPit);
    }

    [Fact]
    public async Task SuperNovaHonorsCountdownAcrossSave()
    {
        var enemy = At(Lane());
        int initialHp = enemy.Hp;
        var wand = Wand(WandFrost, known: true, cursed: true);
        SelectCurse(CursedEffect.SuperNova);
        await Act(HeroIntent.Zap(wand.ItemId, enemy.Cell));
        Hero.Cell = Floor.EntranceCell;
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Invulnerability, 10);
        for (int turn = 0; turn < 9; turn++) await Act(HeroIntent.Wait());
        await Resume();
        Assert.Equal(1, Assert.Single(Floor.Novas).Remaining);
        Assert.Equal(initialHp, Floor.Mobs[enemy.ActorId].Hp);
        await Act(HeroIntent.Wait());
        Assert.Empty(Floor.Novas);
        Assert.True(Floor.Mobs[enemy.ActorId].Hp < initialHp);
        await Resume();
        Assert.Empty(Floor.Novas);
    }

    [Fact]
    public async Task GravityMovesActorsOnceAndSchedulesNextPulseOnResume()
    {
        var enemy = At(Lane());
        var wand = Wand(WandFrost, known: true, cursed: true);
        SelectCurse(CursedEffect.GravityChaos);
        await Act(HeroIntent.Zap(wand.ItemId, enemy.Cell));
        var oldCell = Hero.Cell;
        var pulses = BuffRules.GetBuff(Hero.Buffs, BuffKind.GravityChaos)!.FlatPerTick;
        await Resume();
        await Act(HeroIntent.Wait());
        var remaining = BuffRules.GetBuff(Hero.Buffs, BuffKind.GravityChaos)!;
        Assert.InRange(remaining.Remaining, 1, 3);
        Assert.Equal(pulses - 1, remaining.FlatPerTick);
        Assert.NotEqual(oldCell, Hero.Cell);
        await Resume();
        Assert.Equal(remaining.FlatPerTick, BuffRules.GetBuff(Hero.Buffs, BuffKind.GravityChaos)!.FlatPerTick);
    }

    public static IEnumerable<object[]> Curses => Enum.GetValues<CursedEffect>().Select(k => new object[] { k });

    [Theory]
    [MemberData(nameof(Curses))]
    public async Task EachWildEffectDebitsOnceAndCanResume(CursedEffect expected)
    {
        var enemy = At(Lane());
        var wand = Wand(WandFireblast, 7, known: true, cursed: true);
        SelectCurse(expected);
        int count = Floor.Mobs.Count;
        await Act(HeroIntent.Zap(wand.ItemId, enemy.Cell));
        Assert.Equal(8, wand.CurCharges);
        Assert.True(wand.CursedKnown);
        switch (expected)
        {
            case CursedEffect.SheepPolymorph:
                Assert.DoesNotContain(enemy.ActorId, Floor.Mobs.Keys);
                Assert.Contains(Floor.Mobs.Values, m => m.Cell == enemy.Cell && m.Kind == MobKind.Sheep);
                break;
            case CursedEffect.CurseEquipment: Assert.True(Hero.EquippedWeapon!.Cursed || Hero.EquippedArmor!.Cursed); break;
            case CursedEffect.SummonMonsters: Assert.InRange(Floor.Mobs.Count - count, 1, 3); break;
            case CursedEffect.Petrify: Assert.True(Hero.InStasis); break;
            case CursedEffect.Transfer: Assert.True(enemy.Hp < 200 || Hero.Hp < Hero.MaxHp); break;
            case CursedEffect.Flock: Assert.Contains(Floor.Mobs.Values, m => m.Kind == MobKind.Sheep); break;
            case CursedEffect.Gas: Assert.NotEmpty(Floor.ConfusionGas.Keys.Concat(Floor.ToxicGas.Keys).Concat(Floor.ParalyticGas.Keys)); break;
            case CursedEffect.Levitate: Assert.True(enemy.Flying); break;
            case CursedEffect.Invulnerability: Assert.True(BuffRules.HasBuff(Hero.Buffs, BuffKind.Invulnerability)); break;
            case CursedEffect.GoldenMimic:
                var mimic = Assert.Single(Floor.Mobs.Values, m => m.Kind == MobKind.GoldenMimic);
                Assert.True(Assert.Single(mimic.LootItems).Level >= 1 && !mimic.IsHiddenMimic);
                break;
            case CursedEffect.ShapeShift:
                var disguise = Assert.Single(Dungeon.BuildViewSnapshot().Hero.Buffs, b => b.Kind == BuffKind.HeroDisguise);
                Assert.NotEqual(Hero.HeroClassId, disguise.DisguiseClassId);
                break;
            case CursedEffect.SuperNova: Assert.Equal(new WandCountdown(enemy.Cell, 10), Assert.Single(Floor.Novas)); break;
            case CursedEffect.SinkHole: Assert.Equal(new WandCountdown(Hero.Cell, 1), Floor.Sinkhole); break;
            case CursedEffect.GravityChaos: Assert.True(BuffRules.HasBuff(Hero.Buffs, BuffKind.GravityChaos)); break;
            case CursedEffect.ForestFire: Assert.True(Floor.Regrowth.Count > 100); break;
            case CursedEffect.Plant: Assert.Contains(enemy.Cell, Floor.Plants.Keys); break;
            case CursedEffect.Lightning: Assert.True(Hero.Hp < Hero.MaxHp); break;
        }
        await Resume();
        if (expected == CursedEffect.Transmogrify)
        {
            Assert.Null(Bag.FindOwnedAnywhere(wand.ItemId));
            Assert.Contains(Floor.Items, i => i.Cell == Hero.Cell && i.CursedKnown && i.Cursed && i.Level >= 1);
            return;
        }
        Assert.Equal(8, Bag.FindInBackpack(wand.ItemId)!.CurCharges);
        if (expected == CursedEffect.Levitate)
        {
            var restored = Floor.Mobs[enemy.ActorId];
            Assert.True(restored.Flying);
            BuffRules.RemoveBuff(restored.Buffs, BuffKind.Levitation);
            Assert.False(restored.Flying);
        }
    }

    private MobState At(int cell, int index = 0)
    {
        var mob = Floor.Mobs.Values.ElementAt(index);
        mob.Cell = cell;
        mob.Hp = mob.MaxHp = 200;
        return mob;
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(4, 2)]
    [InlineData(7, 3)]
    public async Task FireConeHitsOffAxisAndKeepsShadowBehindWall(int charges, int cost)
    {
        var cell = Lane();
        var hit = At(cell - 1 + Floor.Size.Width);
        BuffRules.RemoveBuff(hit.Buffs, BuffKind.Paralysis);
        BuffRules.ApplyDurationBuff(hit.Buffs, BuffKind.Roots, 5);
        var blocked = At(cell, 1);
        Floor.SetTerrain(cell - 1, TerrainType.Wall);
        var wand = Wand(WandFireblast, 5);
        wand.CurCharges = charges;
        await Act(HeroIntent.Zap(wand.ItemId, cell));
        Assert.Equal(charges - cost, wand.CurCharges);
        Assert.Equal(200, blocked.Hp);
        Assert.DoesNotContain(blocked.Cell, Floor.LiquidFire.Keys);
        Assert.True(hit.Hp < 200);
        Assert.True(BuffRules.HasBuff(hit.Buffs, BuffKind.Burning));
        Assert.Equal(cost == 2, BuffRules.HasBuff(hit.Buffs, BuffKind.Cripple));
        Assert.Equal(cost == 3, BuffRules.HasBuff(hit.Buffs, BuffKind.Paralysis));
        Assert.False(BuffRules.HasBuff(hit.Buffs, BuffKind.Chill));
        Assert.DoesNotContain(Hero.Cell, Floor.LiquidFire.Keys);
        Assert.True(Floor.LiquidFire.ContainsKey(hit.Cell));
        await Resume();
        Assert.True(Floor.LiquidFire.ContainsKey(hit.Cell));
    }

    [Fact]
    public async Task FireCanIgniteAdjacentBarricadeButCannotCrossIt()
    {
        var cell = Lane();
        Floor.SetTerrain(Hero.Cell + 1, TerrainType.Barricade);
        var mob = At(cell);
        await Act(HeroIntent.Zap(Wand(WandFireblast).ItemId, cell));
        int wall = Hero.Cell + 1;
        Assert.Equal(TerrainType.Barricade, Floor.Terrain[wall]);
        Assert.Equal(200, mob.Hp);
        int turns = Floor.LiquidFire[wall];
        Assert.InRange(turns, 1, 3);
        for (int i = 0; i < turns; i++) await Act(HeroIntent.Wait());
        Assert.Equal(TerrainType.Embers, Floor.Terrain[wall]);
    }

    [Fact]
    public async Task FrostClearsFireAndRepeatedWaterHitsExtendChillWithoutFreezing()
    {
        var cell = Lane();
        var mob = At(cell);
        Floor.SetTerrain(cell, TerrainType.Water);
        Floor.LiquidFire[cell] = 5;
        var wand = Wand(WandFrost, 3);
        await Act(HeroIntent.Zap(wand.ItemId, cell));
        Assert.DoesNotContain(cell, Floor.LiquidFire.Keys);
        Assert.Equal(6, BuffRules.GetBuff(mob.Buffs, BuffKind.Chill)!.Remaining);
        await Act(HeroIntent.Zap(wand.ItemId, cell));
        Assert.False(BuffRules.HasBuff(mob.Buffs, BuffKind.Frost));
        Assert.Equal(12, BuffRules.GetBuff(mob.Buffs, BuffKind.Chill)!.Remaining);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LightningRespectsWallsEvenWhenPrimaryIsInWater(bool wall)
    {
        var cell = Lane();
        var primary = At(cell);
        var secondary = At(cell + 2 * Floor.Size.Width, 1);
        Floor.SetTerrain(cell, TerrainType.Water);
        if (wall)
            for (int x = -1; x <= 1; x++) Floor.SetTerrain(cell + x + Floor.Size.Width, TerrainType.Wall);
        await Act(HeroIntent.Zap(Wand(WandLightning).ItemId, cell));
        Assert.InRange(primary.Hp, 190, 195);
        Assert.Equal(wall, secondary.Hp == 200);
        Assert.Equal(100, Hero.Hp);
    }

    [Fact]
    public async Task LightningUsesAlliesAsConductorsAndCanReturnThroughTheHero()
    {
        Lane();
        var primary = At(Hero.Cell + 1);
        var ally = At(Hero.Cell + 2, 1);
        BuffRules.ApplyDurationBuff(ally.Buffs, BuffKind.Enthralled, 5);
        var behind = At(Hero.Cell - 1, 2);
        await Act(HeroIntent.Zap(Wand(WandLightning).ItemId, primary.Cell));
        Assert.Equal(200, ally.Hp);
        Assert.True(primary.Hp < 200);
        Assert.True(behind.Hp < 200);
        Assert.True(Hero.Hp < 100);
    }

    [Fact]
    public async Task BlastWavePushesCasterAndStopsAtTheFirstObstacle()
    {
        Lane();
        int origin = Hero.Cell;
        var mob = At(origin + 1);
        Floor.SetTerrain(origin + 3, TerrainType.Wall);
        await Act(HeroIntent.Zap(Wand(WandBlastWave).ItemId, mob.Cell));
        Assert.Equal(origin - 2, Hero.Cell);
        Assert.Equal(origin + 2, mob.Cell);
        Assert.InRange(mob.Hp, 195, 198);
        Assert.Equal(1, Time);
    }

    [Fact]
    public async Task EmpowermentSurvivesResumeThenExpiresOnTheLowerWand()
    {
        var cell = Lane();
        var mob = At(cell);
        var other = Wand(WandFrost);
        await Act(HeroIntent.Zap(Wand(WandMagicMissile, 4).ItemId, cell));
        await Resume();
        Assert.Equal(4, BuffRules.GetBuff(Hero.Buffs, BuffKind.MagicCharge)!.FlatPerTick);
        await Act(HeroIntent.Zap(other.ItemId, cell));
        Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.MagicCharge));
        Assert.Equal(5, BuffRules.GetBuff(Floor.Mobs[mob.ActorId].Buffs, BuffKind.Chill)!.Remaining);
    }

    [Fact]
    public async Task PrismaticDiscoveryDoesNotCancelTheLastTickOfFire()
    {
        var cell = Lane();
        var secret = cell - 1 + Floor.Size.Width;
        Floor.SetTerrain(secret, TerrainType.SecretDoor);
        Floor.LiquidFire[secret] = 1;
        await Act(HeroIntent.Zap(Wand(WandPrismaticLight).ItemId, cell));
        Assert.True(Floor.Visibility.IsMapped(secret));
        Assert.Equal(TerrainType.Embers, Floor.Terrain[secret]);
        Assert.DoesNotContain(secret, Floor.LiquidFire.Keys);
    }

    [Fact]
    public async Task DisintegrationHitsBothSidesOfABarrierAndStopsAtLevelRange()
    {
        var cell = Lane();
        var first = At(cell - 1);
        Floor.SetTerrain(cell, TerrainType.Barricade);
        var second = At(cell + 1, 1);
        Floor.SetTerrain(cell + 4, TerrainType.Empty);
        var beyond = At(cell + 4, 2);
        await Act(HeroIntent.Zap(Wand(WandDisintegration).ItemId, first.Cell));
        Assert.Equal(TerrainType.Embers, Floor.Terrain[cell]);
        Assert.InRange(first.Hp, 184, 196);
        Assert.InRange(second.Hp, 184, 196);
        Assert.Equal(200, beyond.Hp);
    }

    [Fact]
    public async Task ArcanaDoesNotAmplifyWandDamage()
    {
        var ring = Give(RingArcana);
        ring.Level = 30;
        await Act(HeroIntent.Equip(ring.ItemId));
        var mob = At(Lane());
        await Act(HeroIntent.Zap(Wand(WandMagicMissile).ItemId, mob.Cell));
        Assert.InRange(mob.Hp, 192, 198);
    }

    [Fact]
    public async Task CorrosiveCloudBypassesCreaturesUsesStrongestSourceAndSurvivesReload()
    {
        var cell = Lane();
        var near = At(cell - 2);
        var target = At(cell, 1);
        var wand = Wand(WandCorrosion, 4, known: true);
        var projection = Dungeon.BuildViewSnapshot().Hero.Backpack.Single(i => i.ItemId == wand.ItemId);
        Assert.Contains("酸雾量 90", projection.StatSummaryZh);
        Assert.Contains("腐蚀伤害 6", projection.StatSummaryZh);
        await Act(HeroIntent.Zap(wand.ItemId, cell));
        Assert.Equal(200, near.Hp);
        Assert.Equal(194, target.Hp);
        Assert.Equal(6, Floor.CorrosiveGasStrength);
        Assert.True(Floor.CorrosiveGas.Count > 1);
        Assert.Equal(5, wand.CurCharges);
        await Resume();
        Assert.Equal(6, Floor.CorrosiveGasStrength);
        Assert.Equal(194, Floor.Mobs[target.ActorId].Hp);
        var path = new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId);
        var doc = JsonNode.Parse(await File.ReadAllTextAsync(path))!;
        var floor = doc["dungeon"]!["floors"]![0]!.AsObject();
        floor.Remove("corrosiveGasStrength");
        var legacy = RunSaveCodec.DeserializeAndValidate(doc.ToJsonString());
        Assert.Equal(2, legacy.Value!.Floors.Single().CorrosiveGasStrength);
        floor["corrosiveGasStrength"] = 1;
        Assert.Equal(SaveErrorCode.ValidationFailed, RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).ErrorCode);
        await Act(HeroIntent.Throw(Give(PotionCorrosiveGas).ItemId, cell));
        Assert.Equal(6, Floor.CorrosiveGasStrength);
        Assert.True(Floor.Mobs[target.ActorId].Hp < 194);
    }

    [Fact]
    public async Task CorrosiveCloudStopsBeforeWallAndLosesStrengthWhenDispersed()
    {
        var cell = Lane();
        Floor.SetTerrain(cell, TerrainType.Wall);
        await Act(HeroIntent.Zap(Wand(WandCorrosion, 5).ItemId, cell + 1));
        Assert.Contains(cell - 1, Floor.CorrosiveGas.Keys);
        Assert.DoesNotContain(cell + 1, Floor.CorrosiveGas.Keys);
        await Act(HeroIntent.Throw(Give(PotionPurity).ItemId, cell - 1));
        Assert.Empty(Floor.CorrosiveGas);
        Assert.Equal(0, Floor.CorrosiveGasStrength);
        await Act(HeroIntent.Zap(Wand(WandCorrosion).ItemId, cell - 1));
        Assert.Equal(2, Floor.CorrosiveGasStrength);
    }
}
