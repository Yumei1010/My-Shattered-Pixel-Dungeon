// SPD 4.0.3 (0fbf411d), RankingsScene, WndRanking and WndScoreBreakdown. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya, Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.persistence;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class RankingStatsView : Control
{
    private const string Stats = "windows.wndranking$statstab.";
    [Signal] public delegate void ScoreRequestedEventHandler();

    internal void Bind(RankingEntry entry, RankingDetails details)
    {
        var sheet = this;
        var hero = SpdHeroCatalog.All.First(h => h.Id == entry.Hero);
        sheet.GetNode<TextureRect>("Hero").Texture = SpdHeroCatalog.GetHudAvatar(hero);
        string title = T(Stats + "title").Replace("%1$d", entry.Level.ToString())
            .Replace("%2$s", T("actors.hero.heroclass." + entry.Hero));
        FitTitle(sheet.GetNode<Label>("Title"), title.ToUpperInvariant());
        Caption(sheet, "Date", entry.Date.ToString("yyyy-MM-dd"));
        Caption(sheet, "Version", "v4.0.3");
        Label Stat(int y, string key, string value)
        {
            var color = key == "custom_seed" ? SpdUiAtlas.TitleGold : Colors.White;
            var row = UiScenes.Add<Control>(sheet, "component/rankings/stat");
            row.Position = new(0, y);
            Caption(row, "Name", T(Stats + key).Trim('_')).AddThemeColorOverride("font_color", color);
            var field = Caption(row, "Value", value);
            field.AddThemeColorOverride("font_color", color);
            field.Name = "Stat_" + key;
            return field;
        }
        Stat(27, "score", entry.Score.ToString());
        BindButton(sheet.GetNode<Button>("ScoreButton"), () => EmitSignal(SignalName.ScoreRequested));
        Stat(36, "str", RunDetails.Strength(details.Strength, details.EffectiveStrength));
        Stat(45, "duration", details.Duration.ToString());
        Stat(54, "depth", entry.Depth.ToString());
        RunDetails.Seed(Stat(63, entry.CustomSeed == null ? "seed" : "custom_seed", ""), entry.Seed, entry.CustomSeed);
        Stat(76, "enemies", RunDetails.Collected(details.Kills, details.PartialTotals));
        Stat(85, "gold", RunDetails.Collected(entry.Gold, details.PartialGold));
        Stat(94, "food", RunDetails.Collected(details.Food, details.PartialTotals));
        Stat(103, "alchemy", RunDetails.Collected(details.Crafted, details.PartialTotals));
    }
}
