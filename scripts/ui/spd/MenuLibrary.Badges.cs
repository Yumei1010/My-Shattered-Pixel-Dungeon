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
        var view = UiScenes.Add<BadgeListView>(body, "panel/journal/badges");
        view.Size = body.Size;
        view.ScopeChanged += all => selected?.Invoke(all);
        view.BadgeRequested += (id, earned) => BadgeDetail(host, id, earned);
        view.Bind(run.HasValue, overall, all => VisibleBadges(
            all ? SpdSessionNavigation.Progress.Badges : run.GetValueOrDefault(), all).ToArray());
    }

    internal static void BadgeDetail(Control host, string id, bool earned)
    {
        var layer = MenuLayer.Open(host, "BadgeDetail");
        string key = "badges$badge." + id;
        var table = Table("misc");
        string title = table[key + ".title"], desc = table[key + ".desc"];
        var panel = UiScenes.Create<BadgeDetailView>("panel/journal/badge_detail");
        layer.Mount(panel);
        panel.DismissRequested += layer.Close;
        panel.Bind(id, title, desc, earned);
    }
}
