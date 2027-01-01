// SPD 4.0.3 (0fbf411d), Badges, BadgesGrid, BadgesList, WndBadge, WndJournal. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya, Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class BadgeListView : Control
{
    [Signal] public delegate void ScopeChangedEventHandler(bool overall);
    [Signal] public delegate void BadgeRequestedEventHandler(string id, bool earned);

    internal void Bind(bool hasRun, bool overall, Func<bool, (string Id, bool Earned)[]> entriesFor)
    {
        const string key = "windows.wndjournal$badgestab.";
        var local = new List<Label>();
        float top = hasRun ? 20 : 14;
        var view = this;
        var area = view.GetNode<Control>("BadgeArea");
        area.Position = new(0, top);
        area.Size = new(Size.X, Size.Y - top);
        void Show(bool all)
        {
            EmitSignal(SignalName.ScopeChanged, all);
            for (int i = 0; i < local.Count; i++)
                local[i].AddThemeColorOverride("font_color", all == (i == 1) ? SpdUiAtlas.TitleGold : Colors.White);
            foreach (var old in area.GetChildren()) { area.RemoveChild(old); old.QueueFree(); }
            var entries = entriesFor(all);
            if (entries.Length == 0) return;
            if (!all && entries.Length <= 8)
            {
                var scroll = UiScenes.Add<RunBadgesView>(area, "panel/journal/badge_list");
                scroll.BadgeRequested += (id, earned) => EmitSignal(SignalName.BadgeRequested, id, earned);
                scroll.Bind(area.Size, entries);
                return;
            }
            int cols = Math.Max(1, (int)MathF.Round(MathF.Sqrt(area.Size.X * entries.Length / area.Size.Y)));
            float w = area.Size.X / cols, h = area.Size.Y / MathF.Ceiling(entries.Length / (float)cols);
            foreach (var (i, entry) in entries.Index())
            {
                var (id, earned) = entry;
                string title = Table("misc")["badges$badge." + id + ".title"];
                float x = (i % cols + .5f) * w - 8;
                float y = (i / cols + .5f) * h - 8;
                var button = Btn(area, id, "", x, y, 16, 16,
                    () => EmitSignal(SignalName.BadgeRequested, id, earned), "");
                button.TooltipText = title;
                Art(button, "badges/" + id, 0, 0, 16).Modulate = earned ? Colors.White : Colors.White.Darkened(.6f);
            }
        }
        var heading = view.GetNode<Label>("Title");
        heading.Visible = !hasRun;
        if (!hasRun) FitTitle(heading, T(key + "title_main_menu"));
        for (int i = 0; i < 2; i++)
        {
            bool all = i == 1;
            float w = Size.X / 2;
            var button = view.GetNode<Button>(all ? "OverallBadges" : "RunBadges");
            button.Visible = hasRun;
            if (!hasRun) continue;
            BindButton(button, () => Show(all));
            string label = T(key + (all ? "overall" : "this_run"));
            var font = SpdTypography.DialogFont(9);
            float start = Mathf.Floor((w - font.GetStringSize(label, fontSize: 9).X - 18) / 2);
            Art(button, "badges", start, 1, 16);
            local.Add(Text(button, label, start + 18, 0, w - start - 20, 18, 9, null, HorizontalAlignment.Left, font));
        }
        Show(overall);
    }
}
