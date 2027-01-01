// SPD 4.0.3 (0fbf411d), WndJournal.AlchemyTab, QuickRecipe. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class RecipeRowView : Control
{
    internal void Bind(int start, int end, int width, int used, bool more, Func<int, int> measure, Action<int, int> render)
    {
        CustomMinimumSize = new(0, 16);
        var row = this;
        int gap = (width - used) / (end - start + 1), x = gap;
        for (int j = start; j < end; j++)
        {
            if (j > start) Divider(row, x - gap / 2, 0, 1, 16);
            render(j, x);
            x += measure(j) + gap;
        }
        if (more) Divider(row, 0, 16, width, 1);
    }
}
