using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private void OpenShardPicker(ItemSnapshot shard)
    {
        if (_latestSnapshot is not { } snapshot) return;
        PickItem(snapshot, MenuWidgets.T("items.trinkets.shardofoblivion.identify_prompt"),
            item => item is { Identified: false } && ItemCatalog.Get(item.DefinitionId).Upgradable,
            item => DispatchHeroIntent(HeroIntent.UseItem(shard.ItemId, item!.ItemId)), mainBag: true);
    }

    private void OpenStylus(ItemSnapshot stylus)
    {
        if (_latestSnapshot is not { } snapshot) return;
        PickItem(snapshot, MenuWidgets.T("items.stylus.prompt"), item => item?.Category == ItemCategory.Armor,
            armor => DispatchHeroIntent(HeroIntent.UseItem(stylus.ItemId, armor!.ItemId)), mainBag: true);
    }
}
