// SPD 4.0.3 (0fbf411d), StatusPane.update and Visual.tint. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.simulation.combat;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class HeroStatsView : Control
{
    [Signal] public delegate void InfoRequestedEventHandler();
    [Signal] public delegate void LogRequestedEventHandler();

    internal void Bind(HeroSnapshot hero, SpdHeroDefinition definition, Texture2D avatar, string experience, int deepest, long? seed)
    {
        var stats = this;
        stats.GetNode<TextureRect>("Avatar").Texture = avatar;
        string StatText(string key) => MenuWidgets.T("windows.wndhero$statstab." + key).Trim('_');
        var level = StatText("title").Replace("%1$d", hero.Level.ToString())
            .Replace("%2$s", MenuWidgets.T("actors.hero.heroclass." + definition.Id));
        var title = stats.GetNode<Label>("Name");
        SpdTypography.StyleDialogTitle(title);
        title.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        title.Text = (hero.NameZh == definition.TitleZh ? level : $"{hero.NameZh}\n{level}").ToUpperInvariant();
        void Stat(string id, string key, string value)
        {
            stats.GetNode<Label>(id + "Title").Text = StatText(key);
            stats.GetNode<Label>(id).Text = value;
        }
        Stat("Strength", "str", RunDetails.Strength(hero.Strength, hero.EffectiveStrength));
        Stat("Health", "health", RunDetails.Health(hero.Hp, hero.MaxHp, hero.Vitals.Shield));
        Stat("Experience", "exp", experience);
        Stat("Gold", "gold", RunDetails.Collected(hero.GoldCollected, hero.IncompleteGoldHistory));
        Stat("Depth", "depth", deepest.ToString());
        stats.GetNode<Label>("SeedTitle").Text = StatText(hero.CustomSeed == null ? "dungeon_seed" : "custom_seed");
        RunDetails.Seed(stats.GetNode<Label>("Seed"), seed, hero.CustomSeed, stats.GetNode<Label>("SeedTitle"));
        // 长种子会改用小字号，先确定字号和字体，再计算各行标题的字距。
        foreach (var field in stats.GetChildren().OfType<Label>())
        {
            if (field == title) continue;
            SpdTypography.StyleLabel(field);
            if (field.Name.ToString().EndsWith("Title", StringComparison.Ordinal))
                field.Size = new(SpdTypography.CaptionWidth(field), field.Size.Y);
        }
        GetNode<Button>("Info").Pressed += () => EmitSignal(SignalName.InfoRequested);
        GetNode<Button>("Scroll").Pressed += () => EmitSignal(SignalName.LogRequested);
    }
}
