using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.command;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using Xunit;

namespace MyShatteredPixelDungeon.Tests.dungeon;

public sealed partial class SewerEncounterTests
{
    [Theory]
    [InlineData("warrior", TerrainType.HighGrass, TerrainType.Grass)]
    [InlineData("warrior", TerrainType.FurrowedGrass, TerrainType.Grass)]
    [InlineData("huntress", TerrainType.HighGrass, TerrainType.FurrowedGrass)]
    [InlineData("huntress", TerrainType.FurrowedGrass, TerrainType.FurrowedGrass)]
    public async Task GrassFootstepsChangeTheTerrainAndSightTogether(string heroClass, TerrainType original, TerrainType expected)
    {
        if (heroClass != Hero.HeroClassId) await StartHero(heroClass);
        Corridor();
        int start = Hero.Cell, grass = start + 1;
        Floor.SetTerrain(grass, original);
        await Act(HeroIntent.Wait());
        Assert.False(Floor.Visibility.IsVisible(start + 2));
        if (heroClass == "warrior" && original == TerrainType.HighGrass &&
            Environment.GetEnvironmentVariable("SPD_P507_GRASS") is { Length: > 0 } root)
        {
            await _arch.Context.SendCommandAsync(new SaveActiveRunCommand(Request()));
            var source = new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId);
            File.Copy(source, Path.Combine(Directory.CreateDirectory(root).FullName, "slot_1.json"), true);
        }
        var before = Random.CaptureForSave(Run);
        await Act(HeroIntent.Step(1, 0));
        if (original == TerrainType.FurrowedGrass)
            Assert.Equal(before, Random.CaptureForSave(Run));
        Assert.Equal(grass, Hero.Cell);
        Assert.Equal(expected, Floor.Terrain[grass]);
        Assert.Equal(expected != original ? 1 : 0, _events.Count(e => e.Kind == DungeonFeedbackKind.GrassTrampled));
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal(start + 2, Hero.Cell);
        Assert.Equal(expected == TerrainType.Grass, Floor.Visibility.IsVisible(start));
        Assert.True(Floor.Visibility.IsVisited(start));
        await Resume();
        Assert.Equal(expected, Floor.Terrain[grass]);
        Assert.Equal(expected == TerrainType.Grass, Floor.Visibility.IsVisible(start));
    }

    [Theory]
    [InlineData(TerrainType.HighGrass)]
    [InlineData(TerrainType.FurrowedGrass)]
    public async Task GrassRemainsIntactUntilLevitationEnds(TerrainType original)
    {
        Corridor();
        int grass = Hero.Cell + 1;
        Floor.SetTerrain(grass, original);
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Levitation, 2);
        var before = Random.CaptureForSave(Run);
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal(before, Random.CaptureForSave(Run));
        Assert.Equal(grass, Hero.Cell);
        Assert.Equal(original, Floor.Terrain[grass]);
        Assert.DoesNotContain(_events, e => e.Kind == DungeonFeedbackKind.GrassTrampled);
        await Act(HeroIntent.Wait());
        Assert.Equal(TerrainType.Grass, Floor.Terrain[grass]);
        Assert.Single(_events, e => e.Kind == DungeonFeedbackKind.GrassTrampled);
    }

    [Theory]
    [InlineData(false, TerrainType.HighGrass)]
    [InlineData(true, TerrainType.HighGrass)]
    [InlineData(false, TerrainType.FurrowedGrass)]
    [InlineData(true, TerrainType.FurrowedGrass)]
    public async Task GrassTrampledByGroundedEnemiesOpensSightWithoutActivatingHeroGear(bool flying, TerrainType original)
    {
        Corridor();
        Hero.EquippedArmor!.Glyph = new(ArmorGlyphRules.Camouflage, GlyphGrade.Uncommon);
        int grass = Hero.Cell + 2;
        Floor.SetTerrain(grass, original);
        var rat = Spawn(MobKind.Rat, 3);
        rat.Flying = flying;
        rat.AiState = MobAiState.Hunting;
        rat.TargetCell = Hero.Cell;
        await Turn(rat, HeroIntent.Wait());
        Assert.Equal(grass, rat.Cell);
        Assert.Equal(flying ? original : TerrainType.Grass, Floor.Terrain[grass]);
        Assert.Equal(!flying, Floor.Visibility.IsVisible(grass + 1));
        Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.Invisibility));
    }
}
