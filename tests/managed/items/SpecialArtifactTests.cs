using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.events;
using MyShatteredPixelDungeon.scripts.cqrs.run.events;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.random;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class SpecialArtifactTests : EquipmentCommandFixture
{
    private void PrepareRoom()
    {
        var size = Floor.Size;
        Hero.Cell = size.PointToCell(size.Width / 2, size.Height / 2);
        for (int y = -3; y <= 3; y++)
        for (int x = -4; x <= 4; x++)
        {
            int c = Hero.Cell + y * size.Width + x;
            Floor.SetTerrain(c, TerrainType.Empty);
            Floor.Plants.Remove(c);
            Floor.Visibility.MarkMapped(c);
        }
        int outside = size.PointToCell(1, 1);
        foreach (var mob in Floor.Mobs.Values)
        {
            Floor.SetTerrain(outside, TerrainType.Empty);
            mob.Cell = outside++;
            BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Paralysis, 30);
        }
    }

    private async Task<ItemInstance> Equip(string id, int level = 0, bool cursed = false)
    {
        var item = ItemInstance.Create(Dungeon.AllocateItemId(Run), id, 1, level, true, cursed);
        Assert.True(Bag.TryCollect(item));
        await Act(HeroIntent.Equip(item.ItemId));
        return Assert.IsType<ItemInstance>(Bag.Artifact(id));
    }

    [Fact]
    public async Task TomeQuickSpellIsOwnedValidatedAndFreeAcrossResume()
    {
        await StartHero("cleric");
        var tome = Assert.IsType<ItemInstance>(Bag.Artifact(HolyTome));
        var time = Time;
        HeroIntent Bind(ArtifactAction spell) => HeroIntent.Artifact(tome.ItemId, ArtifactAction.BindQuickSpell, option: (int)spell);
        await Act(Bind(ArtifactAction.HolyWard));
        Assert.Equal(ArtifactAction.HolyWard, tome.Artifact!.QuickSpell);
        await Act(Bind(ArtifactAction.Steal));
        Assert.Equal(ArtifactAction.HolyWard, tome.Artifact!.QuickSpell);
        Assert.Equal(3, tome.CurCharges);
        Assert.Equal(time, Time);
        await Resume();
        tome = Bag.Artifact(HolyTome)!;
        Assert.Equal(ArtifactAction.HolyWard, tome.Artifact!.QuickSpell);
        await Act(Bind(ArtifactAction.HolyWard));
        Assert.Equal(ArtifactAction.None, tome.Artifact!.QuickSpell);
        Assert.Equal(time, Time);
    }

    [Fact]
    public async Task TomeSpendsOnlySuccessfulCastsAndCarriesExperienceAcrossResume()
    {
        await StartHero("cleric");
        PrepareRoom();
        var tome = Assert.IsType<ItemInstance>(Bag.Artifact(HolyTome));
        Assert.Equal((3, 3, 0), (tome.CurCharges, tome.MaxCharges, tome.Artifact!.Exp));
        var enemy = Target();
        await Act(HeroIntent.Artifact(tome.ItemId, ArtifactAction.GuidingLight, cell: Hero.Cell));
        Assert.Equal(3, tome.CurCharges);
        await Act(HeroIntent.Artifact(tome.ItemId, ArtifactAction.HolyWeapon));
        Assert.Equal(0, Time);
        Assert.Equal(50, BuffRules.GetBuff(Hero.Buffs, BuffKind.HolyWeapon)!.Remaining);
        await Act(HeroIntent.Artifact(tome.ItemId, ArtifactAction.HolyWeapon));
        Assert.Equal(1, tome.CurCharges);
        await Act(HeroIntent.Artifact(tome.ItemId, ArtifactAction.GuidingLight, cell: Hero.Cell + 3));
        Assert.InRange(enemy.Hp, 92, 98);
        Assert.True(BuffRules.HasBuff(enemy.Buffs, BuffKind.Illuminated));
        Assert.Equal(1, Time);
        await Resume();
        tome = Bag.Artifact(HolyTome)!;
        Assert.Equal((0, 30), (tome.CurCharges, tome.Artifact!.Exp));
        Assert.True(BuffRules.HasBuff(Floor.Mobs[enemy.ActorId].Buffs, BuffKind.Illuminated));
        await Act(HeroIntent.Artifact(tome.ItemId, ArtifactAction.HolyWard));
        Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.HolyWard));
        tome.CurCharges = 2;
        await Act(HeroIntent.Artifact(tome.ItemId, ArtifactAction.HolyWard));
        await Act(HeroIntent.Artifact(tome.ItemId, ArtifactAction.HolyWard));
        Assert.Equal((1, 0, 4), (tome.Level, tome.Artifact.Exp, tome.MaxCharges));
        Assert.Equal(100, BuffRules.GetBuff(Hero.Buffs, BuffKind.HolyWard)!.Remaining);
        await Resume();
        Assert.Equal(100, BuffRules.GetBuff(Hero.Buffs, BuffKind.HolyWard)!.Remaining);
    }

    [Fact]
    public async Task KeyCanRelockForTwoAndReopenForFreeAndOnlyLevelsAboveThreshold()
    {
        PrepareRoom();
        var key = await Equip(SkeletonKey);
        int cell = Hero.Cell + 1;
        var action = HeroIntent.Artifact(key.ItemId, ArtifactAction.Insert, cell: cell);
        Floor.SetTerrain(cell, TerrainType.LockedExit);
        float time = Time;
        await Act(action);
        Assert.Equal(time, Time);
        Floor.SetTerrain(cell, TerrainType.Door);
        await Act(action);
        Assert.Equal(TerrainType.HeroLockedDoor, Floor.Terrain[cell]);
        Assert.Equal((1, 2), (key.CurCharges, key.Artifact!.Exp));
        await Act(action);
        Assert.Equal(TerrainType.Door, Floor.Terrain[cell]);
        await Act(action);
        Assert.Equal((time + 2, 1), (Time, key.CurCharges));
        key.CurCharges = 2;
        await Act(action);
        Assert.Equal((0, 4), (key.Level, key.Artifact.Exp));
        await Resume();
        key = Bag.Artifact(SkeletonKey)!;
        await Act(action);
        Floor.SetTerrain(cell, TerrainType.LockedDoor);
        key.CurCharges = 1;
        Hero.KeyRing.AddKey(Floor.Depth, KeyKind.Iron, 20);
        Hero.KeyRing.AddKey(Floor.Depth + 1, KeyKind.Iron);
        await Act(action);
        Assert.Equal(TerrainType.Door, Floor.Terrain[cell]);
        Assert.Equal((1, 3), (key.Level, key.Artifact!.Exp));
        Assert.True(Floor.KeysReplaced);
        Assert.Equal(Floor.Terrain.Count(t => t == TerrainType.LockedDoor), Hero.KeyRing.GetCount(Floor.Depth, KeyKind.Iron));
        Assert.Equal(1, Hero.KeyRing.GetCount(Floor.Depth + 1, KeyKind.Iron));
    }

    [Theory]
    [InlineData(GroundHeapKind.LockedChest, 2, 4)]
    [InlineData(GroundHeapKind.CrystalChest, 5, 7)]
    public async Task KeyOpensChestAfterCheckingCost(GroundHeapKind kind, int cost, int xp)
    {
        PrepareRoom();
        var key = await Equip(SkeletonKey, 4);
        int cell = Hero.Cell + 1;
        var reward = ItemInstance.Create(Dungeon.AllocateItemId(Run), Ration, 1, 0, true, false);
        Floor.Heaps[cell] = new() { Cell = cell, Kind = kind, Items = { reward } };
        var action = HeroIntent.Artifact(key.ItemId, ArtifactAction.Insert, cell: cell);
        key.CurCharges = cost - 1;
        await Act(action);
        Assert.True(Floor.Heaps.ContainsKey(cell));
        Assert.Equal(0, key.Artifact!.Exp);
        key.CurCharges = cost;
        await Act(action);
        Assert.False(Floor.Heaps.ContainsKey(cell));
        Assert.Equal((0, xp), (key.CurCharges, key.Artifact.Exp));
        await Resume();
        Assert.Contains(Floor.Items, item => item.Cell == cell && item.ItemId == reward.ItemId);
    }

    [Theory]
    [InlineData(false, 3)]
    [InlineData(true, 5)]
    public async Task SpectralWallCoversAndRestoresActualTerrainAfterResume(bool diagonal, int count)
    {
        PrepareRoom();
        var key = await Equip(SkeletonKey);
        int aim = Hero.Cell + 3 + (diagonal ? Floor.Size.Width * 3 : 0);
        Floor.SetTerrain(Hero.Cell + 1, TerrainType.Water);
        await Act(HeroIntent.Artifact(key.ItemId, ArtifactAction.Insert, cell: aim));
        Assert.Equal(count, Floor.KeyWalls.Count);
        Assert.Equal(TerrainType.Wall, Floor.Terrain[Hero.Cell + 1]);
        Assert.Equal(1, key.CurCharges);
        await Resume();
        Assert.Equal(count, Floor.KeyWalls.Count);
        int turns = Floor.KeyWalls[Hero.Cell + 1].Turns;
        Assert.InRange(turns, 9, 10);
        for (int i = 0; i < turns; i++) await Act(HeroIntent.Wait());
        Assert.Empty(Floor.KeyWalls);
        Assert.Equal(TerrainType.Water, Floor.Terrain[Hero.Cell + 1]);
    }

    [Fact]
    public async Task EmptyTargetAndInsufficientWallChargeReportTheirOwnReasonWithoutTimeOrCost()
    {
        PrepareRoom();
        var key = await Equip(SkeletonKey);
        var armband = await Equip(MasterThievesArmband);
        key.CurCharges = armband.CurCharges = 1;
        float time = Time;
        List<RunRequestResultEvent> results = [];
        _arch.Context.RegisterEvent<RunRequestResultEvent>(results.Add);
        await Act(HeroIntent.Artifact(key.ItemId, ArtifactAction.Insert, cell: Hero.Cell + 1));
        await Act(HeroIntent.Artifact(armband.ItemId, ArtifactAction.Steal, cell: Hero.Cell + 1));
        Assert.Equal(new[] { "items.artifacts.skeletonkey.wall_charges", "items.artifacts.masterthievesarmband.no_target" },
            results.Select(e => e.DiagnosticMessage));
        Assert.Equal((time, 1, 1), (Time, key.CurCharges, armband.CurCharges));
    }

    [Fact]
    public async Task RoseRequiresQuestChecksStrengthAndTransfersEachItemExactlyOnce()
    {
        PrepareRoom();
        var rose = await Equip(DriedRose);
        var dagger = Give(Dagger);
        var leather = Give(ArmorLeather);
        float time = Time;
        await Act(HeroIntent.Artifact(rose.ItemId, ArtifactAction.Outfit, dagger.ItemId));
        await Act(HeroIntent.Artifact(rose.ItemId, ArtifactAction.Summon));
        Assert.Equal(time, Time);
        Assert.Null(rose.GhostWeapon);
        Assert.Equal(100, rose.CurCharges);
        Hero.GhostQuestCompleted = true;
        await Act(HeroIntent.Artifact(rose.ItemId, ArtifactAction.Outfit, Give(ArmorPlate).ItemId));
        await Act(HeroIntent.Artifact(rose.ItemId, ArtifactAction.Outfit, Hero.EquippedArmor!.ItemId));
        Assert.Null(rose.GhostArmor);
        await Act(HeroIntent.Artifact(rose.ItemId, ArtifactAction.Outfit, dagger.ItemId));
        await Act(HeroIntent.Artifact(rose.ItemId, ArtifactAction.Outfit, leather.ItemId));
        Assert.Equal(dagger.ItemId, rose.GhostWeapon!.ItemId);
        Assert.Equal(leather.ItemId, rose.GhostArmor!.ItemId);
        var view = Dungeon.BuildViewSnapshot().Hero.EquippedArtifact1!;
        Assert.Equal(dagger.ItemId, view.GhostWeaponInfo!.ItemId);
        Assert.Equal(leather.ItemId, view.GhostArmorInfo!.ItemId);
        Assert.Null(Bag.FindOwnedAnywhere(dagger.ItemId));
        Assert.Null(Bag.FindOwnedAnywhere(leather.ItemId));
        await Resume();
        rose = Bag.Artifact(DriedRose)!;
        Assert.Equal(dagger.ItemId, rose.GhostWeapon!.ItemId);
        Assert.Equal(leather.ItemId, rose.GhostArmor!.ItemId);
        await Act(HeroIntent.Artifact(rose.ItemId, ArtifactAction.Outfit, option: 1));
        await Act(HeroIntent.Artifact(rose.ItemId, ArtifactAction.Outfit));
        Assert.Null(rose.GhostWeapon);
        Assert.Null(rose.GhostArmor);
        Assert.NotNull(Bag.FindInBackpack(dagger.ItemId));
        Assert.NotNull(Bag.FindInBackpack(leather.ItemId));
        await Resume();
    }

    [Fact]
    public async Task RoseDirectsOnePersistentGhostAndUnequippingCausesAttrition()
    {
        PrepareRoom();
        Hero.GhostQuestCompleted = true;
        var rose = await Equip(DriedRose, 2);
        var summon = HeroIntent.Artifact(rose.ItemId, ArtifactAction.Summon);
        await Act(summon);
        var ghost = Assert.Single(Floor.Mobs.Values, m => m.Kind == MobKind.GhostHero && m.IsAlive);
        Assert.Equal((0, 60, 60), (rose.CurCharges, ghost.Hp, ghost.MaxHp));
        float time = Time;
        await Act(summon);
        int destination = Hero.Cell + 2;
        await Act(HeroIntent.Artifact(rose.ItemId, ArtifactAction.Direct, cell: destination));
        Assert.Equal(time, Time);
        await Resume();
        Assert.Equal(destination, Floor.Mobs[ghost.ActorId].TargetCell);
        await Act(HeroIntent.Artifact(rose.ItemId, ArtifactAction.Direct, cell: Hero.Cell));
        Assert.Equal(-1, Floor.Mobs[ghost.ActorId].TargetCell);
        Hero.Cell = Floor.ExitCell;
        await Act(HeroIntent.Descend());
        await Resume();
        var companion = Assert.Single(Floor.Mobs.Values, m => m.Kind == MobKind.GhostHero && m.IsAlive);
        Assert.Equal(ghost.ActorId, companion.ActorId);
        Assert.True(Floor.Size.AreAdjacent(Hero.Cell, companion.Cell));
        await Act(HeroIntent.UnequipArtifact(rose.ItemId));
        await Act(HeroIntent.Wait());
        Assert.True(companion.Hp < 60);
    }

    [Fact]
    public async Task RosePetalRequiresOwnershipUpgradesOnceAndConsumesAtCap()
    {
        PrepareRoom();
        int cell = Hero.Cell + 1;
        var petal = ItemInstance.Create(Dungeon.AllocateItemId(Run), RosePetal, 1, 0, true, false);
        Floor.Items.Add(GroundItemState.FromItemInstance(petal, cell));
        await Act(HeroIntent.MoveTo(cell));
        Assert.Contains(Floor.Items, item => item.ItemId == petal.ItemId);
        Assert.Null(Bag.FindInBackpack(petal.ItemId));
        var rose = ItemInstance.Create(Dungeon.AllocateItemId(Run), DriedRose, 1, 9, true, false);
        Assert.True(Bag.TryCollect(rose));
        await Act(HeroIntent.MoveTo(cell));
        Assert.Equal(10, rose.Level);
        Assert.DoesNotContain(Floor.Items, item => item.ItemId == petal.ItemId);
        var extra = ItemInstance.Create(Dungeon.AllocateItemId(Run), RosePetal, 1, 0, true, false);
        Floor.Items.Add(GroundItemState.FromItemInstance(extra, cell));
        await Act(HeroIntent.MoveTo(cell));
        await Resume();
        Assert.Equal(10, Bag.FindInBackpack(rose.ItemId)!.Level);
        Assert.DoesNotContain(Floor.Items, item => item.ItemId == extra.ItemId);
        Assert.Null(Bag.FindInBackpack(extra.ItemId));
    }

    [Fact]
    public async Task SpellbookOnlyConsumesIdentifiedFrontPairAndPreservesPageOrder()
    {
        PrepareRoom();
        var book = await Equip(UnstableSpellbook);
        string[] pages = book.Artifact!.Pages!.Split(',');
        Assert.Equal(10, pages.Distinct().Count());
        Assert.DoesNotContain(ScrollUpgrade, pages);
        Assert.DoesNotContain(ScrollTransmutation, pages);
        float time = Time;
        int third = Give(pages[2]).ItemId;
        Bag.MarkTypeIdentified(pages[2]);
        await Act(HeroIntent.Artifact(book.ItemId, ArtifactAction.Add, third));
        Assert.Equal(time, Time);
        Assert.NotNull(Bag.FindInBackpack(third));
        int second = Give(pages[1], 2).ItemId;
        Bag.MarkTypeIdentified(pages[1]);
        await Act(HeroIntent.Artifact(book.ItemId, ArtifactAction.Add, second));
        Assert.Equal(time + 2, Time);
        await Resume();
        book = Bag.Artifact(UnstableSpellbook)!;
        Assert.Equal(1, book.Level);
        Assert.Equal(1, Bag.FindInBackpack(second)!.Quantity);
        Assert.Equal(pages.Where((_, i) => i != 1), book.Artifact!.Pages!.Split(','));
    }

    // 定位第一个命中目标权重区间的真实单局流状态，回退这一抽后执行正式阅读。
    private void SeekDraw(int low, int high, bool halve = false)
    {
        var random = _arch.Context.GetModel<RandomModel>()!;
        for (int i = 0; i < 1000; i++)
        {
            var state = random.CaptureForSave(Run);
            float roll = random.NextFloat(Run) * 30;
            if (roll < low || roll >= high || halve && random.NextInt(Run, 2) == 0) continue;
            random.RestoreForRun(Run, state);
            return;
        }
        Assert.Fail("No matching scroll draw.");
    }

    [Theory]
    [InlineData(0, BuffKind.Recharging)]
    [InlineData(1, BuffKind.ArtifactRecharge)]
    public async Task EmpoweredReadingCannotRerollLearnOrConsumeTwice(int choice, BuffKind effect)
    {
        PrepareRoom();
        var book = await Equip(UnstableSpellbook, 10);
        SeekDraw(13, 16);
        float time = Time;
        await Act(HeroIntent.Artifact(book.ItemId, ArtifactAction.Read));
        Assert.Equal(ScrollRecharging, Hero.PendingScroll!.DefinitionId);
        Assert.True(Hero.PendingScroll.ChooseExotic);
        await Act(HeroIntent.Wait());
        await Act(HeroIntent.ReadScroll(book.ItemId, pending: true, option: 2));
        Assert.Equal((time, 7), (Time, book.CurCharges));
        await Resume();
        Assert.Equal(ScrollRecharging, Hero.PendingScroll!.DefinitionId);
        List<DungeonFeedbackEvent> cues = [];
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e => cues.AddRange(e.Snapshot.Feedback));
        await Act(HeroIntent.ReadScroll(book.ItemId, pending: true, option: choice));
        Assert.Equal(choice == 0 ? ScrollRecharging : ScrollMysticalEnergy,
            Assert.Single(cues, f => f.Kind == DungeonFeedbackKind.SpellbookRead).Label);
        Assert.Null(Hero.PendingScroll);
        Assert.False(Bag.IsTypeIdentified(ScrollRecharging));
        Assert.True(BuffRules.HasBuff(Hero.Buffs, effect));
        await Act(HeroIntent.ReadScroll(book.ItemId, pending: true, option: choice));
        Assert.Equal((time + 1, 7 - choice), (Time, Bag.Artifact(UnstableSpellbook)!.CurCharges));
    }

    [Fact]
    public async Task AnonymousRemoveCurseHasNoSecondCostOrKnowledgeLeakWhenCancelled()
    {
        PrepareRoom();
        var book = await Equip(UnstableSpellbook);
        SeekDraw(6, 10, true);
        float time = Time;
        await Act(HeroIntent.Artifact(book.ItemId, ArtifactAction.Read));
        Assert.Equal(ScrollRemoveCurse, Hero.PendingScroll!.DefinitionId);
        await Resume();
        await Act(HeroIntent.ReadScroll(book.ItemId, pending: true, discard: true));
        Assert.Equal(time + 1, Time);
        Assert.Equal(1, Bag.Artifact(UnstableSpellbook)!.CurCharges);
        Assert.False(Bag.IsTypeIdentified(ScrollRemoveCurse));
        Assert.Null(Hero.PendingScroll);
    }

    [Fact]
    public async Task CursedBookBlocksOrdinaryScrollButCanBeCleansed()
    {
        PrepareRoom();
        var book = await Equip(UnstableSpellbook, cursed: true);
        var scroll = Give(ScrollRecharging);
        float time = Time;
        await Act(HeroIntent.UseItem(scroll.ItemId));
        Assert.Equal(time, Time);
        Assert.NotNull(Bag.FindInBackpack(scroll.ItemId));
        await Act(HeroIntent.UseItem(Give(ScrollRemoveCurse).ItemId, book.ItemId));
        Assert.False(book.Cursed);
        await Act(HeroIntent.UseItem(scroll.ItemId));
        Assert.Null(Bag.FindInBackpack(scroll.ItemId));
    }

    [Fact]
    public void PageValidationRejectsDuplicatesAndUnsupportedScrolls()
    {
        var pages = SpellbookRules.Pages(new JavaRandomStream(30505), 8).Split(',');
        Assert.True(SpellbookRules.ValidPages(string.Join(',', pages), 8));
        Assert.False(SpellbookRules.ValidPages($"{pages[0]},{pages[0]}", 8));
        Assert.False(SpellbookRules.ValidPages($"{pages[0]},{ScrollUpgrade}", 8));
        Assert.False(SpellbookRules.ValidPages($"{pages[0]},{ScrollTransmutation}", 8));
        Assert.True(SpellbookRules.ValidPages("", 10));
    }
}
