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
        var option = Panel(Tab.Interface).GetNode<Control>("%scale");
        var track = option.GetNode<HSlider>("%Track");
        int max = Math.Max(2, (int)Math.Min(_host.Size.X / 320, _host.Size.Y / 190));
        track.SetBlockSignals(true);
        track.MaxValue = max;
        track.TickCount = max - 1;
        track.SetValueNoSignal(Zoom(_host.Size));
        track.SetBlockSignals(false);
        track.Editable = max > 2 && _host is TitlePage;
        option.GetNode<Label>("%High").Text = $"{max}X";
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
        SyncScale();
        Slider(Tab.Interface, "scale", Zoom(_host.Size), v => { PreferredZoom = v; Refresh(); });
        Toggle(Tab.Interface, "system_font", MenuWidgets.SystemFont, v => { MenuWidgets.SystemFont = v; Refresh(); });
        OnPress(Panel(Tab.Input).GetNode<Button>("%KeyBindings"), () =>
            MenuLayer.Open(_host, "KeyHelp").Detail(Message(Tab.Input, "key_bindings"), "keyboard",
                Local("WASD / ↑ ↓ ← →   移动\nSpace / 小键盘 5   拾取、踩踏或等待，长按休息\nZ   休息\nE   查看，再按或长按搜索\nF / I   背包\nR   恢复行走     X   快捷动作\nQ   攻击\nC / Enter   拾取\n1–7   快捷槽\nTab   切换敌人\nH / J   人物 / 日志\n点击脚下楼梯   换层\nEsc   取消 / 菜单",
                    "WASD / ↑ ↓ ← →   移動\nSpace / 小鍵盤 5   拾取、踩踏或等待，按住休息\nZ   休息\nE   查看，再按或按住搜尋\nF / I   背包\nR   恢復行走     X   快捷動作\nQ   攻擊\nC / Enter   拾取\n1–7   快捷欄\nTab   切換敵人\nH / J   人物 / 日誌\n點擊腳下樓梯   換層\nEsc   取消 / 選單",
                    "WASD / ↑ ↓ ← →   Move\nSpace / Numpad 5   Pick up, trample or wait, hold to rest\nZ   Rest\nE   Examine, repeat or hold to search\nF / I   Inventory\nR   Resume     X   Special action\nQ   Attack\nC / Enter   Pick up\n1–7   Quickslots\nTab   Cycle targets\nH / J   Hero / Journal\nClick stairs to change floors\nEsc   Cancel / Menu")));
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
            if (!button.Disabled) OnPress(button, () => { Language = button.Name; Refresh(); DesktopPreferences.Save(); });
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
