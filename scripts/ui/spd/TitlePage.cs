/*
 * Title UI fade behavior follows Shattered Pixel Dungeon TitleScene.java,
 * fixed commit 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * Licensed under GNU General Public License v3.0 or later (GPL-3.0-or-later).
 */

using GFramework.Core.Extensions;
using GFramework.Core.SourceGenerators.Abstractions.Logging;
using GFramework.Core.SourceGenerators.Abstractions.Rule;
using GFramework.Godot.Extensions;
using Godot;
using MyShatteredPixelDungeon.global;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.command;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.events;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.framework.command;
using MyShatteredPixelDungeon.scripts.persistence;

using MyShatteredPixelDungeon.scripts.ui.menu.settings_menu;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>
/// 按原版桌面截图与 TitleScene 逻辑尺寸布局，前景和背景独立缩放。
/// 并支持通过 RunPersistenceSystem 查询本地存档摘要、继续冒险或诊断损坏存档。
/// </summary>
[Log]
[ContextAware]
public partial class TitlePage : Control
{
    private const double UiFadeDuration = 0.5;

    private enum TitleUiState { Visible, FadingOut, Hidden, FadingIn }

    private Control _uiLayer = null!;
    private AudioStreamPlayer _musicPlayer = null!;

    private TitleUiState _uiState;
    private Tween? _uiFadeTween;

    private bool _initialized;
    private RequestId? _summaryRequestId;
    private RequestId? _loadRequestId;
    private SaveSlotSummary? _cachedSummary;
    private SaveErrorCode _cachedSaveError = SaveErrorCode.NotFound;
    private string _cachedSaveDiagnostic = string.Empty;

    public bool HasCachedSave => _cachedSummary is not null;
    public int CachedSaveDepth => _cachedSummary?.Depth ?? 0;

    public override async void _Ready()
    {
        try
        {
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

            this.RegisterEvent<SaveSlotSummaryReadyEvent>(OnSaveSlotSummaryReady).UnRegisterWhenNodeExitTree(this);
            this.RegisterEvent<RunLoadCompletedEvent>(OnRunLoadCompleted).UnRegisterWhenNodeExitTree(this);

            _initialized = true;
            _summaryRequestId = RequestId.NewId();
            this.SendCommandDetached(new QuerySaveSlotSummaryCommand(_summaryRequestId.Value), _log);
        }
        catch (Exception exception)
        {
            GD.PushError($"Failed to initialize TitlePage: {exception}");
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (_uiState == TitleUiState.Visible)
            return;

        // 在 GUI 分发前消费整个恢复手势；透明按钮不能接收这次点击。
        GetViewport().SetInputAsHandled();
        var restore = @event is InputEventMouseButton
        { Pressed: false, ButtonIndex: MouseButton.Left or MouseButton.Right or MouseButton.Middle }
            or InputEventScreenTouch { Pressed: false }
            or InputEventKey { Pressed: true, Echo: false };
        if (restore && _uiState is TitleUiState.Hidden or TitleUiState.FadingOut)
            SetUiHidden(false);
    }

    public override void _ExitTree()
    {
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

        if (!_initialized || _summaryRequestId.HasValue)
        {
            _playPending = true;
            return;
        }
        if (_cachedSummary is { } summary)
        {
            OpenStartMenu(summary);
            return;
        }

        if (_cachedSaveError is not (SaveErrorCode.None or SaveErrorCode.NotFound))
        {
            OpenCorruptSaveModal(_cachedSaveError, _cachedSaveDiagnostic);
            return;
        }

        GetTree().ChangeSceneToFile(SpdSessionNavigation.HeroSelectPagePath);
    }

    private void OpenCorruptSaveModal(SaveErrorCode errorCode, string diagnostic)
    {
        var modal = SpdChromeWindow.Create("存档读取异常", SpdIconType.Info, width: 560f, maxHeight: 360f);
        modal.Body.AddChild(SpdUiAtlas.CreatePixelRichText(
            $"本地存档无法安全加载（错误码：_{errorCode}_），未静默覆盖现有文件。\n\n" +
            $"诊断信息：{diagnostic}",
            15));

        var clearBtn = SpdUiAtlas.CreateStyledButton("清除异常存档并开启新冒险", SpdIconType.Exit, SpdChromeType.RedButton, SpdUiAtlas.BodyWhite, fontSize: 17);
        clearBtn.Name = "DeleteCorruptSaveButton";
        clearBtn.CustomMinimumSize = new Vector2(0f, 46f);
        clearBtn.Pressed += () =>
        {
            SpdUiAudio.PlayClick(this);
            modal.Close();
            ConfirmSaveAction(true, corrupt: true);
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
            if (_summaryRequestId is not { } expected || message.RequestId != expected)
                return;

            _summaryRequestId = null;
            _cachedSummary = message.HasSave ? message.Summary : null;
            _cachedSaveError = message.ErrorCode;
            _cachedSaveDiagnostic = message.DiagnosticMessage;
            if (_playPending)
            {
                _playPending = false;
                OnPlayPressed();
            }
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
                var matchedHero = SpdHeroCatalog.All.FirstOrDefault(h => h.Id == snap.Hero.HeroClassId);
                if (matchedHero is not null)
                    SpdSessionNavigation.SelectedHero = matchedHero;
                GetTree().ChangeSceneToFile(SpdSessionNavigation.DungeonPagePath);
                return;
            }

            _details!.Busy = false;
            _details.Close();
            _startMenu!.Close();

            OpenCorruptSaveModal(message.ErrorCode, message.DiagnosticMessage);
        }).CallDeferred();
    }

    private void OnSettingsPressed()
    {
        SpdUiAudio.PlayClick(this);
        _libraryRow.Hide();
        SettingsMenu.Open(this, _musicPlayer, _libraryRow.Show);
    }

    private void OnRankingsPressed() => MenuLibrary.Open(this, _uiLayer, false);
    private void OnJournalPressed() => MenuLibrary.Open(this, _uiLayer, true);

    private void OnNewsPressed()
    {
        SpdUiAudio.PlayClick(this);
        var modal = SpdChromeWindow.Create("开发动态与内置工具", SpdIconType.News, width: 580f, maxHeight: 430f);
        modal.Body.AddChild(SpdUiAtlas.CreatePixelRichText(
            "_M1 核心内核 + M2 首个可玩下水道闭环已上线_\n" +
            "- 纯规则内核：Java48+MX3 兼容随机、反向 BFS 寻路、八象限阴影投射 FOV、Actor 时间线调度、单局串行会话与确定性下水道 1–5 层生成。\n" +
            "- 桌面端实景玩法：双层 `tiles_sewers.png` 地形/墙顶遮挡与动态积水、战争迷雾、鼠/蛇/豺狼 AI 与突袭战斗、露珠水袋/治疗药水/口粮拾取与使用、上下楼往返与阵亡重开。",
            15));

        var toolsRow = new HBoxContainer();
        toolsRow.AddThemeConstantOverride("separation", 10);
        modal.Body.AddChild(toolsRow);

        var previewBtn = SpdUiAtlas.CreateStyledButton("打开 A-002 素材验收台", SpdIconType.Magnify, SpdChromeType.GreyButtonTr, fontSize: 16);
        previewBtn.CustomMinimumSize = new Vector2(0f, 44f);
        previewBtn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        previewBtn.Pressed += () =>
        {
            SpdUiAudio.PlayClick(this);
            GetTree().ChangeSceneToFile(SpdSessionNavigation.AssetPreviewPagePath);
        };
        toolsRow.AddChild(previewBtn);

        var m0Btn = SpdUiAtlas.CreateStyledButton("打开 M0 工程状态页", SpdIconType.Data, SpdChromeType.GreyButtonTr, fontSize: 16);
        m0Btn.CustomMinimumSize = new Vector2(0f, 44f);
        m0Btn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        m0Btn.Pressed += () =>
        {
            SpdUiAudio.PlayClick(this);
            GetTree().ChangeSceneToFile(SpdSessionNavigation.ProjectPagePath);
        };
        toolsRow.AddChild(m0Btn);

        AddChild(modal);
    }

    private void OnChangesPressed()
    {
        SpdUiAudio.PlayClick(this);
        var modal = SpdChromeWindow.Create("更新记录", SpdIconType.Changes, width: 580f, maxHeight: 420f);
        modal.Body.AddChild(SpdUiAtlas.CreatePixelRichText(
            "_M2 下水道可玩闭环 + A-003 / M1-06（当前）_\n" +
            "- 接入 A-003 下水道双层图集规则、M1-06 确定性下水道生成（1–5 层、房间环路、暗门、积水、高草、楼梯与怪物/道具投放）。\n" +
            "- 接入 `DungeonGameplaySystem` 与 `SpdDungeonCanvas` 实景探索、自动寻路、突袭近战、鼠/蛇/豺狼 AI、消耗品快捷栏与原版音效。\n\n" +
            "_桌面端 UI 与 M1 核心底座（已验证 66/66 托管测试）_\n" +
            "- 原版桌面端 TitlePage / HeroSelectPage / DungeonPage HUD 与九宫格\n" +
            "- M1-01..05 会话契约、兼容随机、网格寻路、Actor 时间线与八象限 FOV\n\n" +
            "_参考基线_：Shattered Pixel Dungeon v4.0.3 (commit 0fbf411d)。",
            15));
        AddChild(modal);
    }

    private void OnAboutPressed()
    {
        SpdUiAudio.PlayClick(this);
        var modal = SpdChromeWindow.Create("关于", SpdIconType.Shpx, width: 580f, maxHeight: 420f);
        modal.Body.AddChild(SpdUiAtlas.CreatePixelRichText(
            "_My Shattered Pixel Dungeon_（Godot 4.7.2 .NET + GFramework 复刻）\n\n" +
            "_原版版权与许可_\n" +
            "- Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya\n" +
            "- Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham\n" +
            "- 上游算法与素材依据 GNU GPL v3.0 or later 保留署名与许可。\n\n" +
            "_字体_\n" +
            "- Ark Pixel Font 12px（TakWolf，SIL Open Font License 1.1）。",
            15));
        AddChild(modal);
    }
}
