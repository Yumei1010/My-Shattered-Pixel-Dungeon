// Shattered Pixel Dungeon 4.0.3 (0fbf411d), Talent and WndHeroInfo.
// Copyright (C) 2012-2015 Oleg Dolya, 2014-2026 Evan Debenham. GPL-3.0-or-later.
using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class HeroPreviewView : Control
{
    internal VBoxContainer Bind(string title, int index)
    {
        Caption(this, "Title", TitleCase(title), dialog: true);
        var rows = Rows(GetNode<ScrollContainer>("Content"));
        if (index != 1) rows.AddThemeConstantOverride("separation", 8);
        return rows;
    }
}
