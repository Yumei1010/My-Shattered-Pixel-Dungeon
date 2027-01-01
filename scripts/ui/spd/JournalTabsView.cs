// SPD 4.0.3 (0fbf411d), Document.pageSprite, WndJournal.GuideTab and ScrollingListPane.ListItem. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya, Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class JournalTabsView : Control
{
    [Signal] public delegate void SectionRequestedEventHandler(int index);

    internal int Bind(int tab, ulong pages, int initial)
    {
        var body = this;
        string[] icons = tab == 3 ? ["weapon_holder", "potion_holder", "mob_holder", "document_holder"] :
            ["seed_holder", "stone_holder", "food_holder", "potion_holder", "scroll_holder", "bomb_holder", "missile_holder", "elixir_holder", "spell_holder"];
        float w = body.Size.X / icons.Length;
        bool Available(int n) => tab == 3 || (pages & (1UL << (14 + n))) != 0;
        if (!Available(initial)) initial = Math.Max(0, Array.FindIndex(Enumerable.Range(0, icons.Length).ToArray(), Available));
        var buttons = new List<TextureRect>();
        var highlight = SelectedIcon();
        void FocusSection(int index)
        {
            for (int n = 0; n < buttons.Count; n++)
            {
                bool active = index == n && Available(n);
                buttons[n].Material = active ? highlight : null;
                buttons[n].Modulate = active ? Colors.White : Colors.Black;
            }
        }
        for (int i = 0; i < icons.Length; i++)
        {
            int n = i;
            var b = Btn(body, $"Section{i}", "", i * w, 0, w, 18, !Available(n) ? null : () =>
            {
                if (!IsVisibleInTree() || IsQueuedForDeletion()) return;
                FocusSection(n);
                EmitSignal(SignalName.SectionRequested, n);
            }, "red_button");
            if (b.Disabled) b.Modulate = Colors.White;
            var image = Art(b, "items/" + (Available(i) ? icons[i] : "something"), (w - 16) / 2, 1, 16);
            if (tab == 3) image.StretchMode = TextureRect.StretchModeEnum.KeepCentered;
            buttons.Add(image);
        }
        FocusSection(initial);
        return initial;
    }
}
