using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.simulation.buffs;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private sealed record Effect(string Name, Texture2D Icon, Color Tint, string Description, string Value);

    private static IEnumerable<Effect> Effects(HeroSnapshot hero)
    {
        if (hero.HungerStatus != HungerStatus.Satisfied)
        {
            bool starving = hero.HungerStatus == HungerStatus.Starving;
            yield return new(starving ? "饥肠辘辘" : "饥饿", SpdUiAtlas.GetHungerBuffIcon(hero.HungerStatus),
                Colors.White, (starving ? "停止自然回血并持续损失生命，请尽快进食。" : "你开始感到饥饿，记得及时进食。")
                + $"\n\n饥饿值 {hero.HungerLevel}/{hero.HungerStarvingThreshold}", "");
        }
        foreach (var buff in hero.Buffs)
            yield return new(buff.NameZh, SpdUiAtlas.GetBuffIcon(buff.Kind), SpdUiAtlas.GetBuffTint(buff.Kind),
                buff.DescriptionZh, Math.Ceiling(buff.Remaining).ToString());
    }

    private void RefreshHeroBuffBar(HeroSnapshot hero) => PopulateEffects(_buffBar, hero, true);

    private void PopulateEffects(Control parent, HeroSnapshot hero, bool compact)
    {
        foreach (var old in parent.GetChildren())
        {
            parent.RemoveChild(old);
            old.QueueFree();
        }
        var template = GD.Load<PackedScene>("res://scenes/ui/component/dungeon/effect.tscn");
        foreach (var effect in Effects(hero))
        {
            var button = template.Instantiate<Button>();
            var icon = button.GetNode<TextureRect>("Glyph");
            icon.Texture = effect.Icon;
            icon.Modulate = effect.Tint;
            button.GetNode<Label>("Name").Text = compact ? "" : effect.Name;
            button.GetNode<Label>("Value").Text = compact ? effect.Value : "";
            button.TooltipText = effect.Name;
            button.Pressed += () =>
            {
                CancelAutoWalk();
                SpdUiAudio.PlayClick(this);
                var detail = GD.Load<PackedScene>("res://scenes/ui/panel/hero/effect_detail.tscn").Instantiate<Control>();
                var glyph = detail.GetNode<TextureRect>("Body/Header/Glyph");
                glyph.Texture = effect.Icon;
                glyph.Modulate = effect.Tint;
                detail.GetNode<Label>("Body/Header/Title").Text = effect.Name;
                detail.GetNode<Label>("Body/Description").Text = effect.Description;
                MenuLayer.Open(this, "EffectDetail").Mount(detail);
            };
            parent.AddChild(button);
        }
    }

    private void OpenHeroStatusModal()
    {
        if (_latestSnapshot is not { } snapshot || HasModalOpen() || _inFlightIntentRequestId.HasValue) return;
        CancelAutoWalk();
        SpdUiAudio.PlayClick(this);
        var hero = snapshot.Hero;
        var definition = SpdHeroCatalog.All.First(h => h.Id == hero.HeroClassId);
        var menu = GD.Load<PackedScene>("res://scenes/ui/menu/hero_menu/hero_menu.tscn").Instantiate<Control>();
        var stats = menu.GetNode<Control>("Stats");
        var talents = menu.GetNode<Control>("Talents");
        var effects = menu.GetNode<Control>("Effects");
        Control[] pages = [stats, talents, effects];
        int current = 0;
        void Select(int index)
        {
            current = index;
            for (int i = 0; i < pages.Length; i++)
            {
                bool selected = index == i;
                pages[i].Visible = selected;
                var tab = menu.GetNode<Button>(pages[i].Name + "Tab");
                MenuWidgets.Skin(tab, selected ? "tab_selected" : "tab_unselected");
                tab.Size = new(44, selected ? 26 : 23);
                var icon = tab.GetNode<TextureRect>("Glyph");
                icon.Position = ((tab.Size - icon.Size) / 2).Round();
                icon.Modulate = selected ? Colors.White : Colors.Gray;
            }
        }
        MenuLayer.Open(this, "HeroMenuLayer").Mount(menu, () => Select((current + 1) % pages.Length));
        for (int i = 0; i < pages.Length; i++)
        {
            int index = i;
            menu.GetNode<Button>(pages[i].Name + "Tab").Pressed += () => Select(index);
        }
        stats.GetNode<TextureRect>("Avatar").Texture = _avatarRect.Texture;
        var level = $"{hero.Level}级{definition.TitleZh}";
        var title = stats.GetNode<Label>("Name");
        title.Text = hero.NameZh == definition.TitleZh ? level : $"{hero.NameZh}\n{level}";
        var delta = hero.EffectiveStrength - hero.Strength;
        stats.GetNode<Label>("Strength").Text = delta == 0 ? hero.Strength.ToString() : $"{hero.Strength} {delta:+0;-0}";
        stats.GetNode<Label>("Health").Text = _hpLabel.Text;
        stats.GetNode<Label>("Experience").Text = _expLabel.Text;
        stats.GetNode<Label>("Gold").Text = hero.Gold.ToString();
        stats.GetNode<Label>("Depth").Text = _deepest.ToString();
        var seed = stats.GetNode<Label>("Seed");
        seed.Text = _seed?.ToString() ?? "—";
        seed.TooltipText = seed.Text;
        if (seed.Text.Length > 11)
        {
            seed.AddThemeFontSizeOverride("font_size", 5);
            seed.AutowrapMode = TextServer.AutowrapMode.Arbitrary;
        }
        stats.GetNode<Button>("Info").Pressed += () => HeroPreview.Open(this, definition.Id);
        stats.GetNode<Button>("Scroll").Pressed += () => MenuLayer.Open(this).Detail("冒险记录", "icons/scroll_grey",
            string.Join("\n", snapshot.RecentLogs), story: true);
        HeroPreview.BindHeroTier(this, talents.GetNode<Control>("Line1"), definition.Id, 1);
        bool second = hero.Level >= 6;
        talents.GetNode<Control>("Tier2").Visible = talents.GetNode<Control>("Line2").Visible = second;
        if (second)
        {
            HeroPreview.BindHeroTier(this, talents.GetNode<Control>("Line2"), definition.Id, 2);
            talents.GetNode<Label>("Lock/Hint").Text = "击败第二个Boss以解锁更多天赋";
        }
        PopulateEffects(effects.GetNode<Control>("Rows"), hero, false);
        Select(0);
    }
}
