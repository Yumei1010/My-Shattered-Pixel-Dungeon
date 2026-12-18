using System.Text.Json.Nodes;
using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.random;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.simulation.combat;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.traps;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class ArtifactAcceptanceTests : EquipmentCommandFixture
{
    private async Task<ItemInstance> Wear(string id, int level = 0)
    {
        var item = ItemInstance.Create(Dungeon.AllocateItemId(Run), id, 1, level, true, false);
        Assert.True(Bag.TryCollect(item));
        await Act(HeroIntent.Equip(item.ItemId));
        return Assert.IsType<ItemInstance>(Bag.Artifact(id));
    }

    private async Task<JsonNode> SavedHero()
    {
        await Resume();
        string file = new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId);
        return JsonNode.Parse(await File.ReadAllTextAsync(file))!["dungeon"]!["hero"]!;
    }

    [Theory]
    [InlineData("cleric", false, 15, true)]
    [InlineData("cleric", true, 15, true)]
    [InlineData("cleric", false, 5, false)]
    [InlineData("cleric", true, 5, false)]
    [InlineData("warrior", false, 15, false)]
    public async Task A_GuidingLightDefenseAfterReload(string role, bool missile, int strength, bool hits)
    {
        await StartHero(role);
        var tome = Bag.Artifact(HolyTome) ?? await Wear(HolyTome);
        var enemy = Target();
        enemy.AttackSkill = 1;
        await Act(HeroIntent.Artifact(tome.ItemId, ArtifactAction.GuidingLight, cell: enemy.Cell));
        await Resume();
        enemy = Floor.Mobs[enemy.ActorId];
        Assert.True(BuffRules.HasBuff(enemy.Buffs, BuffKind.Illuminated));
        enemy.DefenseSkill = CombatRules.InfiniteSkill;
        enemy.SawHeroLastTurn = true;
        enemy.AiState = MobAiState.Hunting;
        Hero.Strength = strength;
        Hero.AttackSkill = 1;
        int before = enemy.Hp;
        await Act(missile ? HeroIntent.Throw(Give(ThrowingKnife).ItemId, enemy.Cell) : HeroIntent.Step(1, 0));
        Assert.Equal(hits, enemy.Hp < before);
        Assert.Equal(!hits, BuffRules.HasBuff(enemy.Buffs, BuffKind.Illuminated));
        before = enemy.Hp;
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal(before, enemy.Hp);
    }

    [Fact]
    public async Task B_InvalidOutfitSlotDoesNotTransferWeapon()
    {
        Hero.GhostQuestCompleted = true;
        var rose = await Wear(DriedRose);
        var dagger = Give(Dagger);
        await Act(HeroIntent.Artifact(rose.ItemId, ArtifactAction.Outfit, dagger.ItemId, option: 99));
        Assert.Same(dagger, Bag.FindInBackpack(dagger.ItemId));
        Assert.Null(rose.GhostWeapon);
    }

    [Fact]
    public async Task A_OutfittedRoseTransmutationPreservesEquipmentOnce()
    {
        Hero.GhostQuestCompleted = true;
        var rose = await Wear(DriedRose);
        var dagger = Give(Dagger);
        var armor = Give(ArmorLeather);
        await Act(HeroIntent.Artifact(rose.ItemId, ArtifactAction.Outfit, dagger.ItemId));
        await Act(HeroIntent.Artifact(rose.ItemId, ArtifactAction.Outfit, armor.ItemId));
        await Act(HeroIntent.Artifact(rose.ItemId, ArtifactAction.Summon));
        await Resume();
        var ghost = Assert.Single(Floor.Mobs.Values, m => m.Kind == MobKind.GhostHero);
        int hp = ghost.Hp;
        await Act(HeroIntent.UseItem(Give(ScrollTransmutation).ItemId, rose.ItemId));
        Assert.Null(Bag.Artifact(DriedRose));
        Assert.True(ghost.Hp < hp);
        await Resume();
        foreach (var gear in new[] { dagger, armor })
        {
            Assert.Single(Floor.Items, i => i.ItemId == gear.ItemId);
            Assert.Null(Bag.FindOwnedAnywhere(gear.ItemId));
        }
        await Act(HeroIntent.Wait());
        Assert.NotNull(Bag.FindInBackpack(dagger.ItemId));
        Assert.NotNull(Bag.FindInBackpack(armor.ItemId));
        await Resume();
        Assert.Single(Floor.Mobs.Values, m => m.Kind == MobKind.GhostHero);
    }

    [Fact]
    public async Task A_ReplaceFrozenHourglassReleasesOriginalTrapAndClearsNewSlot()
    {
        var glass = await Wear(TimekeepersHourglass);
        await Wear(HornOfPlenty);
        int cell = Hero.Cell + 1;
        Floor.SetTerrain(cell, TerrainType.SecretTrap);
        Floor.Traps[cell] = new TrapRuntimeState { Kind = TrapKind.Alarm, Cell = cell };
        await Act(HeroIntent.Artifact(glass.ItemId, ArtifactAction.Freeze));
        await Act(HeroIntent.Step(1, 0));
        await Resume();
        Assert.True(Floor.Traps[cell].Active);
        await Wear(AlchemistsToolkit);
        await Resume();
        Assert.False(Floor.Traps[cell].Active);
        Assert.True(Bag.FindInBackpack(glass.ItemId)!.Artifact!.DelayedPresses.IsDefaultOrEmpty);
        Assert.Equal(100, Bag.Artifact(AlchemistsToolkit)!.Artifact!.Timer);
    }

    [Fact]
    public async Task B_FreeFreezeCannotBeRestoredAfterBothResourcesAreGone()
    {
        var glass = await Wear(TimekeepersHourglass);
        glass.CurCharges = 1;
        await Act(HeroIntent.Artifact(glass.ItemId, ArtifactAction.Freeze));
        var hero = await SavedHero();
        hero["equippedArtifact1"]!["artifact"]!["timer"] = 0;
        Assert.False(RunSaveCodec.DeserializeAndValidate(hero.Root.ToJsonString()).Success);
    }

    [Fact]
    public async Task B_ReplacingKeyWallCannotResurrectOldTerrainOrBreakResume()
    {
        var key = await Wear(SkeletonKey);
        int cell = Hero.Cell + 1;
        Floor.SetTerrain(cell, TerrainType.Water);
        Floor.Visibility.MarkMapped(cell);
        await Act(HeroIntent.Artifact(key.ItemId, ArtifactAction.Insert, cell: cell));
        Assert.True(Floor.KeyWalls.ContainsKey(cell));
        Floor.SetTerrain(cell, TerrainType.Empty);
        await Resume();
        Assert.False(Floor.KeyWalls.ContainsKey(cell));
        Assert.Equal(TerrainType.Empty, Floor.Terrain[cell]);
    }

    [Fact]
    public async Task B_PaidBookChoiceCannotClaimFullCharges()
    {
        var book = await Wear(UnstableSpellbook, 10);
        await Act(HeroIntent.Artifact(book.ItemId, ArtifactAction.Read));
        var hero = await SavedHero();
        Assert.True(Hero.PendingScroll!.ChooseExotic);
        hero["equippedArtifact1"]!["curCharges"] = book.MaxCharges;
        Assert.False(RunSaveCodec.DeserializeAndValidate(hero.Root.ToJsonString()).Success);
    }

    [Fact]
    public async Task A_PaidBookPassageReturnsToFirstFloorOnlyOnce()
    {
        var book = await Wear(UnstableSpellbook, 10);
        Hero.Cell = Floor.ExitCell;
        await Act(HeroIntent.Descend());
        var random = _arch.Context.GetModel<RandomModel>()!;
        for (int i = 0; i < 1000; i++)
        {
            var saved = random.CaptureForSave(Run);
            if (random.NextFloat(Run) * 30 is not (>= 16 and < 19)) continue;
            random.RestoreForRun(Run, saved);
            break;
        }
        await Act(HeroIntent.Artifact(book.ItemId, ArtifactAction.Read));
        Assert.Equal(ScrollTeleportation, Hero.PendingScroll!.DefinitionId);
        await Resume();
        var choice = HeroIntent.ReadScroll(book.ItemId, pending: true, option: 1);
        await Act(choice);
        await Resume();
        await Act(choice);
        Assert.Equal(1, Floor.Depth);
        Assert.Null(Hero.PendingScroll);
        Assert.Equal(6, Bag.Artifact(UnstableSpellbook)!.CurCharges);
    }
}
