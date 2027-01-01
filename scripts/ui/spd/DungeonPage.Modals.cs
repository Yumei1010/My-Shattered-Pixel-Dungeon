// SPD 4.0.3 (0fbf411d), WndUpgrade, items/wands/*.upgradeStat, InventoryScroll.WndConfirmCancel. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private Panel InventoryDialog(MenuLayer layer, string view, int width, int height, bool centerOnScreen = false)
    {
        var panel = layer.PanelView("dungeon/" + view);
        panel.Size = new(width, height);
        return MountInventoryDialog(layer, panel, centerOnScreen);
    }

    private T InventoryDialog<T>(MenuLayer layer, string view, bool centerOnScreen = false) where T : ItemDialogView =>
        MountInventoryDialog(layer, UiScenes.Create<T>("panel/dungeon/" + view), centerOnScreen);

    private T MountInventoryDialog<T>(MenuLayer layer, T panel, bool centerOnScreen) where T : Panel
    {
        layer.Mount(panel);
        void Place()
        {
            var surface = layer.Surface;
            var center = !centerOnScreen && _inventory.IsVisibleInTree()
                ? surface.GetGlobalTransform().AffineInverse() * _inventory.GetGlobalRect().GetCenter() : surface.Size / 2;
            var margin = Vector2.One * 3;
            panel.Position = (center - panel.Size / 2).Clamp(margin, (surface.Size - panel.Size - margin).Max(margin)).Round();
        }
        panel.Resized += Place;
        layer.Resized += Place;
        panel.TreeExiting += () =>
        {
            panel.Resized -= Place;
            layer.Resized -= Place;
        };
        Place();
        return panel;
    }

    private void OpenScrollTargetPicker(ItemSnapshot scroll) =>
        OpenScrollChoice(scroll.ItemId, scroll.DefinitionId);
}
