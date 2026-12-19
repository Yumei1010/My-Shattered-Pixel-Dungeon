using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed partial class QuestItemTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task P307_VaultExitRetiresOnlyVaultBeacon(bool markVault)
    {
        if (!markVault) await Act(HeroIntent.UseItem(Give(BeaconOfReturning).ItemId));
        var original = Hero.Alchemy.Beacon;
        var leave = EnterAuditVault();
        if (markVault) await Act(HeroIntent.UseItem(Give(BeaconOfReturning).ItemId));
        Assert.NotNull(Hero.Alchemy.Beacon);
        await Resume();
        await Act(leave);
        Assert.Equal(0, Dungeon.CurrentBranch);
        await Resume();
        Assert.Equal(original, Hero.Alchemy.Beacon);
        if (!markVault) Assert.NotNull(original);
    }
}
