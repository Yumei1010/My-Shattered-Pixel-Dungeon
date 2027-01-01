// SPD 4.0.3 (0fbf411d), Badges, BadgesGrid, BadgesList, WndBadge, WndJournal. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya, Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.persistence;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

internal static partial class MenuLibrary
{
    // 资源在图集中的次序就是可见徽章的枚举次序，和本地化表的键顺序无关。
    private static readonly Lazy<string[]> BadgeOrder = new(() => Table("misc", "eng").Keys
        .Where(k => k.StartsWith("badges$badge.") && k.EndsWith(".title"))
        .Select(k => k["badges$badge.".Length..^6])
        .Where(id => ResourceLoader.Exists($"res://resource/art/badges/{id}.tres"))
        .Select(id => (Id: id, Rect: GD.Load<AtlasTexture>($"res://resource/art/badges/{id}.tres").Region))
        .OrderBy(p => p.Rect.Position.Y).ThenBy(p => p.Rect.Position.X).Select(p => p.Id).ToArray());

    private static IEnumerable<(string Id, bool Earned)> VisibleBadges(PlayerBadges flags, bool overall)
    {
        bool Has(string key) => BadgeIds.TryGetValue(key, out var flag) && (flags & flag) != 0;
        // 分级系列只列最高已得和下一枚未得。跨级取得时也只显示一次。
        int Highest(string series) => Enumerable.Range(1, 5).LastOrDefault(i => Has(series + i));
        int boss = Highest("boss_slain_");
        int level = Highest("level_reached_");
        int Current(string id) => id.StartsWith("boss_slain_") ? boss : id.StartsWith("level_reached_") ? level : 0;
        foreach (var id in BadgeOrder.Value)
            if (Has(id) && (Current(id) == 0 || id[^1] - '0' == Current(id))) yield return (id, true);
        if (!overall) yield break;

        foreach (var id in BadgeOrder.Value)
        {
            if (Has(id)) continue;
            if (id.StartsWith("boss_challenge_"))
            {
                int depth = id[^1] - '0';
                if (!(depth == 5 ? Has("victory") : boss >= depth)) continue;
            }
            else if (id == "taking_the_mick" && !Has("victory") || id == "pacifist_ascent") continue;
            else if (id[^2] == '_' && char.IsDigit(id[^1]))
            {
                if (id[^1] - '0' != Current(id) + 1) continue;
            }
            yield return (id, false);
        }
    }

    internal static void Badges(Control host, Control body, PlayerBadges? run = null, bool overall = true,
        Action<bool>? selected = null)
    {
        const string key = "windows.wndjournal$badgestab.";
        var local = new List<Label>();
        float top = run.HasValue ? 20 : 14;
        var view = UiScenes.Add<Control>(body, "panel/journal/badges");
        view.Size = body.Size;
        var area = view.GetNode<Control>("BadgeArea");
        area.Position = new(0, top);
        area.Size = new(body.Size.X, body.Size.Y - top);
        void Show(bool all)
        {
            selected?.Invoke(all);
            for (int i = 0; i < local.Count; i++)
                local[i].AddThemeColorOverride("font_color", all == (i == 1) ? SpdUiAtlas.TitleGold : Colors.White);
            foreach (var old in area.GetChildren()) { area.RemoveChild(old); old.QueueFree(); }
            var entries = VisibleBadges(all ? SpdSessionNavigation.Progress.Badges : run.GetValueOrDefault(), all).ToArray();
            if (entries.Length == 0) return;
            bool list = !all && entries.Length <= 8;
            Control parent = area;
            if (list)
            {
                var scroll = UiScenes.Add<ScrollContainer>(area, "panel/journal/badge_list");
                scroll.Size = area.Size;
                parent = scroll.GetNode<Control>("Entries");
                parent.CustomMinimumSize = new(area.Size.X, entries.Length * 18);
            }
            int cols = Math.Max(1, (int)MathF.Round(MathF.Sqrt(area.Size.X * entries.Length / area.Size.Y)));
            float w = area.Size.X / cols, h = area.Size.Y / MathF.Ceiling(entries.Length / (float)cols);
            foreach (var (i, entry) in entries.Index())
            {
                var (id, earned) = entry;
                string title = Table("misc")["badges$badge." + id + ".title"];
                float x = list ? 0 : (i % cols + .5f) * w - 8;
                float y = list ? i * 18 : (i / cols + .5f) * h - 8;
                var button = Btn(parent, id, "", x, y, list ? area.Size.X : 16, list ? 18 : 16,
                    () => BadgeDetail(host, id, earned), "");
                button.TooltipText = title;
                Art(button, "badges/" + id, 0, list ? 1 : 0, 16).Modulate = earned ? Colors.White : Colors.White.Darkened(.6f);
                if (list) Text(button, title, 20, 0, area.Size.X - 20, 18, 6, null, HorizontalAlignment.Left);
            }
        }
        var heading = view.GetNode<Label>("Title");
        heading.Visible = !run.HasValue;
        if (!run.HasValue) FitTitle(heading, T(key + "title_main_menu"));
        for (int i = 0; i < 2; i++)
        {
            bool all = i == 1;
            float w = body.Size.X / 2;
            var button = view.GetNode<Button>(all ? "OverallBadges" : "RunBadges");
            button.Visible = run.HasValue;
            if (!run.HasValue) continue;
            BindButton(button, () => Show(all));
            string label = T(key + (all ? "overall" : "this_run"));
            var font = SpdTypography.DialogFont(9);
            float start = Mathf.Floor((w - font.GetStringSize(label, fontSize: 9).X - 18) / 2);
            Art(button, "badges", start, 1, 16);
            local.Add(Text(button, label, start + 18, 0, w - start - 20, 18, 9, null, HorizontalAlignment.Left, font));
        }
        Show(overall);
    }

    internal static void BadgeDetail(Control host, string id, bool earned)
    {
        var layer = MenuLayer.Open(host, "BadgeDetail");
        string key = "badges$badge." + id;
        var table = Table("misc");
        string title = table[key + ".title"], desc = table[key + ".desc"];
        var font = SpdTypography.DialogFont(9);
        float w = Math.Clamp(MathF.Ceiling(Math.Max(font.GetStringSize(title, fontSize: 9).X,
            MenuWidgets.Font.GetStringSize(desc, fontSize: 6).X)), 32, 117);
        var panel = layer.PanelView("journal/badge_detail");
        panel.Size = new(w + 20, 80);
        layer.Mount(panel);
        var icon = panel.GetNode<TextureRect>("Icon");
        icon.Texture = ArtTexture("badges/" + id);
        icon.Position = new(Mathf.Round((panel.Size.X - 32) / 2), 10);
        if (!earned) icon.Modulate = Colors.White.Darkened(.6f);
        var header = Caption(panel, "BadgeTitle", title, dialog: true);
        header.Size = new(w, 12);
        if (!earned) header.AddThemeColorOverride("font_color", Color.FromHtml("888822"));
        header.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
        header.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var label = Caption(panel, "Description", desc);
        label.Size = new(w, 10);
        if (!earned) label.AddThemeColorOverride("font_color", Color.FromHtml("888888"));
        label.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var close = BindButton(panel.GetNode<Button>("DismissBadge"), layer.Close);
        void SizeDetail()
        {
            header.Size = new(w, Math.Max(12, header.GetMinimumSize().Y));
            label.Position = new(10, header.Position.Y + header.Size.Y + 4);
            label.Size = new(w, Math.Max(8, label.GetMinimumSize().Y));
            panel.Size = new(w + 20, label.Position.Y + label.Size.Y + 10);
            close.Size = panel.Size;
            panel.Position = ((layer.Surface.Size - panel.Size) / 2).Round();
        }
        header.MinimumSizeChanged += SizeDetail;
        label.MinimumSizeChanged += SizeDetail;
        layer.Surface.Resized += SizeDetail;
        SizeDetail();
    }
}
