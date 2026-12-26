using Godot;
using MyShatteredPixelDungeon.scripts.model.dungeon;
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

    private PackedScene? _effectTemplate;

    private void RefreshHeroBuffBar(HeroSnapshot hero) => PopulateEffects(_buffBar, hero, true);

    private void PopulateEffects(Control parent, HeroSnapshot hero, bool compact)
    {
        foreach (var old in parent.GetChildren())
        {
            parent.RemoveChild(old);
            old.QueueFree();
        }
        var template = _effectTemplate ??= GD.Load<PackedScene>("res://scenes/ui/component/dungeon/effect.tscn");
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

    private int _lastHeroPage;
    private float _talentBlink;

    private void UpdateTalentHint(DungeonViewSnapshot? before, DungeonViewSnapshot after, bool enter)
    {
        var hero = after.Hero;
        if (hero.Warrior is not { } talents || hero.HeroClassId != "warrior" ||
            talents.Available(hero.Level, 1) + talents.Available(hero.Level, 2) <= 0)
        {
            _talentBlink = 0;
            _avatarRect.SelfModulate = Colors.White;
            return;
        }
        if (!enter && !(before?.Hero.Level < hero.Level)) return;
        _lastHeroPage = 1;
        _talentBlink = 10;
    }

    private void AnimateTalentHint(float delta)
    {
        if (_talentBlink <= 0) return;
        _talentBlink = Math.Max(0, _talentBlink - delta);
        float yellow = _talentBlink > .33f ? .5f * Mathf.Abs(Mathf.Cos(_talentBlink * Mathf.Pi * 1.5f)) : 0;
        _avatarRect.SelfModulate = new Color(1 + yellow, 1 + yellow, 1 - yellow);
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
        int current = _lastHeroPage;
        void Select(int index)
        {
            _lastHeroPage = current = index;
            if (index == 1)
            {
                _talentBlink = 0;
                _avatarRect.SelfModulate = Colors.White;
            }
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
        var layer = MenuLayer.Open(this, "HeroMenuLayer");
        layer.Mount(menu, () => Select((current + 1) % pages.Length));
        layer.HandleKey = key =>
        {
            if (key != Key.H) return false;
            layer.Close();
            return true;
        };
        for (int i = 0; i < pages.Length; i++)
        {
            int index = i;
            menu.GetNode<Button>(pages[i].Name + "Tab").Pressed += () => Select(index);
        }
        stats.GetNode<TextureRect>("Avatar").Texture = _avatarRect.Texture;
        string StatText(string key) => MenuWidgets.T("windows.wndhero$statstab." + key).Trim('_');
        var level = StatText("title").Replace("%1$d", hero.Level.ToString())
            .Replace("%2$s", MenuWidgets.T("actors.hero.heroclass." + definition.Id));
        var title = stats.GetNode<Label>("Name");
        title.Text = hero.NameZh == definition.TitleZh ? level : $"{hero.NameZh}\n{level}";
        void Stat(string id, string key, string value)
        {
            stats.GetNode<Label>(id + "Title").Text = StatText(key);
            stats.GetNode<Label>(id).Text = value;
        }
        Stat("Strength", "str", RunDetails.Strength(hero.Strength, hero.EffectiveStrength));
        Stat("Health", "health", RunDetails.Health(hero.Hp, hero.MaxHp, hero.Vitals.Shield));
        Stat("Experience", "exp", _expLabel.Text);
        Stat("Gold", "gold", RunDetails.Collected(hero.GoldCollected, hero.IncompleteGoldHistory));
        Stat("Depth", "depth", _deepest.ToString());
        stats.GetNode<Label>("SeedTitle").Text = StatText(hero.CustomSeed == null ? "dungeon_seed" : "custom_seed");
        RunDetails.Seed(stats.GetNode<Label>("Seed"), _seed, hero.CustomSeed);
        foreach (var titleLabel in stats.GetChildren().OfType<Label>().Where(l => l.Name.ToString().EndsWith("Title", StringComparison.Ordinal)))
            titleLabel.Size = new(SpdTypography.CaptionWidth(titleLabel), titleLabel.Size.Y);
        stats.GetNode<Button>("Info").Pressed += () => HeroPreview.Open(this, definition.Id);
        stats.GetNode<Button>("Scroll").Pressed += () => MenuLayer.Open(this).Detail(
            MenuWidgets.Local("冒险记录", "冒險記錄", "Adventure log"), "icons/scroll_grey",
            string.Join("\n", AdventureText.Read(snapshot).Select(line => line.Text)), story: true);
        _openTalents = talents;
        talents.TreeExiting += () =>
        {
            if (_openTalents == talents) _openTalents = null;
        };
        RefreshOpenTalents(snapshot);
        PopulateEffects(effects.GetNode<Control>("Rows"), hero, false);
        Select(_lastHeroPage);
    }

    private Control? _openTalents;

    private void RefreshOpenTalents(DungeonViewSnapshot snapshot)
    {
        if (_openTalents is not { } panel) return;
        var hero = snapshot.Hero;
        bool second = hero.Level >= 6;
        panel.GetNode<Control>("Tier2").Visible = panel.GetNode<Control>("Line2").Visible = second;
        if (second) panel.GetNode<Label>("Lock/Hint").Text = "击败第二个Boss以解锁更多天赋";
        for (int tier = 1; tier <= (second ? 2 : 1); tier++)
        {
            var line = panel.GetNode<Control>($"Line{tier}");
            foreach (var old in line.GetChildren())
            {
                line.RemoveChild(old);
                old.QueueFree();
            }
            if (hero.HeroClassId != "warrior" || hero.Warrior is not { } state)
            {
                HeroPreview.BindHeroTier(this, line, hero.HeroClassId, tier);
                continue;
            }

            int points = state.Available(hero.Level, tier);
            var stars = panel.GetNode<Label>($"Tier{tier}/Stars");
            stars.Text = $"★ × {points}";
            stars.AddThemeColorOverride("font_color", points > 0 ? SpdUiAtlas.TitleGold : Colors.Gray);
            var slots = Enum.GetValues<WarriorTalent>().Where(t => WarriorState.Tier(t) == tier).ToArray();
            for (int i = 0; i < slots.Length; i++)
            {
                var talent = slots[i];
                int rank = state.Ranks.GetValueOrDefault(talent);
                string? replacement = state.Replacements?.GetValueOrDefault(talent);
                var id = replacement ?? System.Text.Json.JsonNamingPolicy.SnakeCaseLower.ConvertName(talent.ToString());
                var button = HeroPreview.AddTalentButton(line, i, slots.Length, tier, id, "talents/" + id);
                for (int pip = 0; pip < rank; pip++)
                    MenuWidgets.Put(button, new ColorRect { MouseFilter = MouseFilterEnum.Ignore, Color = SpdUiAtlas.TitleGold },
                        2 + 8 * pip, 20, 7, 4);
                var key = "actors.hero.talent." + id;
                var title = MenuWidgets.T(key + ".title") + (rank > 0 ? $" +{rank}" : "");
                button.TooltipText = title;
                button.Pressed += () =>
                {
                    if (_inFlightIntentRequestId.HasValue || !ReferenceEquals(snapshot, _latestSnapshot)) return;
                    SpdUiAudio.PlayClick(button);
                    var description = MenuWidgets.T(key + ".desc");
                    if (replacement != null && MenuWidgets.Table("actors").TryGetValue(key + ".meta_desc", out var extra))
                        description += "\n\n" + extra;
                    HeroIntent? train = rank < 2 && points > 0 ? HeroIntent.Train(talent, rank) : null;
                    OpenTalentDetail(snapshot, title, id, description, train);
                };
            }
        }
    }

    private void OpenTalentDetail(DungeonViewSnapshot snapshot, string title, string id, string description, HeroIntent? train)
    {
        var detail = MenuLayer.Open(this, "TalentDetail");
        detail.Detail(title, "talents/" + id, description, footer: rows =>
        {
            if (train is not { } intent) return;
            MenuWidgets.Btn(MenuWidgets.Row(rows, 19), "TrainTalent", MenuWidgets.T("windows.wndinfotalent.upgrade"),
                0, 0, 116, 18, () =>
                {
                    if (detail.IsQueuedForDeletion()) return;
                    detail.Close();
                    if (ReferenceEquals(snapshot, _latestSnapshot)) DispatchHeroIntent(intent);
                });
        });
    }
}
