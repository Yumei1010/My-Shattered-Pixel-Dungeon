// SPD 4.0.3 (0fbf411d), RankingsScene, WndRanking and WndScoreBreakdown. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya, Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.persistence;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class RankingRecordView : Button
{
    internal void Bind(RankingEntry entry, int position, bool latest)
    {
        var row = this;
        bool dim = position % 2 == 0;
        var color = entry.Won ? new Color(dim ? "b2b25f" : "ffff88") : new Color(dim ? "888888" : "dddddd");
        if (latest)
        {
            var rays = new Polygon2D { Name = "Latest", Position = new(11, 10), Color = new(color, .15f) };
            var points = new List<Vector2>();
            for (int i = 0; i < 6; i++)
            {
                float angle = i * Mathf.Tau / 6;
                points.Add(Vector2.Right.Rotated(angle) * 24);
                points.Add(Vector2.Right.Rotated(angle + .36f) * 24);
                points.Add(Vector2.Right.Rotated(angle + .7f) * 4);
            }
            rays.Polygon = points.ToArray();
            row.AddChild(rays);
            rays.CreateTween().SetLoops().TweenProperty(rays, "rotation", Mathf.Tau, 4).From(0f);
        }
        string icon = entry.CustomSeed != null ? "seed" : entry.Won ? "items/amulet" : "items/tomb";
        // 满榜时第十一条保留记录只显示图标，不标名次。
        int? rank = position < PlayerProgress.TableSize ? position : null;
        RecordNumber(row, icon, "Rank", rank, color);
        Caption(row, "Cause", Cause(entry)).AddThemeColorOverride("font_color", color);
        if (!entry.Won) RecordNumber(row, "stairs", "Depth", entry.Depth, color);
        RecordNumber(row, "items/" + HeroPreview.ClassIcon(entry.Hero), "Level", entry.Level, color);
    }

    private static void RecordNumber(Button row, string icon, string name, int? value, Color color)
    {
        // 行高会随记录数变化。数字随图标一起移动，中心始终比图标低一个逻辑像素。
        var image = row.GetNode<TextureRect>(name + "Icon");
        image.Texture = ArtTexture(icon);
        if (value is int number) RankingsView.Digits(image, name + "Number", number.ToString(), 5, HorizontalAlignment.Center, color);
    }

    private static string Cause(RankingEntry entry)
    {
        if (entry.Won) return Table("misc")["rankings$record.won"];
        if (entry.Cause.Contains("饥饿")) return T("actors.buffs.hunger.rankings_desc");
        if (entry.Cause.Contains("黏咕") || entry.Cause.Contains("粘咕")) return T("actors.mobs.goo.rankings_desc");
        if (entry.Cause.Contains("毒气")) return T("actors.blobs.toxicgas.rankings_desc");
        // 旧局只保存了中文死因。仅翻译能精确识别的怪物和状态。
        var names = Table("actors");
        foreach (var (key, name) in Table("actors", "zhs"))
        {
            if (name.Length == 0 || !key.EndsWith(".name", StringComparison.Ordinal)) continue;
            if (key.StartsWith("actors.mobs.", StringComparison.Ordinal) && entry.Cause.Contains($"被 {name} 击败"))
                return names.GetValueOrDefault(key[..^4] + "rankings_desc",
                    T("actors.mobs.mob.rankings_desc").Replace("%s", names.GetValueOrDefault(key, name)));
            if (key.StartsWith("actors.buffs.", StringComparison.Ordinal) && entry.Cause.Contains($"因{name}而倒下") &&
                names.TryGetValue(key[..^4] + "rankings_desc", out var cause)) return cause;
        }
        return entry.Cause.Length > 0 ? entry.Cause : Table("misc")["rankings$record.something"];
    }
}
