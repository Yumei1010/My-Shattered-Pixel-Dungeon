using Godot;
using MyShatteredPixelDungeon.scripts.ui.spd;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuDisplay;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.menu.settings_menu;

public partial class SettingsMenu
{
    private void Toggle(Tab panel, string name, bool value, Action<bool> change)
    {
        var button = Panel(panel).GetNode("%" + name).GetNode<CheckBox>("%Toggle");
        button.SetPressedNoSignal(value);
        OnPress(button, () => { change(button.ButtonPressed); DesktopPreferences.Save(); });
    }

    private void Slider(Tab panel, string name, int value, Action<int> change)
    {
        var track = Panel(panel).GetNode("%" + name).GetNode<HSlider>("%Track");
        track.SetValueNoSignal(value);
        void Changed(double next)
        {
            change((int)next);
            DesktopPreferences.Save();
        }
        track.ValueChanged += Changed;
        _disconnect.Add(() => track.ValueChanged -= Changed);
    }

    private void SyncScale()
    {
        var track = Panel(Tab.Interface).GetNode("%scale").GetNode<HSlider>("%Track");
        track.SetValueNoSignal(ScalePercent(_host.Size));
    }

    private void BindScale()
    {
        var track = Panel(Tab.Interface).GetNode("%scale").GetNode<HSlider>("%Track");
        SyncScale();
        // 拖动时实时预览底层界面，松手后再调整设置窗，避免滑轨在手指下移动。
        bool dragging = false;
        void Start() => dragging = true;
        void Commit()
        {
            if (dragging || !IsInsideTree()) return;
            _layer.Reflow();
            DesktopPreferences.Save();
        }
        void Finish(bool changed)
        {
            dragging = false;
            Commit();
        }
        void Preview(double value)
        {
            UiScalePercent = (int)value;
            if (_host is DungeonPage dungeon) dungeon.LayoutHud();
            else if (_host is TitlePage title) title.RefreshMenu();
            // Godot 点击滑轨时可能先发出 ValueChanged，再发出 DragStarted。
            if (!dragging) Callable.From(Commit).CallDeferred();
        }
        track.DragStarted += Start;
        track.ValueChanged += Preview;
        track.DragEnded += Finish;
        _disconnect.Add(() =>
        {
            track.DragStarted -= Start;
            track.ValueChanged -= Preview;
            track.DragEnded -= Finish;
        });
    }

    private void BindOptions()
    {
        Panel(Tab.Display).GetNode("%fullscreen").GetNode<CheckBox>("%Toggle").Disabled = SpdUiAudio.IsHeadless;
        Toggle(Tab.Display, "fullscreen", DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen,
            v => DisplayServer.WindowSetMode(v ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed));
        Slider(Tab.Display, "brightness", Brightness, v => { Brightness = v; ApplyBrightness(_host); });
        Slider(Tab.Display, "visual_grid", GridLevel, v => GridLevel = v);
        Slider(Tab.Input, "movement_sensitivity", MovementSensitivity, v => MovementSensitivity = v);
        Slider(Tab.Display, "camera_follow", FollowLevel, v => FollowLevel = v);
        Slider(Tab.Display, "screenshake", ScreenShake, v => ScreenShake = v);
        BindScale();
        Toggle(Tab.Interface, "system_font", MenuWidgets.SystemFont, v => { MenuWidgets.SystemFont = v; Refresh(); });
        if (OS.HasFeature("android") || OS.HasFeature("ios"))
        {
            Panel(Tab.Interface).GetNode("%vibration").GetNode<CheckBox>("%Toggle").Disabled = false;
            Toggle(Tab.Interface, "vibration", Vibration, v => Vibration = v);
        }
        OnPress(Panel(Tab.Input).GetNode<Button>("%KeyBindings"), OpenBindings);
        Slider(Tab.Audio, "music_vol", Mathf.RoundToInt(SpdUiAudio.MusicVolumeLinear * 10), v =>
        {
            SpdUiAudio.MusicVolumeLinear = v / 10f;
            SpdUiAudio.ApplyMusicState(_music);
        });
        Slider(Tab.Audio, "sfx_vol", Mathf.RoundToInt(SpdUiAudio.SfxVolumeLinear * 10), v => SpdUiAudio.SfxVolumeLinear = v / 10f);
        Toggle(Tab.Audio, "music_mute", SpdUiAudio.MusicMuted, v =>
        {
            SpdUiAudio.MusicMuted = v;
            SpdUiAudio.ApplyMusicState(_music);
        });
        Toggle(Tab.Audio, "sfx_mute", SpdUiAudio.SfxMuted, v => SpdUiAudio.SfxMuted = v);
        Toggle(Tab.Audio, "music_bg", SpdUiAudio.BackgroundMusic, v => SpdUiAudio.BackgroundMusic = v);
        foreach (var button in Panel(Tab.Language).GetNode("%Languages").GetChildren().OfType<Button>())
        {
            if (!button.Disabled) OnPress(button, () =>
            {
                Language = button.Name;
                Refresh();
                _languageSelected?.Invoke();
                DesktopPreferences.Save();
            });
        }
        OnPress(Panel(Tab.Language).GetNode<Button>("%Credits"), ShowCredits);
    }

    private void ShowCredits()
    {
        string Msg(string key) => Message(Tab.Language, key);
        MenuLayer.Open(_host, "CreditsWindow").Detail(Msg("credits"), "langs",
            Language == "eng" ? "Shattered Pixel Dungeon · Evan Debenham" : Msg("reviewers") + "\n" + (Language == "zhs" ?
                        "Chronie_Lynn_Iwa, Jinkeloid(zdx00793), endlesssolitude" + "\n\n" + Msg("translators") + "\n" + "931451545, Budding, DM_216, Fatir, Fishbone, Hcat, HoofBumpBlurryface, Horr_lski, Lery, Lyn_0401, Lyx0527, Ooooscar, RainSlide, ShatteredFlameBlast, SpaceAnchor, SunsetGlowTheDOGE, Teller, hmdzl001, leo, tempest102, tequilasunset, 户方狸奴" :
                        "JZR, Yichm, p2635" + "\n\n" + Msg("translators") + "\n" + "DT227, Fishbone, Ken4Ro, Lstron, Relrin167, Sotis425, Zoe096423, arnolam, jackymaxj, redbrow, shiba, 唐延諭"));
    }
}
