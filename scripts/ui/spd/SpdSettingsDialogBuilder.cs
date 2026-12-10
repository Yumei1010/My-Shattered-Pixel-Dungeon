using Godot;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>
/// 复刻原版桌面端 WndSettings 分页设置弹窗（显示 / 音频 / 控制），供 TitlePage 与 DungeonPage 复用。
/// </summary>
public static class SpdSettingsDialogBuilder
{
    public static SpdChromeWindow Open(Node host, AudioStreamPlayer? musicPlayer = null)
    {
        var modal = SpdChromeWindow.Create("设置", SpdIconType.Prefs, width: 580f, maxHeight: 450f);
        host.AddChild(modal);

        var tabBar = new HBoxContainer();
        tabBar.AddThemeConstantOverride("separation", 8);
        modal.Body.AddChild(tabBar);

        var contentHost = new VBoxContainer();
        contentHost.AddThemeConstantOverride("separation", 12);
        modal.Body.AddChild(contentHost);

        var tabButtons = new List<Button>();

        void SelectTab(int index)
        {
            for (var i = 0; i < tabButtons.Count; i++)
            {
                var selected = i == index;
                var style = SpdUiAtlas.CreateChromeStyle(
                    selected ? SpdChromeType.TabSelected : SpdChromeType.TabUnselected,
                    pixelScale: 2,
                    modulate: selected ? Colors.White : new Color(0.80f, 0.80f, 0.80f, 1f),
                    contentMarginX: 12f,
                    contentMarginY: 6f);
                tabButtons[i].AddThemeStyleboxOverride("normal", style);
                tabButtons[i].AddThemeStyleboxOverride("hover", style);
                tabButtons[i].AddThemeStyleboxOverride("pressed", style);
            }

            foreach (var child in contentHost.GetChildren())
                child.QueueFree();

            switch (index)
            {
                case 0:
                    BuildDisplayTab(contentHost, host);
                    break;
                case 1:
                    BuildAudioTab(contentHost, host, musicPlayer);
                    break;
                case 2:
                    BuildControlsTab(contentHost);
                    break;
            }
        }

        var tabs = new[]
        {
            ("显示", SpdIconType.DisplayLand),
            ("音频", SpdIconType.Audio),
            ("控制", SpdIconType.Keyboard)
        };

        for (var i = 0; i < tabs.Length; i++)
        {
            var tabIndex = i;
            var btn = SpdUiAtlas.CreateStyledButton(tabs[i].Item1, tabs[i].Item2, SpdChromeType.TabUnselected, fontSize: 18, iconScale: 2, chromeScale: 3);
            btn.CustomMinimumSize = new Vector2(148f, 44f);
            btn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            btn.Pressed += () =>
            {
                SpdUiAudio.PlayClick(host);
                SelectTab(tabIndex);
            };
            tabButtons.Add(btn);
            tabBar.AddChild(btn);
        }

        SelectTab(0);
        return modal;
    }

    private static void BuildDisplayTab(VBoxContainer parent, Node host)
    {
        parent.AddChild(SpdUiAtlas.CreatePixelLabel("桌面窗口模式", 18, SpdUiAtlas.TitleGold));

        var isFullscreen = !SpdUiAudio.IsHeadless && DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen;
        var modeBtn = SpdUiAtlas.CreateStyledButton(
            isFullscreen ? "当前：全屏（点击切换窗口）" : "当前：窗口 1152×720（点击切换全屏）",
            SpdIconType.DisplayLand,
            SpdChromeType.GreyButtonTr,
            fontSize: 18);
        modeBtn.CustomMinimumSize = new Vector2(0f, 46f);
        modeBtn.Pressed += () =>
        {
            SpdUiAudio.PlayClick(host);
            if (SpdUiAudio.IsHeadless)
                return;

            var currentlyFull = DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen;
            DisplayServer.WindowSetMode(currentlyFull ? DisplayServer.WindowMode.Windowed : DisplayServer.WindowMode.Fullscreen);
            UpdateButtonLabel(modeBtn, currentlyFull ? "当前：窗口 1152×720（点击切换全屏）" : "当前：全屏（点击切换窗口）");
        };
        parent.AddChild(modeBtn);

        parent.AddChild(SpdUiAtlas.CreatePixelRichText(
            "逻辑画布固定 _960×600_（桌面 16:10 整数像素最近邻滤波），保留原版锐利像素边与中文 Ark Pixel 字体。",
            16,
            SpdUiAtlas.MutedGrey));
    }

    private static void BuildAudioTab(VBoxContainer parent, Node host, AudioStreamPlayer? musicPlayer)
    {
        parent.AddChild(SpdUiAtlas.CreatePixelLabel("音乐与音效", 18, SpdUiAtlas.TitleGold));

        AddVolumeRow(parent, "背景音乐音量", SpdUiAudio.MusicVolumeLinear, v =>
        {
            SpdUiAudio.MusicVolumeLinear = v;
            SpdUiAudio.ApplyMusicState(musicPlayer);
        });

        var musicMuteBtn = SpdUiAtlas.CreateStyledButton(
            SpdUiAudio.MusicMuted ? "音乐已静音（点击恢复）" : "静音背景音乐",
            SpdIconType.Audio,
            SpdChromeType.GreyButtonTr,
            fontSize: 16);
        musicMuteBtn.CustomMinimumSize = new Vector2(0f, 42f);
        musicMuteBtn.Pressed += () =>
        {
            SpdUiAudio.MusicMuted = !SpdUiAudio.MusicMuted;
            SpdUiAudio.ApplyMusicState(musicPlayer);
            SpdUiAudio.PlayClick(host);
            UpdateButtonLabel(musicMuteBtn, SpdUiAudio.MusicMuted ? "音乐已静音（点击恢复）" : "静音背景音乐");
        };
        parent.AddChild(musicMuteBtn);

        AddVolumeRow(parent, "界面音效音量", SpdUiAudio.SfxVolumeLinear, v =>
        {
            SpdUiAudio.SfxVolumeLinear = v;
        });

        var sfxMuteBtn = SpdUiAtlas.CreateStyledButton(
            SpdUiAudio.SfxMuted ? "音效已静音（点击恢复）" : "静音界面音效",
            SpdIconType.Audio,
            SpdChromeType.GreyButtonTr,
            fontSize: 16);
        sfxMuteBtn.CustomMinimumSize = new Vector2(0f, 42f);
        sfxMuteBtn.Pressed += () =>
        {
            SpdUiAudio.SfxMuted = !SpdUiAudio.SfxMuted;
            if (!SpdUiAudio.SfxMuted)
                SpdUiAudio.PlayClick(host);
            UpdateButtonLabel(sfxMuteBtn, SpdUiAudio.SfxMuted ? "音效已静音（点击恢复）" : "静音界面音效");
        };
        parent.AddChild(sfxMuteBtn);
    }

    private static void BuildControlsTab(VBoxContainer parent)
    {
        parent.AddChild(SpdUiAtlas.CreatePixelLabel("桌面端快捷键一览（对齐 SPD Desktop）", 18, SpdUiAtlas.TitleGold));
        parent.AddChild(SpdUiAtlas.CreatePixelRichText(
            "_左键点击地板 / 怪物_：寻路移动、自动开门、踩草或近战攻击\n" +
            "_WASD / 方向键 / 小键盘 1–9_：八方向移动与攻击\n" +
            "_Space_：等待 1 回合 / 拾取脚下物品\n" +
            "_F_：搜索周围 5×5 隐藏暗门\n" +
            "_E / Enter_：上下楼梯（站立于楼梯格时）\n" +
            "_1 / 2 / 3_：快捷使用水袋 / 治疗药水 / 口粮\n" +
            "_滚轮 / 右键拖动_：缩放视野（2x–4x）与拖动观察\n" +
            "_I / Tab_：打开背包   ·   _Esc_：游戏菜单 / 关闭窗口",
            15,
            SpdUiAtlas.BodyWhite));
    }

    private static void AddVolumeRow(VBoxContainer parent, string labelText, float initial, Action<float> onChanged)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        parent.AddChild(row);

        var title = SpdUiAtlas.CreatePixelLabel(labelText, 16, SpdUiAtlas.BodyWhite);
        title.CustomMinimumSize = new Vector2(140f, 0f);
        row.AddChild(title);

        var slider = new HSlider
        {
            MinValue = 0.0,
            MaxValue = 1.0,
            Step = 0.05,
            Value = initial,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
        };
        var pct = SpdUiAtlas.CreatePixelLabel($"{Mathf.RoundToInt(initial * 100f)}%", 16, SpdUiAtlas.TitleGold, HorizontalAlignment.Right);
        pct.CustomMinimumSize = new Vector2(54f, 0f);

        slider.ValueChanged += value =>
        {
            var f = (float)value;
            pct.Text = $"{Mathf.RoundToInt(f * 100f)}%";
            onChanged(f);
        };

        row.AddChild(slider);
        row.AddChild(pct);
    }

    private static void UpdateButtonLabel(Button button, string text)
    {
        foreach (var child in button.GetChildren())
        {
            if (child is HBoxContainer hbox)
            {
                foreach (var inner in hbox.GetChildren())
                {
                    if (inner is Label label)
                    {
                        label.Text = text;
                        return;
                    }
                }
            }
        }
    }
}
