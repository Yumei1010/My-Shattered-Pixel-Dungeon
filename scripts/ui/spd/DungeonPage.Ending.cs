// SPD 4.0.3 (0fbf411d), GameScene.gameOver and WndGame. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya, Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.command;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.events;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.cqrs.run.command;
using MyShatteredPixelDungeon.scripts.framework.command;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.persistence;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;
using Destination = MyShatteredPixelDungeon.scripts.ui.spd.SpdSessionNavigation.Destination;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private EndingView? _ending;
    private (RequestId Request, RunId Run)? _endingDeletion;
    private bool _slotCleared;
    private Destination? _endingRoute;

    private void ClearEnding()
    {
        if (IsInstanceValid(_ending)) _ending!.QueueFree();
        _ending = null;
        _gameOverDialogShown = _slotCleared = false;
        _endingDeletion = null;
        _endingRoute = null;
    }

    private void ShowEnding(DungeonViewSnapshot snap)
    {
        var group = _ending = UiScenes.Add<EndingView>(_hud, "panel/dungeon/ending");
        group.RestartRequested += () => { if (_ending == group) LeaveFinishedRun(Destination.Restart); };
        group.MenuRequested += () => { if (_ending == group) OpenPauseMenu(); };
        group.Bind(snap.Hero.Quests?.Amulet == AmuletStage.Won);
        AnimateEnding(0);
    }

    private void AnimateEnding(float delta) => _ending?.Animate(delta, _hud.Size, BannerOffset());

    // 结算即清档，成功后才能切新局。删除失败时保留本页，允许玩家再次操作。
    private void DeleteFinishedSlot()
    {
        if (_slotCleared || _endingDeletion != null || _activeRunId is not { } runId) return;
        var ticket = RequestId.NewId();
        _endingDeletion = (ticket, runId);
        this.SendCommandDetached(new DeleteSaveSlotCommand(ticket, _slotId));
    }

    private void ReceiveDeathDeletion(long sessionToken, SaveSlotSummaryReadyEvent result)
    {
        if (!IsSessionCallbackValid(sessionToken) || _endingDeletion is not { } pending ||
            pending.Request != result.RequestId || pending.Run != _activeRunId || result.SlotId != _slotId) return;
        _endingDeletion = null;
        _slotCleared = result.ErrorCode == SaveErrorCode.NotFound && !result.HasSave;
        if (!_slotCleared)
        {
            _endingRoute = null;
            GD.PushWarning(result.DiagnosticMessage ?? "Could not delete completed run.");
            AppendLocalHint(MenuWidgets.Local("未能清除已结束的存档，请重试。", "未能清除已結束的存檔，請重試。",
                "Could not clear the finished save. Please retry."));
        }
        else if (_endingRoute.HasValue) EndFinishedRun();
    }

    private void LeaveFinishedRun(Destination route)
    {
        if (_latestSnapshot is not { IsGameOver: true } || HasModalOpen() ||
            _endingRoute.HasValue || HasPendingEndRunRequest) return;
        _endingRoute = route;
        if (_slotCleared) EndFinishedRun();
        else DeleteFinishedSlot();
    }

    private void EndFinishedRun()
    {
        if (_activeRunId is not { } runId) return;
        var request = RequestId.NewId();
        if (!_viewSession.TryBeginEndRunRequest(request))
        {
            _endingRoute = null;
            return;
        }
        this.SendCommandDetached(new EndRunCommand(RunRequestContext.Create(runId, request), "hero_died"));
    }
}
