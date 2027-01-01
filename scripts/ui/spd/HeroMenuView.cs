// SPD 4.0.3 (0fbf411d), StatusPane.update and Visual.tint. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class HeroMenuView : Panel
{
    [Signal] public delegate void PageSelectedEventHandler(int index);
    internal HeroStatsView Stats => GetNode<HeroStatsView>("Stats");
    internal TalentsView Talents => GetNode<TalentsView>("Talents");
    internal EffectsView Effects => GetNode<EffectsView>("Effects");
    internal Action Cycle { get; private set; } = null!;

    internal void Bind(int initial)
    {
        var menu = this;
        Control[] pages = [Stats, Talents, Effects];
        int current = initial;
        void Select(int index)
        {
            current = index;
            EmitSignal(SignalName.PageSelected, index);
            for (int i = 0; i < pages.Length; i++)
            {
                bool selected = index == i;
                pages[i].Visible = selected;
                var tab = menu.GetNode<Button>(pages[i].Name + "Tab");
                MenuWidgets.Skin(tab, selected ? "tab_selected" : "tab_unselected");
                tab.Size = new(44, selected ? 25 : 23);
                var icon = tab.GetNode<TextureRect>("Glyph");
                // 三枚图标的原始尺寸各异，统一压成 14×14 会使柱条和箭头变形。
                icon.Size = icon.Texture.GetSize();
                icon.Position = ((tab.Size - icon.Size) / 2).Round();
                icon.Modulate = selected ? Colors.White : Colors.White.Darkened(.4f);
            }
        }
        for (int i = 0; i < pages.Length; i++)
        {
            int index = i;
            menu.GetNode<Button>(pages[i].Name + "Tab").Pressed += () => Select(index);
        }
        Cycle = () => Select((current + 1) % pages.Length);
        Select(initial);
    }
}
