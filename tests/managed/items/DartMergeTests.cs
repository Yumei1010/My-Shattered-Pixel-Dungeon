using System.Text.Json.Nodes;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class DartMergeTests : EquipmentCommandFixture
{
    private int Put(string id, float durability, int cell, int quantity = 1)
    {
        var item = ItemInstance.Create(Dungeon.AllocateItemId(Run), id, quantity, 0, true, false);
        item.Durability = durability;
        Floor.Items.Add(GroundItemState.FromItemInstance(item, cell));
        return item.ItemId;
    }

    [Theory]
    [InlineData(false, 40, 1, 80)]
    [InlineData(false, 60, 1, 100)]
    [InlineData(false, 80, 2, 20)]
    [InlineData(false, 100, 2, 40)]
    [InlineData(true, 40, 1, 80)]
    [InlineData(true, 60, 1, 100)]
    [InlineData(true, 80, 2, 20)]
    [InlineData(true, 100, 2, 40)]
    public async Task P302_TipMergeKeepsOriginalStackAndReturnsShaft(bool pickup, int wear, int tipped, int remaining)
    {
        int cell = Hero.Cell;
        int loose = Put(RotDart, wear, cell);
        var held = Give(RotDart);
        held.Durability = 40;
        int id = held.ItemId;
        await Act(HeroIntent.BindQuickSlot(4, id));
        await Resume();
        await Act(pickup ? HeroIntent.PickUp(cell, loose) : HeroIntent.Drop(id));
        Assert.Equal(1, Time);
        void Check()
        {
            var items = pickup ? Bag.Backpack.ToArray() :
                Floor.Items.Where(i => i.Cell == cell).Select(i => i.ToItemInstance()).ToArray();
            var tip = Assert.Single(items, i => i.DefinitionId == RotDart);
            Assert.Equal((pickup ? id : loose, tipped, (float)remaining), (tip.ItemId, tip.Quantity, tip.Durability));
            Assert.Equal(2 - tipped, items.Where(i => i.DefinitionId == Dart).Sum(i => i.Quantity));
            Assert.Equal(pickup ? 0 : tipped, Floor.Items.Where(i => i.Cell == cell && i.DefinitionId == RotDart).Sum(i => i.Quantity));
            if (tipped == 1)
            {
                var plain = Assert.Single(items, i => i.DefinitionId == Dart);
                Assert.Equal(100, plain.Durability);
                Assert.NotEqual(tip.ItemId, plain.ItemId);
                if (!pickup) Assert.Equal(plain.ItemId, items[^1].ItemId);
            }
            if (pickup) Assert.Equal(id, Bag.QuickSlots.GetSlot(4).ItemId);
            else Assert.Equal(-1, Bag.QuickSlots.FindSlotForItem(id));
        }
        Check();
        await Resume();
        Check();
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task P302_TipMergeWithFullPackReturnsOnceAtHero(bool remote, bool havePlain)
    {
        int origin = Hero.Cell;
        int cell = remote ? origin + 1 : origin;
        if (remote) Floor.SetTerrain(cell, TerrainType.Empty);
        int loose = Put(RotDart, 40, cell);
        var tip = Give(RotDart);
        tip.Durability = 40;
        int existing = havePlain ? Give(Dart, 2).ItemId : 0;
        int spell = remote ? Give(TelekineticGrab, 2).ItemId : 0;
        while (!Bag.IsBackpackFull) Give(Dagger);
        await Act(remote ? HeroIntent.CastAt(spell, cell) : HeroIntent.PickUp(cell, loose));
        Assert.Equal(1, Time);
        await Resume();
        Assert.Equal(origin, Hero.Cell);
        Assert.Equal(80, Bag.FindInBackpack(tip.ItemId)!.Durability);
        Assert.Equal(1, Bag.CountByDefinition(RotDart));
        Assert.Equal(havePlain ? 3 : 0, Bag.CountByDefinition(Dart));
        Assert.DoesNotContain(Floor.Items, i => i.ItemId == loose);
        if (havePlain)
        {
            Assert.Equal(3, Bag.FindInBackpack(existing)!.Quantity);
            Assert.DoesNotContain(Floor.Items, i => i.DefinitionId == Dart);
        }
        else
        {
            var fallen = Assert.Single(Floor.Items, i => i.DefinitionId == Dart);
            Assert.Equal((origin, 1, 100f), (fallen.Cell, fallen.Quantity, fallen.Durability));
            Assert.NotEqual(tip.ItemId, fallen.ItemId);
        }
        await Act(HeroIntent.PickUp(origin, loose));
        Assert.Equal(1, Time);
        await Resume();
        Assert.Equal(havePlain ? 3 : 1, Bag.CountByDefinition(Dart) +
            Floor.Items.Where(i => i.DefinitionId == Dart).Sum(i => i.Quantity));
    }

    [Fact]
    public async Task P302_GroundDartsRejoinExistingPlainStackOnTop()
    {
        int cell = Hero.Cell;
        int plain = Put(Dart, 100, cell, 2);
        int tip = Put(RotDart, 60, cell);
        int other = Put(Dagger, 100, cell);
        var add = Give(RotDart);
        add.Durability = 40;
        await Act(HeroIntent.Drop(add.ItemId));
        await Resume();
        var heap = Floor.Items.Where(i => i.Cell == cell).ToArray();
        Assert.Equal(new[] { other, tip, plain }, heap.Select(i => i.ItemId));
        Assert.Equal((3, 100f), (heap[^1].Quantity, heap[^1].Durability));
        await Act(HeroIntent.PickUp(cell, tip));
        Assert.Equal(1, Time);
        await Act(HeroIntent.PickUp(cell, plain));
        Assert.Equal(3, Bag.CountByDefinition(Dart));
        Assert.Equal(2, Time);
    }

    [Theory]
    [InlineData(5, 2)]
    [InlineData(5, 4)]
    [InlineData(15, 2)]
    [InlineData(15, 4)]
    public Task P302_OnlyDestinationLotusRecoversSpentTipAfterReload(int level, int count) =>
        Recover(level, count, false, true, 99.999f);

    [Theory]
    [InlineData(5, false, 33.33133f)]
    [InlineData(6, false, 33.33133f)]
    [InlineData(7, false, 33.33133f)]
    [InlineData(9, false, 49.998f)]
    [InlineData(12, false, 74.998f)]
    [InlineData(14, false, 91.998f)]
    [InlineData(15, false, 100f)]
    [InlineData(5, true, 66.664665f)]
    [InlineData(6, true, 66.664665f)]
    [InlineData(7, true, 66.664665f)]
    [InlineData(9, true, 74.998f)]
    [InlineData(12, true, 87.498f)]
    [InlineData(14, true, 95.998f)]
    [InlineData(15, true, 99.999f)]
    public Task P302_TwoPinnedDartsKeepExactRemainder(int level, bool onlyDestination, float expected) =>
        Recover(level, 4, true, onlyDestination, expected);

    private async Task Recover(int level, int count, bool twice, bool onlyDestination, float expected)
    {
        int origin = Floor.Size.PointToCell(Floor.Size.Width / 2, Floor.Size.Height / 2);
        Hero.Cell = origin;
        for (int n = 0; n <= 3; n++)
        {
            Floor.SetTerrain(origin + n, TerrainType.Empty);
            Floor.Traps.Remove(origin + n);
            Floor.Plants.Remove(origin + n);
        }
        foreach (var mob in Floor.Mobs.Values)
            BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Paralysis, 20);
        var wand = ItemInstance.Create(Dungeon.AllocateItemId(Run), WandRegrowth, 1, level, false, false);
        Assert.True(Bag.TryCollect(wand));
        await Act(HeroIntent.Zap(wand.ItemId, origin + 3));
        var lotus = Assert.Single(Floor.Mobs.Values, m => m.Kind == MobKind.Lotus);
        origin = Floor.Size.PointToCell(2, Floor.Size.Height / 2);
        int target = origin + 1;
        Hero.Cell = origin;
        lotus.Cell = twice ? origin + 3 : target + level;
        foreach (int pos in new[] { origin, target, lotus.Cell })
        {
            Floor.SetTerrain(pos, TerrainType.Empty);
            Floor.Traps.Remove(pos);
            Floor.Plants.Remove(pos);
        }
        int id = Give(BlindingDart, count).ItemId;
        var victim = Target();
        if (twice)
        {
            await Act(HeroIntent.Throw(id, target));
            Assert.Single(victim.StuckMissiles, i => i.DefinitionId == BlindingDart);
            await Resume();
            lotus = Floor.Mobs[lotus.ActorId];
            if (onlyDestination) lotus.Cell = target + level;
            Floor.SetTerrain(lotus.Cell, TerrainType.Empty);
            victim = Target();
        }
        Assert.Equal(onlyDestination, Floor.Size.EuclideanDistanceSquared(lotus.Cell, origin) > level * level);
        Assert.True(Floor.Size.EuclideanDistanceSquared(lotus.Cell, target) <= level * level);
        await Act(HeroIntent.Throw(id, target));
        Assert.Equal(twice ? 2 : 1, victim.StuckMissiles.Where(i => i.DefinitionId == BlindingDart).Sum(i => i.Quantity));
        await Resume();
        if (onlyDestination) Assert.InRange(Bag.FindInBackpack(id)!.Durability, float.Epsilon, .001f);
        Floor.Mobs[victim.ActorId].Hp = 1;
        await Act(HeroIntent.MoveTo(target));
        var pile = Assert.Single(Floor.Items, i => i.Cell == target && i.DefinitionId == BlindingDart);
        Assert.Equal((twice ? 2 : 1, 100f), (pile.Quantity, pile.Durability));
        await Act(HeroIntent.MoveTo(target));
        await Resume();
        Assert.DoesNotContain(Floor.Items, i => i.ItemId == pile.ItemId);
        Assert.Equal(count - (onlyDestination ? 1 : 0), Bag.FindInBackpack(id)!.Quantity);
        Assert.Equal(expected, Bag.FindInBackpack(id)!.Durability);
        Assert.Equal(onlyDestination ? 1 : 0, Bag.CountByDefinition(Dart));
        Assert.DoesNotContain("spentTipDurability", ReadSave());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task P302_HolsterTransferReturnsShaftAndKeepsTipBinding(bool toHolster)
    {
        int bag = Give(MagicalHolster).ItemId;
        var root = Give(RotDart);
        Assert.True(Bag.TryTransfer(root.ItemId, 0));
        var inside = Give(RotDart);
        Assert.Equal(bag, inside.ContainerId);
        inside.Durability = root.Durability = 40;
        int source = toHolster ? root.ItemId : inside.ItemId;
        int target = toHolster ? inside.ItemId : root.ItemId;
        await Act(HeroIntent.BindQuickSlot(4, source));
        await Act(HeroIntent.Transfer(source, toHolster ? bag : 0));
        Assert.Equal(0, Time);
        await Resume();
        Assert.Equal(target, Bag.QuickSlots.GetSlot(4).ItemId);
        Assert.Equal(80f, Bag.FindInBackpack(target)!.Durability);
        Assert.Equal(1, Bag.CountByDefinition(RotDart));
        var plain = Assert.Single(Bag.Backpack, i => i.DefinitionId == Dart);
        Assert.Equal((1, 100f, bag), (plain.Quantity, plain.Durability, plain.ContainerId));
        Assert.NotEqual(target, plain.ItemId);
        Assert.Null(Bag.FindInBackpack(source));
        await Act(HeroIntent.Transfer(source, toHolster ? bag : 0));
        await Resume();
        Assert.Equal(0, Time);
        Assert.Equal(target, Bag.QuickSlots.GetSlot(4).ItemId);
        Assert.Equal(bag, Bag.FindInBackpack(plain.ItemId)!.ContainerId);
        Assert.Equal(1, Bag.CountByDefinition(Dart));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task P302_PlainStackAtLimitDoesNotWrapOrDiscardReturnedDart(bool pickup)
    {
        int cell = Hero.Cell;
        int full = pickup ? Give(Dart, int.MaxValue).ItemId : Put(Dart, 100, cell, int.MaxValue);
        int loose = Put(RotDart, 40, cell);
        var tip = Give(RotDart);
        tip.Durability = 40;
        await Act(pickup ? HeroIntent.PickUp(cell, loose) : HeroIntent.Drop(tip.ItemId));
        await Resume();
        var items = Bag.Backpack.Concat(Floor.Items.Select(i => i.ToItemInstance())).ToArray();
        Assert.Equal(int.MaxValue, Assert.Single(items, i => i.ItemId == full).Quantity);
        var returned = Assert.Single(Floor.Items, i => i.Cell == cell && i.DefinitionId == Dart && i.ItemId != full);
        Assert.Equal(1, returned.Quantity);
        Assert.Equal(1, Assert.Single(items, i => i.DefinitionId == RotDart).Quantity);
    }

    [Fact]
    public async Task P302_TwoSpentTipsLeaveOnlyPlainDartsAndClearTheSlot()
    {
        int cell = Hero.Cell;
        var held = Give(BlindingDart);
        var loose = ItemInstance.Create(Dungeon.AllocateItemId(Run), BlindingDart, 1, 0, true, false);
        foreach (var item in new[] { held, loose })
        {
            var shot = ItemInstance.Create(Dungeon.AllocateItemId(Run), BlindingDart, 1, 0, true, false);
            Assert.True(shot.ApplyMissileWear(item, 0f, 100f + .001f));
        }
        Floor.Items.Add(GroundItemState.FromItemInstance(loose, cell));
        await Act(HeroIntent.BindQuickSlot(4, held.ItemId));
        await Resume();
        await Act(HeroIntent.PickUp(cell, loose.ItemId));
        await Resume();
        Assert.Equal(1, Time);
        Assert.Equal(0, Bag.CountByDefinition(BlindingDart));
        Assert.Equal(2, Bag.CountByDefinition(Dart));
        Assert.Equal(-1, Bag.QuickSlots.FindSlotForItem(held.ItemId));
    }

    [Fact]
    public async Task P302_TransferFailingToReturnPlainDartKeepsBothStacks()
    {
        int holster = Give(MagicalHolster).ItemId;
        var source = Give(RotDart);
        Assert.True(Bag.TryTransfer(source.ItemId, 0));
        var destination = Give(RotDart);
        destination.Durability = source.Durability = 40f;
        int full = Give(Dart, int.MaxValue).ItemId;
        await Act(HeroIntent.BindQuickSlot(4, source.ItemId));
        await Act(HeroIntent.Transfer(source.ItemId, holster));
        await Resume();
        Assert.Equal(0, Time);
        Assert.Equal(source.ItemId, Bag.QuickSlots.GetSlot(4).ItemId);
        Assert.Equal(0, Bag.FindInBackpack(source.ItemId)!.ContainerId);
        Assert.Equal(holster, Bag.FindInBackpack(destination.ItemId)!.ContainerId);
        Assert.Equal(int.MaxValue, Bag.FindInBackpack(full)!.Quantity);
        Assert.All(Bag.Backpack.Where(i => i.DefinitionId == RotDart), i => Assert.Equal(40f, i.Durability));
    }

    [Fact]
    public void P302_NoGroundContextRejectsUnstorableResultBeforeMutating()
    {
        var held = Give(RotDart);
        var source = ItemInstance.Create(Dungeon.AllocateItemId(Run), RotDart, 1, 0, true, false);
        source.Durability = held.Durability = 40f;
        while (!Bag.IsBackpackFull) Give(Dagger);
        Assert.False(Bag.CanCollect(source));
        Assert.False(Bag.TryCollect(source));
        Assert.Equal((1, 40f), (held.Quantity, held.Durability));
        Assert.Equal((1, 40f), (source.Quantity, source.Durability));
        Assert.Equal(0, Bag.CountByDefinition(Dart));
    }

    private string ReadSave() => File.ReadAllText(new AtomicFileRunSaveStore(_dir)
        .GetPrimaryPath(SaveFormatConstants.DefaultSlotId));

    private ItemInstance WornStack(int count)
    {
        var tip = Give(BlindingDart, count);
        tip.Durability = 66.665665f;
        var shot = ItemInstance.Create(Dungeon.AllocateItemId(Run), BlindingDart, 1, 0, true, false);
        Assert.True(shot.ApplyMissileWear(tip, 33.334335f, 100f + .001f));
        return tip;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task P302_SpentTipSurvivesGroundAndTransfer(bool drop)
    {
        int holster = Give(MagicalHolster).ItemId;
        var tip = WornStack(2);
        await Resume();
        Assert.Contains("spentTipDurability", ReadSave());
        await Act(HeroIntent.Transfer(tip.ItemId, 0));
        await Resume();
        Assert.Equal(0, Bag.FindInBackpack(tip.ItemId)!.ContainerId);
        if (drop)
        {
            await Act(HeroIntent.Drop(tip.ItemId, tip.Quantity));
            await Resume();
            Assert.Contains("spentTipDurability", ReadSave());
            await Act(HeroIntent.PickUp(Hero.Cell, tip.ItemId));
            await Resume();
            Assert.Equal(holster, Bag.FindInBackpack(tip.ItemId)!.ContainerId);
            Put(BlindingDart, 100f, Hero.Cell);
            await Act(HeroIntent.PickUp(Hero.Cell, Floor.Items.Last().ItemId));
        }
        else
        {
            Give(BlindingDart);
            await Act(HeroIntent.Transfer(tip.ItemId, holster));
        }
        await Resume();
        var kept = Assert.Single(Bag.Backpack, i => i.DefinitionId == BlindingDart);
        Assert.Equal((2, 66.664665f), (kept.Quantity, kept.Durability));
        Assert.Equal(1, Bag.CountByDefinition(Dart));
        Assert.DoesNotContain("spentTipDurability", ReadSave());
    }

    [Fact]
    public async Task P302_SpentTipDoesNotFollowTheSplitOrRepairedStack()
    {
        var tip = WornStack(3);
        await Act(HeroIntent.Drop(tip.ItemId, 1));
        await Resume();
        var ground = Assert.Single(Floor.Items, i => i.DefinitionId == BlindingDart);
        Assert.Equal(100f, ground.Durability);
        Assert.Equal(2, ReadSave().Split("spentTipDurability").Length);
        Bag.FindInBackpack(tip.ItemId)!.Durability = 100f;
        await Resume();
        Assert.DoesNotContain("spentTipDurability", ReadSave());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task P302_SpentTipSaveRejectsWrongTypeAmountAndMarker(bool ground)
    {
        int id = WornStack(1).ItemId;
        if (ground) await Act(HeroIntent.Drop(id));
        await Resume();
        var root = JsonNode.Parse(ReadSave())!;
        var dungeon = root["dungeon"]!;
        var items = ground ? dungeon["floors"]![0]!["items"] : dungeon["hero"]!["backpack"];
        var item = items!.AsArray().Single(i => i!["itemId"]!.GetValue<int>() == id)!.AsObject();
        Assert.True(item.ContainsKey("spentTipDurability"));
        Assert.Equal(-33.335335f, item["spentTipDurability"]!.GetValue<float>());
        bool Valid() => RunSaveCodec.DeserializeAndValidate(root.ToJsonString()).Success;
        Assert.True(Valid());
        foreach (float amount in new[] { 1f, -101f })
        {
            item["spentTipDurability"] = amount;
            Assert.False(Valid());
        }
        item["spentTipDurability"] = "NaN";
        Assert.False(Valid());
        item["spentTipDurability"] = -33.335335f;
        item["durability"] = 50f;
        Assert.False(Valid());
        item["durability"] = 1e-20f;
        item["definitionId"] = Dart;
        Assert.False(Valid());
        item["definitionId"] = BlindingDart;
        Assert.True(Valid());
        item.Remove("spentTipDurability");
        Assert.True(Valid());
    }

    [Fact]
    public async Task P302_TransmutingLastTipLeavesNoBindingWhenBothShaftsFall()
    {
        int source = Give(RotDart).ItemId;
        // 嬗变的每一种可能结果都已耗尽，数量只有一枚。
        foreach (string id in new[] { HealingDart, DisplacingDart, ChillingDart, IncendiaryDart,
            PoisonDart, AdrenalineDart, BlindingDart, ShockingDart, ParalyticDart, CleansingDart, HolyDart })
        {
            var tip = Give(id);
            tip.Durability = .001f;
            var shot = ItemInstance.Create(Dungeon.AllocateItemId(Run), id, 1, 0, true, false);
            Assert.True(shot.ApplyMissileWear(tip, 0f, 100.001f));
        }
        int full = Give(Dart, int.MaxValue).ItemId;
        int scroll = Give(ScrollTransmutation).ItemId;
        await Act(HeroIntent.BindQuickSlot(4, source));
        await Resume();
        await Act(HeroIntent.UseItem(scroll, source));
        await Resume();
        Assert.Null(Bag.FindInBackpack(source));
        Assert.Null(Bag.FindInBackpack(scroll));
        Assert.Equal(10, Bag.Backpack.Count(i => DartRules.IsTipped(i.DefinitionId)));
        Assert.Equal(int.MaxValue, Bag.FindInBackpack(full)!.Quantity);
        Assert.Equal(2, Assert.Single(Floor.Items, i => i.Cell == Hero.Cell && i.DefinitionId == Dart).Quantity);
        Assert.Equal(-1, Bag.QuickSlots.FindSlotForItem(source));
        Assert.Equal(QuickSlotBinding.Empty, Bag.QuickSlots.GetSlot(4));
    }
}
