using System.Text.Json.Nodes;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.traps;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class RunestoneTests : EquipmentCommandFixture
{
    public static IEnumerable<object[]> Stones => ItemCatalog.All.Where(i => i.Category == ItemCategory.Runestone)
        .Select(i => new object[] { i.Id });

    private ItemInstance Unknown(string id)
    {
        var item = ItemInstance.Create(Dungeon.AllocateItemId(Run), id, 1, 0, false, false);
        Assert.True(Bag.TryCollect(item));
        return item;
    }

#if DEBUG
    [Fact]
    public void P303_StoneCatalogMatchesFrozenListAndAtlas()
    {
        var ids = EquipmentCatalogTests.Entries("playable_entries", package: "P3-03")
            .Where(e => e.GetProperty("category").GetString() == "stone")
            .Select(e => e.GetProperty("id").GetString()!).Order().ToArray();
        Assert.Equal(12, ids.Length);
        Assert.Equal(ids, Stones.Select(p => (string)p[0]).Order());
        Assert.Equal(12, ids.Select(id => Bag.Identification.ResolveSpriteRect(id)).Distinct().Count());
        Assert.Equal(4, ids.Count(RunestoneRules.Inventory));
    }
#endif

    [Theory]
    [MemberData(nameof(Stones))]
    public async Task P303_StoneActionAndResume(string id)
    {
        int source = Give(id, 2).ItemId;
        int start = Hero.Cell;
        int cell = start + 1;
        int weapon = Hero.EquippedWeapon!.ItemId;
        int target = weapon;
        Floor.SetTerrain(cell, TerrainType.Empty);
        if (id == StoneOfIntuition) target = Unknown(PotionStrength).ItemId;
        if (id == StoneOfDetectMagic)
        {
            var ring = Unknown(RingAccuracy);
            ring.Cursed = true;
            target = ring.ItemId;
        }
        if (id == StoneOfClairvoyance) Floor.SetTerrain(start + 2, TerrainType.SecretDoor);
        if (id == StoneOfShock)
        {
            var wand = Give(WandMagicMissile);
            wand.InitializeMagicState();
            wand.CurCharges = 0;
            target = wand.ItemId;
        }
        var mob = id is StoneOfFear or StoneOfAggression or StoneOfDeepSleep or StoneOfBlast or StoneOfShock ? Target() : null;
        await Act(HeroIntent.BindQuickSlot(4, source));
        var slot = Dungeon.BuildViewSnapshot().Hero.QuickSlots[4];
        Assert.True(slot.RequiresAim != slot.RequiresItemTarget);
        Assert.Equal(RunestoneRules.Inventory(id), slot.RequiresItemTarget);
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Invisibility, 10);
        int hp = Hero.Hp;
        var existing = Floor.Items.Where(i => i.DefinitionId == id).Select(i => i.ItemId).ToArray();
        await Act(id switch
        {
            StoneOfAugmentation => HeroIntent.AugmentEquipment(source, weapon, EquipmentAugment.Speed),
            StoneOfIntuition => HeroIntent.GuessType(source, target, PotionStrength),
            StoneOfEnchantment or StoneOfDetectMagic => HeroIntent.UseItem(source, target),
            _ => HeroIntent.Throw(source, cell)
        });
        Assert.Equal(1, Time);
        Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.Invisibility));
        await Resume();
        Assert.Equal(id == StoneOfIntuition ? 2 : 1, Bag.FindInBackpack(source)!.Quantity);
        Assert.Equal(4, Bag.QuickSlots.FindSlotForItem(source));
        Assert.Equal(existing, Floor.Items.Where(i => i.DefinitionId == id).Select(i => i.ItemId));
        bool Has(BuffKind kind) => BuffRules.HasBuff(Floor.Mobs[mob!.ActorId].Buffs, kind);
        Assert.True(id switch
        {
            StoneOfAggression => Has(BuffKind.Aggression),
            StoneOfAugmentation => Hero.EquippedWeapon!.Augment == EquipmentAugment.Speed,
            StoneOfBlast => Hero.Hp < hp && Floor.Mobs[mob!.ActorId].Hp < 100,
            StoneOfBlink => Hero.Cell == cell,
            StoneOfClairvoyance => Floor.Terrain[start + 2] == TerrainType.Door,
            StoneOfDeepSleep => Has(BuffKind.MagicalSleep),
            StoneOfDetectMagic => Bag.FindInBackpack(target) is { CursedKnown: true, Cursed: true, Identified: false },
            StoneOfEnchantment => Hero.EquippedWeapon!.Modifier != null,
            StoneOfFear => Has(BuffKind.Terror),
            StoneOfFlock => Floor.Mobs.Values.Any(m => m.Cell == cell && m.Kind == MobKind.Sheep),
            StoneOfIntuition => Hero.IntuitionUsed && Bag.IsTypeIdentified(PotionMastery),
            StoneOfShock => Bag.FindInBackpack(target)!.CurCharges == 3,
            _ => false
        }, id);
    }

    [Theory]
    [MemberData(nameof(Stones))]
    public async Task P303_InvalidTargetsAreFreeAndMagicImmuneDropsIntact(string id)
    {
        int source = Give(id, 2).ItemId;
        int cell = Hero.Cell + 1;
        Floor.SetTerrain(cell, TerrainType.Empty);
        await Act(HeroIntent.UseItem(source));
        await Act(HeroIntent.UseItem(source, source));
        await Act(HeroIntent.Throw(source, -1));
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.MagicImmune, 20);
        await Act(HeroIntent.UseItem(source, Hero.EquippedWeapon!.ItemId));
        await Act(HeroIntent.AugmentEquipment(source, Hero.EquippedWeapon!.ItemId, EquipmentAugment.Speed));
        Assert.Equal(0, Time);
        Assert.Equal(2, Bag.CountByDefinition(id));
        await Act(HeroIntent.Throw(source, cell));
        await Resume();
        Assert.Equal(1, Time);
        Assert.Equal(1, Bag.CountByDefinition(id));
        Assert.Contains(Floor.Items, i => i.Cell == cell && i.DefinitionId == id);
    }

    [Theory]
    [InlineData(StoneOfIntuition)]
    [InlineData(StoneOfEnchantment)]
    [InlineData(StoneOfDetectMagic)]
    [InlineData(StoneOfAugmentation)]
    public async Task P303_InventoryStonesDoNotActivateOnThrow(string id)
    {
        int source = Give(id).ItemId;
        var target = Target();
        int cell = target.Cell;
        await Act(HeroIntent.Throw(source, cell));
        await Resume();
        Assert.Contains(Floor.Items, i => i.Cell == cell && i.DefinitionId == id);
        Assert.False(Hero.IntuitionUsed);
    }

    [Theory]
    [InlineData(PotionMastery, PotionSnapFreeze, PotionStrength)]
    [InlineData(ScrollEnchantment, ScrollDread, ScrollUpgrade)]
    [InlineData(RingAccuracy, RingArcana, PotionHealing)]
    public async Task P303_IntuitionValidatesGuessesAndCarriesSecondUseAcrossStacks(string id, string wrong, string invalid)
    {
        var source = Give(StoneOfIntuition);
        var target = Unknown(id);
        await Act(HeroIntent.GuessType(source.ItemId, target.ItemId, invalid));
        if (id == PotionMastery) await Act(HeroIntent.GuessType(source.ItemId, target.ItemId, PotionShielding));
        Assert.False(Hero.IntuitionUsed);
        Assert.Equal(0, Time);
        await Act(HeroIntent.GuessType(source.ItemId, target.ItemId, wrong));
        Assert.False(Bag.IsTypeIdentified(id));
        Assert.True(Hero.IntuitionUsed);
        Assert.Equal(1, Time);
        await Act(HeroIntent.Drop(source.ItemId, 1));
        var replacement = Give(StoneOfIntuition);
        await Resume();
        Assert.True(Hero.IntuitionUsed);
        await Act(HeroIntent.GuessType(replacement.ItemId, target.ItemId, id));
        await Resume();
        Assert.False(Hero.IntuitionUsed);
        Assert.Null(Bag.FindInBackpack(replacement.ItemId));
        Assert.True(Bag.IsTypeIdentified(id));
        Assert.Equal(id != RingAccuracy, Bag.FindInBackpack(target.ItemId)!.Identified);
        float now = Time;
        await Act(HeroIntent.GuessType(Give(StoneOfIntuition).ItemId, target.ItemId, id));
        Assert.Equal(now, Time);
    }

    [Theory]
    [InlineData(0, false, "没有探测到魔力")]
    [InlineData(1, false, "存在正面魔力")]
    [InlineData(0, true, "存在负面魔力")]
    [InlineData(1, true, "同时存在正面和负面魔力")]
    public async Task P303_DetectMagicReportsBothSignsWithoutLearningRing(int level, bool cursed, string text)
    {
        var ring = Unknown(RingAccuracy);
        ring.Level = level;
        ring.Cursed = cursed;
        await Act(HeroIntent.UseItem(Give(StoneOfDetectMagic).ItemId, ring.ItemId));
        Assert.Contains(Dungeon.CaptureLogs(), entry => entry.Contains(text));
        await Resume();
        Assert.False(Bag.IsTypeIdentified(RingAccuracy));
        Assert.True(Bag.FindInBackpack(ring.ItemId)!.CursedKnown);
        Assert.False(Bag.FindInBackpack(ring.ItemId)!.Identified);
    }

    [Fact]
    public async Task P303_BossResistsAggressionButStoneIsSpent()
    {
        var target = Target();
        target.IsBoss = true;
        var stone = Give(StoneOfAggression);
        await Act(HeroIntent.Throw(stone.ItemId, target.Cell));
        Assert.Equal(1, Time);
        Assert.Null(Bag.FindInBackpack(stone.ItemId));
        Assert.DoesNotContain(target.Buffs, b => b.Kind == BuffKind.Aggression);
        Assert.DoesNotContain(Floor.Items, i => i.DefinitionId == StoneOfAggression);
    }

    [Fact]
    public async Task P303_AggressionRedirectsAlertEnemiesToTheMarkedMob()
    {
        var marked = Target();
        var attacker = Floor.Mobs.Values.First(m => m != marked && m.IsAlive);
        attacker.Cell = marked.Cell + 1;
        Floor.SetTerrain(attacker.Cell, TerrainType.Empty);
        attacker.AiState = MobAiState.Hunting;
        attacker.AttackSkill = 10000;
        attacker.DamageMin = attacker.DamageMax = 3;
        BuffRules.ApplyDurationBuff(marked.Buffs, BuffKind.Paralysis, 6);
        await Act(HeroIntent.Throw(Give(StoneOfAggression).ItemId, marked.Cell));
        await Resume();
        await Act(HeroIntent.Wait());
        Assert.True(Floor.Mobs[marked.ActorId].Hp < 100);
        Assert.Equal(marked.Cell, Floor.Mobs[attacker.ActorId].TargetCell);
    }

    [Fact]
    public async Task P303_ClairvoyanceRevealsAcrossWallsWithinRangeOnly()
    {
        int cell = Hero.Cell + 1;
        Floor.SetTerrain(cell, TerrainType.Empty);
        int near = cell - Floor.Size.Width * 18, far = cell - Floor.Size.Width * 21;
        Floor.SetTerrain(cell - Floor.Size.Width, TerrainType.Wall);
        Floor.SetTerrain(near, TerrainType.SecretDoor);
        Floor.SetTerrain(far, TerrainType.SecretDoor);
        await Act(HeroIntent.Throw(Give(StoneOfClairvoyance).ItemId, cell));
        await Resume();
        Assert.Equal(TerrainType.Door, Floor.Terrain[near]);
        Assert.Equal(TerrainType.SecretDoor, Floor.Terrain[far]);
    }

    [Fact]
    public async Task P303_FlockRespectsWallsAndOccupantsAndExpiresAfterResume()
    {
        int cell = Hero.Cell + 1;
        Floor.SetTerrain(cell, TerrainType.Empty);
        Floor.SetTerrain(cell + 1, TerrainType.Wall);
        Floor.SetTerrain(cell - Floor.Size.Width, TerrainType.Chasm);
        await Act(HeroIntent.Throw(Give(StoneOfFlock).ItemId, cell));
        await Resume();
        var flock = Floor.Mobs.Values.Where(m => m.Kind == MobKind.Sheep).ToArray();
        Assert.NotEmpty(flock);
        Assert.All(flock, sheep =>
        {
            Assert.True(sheep.IsPassiveNpc);
            Assert.NotEqual(Hero.Cell, sheep.Cell);
            Assert.NotEqual(TerrainType.Chasm, Floor.Terrain[sheep.Cell]);
            Assert.NotEqual(TerrainType.Wall, Floor.Terrain[sheep.Cell]);
            Assert.InRange(Floor.Size.ChebyshevDistance(cell, sheep.Cell), 0, 2);
        });
        Assert.Equal(flock.Length, flock.Select(m => m.Cell).Distinct().Count());
        int start = Hero.Cell;
        var sheep = flock[0];
        sheep.Hp = 0;
        BuffRules.ApplyPoison(sheep.Buffs, 3);
        BuffRules.ApplyDurationBuff(sheep.Buffs, BuffKind.Paralysis, 3);
        Assert.True(sheep.IsAlive);
        Assert.Equal(BuffKind.SheepLife, Assert.Single(sheep.Buffs).Kind);
        await Act(HeroIntent.MoveTo(cell));
        Assert.Equal(2, Time);
        Assert.Equal(start, Hero.Cell);
        var path = new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId);
        var save = JsonNode.Parse(await File.ReadAllTextAsync(path))!;
        var dto = save["dungeon"]!["floors"]![0]!["mobs"]!.AsArray().First(m => (string?)m!["kindId"] == "sheep")!;
        dto["buffs"]!.AsArray().Clear();
        Assert.False(RunSaveCodec.DeserializeAndValidate(save.ToJsonString()).Success);
        for (int i = 0; i < 10; i++) await Act(HeroIntent.Wait());
        await Resume();
        Assert.DoesNotContain(Floor.Mobs.Values, m => m.Kind == MobKind.Sheep);
    }

    [Fact]
    public async Task P303_BlinkStopsBeforeMobAndChasmsKeepStones()
    {
        int start = Hero.Cell;
        var mob = Target();
        mob.Cell = start + 2;
        Floor.SetTerrain(mob.Cell, TerrainType.Empty);
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Roots, 4);
        await Act(HeroIntent.Throw(Give(StoneOfBlink).ItemId, mob.Cell));
        Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.Roots));
        Assert.Equal(start + 1, Hero.Cell);
        int pit = Hero.Cell + Floor.Size.Width;
        Floor.SetTerrain(pit, TerrainType.Chasm);
        await Act(HeroIntent.Throw(Give(StoneOfBlast).ItemId, pit));
        await Resume();
        Assert.Contains(Floor.FallingItems, item => item.DefinitionId == StoneOfBlast);
    }

    [Fact]
    public async Task P303_BlastBreaksPotionsButProtectsUniqueItemsAndEquipment()
    {
        int cell = Hero.Cell + 1;
        Floor.SetTerrain(cell, TerrainType.HighGrass);
        foreach (string id in new[] { PotionToxicGas, Ration, ScrollUpgrade, StoneOfEnchantment, WornShortsword })
            Floor.Items.Add(GroundItemState.FromItemInstance(ItemInstance.Create(Dungeon.AllocateItemId(Run), id, 1, 0, true, false), cell));
        await Act(HeroIntent.Throw(Give(StoneOfBlast).ItemId, cell));
        await Resume();
        Assert.Equal(TerrainType.Embers, Floor.Terrain[cell]);
        Assert.DoesNotContain(Floor.Items, i => i.Cell == cell && i.DefinitionId is Ration or PotionToxicGas);
        foreach (string id in new[] { ScrollUpgrade, StoneOfEnchantment, WornShortsword })
            Assert.Contains(Floor.Items, i => i.Cell == cell && i.DefinitionId == id);
        Assert.NotEmpty(Floor.ToxicGas);
    }

    [Fact]
    public async Task P303_ShockTargetsOnlyReachableActorsAndChargesEveryWand()
    {
        var mob = Target();
        var wand = Give(WandFrost);
        var other = Give(WandMagicMissile);
        wand.CurCharges = other.CurCharges = 0;
        var far = Floor.Mobs.Values.First(m => m != mob);
        far.Cell = mob.Cell + 3;
        Floor.SetTerrain(far.Cell, TerrainType.Empty);
        BuffRules.ResetTimeBubble(Hero.Buffs);
        await Act(HeroIntent.Throw(Give(StoneOfShock).ItemId, mob.Cell));
        Assert.Equal(0, Time);
        await Resume();
        Assert.Equal(1, BuffRules.GetBuff(Hero.Buffs, BuffKind.Paralysis)!.Remaining);
        Assert.Equal(1, BuffRules.GetBuff(Floor.Mobs[mob.ActorId].Buffs, BuffKind.Paralysis)!.Remaining);
        Assert.False(BuffRules.HasBuff(Floor.Mobs[far.ActorId].Buffs, BuffKind.Paralysis));
        Assert.Equal(Math.Min(wand.MaxCharges, 3), Bag.FindInBackpack(wand.ItemId)!.CurCharges);
        Assert.Equal(3, Bag.FindInBackpack(other.ItemId)!.CurCharges);
    }

    [Theory]
    [InlineData(StoneOfClairvoyance)]
    [InlineData(StoneOfFlock)]
    public async Task P303_EmptyCellOrSheepTriggersTrap(string id)
    {
        int cell = Hero.Cell + 1;
        Floor.SetTerrain(cell, TerrainType.SecretTrap);
        Floor.Traps[cell] = new TrapRuntimeState { Cell = cell, Kind = TrapKind.Alarm, Active = true, Visible = false };
        await Act(HeroIntent.Throw(Give(id).ItemId, cell));
        await Resume();
        Assert.False(Floor.Traps[cell].Active);
        Assert.Equal(TerrainType.InactiveTrap, Floor.Terrain[cell]);
    }

    [Fact]
    public async Task P303_TransmutationChangesOneStoneUsingDefaultPool()
    {
        var stack = Give(StoneOfBlink, 2);
        await Act(HeroIntent.UseItem(Give(ScrollTransmutation).ItemId, stack.ItemId));
        await Resume();
        Assert.Equal(1, Bag.CountByDefinition(StoneOfBlink));
        Assert.Contains(Bag.EnumerateAllOwned(), i => i.Definition.Category == ItemCategory.Runestone
            && i.DefinitionId is not (StoneOfBlink or StoneOfEnchantment or StoneOfAugmentation));
    }
}
