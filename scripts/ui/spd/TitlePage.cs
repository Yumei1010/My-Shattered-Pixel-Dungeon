/*
 * Title UI fade behavior follows Shattered Pixel Dungeon TitleScene.java,
 * fixed commit 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * Licensed under GNU General Public License v3.0 or later (GPL-3.0-or-later).
 */

using GFramework.Godot.Extensions;
using Godot;
using MyShatteredPixelDungeon.global;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.command;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.events;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.framework.command;
using MyShatteredPixelDungeon.scripts.persistence;

using MyShatteredPixelDungeon.scripts.ui.menu.settings_menu;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>
/// 按原版桌面截图与 TitleScene 逻辑尺寸布局，前景和背景独立缩放。
/// 并支持通过 RunPersistenceSystem 查询本地存档摘要、继续冒险或诊断损坏存档。
/// </summary>
public partial class TitlePage : Control
{
    private const double UiFadeDuration = 0.5;

    private enum TitleUiState { Visible, FadingOut, Hidden, FadingIn }

    private Control _uiLayer = null!;
    private AudioStreamPlayer _musicPlayer = null!;

    private TitleUiState _uiState;
    private Tween? _uiFadeTween;

    private bool _initialized;
    private readonly Dictionary<RequestId, string> _pendingSlots = [];
    private readonly Dictionary<string, SaveSlotSummaryReadyEvent> _slots = [];
    private RequestId? _loadRequestId;

    public bool HasCachedSave => _readyForMenu && _slots.Values.Any(slot => slot.HasSave);
    public int CachedSaveDepth => OrderedSlots().FirstOrDefault()?.Summary?.Depth ?? 0;

    public override async void _Ready()
    {
        try
        {
            DesktopPreferences.LoadOnce();
            MenuDisplay.ApplyBrightness(this);
            _musicPlayer = GetNode<AudioStreamPlayer>("TitleMusicPlayer");
            _uiLayer = GetNode<Control>("UiLayer");
            SpdUiAudio.ApplyMusicState(_musicPlayer);
            BindMenu();
            Resized += LayoutTitleUi;
            RefreshMenu();

            await GameEntryPoint.InitializationTask;
            if (!IsInstanceValid(this) || !IsInsideTree())
                return;

            GameEntryPoint.Architecture.Events.Subscribe<SaveSlotSummaryReadyEvent>(OnSaveSlotSummaryReady).DisposeWhenNodeExits(this);
            GameEntryPoint.Architecture.Events.Subscribe<RunLoadCompletedEvent>(OnRunLoadCompleted).DisposeWhenNodeExits(this);

            GameEntryPoint.Architecture.Events.Subscribe<PlayerProgressReadyEvent>(OnProgressReady).DisposeWhenNodeExits(this);
            _initialized = true;
            _profileRequest = RequestId.NewId();
            this.SendCommandDetached(new QueryPlayerProgressCommand(_profileRequest.Value));
            foreach (var slot in SlotIds)
            {
                var id = RequestId.NewId();
                _pendingSlots.Add(id, slot);
                this.SendCommandDetached(new QuerySaveSlotSummaryCommand(id, slot));
            }
        }
        catch (Exception exception)
        {
            GD.PushError($"Failed to initialize TitlePage: {exception}");
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (_uiState == TitleUiState.Visible)
        {
            if (_playPending && @event is InputEventKey { Keycode: Key.Escape, Pressed: true })
            {
                _playPending = false;
                GetViewport().SetInputAsHandled();
            }
            return;
        }

        // 在 GUI 分发前消费整个恢复手势；透明按钮不能接收这次点击。
        GetViewport().SetInputAsHandled();
        var restore = @event is InputEventMouseButton
        { Pressed: false, ButtonIndex: MouseButton.Left or MouseButton.Right or MouseButton.Middle }
            or InputEventScreenTouch { Pressed: false }
            or InputEventKey { Pressed: true, Echo: false };
        if (restore && _uiState is TitleUiState.Hidden or TitleUiState.FadingOut)
            SetUiHidden(false);
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        // 弹窗和页面先消费返回手势，只有标题根页沿用退出按钮的清理流程。
        if (OS.HasFeature("android") && _initialized && _loadRequestId == null &&
            @event is InputEventKey { Keycode: Key.Escape, Pressed: true, Echo: false })
        {
            GetViewport().SetInputAsHandled();
            _exit.Request();
        }
    }

    public override void _ExitTree()
    {
        _playPending = false;
        _initialized = false;
        _pendingSlots.Clear();
        _profileRequest = null;
        _uiFadeTween?.Kill();
        _uiFadeTween = null;
        UnbindMenu();
        RestoreTitleViewport();
    }

    private void SetUiHidden(bool hidden)
    {
        _uiFadeTween?.Kill();
        _uiState = hidden ? TitleUiState.FadingOut : TitleUiState.FadingIn;
        _uiLayer.Visible = true;
        GetViewport().GuiGetFocusOwner()?.ReleaseFocus();

        // 只淡出前景层；视差背景与音乐继续运行。反向过渡从当前 alpha 接续。
        _uiFadeTween = CreateTween();
        _uiFadeTween.SetTrans(Tween.TransitionType.Linear);
        _uiFadeTween.TweenProperty(_uiLayer, "modulate:a", hidden ? 0f : 1f, UiFadeDuration);
        _uiFadeTween.Finished += () =>
        {
            _uiLayer.Visible = !hidden;
            _uiState = hidden ? TitleUiState.Hidden : TitleUiState.Visible;
            _uiFadeTween = null;
        };
    }

    private void OnPlayPressed()
    {
        SpdUiAudio.PlayClick(this);

        if (!_initialized || !_readyForMenu)
        {
            _playPending = true;
            return;
        }
        EnterDungeonMenu();
    }

    private void EnterDungeonMenu()
    {
        if (_slots.Count > 0) OpenStartMenu();
        else StartNewAdventure();
    }

    private void OpenCorruptSaveModal(string slotId, SaveErrorCode errorCode, string diagnostic)
    {
        var modal = SpdChromeWindow.Create(Local("存档读取异常", "存檔讀取異常", "Save error"), SpdIconType.Info, width: 560f, maxHeight: 360f);
        modal.Body.AddChild(SpdUiAtlas.CreatePixelRichText(
            Local("本地存档无法安全加载，已保留原文件。", "無法安全載入本地存檔，已保留原檔案。",
                "Could not safely load this save. Your file is unchanged.") + $"\n\n_{errorCode}_\n{diagnostic}",
            15));

        var clearBtn = UiScenes.Create<Button>("component/common/chrome_action");
        SpdUiAtlas.StyleChromeButton(clearBtn, SpdChromeType.RedButton, 3);
        var icon = clearBtn.GetNode<TextureRect>("Content/Icon");
        var atlas = SpdUiAtlas.GetIcon(SpdIconType.Exit);
        icon.Texture = atlas;
        icon.CustomMinimumSize = atlas.Region.Size * 2;
        var caption = clearBtn.GetNode<Label>("Content/Caption");
        caption.Text = Local("删除此异常存档", "刪除此異常存檔", "Delete this save");
        caption.AddThemeFontOverride("font", SpdTypography.Text);
        clearBtn.Pressed += () =>
        {
            SpdUiAudio.PlayClick(this);
            modal.Close();
            ConfirmDeletion(slotId);
        };
        modal.Body.AddChild(clearBtn);

        AddChild(modal);
    }

    private void OnSaveSlotSummaryReady(SaveSlotSummaryReadyEvent message)
    {
        Callable.From(() =>
        {
            if (!IsInstanceValid(this) || !IsInsideTree())
                return;
            if (_deleteRequestId == message.RequestId)
            {
                CompleteDeletion(message);
                return;
            }
            if (!_pendingSlots.TryGetValue(message.RequestId, out var slot) || slot != message.SlotId)
                return;
            _pendingSlots.Remove(message.RequestId);
            if (message.ErrorCode != SaveErrorCode.NotFound)
                _slots[slot] = message;
            FinishLoading();
        }).CallDeferred();
    }

    private void OnRunLoadCompleted(RunLoadCompletedEvent message)
    {
        Callable.From(() =>
        {
            if (!IsInstanceValid(this) || !IsInsideTree())
                return;
            if (_loadRequestId is not { } expected || message.RequestId != expected)
                return;

            _loadRequestId = null;
            if (message.Success && message.Snapshot is { } snap)
            {
                SpdSessionNavigation.SlotId = message.SlotId;
                var matchedHero = SpdHeroCatalog.All.FirstOrDefault(h => h.Id == snap.Hero.HeroClassId);
                if (matchedHero is not null)
                    SpdSessionNavigation.SelectedHero = matchedHero;
                GetTree().ChangeSceneToPacked(SpdSessionNavigation.DungeonScene);
                return;
            }

            _details!.Busy = false;
            _details.Close();
            OpenCorruptSaveModal(message.SlotId, message.ErrorCode, message.DiagnosticMessage);
        }).CallDeferred();
    }

    private void OnSettingsPressed()
    {
        SpdUiAudio.PlayClick(this);
        _libraryRow.Hide();
        SettingsMenu.Open(this, _musicPlayer, _libraryRow.Show);
    }

    private void OnRankingsPressed()
    {
        if (_readyForMenu) MenuLibrary.Open(this, _uiLayer, false);
    }
    private void OnJournalPressed() => MenuLibrary.Open(this, _uiLayer, true);

    private readonly HashSet<RequestId> _reading = [];
    internal void ReadLibraryPage(int index)
    {
        if (!_readyForMenu || (SpdSessionNavigation.Progress.ReadPages & (1UL << index)) != 0) return;
        var request = RequestId.NewId();
        _reading.Add(request);
        this.SendCommandDetached(new ReadLibraryPageCommand(request, index));
    }

    private void OnNewsPressed()
    {
        SpdUiAudio.PlayClick(this);
        _uiLayer.Hide();
        var page = MenuLayer.Open(this, "NewsPage");
        page.Dismissed = _uiLayer.Show;
        var body = UiScenes.Add<VBoxContainer>(page.Surface, "menu/title_menu/news");
        void Article(string id, string icon, string title, string description)
        {
            var button = body.GetNode<Button>(id);
            MenuWidgets.BindButton(button, () => MenuLayer.Open(this, "NewsDetail").Detail(title, icon, description));
            MenuWidgets.Caption(button, "Headline", title);
        }

        var (sewers, journey, slots, resume) = MenuWidgets.Language switch
        {
            "eng" => ("Warrior · Sewers", "Explore floors 1–5 as the Warrior. Defeat Goo to unlock the exit on floor 5.",
                "Saved games", "Save and return to the title from the game menu. Choose Enter the Dungeon and select your hero to continue. You can keep up to six runs."),
            "zht" => ("戰士 · 下水道", "選擇戰士，探索下水道的五層地下城。擊敗第 5 層的黏咕，開啟出口。",
                "六個存檔欄位", "從遊戲選單儲存並返回標題。點「進入地下城」，選擇戰士存檔即可繼續。新遊戲會使用空欄位。"),
            _ => ("战士 · 下水道", "选择战士，探索下水道的五层地牢。击败第 5 层的粘咕，开启出口。",
                "六个存档槽位", "从游戏菜单保存并返回标题。点“进入地牢”，选择战士存档即可继续。新游戏会使用空槽位。")
        };
        Article("SewersNews", "changes", sewers, journey);
        Article("SavesNews", "enter", slots, resume);
#if DEBUG
        void Tool(string name, string text, string path)
        {
            if (!ResourceLoader.Exists(path, "PackedScene")) return;
            var button = MenuWidgets.Btn(body, name, text, 0, 0, 200, 20, () =>
            {
                var error = GetTree().ChangeSceneToFile(path);
                if (error != Error.Ok) GD.PushError($"Cannot open {path}: {error}");
            });
            button.CustomMinimumSize = new(200, 20);
        }
        Tool("AssetPreviewButton", Local("打开 A-002 素材验收台", "開啟 A-002 素材驗收台", "A-002 Asset Preview"), SpdSessionNavigation.AssetPreviewPagePath);
        Tool("ProjectStatusButton", Local("打开 M0 工程状态页", "開啟 M0 工程狀態頁", "M0 Project Status"), SpdSessionNavigation.ProjectPagePath);
#endif
        page.Page(MenuWidgets.T("scenes.newsscene.title"), "news",
            size => body.Position = new(Mathf.Round((size.X - 200) / 2), 32));
    }

    private void OnChangesPressed()
    {
        SpdUiAudio.PlayClick(this);
        var modal = SpdChromeWindow.Create(T("scenes.titlescene.changes"), SpdIconType.Changes, width: 580f, maxHeight: 420f);
        modal.Body.AddChild(SpdUiAtlas.CreatePixelRichText(
            Local("_战士 · 下水道_\n探索五层地牢，寻找隐藏的门和宝物。战胜粘咕后可从第五层出口离开。\n\n" +
                  "_桌面操作_\n点击地面自动行走，用小键盘逐格移动。在设置的输入页查看快捷键。\n\n" +
                  "_存档_\n从游戏菜单保存并返回标题。最多可保留六局进度。",
                "_戰士 · 下水道_\n探索五層地下城，尋找隱藏的門與寶物。戰勝黏咕後可從第五層出口離開。\n\n" +
                  "_桌面操作_\n點擊地面自動行走，用小鍵盤逐格移動。在設定的輸入頁查看快速鍵。\n\n" +
                  "_存檔_\n從遊戲選單儲存並返回標題。最多可保留六局進度。",
                "_Warrior · Sewers_\nExplore five floors and uncover hidden doors and treasure. Defeat Goo to unlock the exit on floor five.\n\n" +
                  "_Desktop controls_\nClick to walk or use the numpad to move one step. See the Input tab in Settings for keyboard shortcuts.\n\n" +
                  "_Saves_\nSave and return to the title from the game menu. You can keep up to six runs at a time."),
            15));
        AddChild(modal);
    }

    private void OnAboutPressed()
    {
        SpdUiAudio.PlayClick(this);
        var modal = SpdChromeWindow.Create(T("scenes.titlescene.about"), SpdIconType.Shpx, width: 580f, maxHeight: 420f);
        modal.Body.AddChild(SpdUiAtlas.CreatePixelRichText(
            "_My Shattered Pixel Dungeon_\nGodot 4.8 .NET + GFramework\n\n" +
            Local("_原版版权与许可_", "_原版版權與授權_", "_Original work and license_") + "\n" +
            "- Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya\n" +
            "- Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham\n" +
            "- Shattered Pixel Dungeon v4.0.3 (0fbf411d) · GNU GPL v3.0 or later\n\n" +
            Local("_字体_", "_字體_", "_Fonts_") + "\n" +
            "- Ark Pixel Font 12px (TakWolf, SIL Open Font License 1.1)\n" +
            "- Droid Sans Fallback (Google, Ascender, Steve Matteson, Apache-2.0)",
            15));
        AddChild(modal);
    }
}
