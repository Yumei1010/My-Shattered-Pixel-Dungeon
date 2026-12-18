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

    private void OpenResurrection(HeroSnapshot hero)
    {
        var modal = SpdChromeWindow.Create("十字架复活", SpdIconType.Info, width: 650);
        modal.Name = "ResurrectionChoice";
        modal.Body.AddChild(SpdUiAtlas.CreatePixelLabel("最多保留两件物品，其他物品可在倒下的位置找回。", 15, SpdUiAtlas.MutedGrey));
        var confirm = UtilityButton("ConfirmResurrection", "复活", out var summary);
        modal.Body.AddChild(confirm);
        var keep = new List<int>();
        var options = new List<(int Id, Button Button, Label Text, string Name)>();
        void Refresh()
        {
            summary.Text = $"保留 {keep.Count} 件并复活";
            foreach (var option in options)
            {
                bool selected = keep.Contains(option.Id);
                option.Button.Disabled = !selected && keep.Count == 2;
                option.Text.Text = (selected ? "【保留】" : "") + option.Name;
                option.Text.Modulate = selected ? SpdUiAtlas.TitleGold : Colors.White;
            }
        }

        var gear = EquipmentSlots(hero);
        foreach (var item in gear.OfType<ItemSnapshot>().Concat(hero.Backpack))
        {
            if (!ConsumableRules.CanKeep(ItemCatalog.Get(item.DefinitionId))) continue;
            int id = item.ItemId;
            var button = UtilityButton($"Keep{id}", item.DisplayNameZh, out var label);
            if (item == hero.EquippedArmor || item == hero.EquippedWeapon) keep.Add(id);
            options.Add((id, button, label, item.DisplayNameZh));
            button.Pressed += () =>
            {
                if (!keep.Remove(id) && keep.Count < 2) keep.Add(id);
                Refresh();
            };
            modal.Body.AddChild(button);
        }
        Refresh();
        confirm.Pressed += () =>
        {
            if (modal.IsQueuedForDeletion()) return;
            modal.Close();
            DispatchHeroIntent(HeroIntent.Resurrect(keep.ElementAtOrDefault(0), keep.ElementAtOrDefault(1)));
        };
        AddChild(modal);
    }
}
