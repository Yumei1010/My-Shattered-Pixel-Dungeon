using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.Tests.items;
using Xunit;

namespace MyShatteredPixelDungeon.Tests.dungeon;

public sealed class MindVisionProjectionTests : EquipmentCommandFixture
{
    protected override long RunSeed => 0;

    [Fact]
    public async Task DrinkingRevealsRemotePoolInProjectionOnly()
    {
        var potion = Give(ItemDefinitionId.PotionMindVision);
        Assert.False(Dungeon.BuildViewSnapshot().Visible[394]);
        await Act(HeroIntent.UseItem(potion.ItemId));
        Assert.True(BuffRules.HasBuff(Hero.Buffs, BuffKind.MindVision));
        await Resume();
        var original = Floor.Visibility.CaptureVisible();
        var seen = Floor.Visibility.CaptureVisited();
        var snap = Dungeon.BuildViewSnapshot();
        Assert.Equal(new[] { 505, 507, 394 }, snap.VisibleMobs.Take(3).Select(m => m.Cell));
        foreach (int row in new[] { -37, 0, 37 })
        foreach (int dx in new[] { -1, 0, 1 })
        {
            int cell = 394 + row + dx;
            Assert.False(original[cell]);
            Assert.True(snap.Visible[cell]);
        }
        Assert.False(snap.Visible[396]);
        Assert.Equal(original.ToArray(), Floor.Visibility.CaptureVisible().ToArray());
        Assert.Equal(seen.ToArray(), Floor.Visibility.CaptureVisited().ToArray());
        Hero.Buffs.RemoveAll(b => b.Kind == BuffKind.MindVision);
        Assert.False(Dungeon.BuildViewSnapshot().Visible[394]);

        if (Environment.GetEnvironmentVariable("SPD_P507_POOL") is not { Length: > 0 } root) return;
        var dest = Directory.CreateDirectory(Path.Combine(root, "mind"));
        File.Copy(new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId),
            Path.Combine(dest.FullName, "slot_1.json"), true);
        await File.WriteAllTextAsync(Path.Combine(dest.FullName, "desktop.json"),
            """{"Language":"zhs","SystemFont":true,"Zoom":2,"Follow":4,"MusicMuted":true,"EffectsMuted":true}""");
    }
}
