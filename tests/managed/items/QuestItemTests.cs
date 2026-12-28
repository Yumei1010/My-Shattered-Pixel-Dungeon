using System.Text.Json.Nodes;
using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.simulation;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.world;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed partial class QuestItemTests : EquipmentCommandFixture
{
#if DEBUG
    [Fact]
    public void P308_OwnershipAndVariants()
    {
        var rows = EquipmentCatalogTests.Entries("playable_entries", package: "P3-08");
        Assert.Equal(34, rows.Length);
        var known = ItemCatalog.All.Where(i => i.Category is ItemCategory.Quest or ItemCategory.Remains or ItemCategory.Document
            or ItemCategory.Key or ItemCategory.Crown || i.Id is Pickaxe or Gold).Select(i => i.Id).Append("lost_backpack");
        Assert.Equal(rows.Select(r => r.GetProperty("id").GetString()).Order(), known.Order());
        foreach (var row in rows.Where(r => r.GetProperty("id").GetString() != "lost_backpack"))
        {
            var def = ItemCatalog.Get(row.GetProperty("id").GetString()!);
            Assert.Equal(row.GetProperty("lifecycle").GetProperty("stackable").GetBoolean(), def.Stackable);
        }
        var linked = EquipmentCatalogTests.Entries("playable_entries", true, "P3-08");
        Assert.Equal(17, linked.Length);
        foreach (var row in linked)
            Assert.True(ItemCatalog.TryGet(row.GetProperty("base_entry_id").GetString()!, out _));
    }
#endif

    [Theory]
    [InlineData("warrior", BrokenSeal)]
    [InlineData("mage", MagesStaff)]
    [InlineData("huntress", SpiritBow)]
    [InlineData("cleric", HolyTome)]
    [InlineData("duelist", MirrorSword)]
    [InlineData("rogue", CloakOfShadows)]
    public async Task P308_Mirror(string holder, string gift)
    {
        await StartHero(holder);
        Enter(17);
        Enter(17, 1);
        Floor.AssignSite(vault: new(113, false, .1f, null, 112, 111));
        var pack = new HeroBelongingsState();
        int id = Dungeon.AllocateItemId(Run);
        Assert.True(pack.TryCollect(ItemInstance.Create(id, EscapeCrystal, 1, 0, true, false)));
        Assert.True(Hero.StoreForVault(Floor, pack));
        var claim = new HeroIntent(HeroIntentKind.ClaimMirror, ItemId: id, TargetCell: 111);
        await Act(claim);
        await Resume();
        Assert.True(Hero.Quests.MirrorUsed);
        await Act(claim);
        Assert.Equal(1, Time);
        Assert.Equal(1, Bag.CountByDefinition(gift));
        Ground(DwarfToken);
        await Act(HeroIntent.Wait());
        Assert.Equal(0, Bag.CountByDefinition(DwarfToken));
    }

    [Theory]
    [InlineData(Embers)]
    [InlineData(SeedRotberry)]
    public async Task P308_Wandmaker(string requested)
    {
        Enter(9);
        Floor.AssignSite(new(113, requested, WandFrost, WandFireblast, requested == Embers ? 96 : null));
        var item = Give(requested);
        var exchange = new HeroIntent(HeroIntentKind.GiveWandmaker, TargetCell: 113, ItemId: item.ItemId);
        await Act(exchange with { SlotIndex = 2 });
        await Act(exchange with { TargetCell = 110 });
        Assert.Equal(1, Bag.CountByDefinition(requested));
        await Act(exchange);
        await Resume();
        Assert.Equal(0, Bag.CountByDefinition(requested));
        Assert.Equal(1, Bag.CountByDefinition(WandFrost));
    }

    [Fact]
    public void P308_ForbiddenAreasAndVaultThresholds()
    {
        Assert.Throws<ArgumentException>(() => Floor.AssignSite(new(113, CorpseDust, WandFrost, WandFireblast)));
        Assert.Throws<ArgumentException>(() => Floor.AssignSite(smith: new(113, false)));
        Assert.Throws<ArgumentException>(() => Floor.AssignSite(vault: new(113, false, .1f, null, 112)));
        Assert.False(VaultSite.CanKeep(200, Give(Ration)));
        Assert.True(VaultSite.CanKeep(250, Bag.FindFirstInBackpackByDefinition(Ration)!));
        var wand = Give(WandFrost);
        Assert.False(VaultSite.CanKeep(450, wand));
        Assert.True(VaultSite.CanKeep(500, wand));
        wand.Level = 2;
        Assert.False(VaultSite.CanKeep(1950, wand));
        Assert.True(VaultSite.CanKeep(2000, wand));
        Assert.False(VaultSite.CanKeep(4000, Give(ImpStatue)));
        Assert.Equal(53, JournalPages.Unlocked((1UL << 53) - 1).Distinct().Count());
    }

    private void Enter(int depth, int branch = 0)
    {
        var size = new GridSize(15, 15);
        var id = FloorId.Create(depth, branch);
        var area = new FloorRuntimeState
        {
            FloorId = id, Depth = depth, Size = size, FloorSeed = 1, TileVariance = new byte[size.Length],
            Terrain = Enumerable.Range(0, size.Length).Select(c => size.IsInteriorCell(c) ? TerrainType.Empty : TerrainType.Wall).ToArray(),
            EntranceCell = 16, ExitCell = 208, Visibility = new(size)
        };
        area.SetTerrain(16, TerrainType.Entrance);
        area.SetTerrain(208, TerrainType.Exit);
        Dungeon.StoreFloor(Run, area);
        Dungeon.SetCurrentFloor(Run, id);
        Hero.Cell = 112;
        var run = _arch.Context.GetModel<RunModel>()!;
        run.BeginFloorTransition(Run, id);
        run.CompleteFloorTransition(Run, id);
        var actors = _arch.Context.GetModel<ActorModel>()!;
        actors.ClearForFloor(Run);
        actors.RegisterActor(Run, Hero.ActorId, Time, 0, ActorPriorities.Hero, Dungeon.AllocateRegistrationOrder(Run));
    }

    [Fact]
    public async Task EyeNarrowsVisionWithoutMovingDustSpawnsCloser()
    {
        Enter(7);
        Give(EyeOfNewt).Level = 3;
        Floor.AssignSite(new(113, CorpseDust, WandFrost, WandFireblast));
        Ground(CorpseDust);
        // 基础视距 8，允许召唤的最近格距为 4。把可见空格限制在 3 以内。
        for (int c = 0; c < Floor.Size.Length; c++)
            if (Floor.Size.ChebyshevDistance(Hero.Cell, c) >= 4) Floor.SetTerrain(c, TerrainType.Wall);
        await Act(HeroIntent.Wait());
        Assert.True(Floor.Visibility.IsVisible(Hero.Cell + 3));
        Assert.Equal(1, Hero.Quests.DustPower);
        Assert.Empty(Floor.Mobs);
    }

    [Fact]
    public async Task P308_DustAndDelivery()
    {
        Enter(7);
        Floor.AssignSite(new(113, CorpseDust, WandFrost, WandFireblast));
        int id = Ground(CorpseDust);
        await Act(HeroIntent.Wait());
        Assert.True(Bag.FindInBackpack(id)!.CursedKnown);
        var ghost = Assert.Single(Floor.Mobs.Values);
        Assert.Equal(0, ghost.DustAttacks);
        Assert.True(Floor.Size.ChebyshevDistance(112, ghost.Cell) >= 4);
        await Act(HeroIntent.Drop(id));
        await Act(HeroIntent.Throw(id, 113));
        Assert.Equal(1, Time);
        await Act(HeroIntent.Wait());
        await Resume();
        Assert.Equal(1, Hero.Quests.DustPower);
        Assert.Equal(0, Assert.Single(Floor.Mobs.Values).DustAttacks);
        await Act(new(HeroIntentKind.GiveWandmaker, TargetCell: 113, ItemId: id, SlotIndex: 1));
        Assert.Empty(Floor.Mobs);
        Assert.Equal(0, Bag.CountByDefinition(CorpseDust));
        Assert.Equal(1, Bag.FindFirstInBackpackByDefinition(WandFireblast)!.Level);
        await Resume();
        Assert.True(Hero.Quests.WandDelivered);
        await Act(new(HeroIntentKind.GiveWandmaker, TargetCell: 113, ItemId: Give(CorpseDust).ItemId));
        Assert.Equal(0, Bag.CountByDefinition(WandFrost));
    }

    [Fact]
    public async Task P308_Ritual()
    {
        Enter(8);
        Floor.AssignSite(new(113, Embers, WandFrost, WandFireblast, 112));
        var item = Give(CeremonialCandle, 4);
        foreach (var n in new[] { 97, 113, 127 }) await Act(HeroIntent.Throw(item.ItemId, n));
        Assert.Equal(3, Floor.Items.Count(i => i.Aflame));
        Assert.Empty(Floor.Mobs);
        await Resume();
        Assert.Equal(3, Floor.Items.Count(i => i.Aflame));
        await Act(HeroIntent.Throw(item.ItemId, 111));
        Assert.Empty(Floor.Items);
        var mob = Assert.Single(Floor.Mobs.Values);
        Assert.Equal(MobKind.NewbornFireElemental, mob.Kind);
        Assert.NotEqual(Hero.Cell, mob.Cell);
        await Resume();
        mob = Assert.Single(Floor.Mobs.Values);
        mob.Hp = 1;
        mob.DrMax = mob.DefenseSkill = 0;
        await Act(HeroIntent.Step(mob.Cell % 15 - 7, mob.Cell / 15 - 7));
        Assert.Contains(Floor.Items, i => i.DefinitionId == Embers);
    }

    [Fact]
    public async Task P308_MineAndSmith()
    {
        var id = Give(Pickaxe).ItemId;
        var mine = new HeroIntent(HeroIntentKind.Mine, ItemId: id, TargetCell: 113);
        await Act(mine);
        Assert.Equal(0, Time);
        Enter(12, 1);
        await Act(HeroIntent.Drop(id));
        await Act(HeroIntent.Throw(id, 113));
        Assert.Equal(0, Time);
        Floor.SetTerrain(113, TerrainType.WallDeco);
        await Act(mine);
        Assert.Equal(TerrainType.EmptyDeco, Floor.Terrain[113]);
        Assert.Equal(1, Bag.CountByDefinition(DarkGold));
        await Act(mine);
        Assert.Equal(1, Time);
        Give(DarkGold, 45);
        Enter(12);
        Floor.AssignSite(smith: new(113, true));
        await Act(new(HeroIntentKind.GiveSmith, TargetCell: 113, ItemId: id));
        await Resume();
        Assert.Equal(3000, Hero.Quests.SmithFavor);
        Assert.Equal(id, Floor.SmithPickaxe!.ItemId);
        Assert.Equal(0, Bag.CountByDefinition(DarkGold));
    }

    [Theory]
    [InlineData(true, 4000)]
    [InlineData(false, 2100)]
    public async Task P308_Vault(bool statue, int expected)
    {
        Enter(17);
        Hero.Gold = 99;
        Hero.AlchemyEnergy = 6;
        int weapon = Hero.EquippedWeapon!.ItemId;
        var slots = Bag.QuickSlots.Slots.ToArray();
        var pack = new HeroBelongingsState();
        int crystal = Dungeon.AllocateItemId(Run);
        Assert.True(pack.TryCollect(ItemInstance.Create(crystal, EscapeCrystal, 1, 0, true, false)));
        Enter(17, 1);
        Floor.AssignSite(vault: new(113, false, .5f, .5f, 112));
        var duplicate = new HeroBelongingsState();
        Assert.True(duplicate.TryCollect(ItemInstance.Create(weapon, EscapeCrystal, 1, 0, true, false)));
        Assert.False(Hero.StoreForVault(Floor, duplicate));
        Assert.Null(Hero.Deposit);
        Assert.True(Hero.StoreForVault(Floor, pack));
        await Act(HeroIntent.Drop(crystal));
        await Act(HeroIntent.Throw(crystal, 111));
        Assert.Equal(0, Time);
        var tokens = Give(DwarfToken, 9);
        var open = new HeroIntent(HeroIntentKind.OpenTokenDoor, TargetCell: 113, ItemId: tokens.ItemId);
        await Act(open);
        Assert.False(Floor.Vault!.Open);
        Give(DwarfToken);
        await Act(open);
        Assert.True(Floor.Vault!.Open);
        Assert.Equal(0, Bag.CountByDefinition(DwarfToken));
        if (statue) Give(ImpStatue);
        var food = Give(Ration, 5);
        await Resume();
        var escape = new HeroIntent(HeroIntentKind.EscapeVault, ItemId: crystal, TargetItemId: crystal);
        await Act(escape);
        Assert.Equal(1, Dungeon.CurrentBranch);
        await Act(escape with { TargetItemId = food.ItemId });
        Assert.Equal(0, Dungeon.CurrentBranch);
        Assert.Equal(expected, Hero.Quests.VaultScore);
        Assert.Equal(99, Hero.Gold);
        Assert.Equal(6, Hero.AlchemyEnergy);
        Assert.Equal(weapon, Hero.EquippedWeapon!.ItemId);
        Assert.Equal(slots, Bag.QuickSlots.Slots);
        Assert.Equal(2, Bag.CountByDefinition(Ration));
        Assert.Null(Hero.Deposit);
        await Resume();
        Assert.Equal(expected, Hero.Quests.VaultScore);
    }

    [Fact]
    public async Task P308_BeaconAndWrongArea()
    {
        var beacon = Give(VaultBeacon, 2);
        var crystal = Give(EscapeCrystal);
        await Act(new(HeroIntentKind.EscapeVault, ItemId: crystal.ItemId));
        await Act(HeroIntent.UseItem(beacon.ItemId, crystal.ItemId));
        Assert.Equal(0, Time);
        Enter(17, 1);
        await Act(HeroIntent.UseItem(beacon.ItemId));
        Assert.Equal(Floor.EntranceCell, Hero.Cell);
        Assert.Equal(1, Time);
        Assert.Equal(1, Bag.CountByDefinition(VaultBeacon));
    }

    [Fact]
    public async Task P308_PickaxeStrike()
    {
        await StartHero("duelist");
        var pick = Give(Pickaxe);
        await Act(HeroIntent.Equip(pick.ItemId));
        var target = Target();
        await Act(HeroIntent.Wait());
        var strike = new HeroIntent(HeroIntentKind.PickaxeStrike, ItemId: pick.ItemId, TargetCell: target.Cell, TargetActor: target.ActorId);
        Hero.Strength = 13;
        float before = Time;
        // 与原版一样保留武技入口，选中后提示力量不足，不能从菜单有无推断隐藏等级。
        Assert.Contains(Dungeon.BuildViewSnapshot().QuestOptions, o => o.Intent == strike);
        await Act(strike);
        Assert.Equal(before, Time);
        Assert.Equal(100, target.Hp);
        Assert.Equal(2, Hero.Quests.WeaponCharge);

        Hero.Strength = 14;
        await Act(strike with { TargetCell = Hero.Cell });
        Assert.Equal(2, Hero.Quests.WeaponCharge);
        Assert.Contains(Dungeon.BuildViewSnapshot().QuestOptions, o => o.Intent == strike);
        await Act(strike);
        Assert.True(target.Hp < 100);
        Assert.Contains(target.Buffs, b => b.Kind == MyShatteredPixelDungeon.scripts.simulation.buffs.BuffKind.Vulnerable);
        await Resume();
        Assert.InRange(Hero.Quests.WeaponCharge, 1, 1.1f);
        await Act(strike);
        Assert.True(Hero.Quests.WeaponCharge < 1);
        float time = Time;
        await Act(strike);
        Assert.Equal(time, Time);
    }

    [Fact]
    public async Task P308_Ascent()
    {
        Enter(24);
        Enter(25);
        Hero.Cell = Floor.EntranceCell;
        int id = Ground(Amulet);
        await Act(HeroIntent.Wait());
        await Act(new(HeroIntentKind.KeepAmulet, ItemId: id));
        await Act(new(HeroIntentKind.BeginAscent, ItemId: id));
        await Resume();
        Assert.Equal(AmuletStage.Ascending, Hero.Quests.Amulet);
        await Act(HeroIntent.Ascend());
        Assert.Equal(24, Dungeon.CurrentDepth);
        await Act(HeroIntent.Drop(id));
        await Act(HeroIntent.Throw(id, 17));
        await Act(new(HeroIntentKind.EndWithAmulet, ItemId: id));
        Assert.False(Dungeon.IsGameOver);
        Assert.Equal(1, Bag.CountByDefinition(Amulet));
        Assert.Equal(0, Time);
    }

    [Theory]
    [InlineData(Amulet)]
    [InlineData(EscapeCrystal)]
    public async Task P308_ResurrectionKeepsQuestOwnership(string id)
    {
        int item;
        if (id == Amulet)
        {
            Enter(24);
            Enter(25);
            Hero.Cell = Floor.EntranceCell;
            item = Ground(id);
            await Act(HeroIntent.Wait());
            await Act(new(HeroIntentKind.KeepAmulet, ItemId: item));
            await Act(new(HeroIntentKind.BeginAscent, ItemId: item));
            Assert.Equal(AmuletStage.Ascending, Hero.Quests.Amulet);
        }
        else
        {
            Enter(17);
            Enter(17, 1);
            Floor.AssignSite(vault: new(113, false, .5f, null, 112));
            var temporary = new HeroBelongingsState();
            item = Dungeon.AllocateItemId(Run);
            Assert.True(temporary.TryCollect(ItemInstance.Create(item, id, 1, 0, true, false)));
            Assert.True(Hero.StoreForVault(Floor, temporary));
        }

        int death = Hero.Cell;
        Give(Ankh);
        Hero.PendingResurrection = true;
        Hero.Hp = 1;
        await Act(HeroIntent.Resurrect());
        Assert.Contains(Floor.Heaps[death].Items, i => i.ItemId == item);
        Assert.Equal(0, Bag.CountByDefinition(id));
        await Resume();
        Hero.Cell = death + 1;
        await Act(HeroIntent.Step(-1, 0));
        Assert.Equal(item, Bag.FindFirstInBackpackByDefinition(id)!.ItemId);
        await Resume();
        if (id == EscapeCrystal)
        {
            await Act(new(HeroIntentKind.EscapeVault, ItemId: item));
            Assert.Null(Hero.Deposit);
        }
        else
        {
            Assert.Equal(AmuletStage.Ascending, Hero.Quests.Amulet);
            Hero.Cell = Floor.EntranceCell;
            await Act(HeroIntent.Ascend());
            Assert.Equal(24, Dungeon.CurrentDepth);
        }
    }

    [Fact]
    public async Task P308_Malformed()
    {
        Ground(GuidePage);
        await Resume();
        var path = new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId);
        foreach (var field in new[] { "subclass", "page", "amulet", "dustPower", "vaultScore", "mirrorUsed" })
        {
            var root = JsonNode.Parse(File.ReadAllText(path))!;
            var dungeon = root["dungeon"]!;
            var quests = dungeon["hero"]!["quests"]!;
            if (field == "subclass") quests[field] = "warlock";
            else if (field == "mirrorUsed") quests[field] = true;
            else if (field == "page") dungeon["floors"]![0]!["items"]!.AsArray().Last()![field] = 80;
            else quests[field] = field == "amulet" ? 1 : 49;
            Assert.False(RunSaveCodec.DeserializeAndValidate(root.ToJsonString()).Success);
        }
    }

    private int Ground(string id, int count = 1, int page = 0)
    {
        var item = ItemInstance.Create(Dungeon.AllocateItemId(Run), id, count, 0, true, false);
        Floor.Items.Add(GroundItemState.FromItemInstance(item, Hero.Cell, page));
        return item.ItemId;
    }

    [Theory]
    [InlineData(SealShard)]
    [InlineData(BrokenStaff)]
    [InlineData(CloakScrap)]
    [InlineData(BowFragment)]
    [InlineData(BrokenHilt)]
    [InlineData(TornPage)]
    public async Task P308_Remains(string id)
    {
        await StartHero("rogue");
        Hero.Hp = 40;
        var cloak = Bag.Artifact(CloakOfShadows)!;
        cloak.CurCharges = 0;
        var wand = Give(WandFrost);
        wand.CurCharges = 0;
        Assert.Equal((50, 0), QuestItemRules.MaterialValue(id, 1)!.Value);
        var item = Give(id);
        if (id == BowFragment)
        {
            // 九宫格全部铺空地，避开入口和出口，保留可往返的楼梯。
            Hero.Cell = Enumerable.Range(0, Floor.Size.Length).First(c =>
            {
                var p = Floor.Size.CellToPoint(c);
                return Floor.Size.ChebyshevDistance(c, Floor.EntranceCell) == 2 &&
                    Floor.Size.ChebyshevDistance(c, Floor.ExitCell) > 1 &&
                    Floor.Size.IsInterior(p.X - 1, p.Y - 1) && Floor.Size.IsInterior(p.X + 1, p.Y + 1) &&
                    !Floor.Mobs.Values.Any(m => m.Cell == c);
            });
            foreach (int c in Enumerable.Range(0, Floor.Size.Length).Where(c => Floor.Size.ChebyshevDistance(c, Hero.Cell) <= 1))
                Floor.SetTerrain(c, TerrainType.Empty);
        }
        await Act(HeroIntent.UseItem(item.ItemId, wand.ItemId));
        Assert.Equal(0, Time);
        Assert.Equal(1, Bag.CountByDefinition(id));
        await Act(HeroIntent.UseItem(item.ItemId));
        Assert.Equal(1, Time);
        Assert.Equal(0, Bag.CountByDefinition(id));
        if (id == SealShard) Assert.InRange(Hero.Warrior.Barrier, 19, 20);
        if (id == TornPage) Assert.Equal(50, Hero.Hp);
        if (id == CloakScrap) Assert.Equal(1, cloak.CurCharges);
        if (id == BrokenStaff) Assert.Equal(1, wand.CurCharges);
        if (id == BowFragment) Assert.Equal(5, Enumerable.Range(0, Floor.Size.Length)
            .Count(c => Floor.Size.ChebyshevDistance(c, Hero.Cell) <= 1 && Floor.Terrain[c] == TerrainType.HighGrass));
        await Resume();
        await Act(HeroIntent.UseItem(item.ItemId));
        Assert.Equal(1, Time);
        if (id == BrokenHilt)
        {
            Assert.Equal(2, Hero.Warrior.EmpowerHits);
            Assert.Equal(7, WarriorRules.Attack(Hero, 5));
            await Resume();
            Assert.Equal(8, WarriorRules.Attack(Hero, 6));
            Assert.Equal(6, WarriorRules.Attack(Hero, 6));
        }
    }

    [Fact]
    public async Task P308_DocumentsAndMoneyBypassFullBag()
    {
        while (Bag.CanCollect(ItemInstance.Create(99999, Dagger, 1, 0, true, false))) Give(Dagger);
        Ground(Gold, 37);
        foreach (var def in ItemCatalog.All.Where(d => d.Category == ItemCategory.Document))
            for (int p = 0; JournalPages.Valid(def.Id, p); p++) Ground(def.Id, page: p);
        await Resume();
        await Act(HeroIntent.Wait());
        Assert.Equal(37, Hero.Gold);
        Assert.Equal((1UL << 53) - 1, Hero.Quests.Pages);
        Ground(Guidebook);
        await Act(HeroIntent.Wait());
        await Resume();
        Assert.Equal(Hero.Quests, Dungeon.BuildViewSnapshot().Hero.Quests);
        Assert.Equal((1UL << 53) - 1, Hero.Quests.Pages);
        Assert.DoesNotContain(Bag.Backpack, i => i.Definition.Category == ItemCategory.Document);
    }

    [Theory]
    [InlineData(IronKey, KeyKind.Iron)]
    [InlineData(GoldenKey, KeyKind.Golden)]
    [InlineData(CrystalKey, KeyKind.Crystal)]
    [InlineData(WornKey, KeyKind.Worn)]
    public async Task P308_DepthKeys(string id, KeyKind kind)
    {
        Ground(id, 2);
        await Act(HeroIntent.Wait());
        await Resume();
        Assert.Equal(2, Hero.KeyRing.GetCount(1, kind));
        Assert.False(Hero.KeyRing.TryConsumeKey(2, kind));
        Assert.True(Hero.KeyRing.TryConsumeKey(1, kind));
        Assert.Equal(1, Hero.KeyRing.GetCount(1, kind));
    }

    [Fact]
    public async Task RandomMaskValidatesBeforeConsuming()
    {
        await StartHero("warrior");
        var mask = Give(TengusMask);
        var random = HeroIntent.WearMaskRandomly(mask.ItemId);
        await Act(new HeroIntent(HeroIntentKind.WearMask, ItemId: mask.ItemId));
        await Act(random with { Subclass = "warlock" });
        Assert.Equal(0, Time);
        Assert.Null(Hero.Quests.Subclass);
        await Act(random);
        Assert.Equal(1, Time);
        Assert.Contains(Hero.Quests.Subclass, new[] { "berserker", "gladiator" });
        Assert.Equal(0, Bag.CountByDefinition(TengusMask));
    }

    public static IEnumerable<object[]> Choices => QuestProgress.Choices.Select(c => new object[] { c.Holder, c.Id });

    [Theory, MemberData(nameof(Choices))]
    public async Task P308_Mask(string holder, string subclass)
    {
        await StartHero(holder);
        var mask = Give(TengusMask);
        await Act(HeroIntent.WearMask(mask.ItemId, holder == "warrior" ? "warlock" : "gladiator"));
        Assert.Equal(0, Time);
        Assert.Null(Hero.Quests.Subclass);
        await Act(HeroIntent.WearMask(mask.ItemId, subclass));
        await Resume();
        Assert.Equal(subclass, Hero.Quests.Subclass);
        Assert.Equal(0, Bag.CountByDefinition(TengusMask));
        await Act(HeroIntent.WearMask(Give(TengusMask).ItemId, subclass));
        Assert.Equal(1, Time);
        Assert.Equal(1, Bag.CountByDefinition(TengusMask));
    }

    [Fact]
    public async Task P308_AmuletChoice()
    {
        int id = Ground(Amulet);
        await Act(HeroIntent.Wait());
        Assert.Equal(0, Time);
        Assert.Equal(AmuletStage.Choosing, Hero.Quests.Amulet);
        await Resume();
        await Act(HeroIntent.Drop(id));
        Assert.Equal(1, Bag.CountByDefinition(Amulet));
        await Act(new(HeroIntentKind.KeepAmulet, ItemId: id));
        await Act(new(HeroIntentKind.BeginAscent, ItemId: id));
        Assert.Equal(AmuletStage.Staying, Hero.Quests.Amulet);
        await Act(new(HeroIntentKind.EndWithAmulet, ItemId: id));
        Assert.True(Dungeon.IsGameOver);
        Assert.Equal(AmuletStage.Won, Hero.Quests.Amulet);
    }

    [Theory]
    [InlineData(GooBlob)]
    [InlineData(MetalShard)]
    [InlineData(DarkGold)]
    [InlineData(DwarfToken)]
    [InlineData(ImpStatue)]
    [InlineData(Embers)]
    [InlineData(CeremonialCandle)]
    public async Task P308_CarryOnly(string id)
    {
        int n = ItemCatalog.Get(id).Stackable ? 3 : 1;
        if (id is GooBlob or MetalShard)
            Assert.Equal((id == GooBlob ? 90 : 150, 9), QuestItemRules.MaterialValue(id, n)!.Value);
        var item = Give(id, n);
        await Act(HeroIntent.UseItem(item.ItemId));
        Assert.Equal(0, Time);
        await Act(HeroIntent.Drop(item.ItemId));
        await Resume();
        Assert.Equal(n-1, Bag.CountByDefinition(id));
        await Act(HeroIntent.Wait());
        Assert.Equal(n, Bag.CountByDefinition(id));
    }
}
