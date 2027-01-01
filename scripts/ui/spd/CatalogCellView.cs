// SPD 4.0.3 (0fbf411d), Catalog, WndJournal.CatalogTab. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya, Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class CatalogCellView : Button
{
    [Signal] public delegate void OpenRequestedEventHandler();

    internal void Bind(int column, string id, Texture2D texture, bool seen, string? mark, bool lore)
    {
        var cell = this;
        cell.Name = "Catalog_" + id;
        cell.Position = new(column * 18, 0);
        BindButton(cell, () => { if (IsVisibleInTree() && !IsQueuedForDeletion()) EmitSignal(SignalName.OpenRequested); });
        cell.GetNode<ColorRect>("Background").Color = new Color(seen ? "4b4e45" : lore ? "874e7c" : "7d4e73");
        var sprite = cell.GetNode<TextureRect>("Sprite");
        sprite.Texture = texture;
        sprite.StretchMode = texture.GetWidth() > 16 || texture.GetHeight() > 16
            ? TextureRect.StretchModeEnum.KeepAspectCentered : TextureRect.StretchModeEnum.KeepCentered;
        sprite.Modulate = seen ? Colors.White : Colors.Black;
        if (mark != null) Art(cell, "item_icons/" + mark, 10, 0, 7).Name = "TypeIcon";
    }
}
