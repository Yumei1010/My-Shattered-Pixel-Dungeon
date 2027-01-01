// SPD 4.0.3 (0fbf411d), Catalog, WndJournal.CatalogTab. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya, Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class CatalogView : VBoxContainer
{
    // 标题和进度分别着色。先给完整计数留宽度，再排长标题，双栏故事共用同一行。
    internal static void Caption(Control row, string title, int seen, int total, bool heading = false,
        float left = 0, float width = 216)
    {
        int size = heading ? 9 : 7;
        string count = $"({seen}/{total})" + (heading ? "" : ":");
        var font = SpdTypography.DialogFont(size);
        float countWidth = Mathf.Ceil(MenuWidgets.Font.GetStringSize(count, fontSize: size).X);
        const int gap = 2;
        float titleWidth = Mathf.Ceil(font.GetStringSize(title, fontSize: size).X);
        var name = Text(row, title, left, 0, titleWidth, 9, size, SpdUiAtlas.TitleGold, HorizontalAlignment.Left, font);
        if (!heading) titleWidth = Math.Max(titleWidth, SpdTypography.CaptionWidth(name));
        titleWidth = Math.Min(width - countWidth - gap, titleWidth);
        if (heading) left += Mathf.Round((width - titleWidth - gap - countWidth) / 2);
        name.Position = new(left, 0);
        name.Size = new(titleWidth, 9);
        var progress = Text(row, count, left + titleWidth + gap, 0, countWidth, 9, size, Colors.White);
        if (heading)
        {
            name.Name = "CatalogTitle";
            progress.Name = "CatalogCount";
        }
    }

    internal static CatalogCellView AddCell(Control line, int column, string id, Texture2D texture,
        bool seen, Action pressed, string? mark, bool lore)
    {
        var cell = UiScenes.Add<CatalogCellView>(line, "component/journal/catalog_cell");
        cell.OpenRequested += pressed.Invoke;
        cell.Bind(column, id, texture, seen, mark, lore);
        return cell;
    }
}
