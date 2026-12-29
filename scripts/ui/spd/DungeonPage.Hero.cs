// SPD 4.0.3 (0fbf411d), StatusPane.update and Visual.tint. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.simulation.combat;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.simulation.buffs;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private sealed record Effect(string Name, BuffIcon Icon, string Description, string Value, string? Id = null, Color? CounterTint = null);

    private static Effect Status(string key, BuffIcon icon, string value = "", params int[] args)
    {
        string desc = HeroEffectText.Format(MenuWidgets.T(key + ".desc"), args);
        return new(MenuWidgets.TitleCase(MenuWidgets.T(key + ".name")), icon, desc, value);
    }

    private static IEnumerable<Effect> Effects(DungeonViewSnapshot snapshot)
    {
        var hero = snapshot.Hero;
        if (snapshot.IsFloorLocked)
            yield return Status("actors.buffs.lockedfloor", new("locked_floor")) with { Id = "LockedFloor" };
        if (!hero.PendingResurrection && hero.Warrior is { } state)
        {
            if (state.Shield > 0 || state.Cooldown > 0)
            {
                const string seal = "items.brokenseal$warriorshield.";
                bool active = state.Shield > 0;
                string description = active
                    ? HeroEffectText.Format(MenuWidgets.T(seal + "desc_active"), state.Shield, state.Cooldown)
                    : HeroEffectText.Format(MenuWidgets.T(seal + "desc_cooldown"), state.Cooldown);
                yield return new(MenuWidgets.T(seal + "name"), new("seal_shield", active ? Colors.White : new(.3f, .3f, .3f)),
                    description, (active ? state.Shield : state.Cooldown).ToString(), "WarriorShield");
            }
            if (state.Anger > 0)
                yield return Status("actors.hero.talent$provokedangertracker", new("weapon", new(1.43f, 1.43f, 1.43f)),
                    (state.Anger + 1).ToString(), state.Anger + 1) with { CounterTint = Colors.Green };
            if (state.ProjectileCooldown > 0)
                yield return Status("actors.hero.talent$improvisedprojectilecooldown", new("time", new(.15f, .2f, .5f)),
                    (state.ProjectileCooldown + 1).ToString(), state.ProjectileCooldown + 1);
            int rank = state.Rank(WarriorTalent.HoldFast);
            if (state.RestCell == hero.Cell && rank > 0)
                yield return Status("actors.buffs.holdfast", new("armor", new(1.9f, 2.4f, 3.25f)),
                    "", rank, rank * 2, 25 + rank * 25);
            if (state.FocusDamage > 0 || state.EmpowerHits > 0)
            {
                int hits = state.FocusDamage > 0 ? 1 : state.EmpowerHits;
                yield return Status("actors.buffs.physicalempower", new("upgrade", new(1, .5f, 0)),
                    hits.ToString(), state.FocusDamage + state.EmpowerDamage, hits) with { CounterTint = Colors.Green };
            }
        }
        if (hero.RootArmor > 0)
            yield return Status("plants.earthroot$armor", new("armor"), hero.RootArmor.ToString(),
                (snapshot.Depth + 5) / 2, hero.RootArmor) with { CounterTint = Colors.Green };
        if (hero.DeferredDamage > 0)
            yield return Status("items.armor.glyphs.viscosity$defereddamage", new("deferred"),
                hero.DeferredDamage.ToString(), hero.DeferredDamage) with { CounterTint = Colors.Red };
        if (hero.HungerStatus != HungerStatus.Satisfied)
        {
            bool starving = hero.HungerStatus == HungerStatus.Starving;
            string name = starving ? "starving" : "hungry";
            const string hunger = "actors.buffs.hunger.";
            yield return new(MenuWidgets.T(hunger + name), new(starving ? "starvation" : "hunger"),
                MenuWidgets.T(hunger + "desc_intro_" + name) + MenuWidgets.T(hunger + "desc"), "", "Hunger");
        }
        foreach (var item in new[] { hero.EquippedArtifact1, hero.EquippedArtifact2 })
        {
            if (item?.Artifact is not { } artifact) continue;
            int turns = (int)Math.Ceiling(artifact.Timer);
            if (artifact.Active && item.DefinitionId == ItemDefinitionId.TimekeepersHourglass)
                yield return Status("items.artifacts.timekeepershourglass$timefreeze", new("time", new(1, .5f, 0)),
                    ((int)(artifact.Timer + .001f)).ToString(), turns) with { CounterTint = Colors.Green };
            if (artifact.Active && item.DefinitionId == ItemDefinitionId.CloakOfShadows)
                yield return Status("items.artifacts.cloakofshadows$cloakstealth", new("invisible", new(.6f, .6f, .6f)),
                    turns.ToString(), turns) with { CounterTint = Colors.Green };
            if (artifact.Warning && item.DefinitionId == ItemDefinitionId.TalismanOfForesight)
                yield return Status("items.artifacts.talismanofforesight$foresight", new("foresight"));
        }
        foreach (var buff in hero.Buffs)
        {
            if (BuffIcon.For(buff) is not { } icon) continue;
            var (name, text) = HeroEffectText.Describe(buff);
            var tint = buff.Kind switch
            {
                BuffKind.Invulnerability or BuffKind.HeroDisguise or BuffKind.ShurikenCooldown => Colors.White,
                BuffKind.Drowsy or BuffKind.Illuminated or BuffKind.Enthralled => Colors.Red,
                _ => BuffRules.Negative(buff.Kind) ? Colors.Red : Colors.Green
            };
            yield return new(name, icon, text, HeroEffectText.Counter(buff), buff.Kind.ToString(), tint);
        }
        if (!hero.PendingResurrection && hero.Warrior is { Barrier: > 0 } barrier)
            yield return Status("actors.buffs.barrier", BuffIcon.Shield, barrier.Barrier.ToString(), barrier.Barrier)
                with { Id = "Barrier" };
    }

    private PackedScene? _effectTemplate;

    private void PopulateEffects(Control parent, DungeonViewSnapshot snapshot, bool compact)
    {
        // BuffIndicator 让后出现的状态排在已有图标右侧，受击触发护盾不会推走手指下的目标。
        var order = _buffBar.GetChildren().OfType<Button>().Select(b => b.GetMeta("effect_key").AsString()).ToArray();
        var effects = Effects(snapshot).OrderBy(e =>
        {
            int index = Array.IndexOf(order, e.Id ?? e.Name);
            return index < 0 ? int.MaxValue : index;
        }).ToArray();
        int gap = 1;
        if (compact)
        {
            float available = parent.GetParent<Control>().Size.X;
            gap = Math.Clamp((int)Math.Floor((available - 16 * effects.Length) / Math.Max(1, effects.Length - 1)), -6, 1);
            parent.AddThemeConstantOverride("separation", gap);
        }
        foreach (var old in parent.GetChildren())
        {
            if (compact && old is Button button && button.IsVisibleInTree() &&
                !effects.Any(e => (e.Id ?? e.Name) == button.GetMeta("effect_key").AsString()))
                FadeEffect(button.GetNode<TextureRect>("Glyph"));
            parent.RemoveChild(old);
            old.QueueFree();
        }
        var template = _effectTemplate ??= GD.Load<PackedScene>("res://scenes/ui/component/dungeon/effect.tscn");
        foreach (var effect in effects)
        {
            var button = template.Instantiate<Button>();
            if (effect.Id != null) button.Name = effect.Id;
            if (compact) button.SetMeta("effect_key", effect.Id ?? effect.Name);
            var icon = button.GetNode<TextureRect>("Glyph");
            icon.Texture = effect.Icon.Texture;
            icon.Modulate = effect.Icon.Tint;
            if (!compact)
            {
                button.MouseFilter = MouseFilterEnum.Pass;
                var name = button.GetNode<Label>("Name");
                SpdTypography.StyleLabel(name);
                name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
                name.Text = effect.Name;
            }
            parent.AddChild(button);
            if (compact && effect.Value.Length > 0)
            {
                // 加入树并设置位图字体后再测量，避免默认字体把多位数字挤出滚动区。
                var value = button.GetNode<Label>("Value");
                SpdTypography.ApplyBitmap(value);
                value.Text = effect.Value;
                var color = effect.CounterTint ?? (effect.Id is "WarriorShield" or "Barrier" ? Colors.Green : Colors.White);
                value.Modulate = new Color(color, .7f);
                float width = value.GetThemeFont("font").GetStringSize(effect.Value, fontSize: 8).X;
                float right = 16 + Math.Min(0, gap);
                float scale = width > right ? .5f : 1;
                value.Scale = Vector2.One * scale;
                value.Size = new(width, 8);
                value.Position = new(right - width * scale, 16 - 8 * scale);
            }
            button.TooltipText = effect.Name;
            button.Pressed += () =>
            {
                CancelAutoWalk();
                SpdUiAudio.PlayClick(this);
                var detail = GD.Load<PackedScene>("res://scenes/ui/panel/hero/effect_detail.tscn").Instantiate<Control>();
                var glyph = detail.GetNode<TextureRect>("Body/Header/Glyph");
                glyph.Texture = icon.Texture;
                glyph.Modulate = effect.Icon.Tint;
                var title = detail.GetNode<Label>("Body/Header/Title");
                SpdTypography.StyleDialogTitle(title);
                title.Text = effect.Name;
                var scroll = detail.GetNode<ScrollContainer>("Body/Scroll");
                var description = scroll.GetNode<Label>("Description");
                SpdTypography.StyleLabel(description);
                description.Text = effect.Description;
                // WndInfoBuff 的正文宽度为 120，沿用场景含边框的首选尺寸，窄屏再随可用空间收缩。
                float preferredWidth = detail.Size.X;
                var layer = MenuLayer.Open(this, "EffectDetail");
                layer.Mount(detail);
                void Resize()
                {
                    float maximum = Math.Max(28, MenuWidgets.DetailHeight(layer.Surface.Size) - 32);
                    scroll.CustomMinimumSize = new(0, Math.Min(maximum, description.GetMinimumSize().Y));
                    detail.Size = new(Math.Min(preferredWidth, layer.Surface.Size.X - 8), detail.GetCombinedMinimumSize().Y);
                    detail.Position = ((layer.Surface.Size - detail.Size) / 2).Round();
                }
                detail.MinimumSizeChanged += Resize;
                description.MinimumSizeChanged += Resize;
                layer.Surface.Resized += Resize;
                Resize();
            };
        }
    }

    private void FadeEffect(TextureRect glyph)
    {
        // 把退场副本放在滚动区外，放大时不被状态栏裁掉，也不挡住下一次点按。
        var ghost = new TextureRect
        {
            Texture = glyph.Texture, Modulate = new Color(glyph.Modulate, .6f),
            Size = glyph.Size, PivotOffset = glyph.Size / 2, MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _hud.AddChild(ghost);
        ghost.GlobalPosition = glyph.GlobalPosition;
        var tween = ghost.CreateTween().SetParallel();
        tween.TweenProperty(ghost, "scale", Vector2.One * 6, .6);
        tween.TweenProperty(ghost, "modulate:a", 0, .6);
        tween.Chain().TweenCallback(Callable.From(ghost.QueueFree));
    }

    private int _displayedExp, _displayedLevel;
    private float _warningPhase;
    private ShaderMaterial? _portraitTint;

    private void RefreshExperience(HeroSnapshot hero)
    {
        _displayedLevel = hero.Level;
        _displayedExp = hero.Exp;
        DrawExperience(hero.MaxExp);
    }

    private void DrawExperience(int max)
    {
        var ratio = Math.Clamp(_displayedExp / (float)Math.Max(1, max), 0f, 1f);
        _expBar.Size = new(StatusBarFullWidth * ratio, 7f);
        _expLabel.Text = $"{_displayedExp}/{max}";
        _levelBadge.Text = $"lv. {_displayedLevel}";
    }

    // 多个怪物先后死亡时在各自飘字时刻刷新，结束或跳过演出时用完整快照校准。
    private void GainDisplayedExperience(int amount)
    {
        _displayedExp += amount;
        int max = CombatRules.MaxExpForLevel(_displayedLevel);
        while (_displayedExp >= max)
        {
            if (_displayedLevel >= 30) { _displayedExp = 0; break; }
            _displayedExp -= max;
            max = CombatRules.MaxExpForLevel(++_displayedLevel);
        }
        DrawExperience(max);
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
        // 原版按实际生命值决定警示，不把护盾计入阈值。低血量期间暂停天赋闪烁。
        float amount = .5f;
        var color = Colors.Black;
        if (_portraitHealth is > 0 and < .334f)
        {
            _warningPhase = (_warningPhase + 5 * delta * (.4f - _portraitHealth)) % 1f;
            color.R = .4f + .4f * Mathf.PingPong(_warningPhase * 2, 1);
        }
        else if (_portraitHealth > 0 && _talentBlink > .33f)
        {
            _talentBlink = Math.Max(0, _talentBlink - delta);
            amount = .5f * Mathf.Abs(Mathf.Cos(_talentBlink * Mathf.Pi * 1.5f));
            color = Colors.Yellow;
        }
        else if (_portraitHealth > 0)
        {
            if (_avatarRect.Material != null) _avatarRect.Material = null;
            return;
        }
        _portraitTint ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://resource/shaders/noosa_color.gdshader") };
        if (_avatarRect.Material != _portraitTint) _avatarRect.Material = _portraitTint;
        float factor = 1 - amount;
        _portraitTint.SetShaderParameter("color_mul", new Vector4(factor, factor, factor, 1));
        _portraitTint.SetShaderParameter("color_add", new Vector4(color.R * amount, color.G * amount, 0, 0));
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
                tab.Size = new(44, selected ? 25 : 23);
                var icon = tab.GetNode<TextureRect>("Glyph");
                // 三枚图标的原始尺寸各异，统一压成 14×14 会使柱条和箭头变形。
                icon.Size = icon.Texture.GetSize();
                icon.Position = ((tab.Size - icon.Size) / 2).Round();
                icon.Modulate = selected ? Colors.White : Colors.White.Darkened(.4f);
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
        Stat("Experience", "exp", _expLabel.Text);
        Stat("Gold", "gold", RunDetails.Collected(hero.GoldCollected, hero.IncompleteGoldHistory));
        Stat("Depth", "depth", _deepest.ToString());
        stats.GetNode<Label>("SeedTitle").Text = StatText(hero.CustomSeed == null ? "dungeon_seed" : "custom_seed");
        RunDetails.Seed(stats.GetNode<Label>("Seed"), _seed, hero.CustomSeed, stats.GetNode<Label>("SeedTitle"));
        // 长种子会改用小字号，先确定字号和字体，再计算各行标题的字距。
        foreach (var field in stats.GetChildren().OfType<Label>())
        {
            if (field == title) continue;
            SpdTypography.StyleLabel(field);
            if (field.Name.ToString().EndsWith("Title", StringComparison.Ordinal))
                field.Size = new(SpdTypography.CaptionWidth(field), field.Size.Y);
        }
        stats.GetNode<Button>("Info").Pressed += () => HeroPreview.Open(this, definition.Id);
        stats.GetNode<Button>("Scroll").Pressed += () => MenuLayer.Open(this).Detail(
            MenuWidgets.Local("冒险记录", "冒險記錄", "Adventure log"), "icons/scroll_grey",
            string.Join("\n", AdventureText.Read(snapshot).Select(line => line.Text)), story: true);
        SpdTypography.StyleDialogTitle(talents.GetNode<Label>("Tier1/TierName"));
        SpdTypography.StyleDialogTitle(talents.GetNode<Label>("Tier2/TierName"));
        SpdTypography.StyleLabel(talents.GetNode<Label>("Lock/Hint"));
        _openTalents = talents;
        talents.TreeExiting += () =>
        {
            if (_openTalents == talents) _openTalents = null;
        };
        RefreshOpenTalents(snapshot);
        PopulateEffects(effects.GetNode<Control>("Rows"), snapshot, false);
        Select(_lastHeroPage);
    }

    private Control? _openTalents;

    private void RefreshOpenTalents(DungeonViewSnapshot snapshot)
    {
        if (_openTalents is not { } panel) return;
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
                HeroPreview.BindHeroTier(this, line, hero.HeroClassId, tier);
                continue;
            }

            int points = state.Available(hero.Level, tier);
            var slots = Enum.GetValues<WarriorTalent>().Where(t => WarriorState.Tier(t) == tier).ToArray();
            int used = slots.Sum(t => state.Ranks.GetValueOrDefault(t));
            var stars = panel.GetNode<Control>($"Tier{tier}/Stars");
            ShowPoints(stars, tier == 1 ? 5 : 6, !state.CanInspire(tier), points, used);
            if (points > 0)
            {
                int selected = tier;
                var shuffle = MenuWidgets.Btn(line, "Shuffle" + tier, "", 104, -15, 16, 14, () =>
                {
                    if (CanTrain(snapshot, panel)) OpenRandomTalents(snapshot, panel, selected, points);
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
                    MenuWidgets.Put(button, new ColorRect { MouseFilter = MouseFilterEnum.Ignore, Color = SpdUiAtlas.TitleGold },
                        2 + 8 * pip, 20, 7, 4);
                var key = "actors.hero.talent." + id;
                var title = MenuWidgets.T(key + ".title") + (rank > 0 ? $" +{rank}" : "");
                button.TooltipText = title;
                button.Pressed += () =>
                {
                    if (!CanTrain(snapshot, panel)) return;
                    SpdUiAudio.PlayClick(button);
                    var description = MenuWidgets.T(key + ".desc");
                    if (replacement != null && MenuWidgets.Table("actors").TryGetValue(key + ".meta_desc", out var extra))
                        description += "\n\n" + extra;
                    HeroIntent? train = rank < 2 && points > 0 ? HeroIntent.Train(talent, rank) : null;
                    OpenTalentDetail(snapshot, panel, title, id, description, train);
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

    private bool CanTrain(DungeonViewSnapshot snapshot, Control panel) =>
        ReferenceEquals(snapshot, _latestSnapshot) && _openTalents == panel && panel.IsVisibleInTree()
        && !_inFlightIntentRequestId.HasValue;

    private void ConfirmTraining(MenuLayer detail, DungeonViewSnapshot snapshot, Control panel, HeroIntent intent)
    {
        if (detail.IsQueuedForDeletion()) return;
        detail.Close();
        if (CanTrain(snapshot, panel)) DispatchHeroIntent(intent);
    }

    private void OpenRandomTalents(DungeonViewSnapshot snapshot, Control panel, int tier, int points)
    {
        var detail = MenuLayer.Open(this, "RandomTalents");
        static string Message(string key) => MenuWidgets.T("ui.talentspane.random_" + key);
        detail.Detail(Message("title"), "shuffle", Message("sure"), width: 156, footer: rows =>
        {
            void Choice(string name, string key, Action press) =>
                MenuWidgets.Btn(MenuWidgets.Row(rows, 19), name, Message(key), 0, 0, 144, 18, press, "red_button");
            void Apply(bool all) => ConfirmTraining(detail, snapshot, panel, HeroIntent.TrainRandom(tier, points, all));
            Choice("ShuffleAll", "yes", () => Apply(true));
            Choice("ShuffleOne", "one", () => Apply(false));
            Choice("ShuffleLater", "no", detail.Close);
        });
    }

    private void OpenTalentDetail(DungeonViewSnapshot snapshot, Control panel, string title, string id,
        string description, HeroIntent? train)
    {
        var detail = MenuLayer.Open(this, "TalentDetail");
        detail.Detail(title, "talents/" + id, description, footer: rows =>
        {
            if (train is not { } intent) return;
            var button = MenuWidgets.Btn(MenuWidgets.Row(rows, 19), "TrainTalent", "", 0, 0, 120, 18,
                () => ConfirmTraining(detail, snapshot, panel, intent), "red_button");
            string caption = MenuWidgets.T("windows.wndinfotalent.upgrade");
            var font = SpdTypography.DialogFont(9);
            int w = Math.Min(102, 2 + Mathf.CeilToInt(font.GetStringSize(caption, fontSize: 9).X));
            int left = (120 - w - 15) / 2;
            MenuWidgets.Art(button, "talent", left, 2, 13);
            MenuWidgets.Text(button, caption, left + 15, 0, w, 18, font: font);
        });
    }
}
