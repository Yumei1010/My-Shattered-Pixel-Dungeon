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
    // 历史 11、51、295 表从普通门穿过二层入口。只预置已获得的搜索页，保留原按键、随机流和逐步断言。
    // 未持有搜索页的建层、拾取、搜索与返层见 P510_SearchPageControlsNewFloorTwoDoorsOnly。
    internal static async Task LoadKnownSearch(RunTestArchitecture host, string directory)
    {
        var profile = new PlayerProgress { Pages = JournalPages.Unlock(ItemDefinitionId.GuidePage, 0) };
        var path = Directory.CreateDirectory(Path.Combine(directory, "profile"));
        await File.WriteAllTextAsync(Path.Combine(path.FullName, "progress.json"), JsonSerializer.Serialize(profile));
        await host.Context.SendCommandAsync(new QueryPlayerProgressCommand(RequestId.NewId()));
        Assert.Equal(profile.Pages, host.Context.GetModel<PlayerProgressModel>()!.Current!.Pages);
    }
}
