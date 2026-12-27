using System.Text.Json;
using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.persistence;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.command;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.world.items;
using Xunit;

namespace MyShatteredPixelDungeon.Tests.run;

internal static class SewerTestProfile
{
    // 11、51、295 从普通门穿过二层入口。295 和旧雷区的炼金房不消耗残页抽格。
    // 首局和缺页分支另见 P510_SearchPageControlsNewFloorTwoDoorsOnly 及 P510_LaboratoryPlacesTheMissingPageBeforePaintingLaterRooms。
    internal static Task LoadKnownSearch(RunTestArchitecture host, string directory, bool laboratory = false) =>
        LoadPages(host, directory, search: true, laboratory: laboratory);

    internal static async Task LoadPages(RunTestArchitecture host, string directory, bool search, bool laboratory)
    {
        ulong pages = search ? JournalPages.Unlock(ItemDefinitionId.GuidePage, 0) : 0;
        if (laboratory)
            for (int i = 0; i < 4; i++)
                pages |= JournalPages.Unlock(ItemDefinitionId.AlchemyPage, i);
        var profile = new PlayerProgress { Pages = pages };
        var path = Directory.CreateDirectory(Path.Combine(directory, "profile"));
        await File.WriteAllTextAsync(Path.Combine(path.FullName, "progress.json"), JsonSerializer.Serialize(profile));
        await host.Context.SendCommandAsync(new QueryPlayerProgressCommand(RequestId.NewId()));
        Assert.Equal(profile.Pages, host.Context.GetModel<PlayerProgressModel>()!.Current!.Pages);
    }
}
