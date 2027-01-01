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
    internal sealed record Effect(string Name, BuffIcon Icon, string Description, string Value, string? Id = null, Color? CounterTint = null);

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
            var button = template.Instantiate<EffectView>();
            if (effect.Id != null) button.Name = effect.Id;
            parent.AddChild(button);
            button.Bind(effect, compact, gap);
            button.InspectRequested += () =>
            {
                if (!button.IsVisibleInTree() || button.IsQueuedForDeletion()) return;
                CancelAutoWalk();
                SpdUiAudio.PlayClick(this);
                var detail = UiScenes.Create<EffectDetailView>("panel/hero/effect_detail");
                var layer = MenuLayer.Open(this, "EffectDetail");
                layer.Mount(detail);
                detail.Bind(effect);
            };
        }
    }

    private void FadeEffect(TextureRect glyph)
    {
        // 把退场副本放在滚动区外，放大时不被状态栏裁掉，也不挡住下一次点按。
        var ghost = UiScenes.Add<TextureRect>(_hud, "component/common/sprite");
        ghost.Texture = glyph.Texture;
        ghost.Modulate = new Color(glyph.Modulate, .6f);
        ghost.Size = glyph.Size;
        ghost.PivotOffset = glyph.Size / 2;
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
        _hud.Status.ShowExperience(_displayedExp, max, _displayedLevel);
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
        var menu = UiScenes.Create<HeroMenuView>("menu/hero_menu/hero_menu");
        var stats = menu.Stats;
        var talents = menu.Talents;
        var layer = MenuLayer.Open(this, "HeroMenuLayer");
        menu.PageSelected += index =>
        {
            _lastHeroPage = index;
            if (index != 1) return;
            _talentBlink = 0;
            _avatarRect.SelfModulate = Colors.White;
        };
        menu.Bind(_lastHeroPage);
        layer.Mount(menu, menu.Cycle);
        layer.HandleKey = key =>
        {
            if (key != Key.H) return false;
            layer.Close();
            return true;
        };
        stats.Bind(hero, definition, _avatarRect.Texture, _hud.Status.ExperienceText, _deepest, _seed);
        stats.InfoRequested += () => HeroPreview.Open(this, definition.Id);
        stats.LogRequested += () => MenuLayer.Open(this).Detail(
            MenuWidgets.Local("冒险记录", "冒險記錄", "Adventure log"), "icons/scroll_grey",
            string.Join("\n", AdventureText.Read(snapshot).Select(line => line.Text)), story: true);
        talents.ShuffleRequested += (tier, points) =>
        {
            if (_talentSnapshot is { } snap && CanTrain(snap, talents) && CanUseModal(layer))
                OpenRandomTalents(snap, talents, tier, points);
        };
        talents.TalentRequested += (talent, rank, points, title, id, description) =>
        {
            if (_talentSnapshot is not { } snap || !CanTrain(snap, talents) || !CanUseModal(layer)) return;
            HeroIntent? train = rank < 2 && points > 0 ? HeroIntent.Train((WarriorTalent)talent, rank) : null;
            OpenTalentDetail(snap, talents, title, id, description, train);
        };
        SpdTypography.StyleDialogTitle(talents.GetNode<Label>("Tier1/TierName"));
        SpdTypography.StyleDialogTitle(talents.GetNode<Label>("Tier2/TierName"));
        SpdTypography.StyleLabel(talents.GetNode<Label>("Lock/Hint"));
        _openTalents = talents;
        talents.TreeExiting += () =>
        {
            if (_openTalents != talents) return;
            _openTalents = null;
            _talentSnapshot = null;
        };
        RefreshOpenTalents(snapshot);
        menu.Effects.Bind(rows => PopulateEffects(rows, snapshot, false));
    }

    private TalentsView? _openTalents;
    private DungeonViewSnapshot? _talentSnapshot;

    private void RefreshOpenTalents(DungeonViewSnapshot snapshot)
    {
        if (_openTalents is not { } panel) return;
        _talentSnapshot = snapshot;
        panel.Refresh(this, snapshot);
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
