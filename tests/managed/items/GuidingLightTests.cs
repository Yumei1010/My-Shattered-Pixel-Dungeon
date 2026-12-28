using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.events;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class GuidingLightTests : EquipmentCommandFixture
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LaunchAndImpactUseActualCollisionCell(bool occupied)
    {
        await StartHero("cleric");
        var tome = Bag.Artifact(ItemDefinitionId.HolyTome)!;
        Assert.Equal(ArtifactAction.None, tome.Artifact!.QuickSpell);
        int next = Hero.Cell + 1;
        Floor.SetTerrain(next, TerrainType.Empty);
        Floor.SetTerrain(next + 1, TerrainType.Wall);
        if (occupied) Target();
        List<DungeonFeedbackEvent> cues = [];
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e => cues.AddRange(e.Snapshot.Feedback));

        await Act(HeroIntent.Artifact(tome.ItemId, ArtifactAction.BindQuickSpell, option: (int)ArtifactAction.GuidingLight));
        Assert.Equal(ArtifactAction.GuidingLight, tome.Artifact!.QuickSpell);
        Assert.Equal((3, 0f), (tome.CurCharges, Time));
        Assert.DoesNotContain(cues, c => c.Kind == DungeonFeedbackKind.WandZapped);

        await Act(HeroIntent.Artifact(tome.ItemId, ArtifactAction.GuidingLight, cell: next + 1));
        var cast = Assert.Single(cues, c => c.Kind == DungeonFeedbackKind.WandZapped);
        Assert.Equal((ItemDefinitionId.HolyTome, next), (cast.Label, cast.TargetCell));
        Assert.Equal(occupied ? WandImpactKind.Hit : WandImpactKind.None, cast.WandImpact);
        Assert.Equal((2, 1f), (tome.CurCharges, Time));
    }
}
