using Godot;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.events;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using static MyShatteredPixelDungeon.scripts.ui.spd.SaveWidgets;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class SavedRunView : PanelContainer
{
    [Signal] public delegate void ContinueRequestedEventHandler();
    [Signal] public delegate void DeleteRequestedEventHandler();

    internal void Bind(SaveSlotSummary save, SpdHeroDefinition hero)
    {
        GetNode<TextureRect>("%Portrait").Texture = SpdHeroCatalog.GetHudAvatar(hero);
        var name = GetNode<Label>("%Name");
        name.Visible = save.HeroNameZh != hero.TitleZh;
        name.Text = save.HeroNameZh;
        GetNode<Label>("%ClassLevel").Text = SaveText("title")
            .Replace("%1$d", save.HeroLevel.ToString()).Replace("%2$s", T("actors.hero.heroclass." + hero.Id)).ToUpperInvariant();
        void Stat(string name, string key, string value)
        {
            var label = GetNode<Label>("%" + name + "Title");
            label.Text = SaveText(key).Trim('_');
            GetNode<Label>("%" + name).Text = value;
        }
        Stat("Strength", "str", RunDetails.Strength(save.BaseStrength, save.Strength));
        Stat("Health", "health", RunDetails.Health(save.Hp, save.MaxHp, save.Shield));
        Stat("Experience", "exp", $"{save.Exp}/{save.MaxExp}");
        Stat("Gold", "gold", RunDetails.Collected(save.GoldCollected, save.IncompleteGoldHistory));
        Stat("Deepest", "depth", save.DeepestDepth.ToString());
        GetNode<Label>("%SeedTitle").Text = SaveText(save.CustomSeed == null ? "dungeon_seed" : "custom_seed").Trim('_');
        RunDetails.Seed(GetNode<Label>("%Seed"), save.Seed, save.CustomSeed, GetNode<Label>("%SeedTitle"));
        BindAction(this, "ContinueSavedRunButton", () => EmitSignal(SignalName.ContinueRequested), SaveText("continue"));
        BindAction(this, "DeleteSavedRunButton", () => EmitSignal(SignalName.DeleteRequested), SaveText("erase"));
        StyleSaveText(this);
    }

    internal void DisableActions()
    {
        GetNode<Button>("%ContinueSavedRunButton").Disabled = true;
        GetNode<Button>("%DeleteSavedRunButton").Disabled = true;
    }
}
