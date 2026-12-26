using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private static Button UtilityButton(string name, string caption, out Label text)
    {
        var button = SpdUiAtlas.CreateStyledButton("", null, SpdChromeType.GreyButtonTr, fontSize: 16, chromeScale: 2);
        text = SpdUiAtlas.CreatePixelLabel(caption, 16, SpdUiAtlas.BodyWhite);
        text.MouseFilter = Control.MouseFilterEnum.Ignore;
        text.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        text.HorizontalAlignment = HorizontalAlignment.Center;
        text.VerticalAlignment = VerticalAlignment.Center;
        button.AddChild(text);
        button.Name = name;
        button.CustomMinimumSize = new Vector2(0, 44);
        return button;
    }

    private void OpenShardPicker(ItemSnapshot shard)
    {
        if (_latestSnapshot?.Hero is not { } hero) return;
        CancelAutoWalk();
        var modal = SpdChromeWindow.Create("遗忘碎片", SpdIconType.Info, width: 620);
        modal.Name = "ShardChoice";
        modal.Body.AddChild(SpdUiAtlas.CreatePixelLabel("选择已充分使用的未鉴定装备。鉴定不消耗回合。", 15, SpdUiAtlas.MutedGrey));
        foreach (var target in EquipmentSlots(hero).OfType<ItemSnapshot>().Concat(hero.Backpack)
                     .Where(i => !i.Identified && ItemCatalog.Get(i.DefinitionId).Upgradable))
        {
            var button = UtilityButton($"Identify{target.ItemId}", target.DisplayNameZh, out _);
            button.Pressed += () =>
            {
                if (modal.IsQueuedForDeletion()) return;
                modal.Close();
                DispatchHeroIntent(HeroIntent.UseItem(shard.ItemId, target.ItemId));
            };
            modal.Body.AddChild(button);
        }
        AddChild(modal);
    }

    private void OpenStylus(ItemSnapshot stylus)
    {
        if (_latestSnapshot?.Hero is not { } hero) return;
        CancelAutoWalk();
        var modal = SpdChromeWindow.Create("奥术刻笔", SpdIconType.Info, width: 620);
        modal.Name = "StylusChoice";
        modal.Body.AddChild(SpdUiAtlas.CreatePixelLabel("选择已确认无诅咒的护甲，刻印需两回合。", 15, SpdUiAtlas.MutedGrey));
        foreach (var armor in hero.Backpack.Prepend(hero.EquippedArmor).OfType<ItemSnapshot>().Where(i => i.Category == ItemCategory.Armor))
        {
            var button = UtilityButton($"Inscribe{armor.ItemId}", (armor == hero.EquippedArmor ? "[已装备] " : "[背包] ") + armor.DisplayNameZh, out _);
            button.Pressed += () =>
            {
                if (modal.IsQueuedForDeletion()) return;
                modal.Close();
                DispatchHeroIntent(HeroIntent.UseItem(stylus.ItemId, armor.ItemId));
            };
            modal.Body.AddChild(button);
        }
        AddChild(modal);
    }
}
