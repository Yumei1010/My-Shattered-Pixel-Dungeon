// SPD 4.0.3 (0fbf411d), StatusPane.update and Visual.tint. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.simulation.combat;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class TalentsView : VBoxContainer
{
    [Signal] public delegate void ShuffleRequestedEventHandler(int tier, int points);
    [Signal] public delegate void TalentRequestedEventHandler(int talent, int rank, int points, string title, string id, string description);
    private int _revision;

    internal void Refresh(Control host, DungeonViewSnapshot snapshot)
    {
        var panel = this;
        _revision++;
        var hero = snapshot.Hero;
        bool second = hero.Level >= 6;
        panel.GetNode<Control>("Tier2").Visible = panel.GetNode<Control>("Line2").Visible = second;
        panel.GetNode<Label>("Lock/Hint").Text = MenuWidgets.T(second ? "ui.talentspane.unlock_tier3" : "ui.talentspane.unlock_tier2");
        for (int tier = 1; tier <= (second ? 2 : 1); tier++)
        {
            panel.GetNode<Label>($"Tier{tier}/TierName").Text = HeroPreview.TierTitle(tier);
            var line = panel.GetNode<Control>($"Line{tier}");
            foreach (var old in line.GetChildren().OfType<BaseButton>())
            {
                line.RemoveChild(old);
                old.QueueFree();
            }
            if (hero.HeroClassId != "warrior" || hero.Warrior is not { } state)
            {
                HeroPreview.BindHeroTier(host, line, hero.HeroClassId, tier);
                continue;
            }

            int points = state.Available(hero.Level, tier);
            var slots = Enum.GetValues<WarriorTalent>().Where(t => WarriorState.Tier(t) == tier).ToArray();
            int used = slots.Sum(t => state.Ranks.GetValueOrDefault(t));
            var stars = panel.GetNode<Control>($"Tier{tier}/Stars");
            ShowPoints(stars, tier == 1 ? 5 : 6, !state.CanInspire(tier), points, used);
            if (points > 0)
            {
                int selected = tier, shuffleOwner = _revision;
                var shuffle = MenuWidgets.Btn(line, "Shuffle" + tier, "", 104, -15, 16, 14, () =>
                {
                    if (shuffleOwner == _revision) EmitSignal(SignalName.ShuffleRequested, selected, points);
                }, "");
                MenuWidgets.Art(shuffle, "shuffle", 0, 0, 15);
                shuffle.TooltipText = MenuWidgets.T("ui.talentspane.random_title");
            }
            for (int i = 0; i < slots.Length; i++)
            {
                var talent = slots[i];
                int rank = state.Ranks.GetValueOrDefault(talent);
                string? replacement = state.Replacements?.GetValueOrDefault(talent);
                var id = replacement ?? System.Text.Json.JsonNamingPolicy.SnakeCaseLower.ConvertName(talent.ToString());
                var button = HeroPreview.AddTalentButton(line, i, slots.Length, tier, id, "talents/" + id);
                for (int pip = 0; pip < rank; pip++)
                    MenuWidgets.Divider(button, 2 + 8 * pip, 20, 7, 4).Color = SpdUiAtlas.TitleGold;
                var key = "actors.hero.talent." + id;
                var title = MenuWidgets.T(key + ".title") + (rank > 0 ? $" +{rank}" : "");
                button.TooltipText = title;
                int revision = _revision;
                button.Pressed += () =>
                {
                    if (revision != _revision || button.IsQueuedForDeletion() || !button.IsVisibleInTree()) return;
                    SpdUiAudio.PlayClick(button);
                    var description = MenuWidgets.T(key + ".desc");
                    if (replacement != null && MenuWidgets.Table("actors").TryGetValue(key + ".meta_desc", out var extra))
                        description += "\n\n" + extra;
                    EmitSignal(SignalName.TalentRequested, (int)talent, rank, points, title, id, description);
                };
            }
        }
    }

    private static void ShowPoints(Control stars, int regular, bool inspired, int available, int used)
    {
        foreach (var old in stars.GetChildren())
        {
            stars.RemoveChild(old);
            old.QueueFree();
        }
        stars.CustomMinimumSize = new(regular * 6, inspired ? 12 : 6);
        for (int i = 0; i < regular + (inspired ? 2 : 0); i++)
        {
            var star = MenuWidgets.Art(stars, "specks/star", i % regular * 6, i / regular * 6, 7);
            star.Name = "Point" + i;
            if (i >= available)
                star.Modulate = i < available + used ? new Color(.75f, .75f, .75f) : new Color(.10f, .10f, .10f);
        }
    }
}
