// SPD 4.0.3 (0fbf411d), WndUpgrade, items/wands/*.upgradeStat, InventoryScroll.WndConfirmCancel. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private Panel InventoryDialog(MenuLayer layer, string view, int width, int height, bool centerOnScreen = false)
    {
        var panel = layer.PanelView("dungeon/" + view);
        panel.Size = new(width, height);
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
        Place();
        return panel;
    }

    private static TextureRect InventoryIcon(Control panel, ItemSpriteRect rect, float x, float y)
    {
        var icon = Art(panel, "backpack", x, y, 16);
        icon.StretchMode = TextureRect.StretchModeEnum.KeepCentered;
        icon.Texture = SpdUiAtlas.GetItemSprite(rect);
        return icon;
    }

    private void OpenScrollTargetPicker(ItemSnapshot scroll) =>
        OpenScrollChoice(scroll.ItemId, scroll.DefinitionId);
}
