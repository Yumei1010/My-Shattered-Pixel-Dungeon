using System.Text.Json.Nodes;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.Tests.items;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.magic;

public sealed class WandLifecycleTests : EquipmentCommandFixture
{
    public static TheoryData<string> Wands => new()
    {
        WandMagicMissile, WandFrost, WandLightning, WandDisintegration,
        WandFireblast, WandBlastWave, WandPrismaticLight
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
    [MemberData(nameof(Wands))]
    public async Task OneCastOneDebitAndOneTickThenRestore(string id)
    {
        int target = Lane();
        var wand = Wand(id, 2);
        var starting = id == WandMagicMissile ? 5 : 4;
        int cost = id == WandFireblast ? 2 : 1;
        Assert.Equal(starting, wand.CurCharges);
        await Act(HeroIntent.Zap(wand.ItemId, target));
        Assert.Equal(1, Time);
        Assert.Equal(starting - cost, wand.CurCharges);
        Assert.Equal(1f / (float)(10 + 40 * Math.Pow(.875f, cost)), wand.PartialCharge, 6);
        Assert.Equal((9f, 4f, true, false), (wand.UsesLeftToId, wand.AvailableUsesToId, wand.CursedKnown, wand.CurChargeKnown));
        var projected = Dungeon.BuildViewSnapshot().Hero.Backpack.Single(i => i.ItemId == wand.ItemId);
        Assert.Equal((0, 0, 0), (projected.CurCharges, projected.MaxCharges, projected.Level));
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
}
