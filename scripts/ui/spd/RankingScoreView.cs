// SPD 4.0.3 (0fbf411d), RankingsScene, WndRanking and WndScoreBreakdown. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya, Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.persistence;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class RankingScoreView : Panel
{
    private const string Breakdown = "windows.wndscorebreakdown.";
    private const HorizontalAlignment Left = HorizontalAlignment.Left;
    private const HorizontalAlignment Right = HorizontalAlignment.Right;

    internal void Bind(RankingEntry entry)
    {
        var panel = this;
        var rows = Rows(panel.GetNode<ScrollContainer>("Scores"));
        Caption(panel, "Header/Title", T(Breakdown + "title"));
        void Line(string key, int value, bool description = true)
        {
            var row = Row(rows, 10);
            Text(row, T(Breakdown + key + (description ? "_title" : "")), 0, 0, 78, 10, 7, null, Left);
            Text(row, value.ToString(), 78, 0, 33, 10, 7, null, Right).Name = "Points_" + key;
            if (!description) return;
            var label = Rich(rows, T(Breakdown + key + "_desc"));
            label.AddThemeFontSizeOverride("normal_font_size", 6);
            label.Modulate = Colors.LightGray;
        }
        Line("progress", entry.Progress);
        Line("treasure", entry.Treasure);
        Line("explore", entry.Exploration);
        Line("bosses", entry.Boss);
        Line("quests", entry.Quest);
        if (entry.Won) Line("win_multiplier", 2, false);
        Text(panel, T(Breakdown + "total"), 6, 135, 78, 11, 8, null, Left);
        Text(panel, entry.Score.ToString(), 84, 135, 33, 11, 8, null, Right).Name = "Points_total";
    }
}
