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
    private Control? _ending;
    private float _endTime;
    private (RequestId Request, RunId Run)? _endingDeletion;
    private bool _slotCleared;
    private Destination? _endingRoute;

    private void ClearEnding()
    {
        if (IsInstanceValid(_ending)) _ending!.QueueFree();
        _ending = null;
        _endTime = 0;
        _gameOverDialogShown = _slotCleared = false;
        _endingDeletion = null;
        _endingRoute = null;
    }

    private void ShowEnding(DungeonViewSnapshot snap)
    {
        var group = _ending = Put(_hud, new Control { Name = "GameOver", MouseFilter = MouseFilterEnum.Ignore },
            0, 0, 128, 100);
        if (snap.Hero.Quests?.Amulet == AmuletStage.Won)
            Text(group, MenuWidgets.Local("冒险胜利", "冒險勝利", "Victory"), 0, 0, 128, 35, 12, SpdUiAtlas.TitleGold);
        else
            Put(group, new TextureRect { Name = "GameOverBanner", Texture = SpdUiAtlas.GetBannerGameOver(),
                MouseFilter = MouseFilterEnum.Ignore }, 0, 0, 128, 35);

        void Add(string name, string key, string icon, int y, Action action)
        {
            string text = T(key);
            int w = Math.Min(104, 2 + Mathf.CeilToInt(MenuWidgets.Font.GetStringSize(text, fontSize: 9).X));
            int width = Math.Max(80, w + 24);
            var button = Btn(group, name, "", (128 - width) / 2, y, width, 20, action);
            int left = (width - w - 18) / 2;
            Art(button, icon, left, 2, 16);
            Text(button, text, left + 18, 0, w, 20);
        }
        Add("RestartRunButton", "scenes.startscene.new", "enter", 48, () => LeaveFinishedRun(Destination.Restart));
        Add("GameOverMenuButton", "windows.wndkeybindings.menu", "prefs", 70, OpenPauseMenu);
        AnimateEnding(0);
    }

    private void AnimateEnding(float delta)
    {
        if (_ending == null) return;
        _endTime += delta;
        var size = _hud.Size;
        float lift = _inventory.Visible ? Math.Max(0, Math.Min(300 - size.Y, 460 - size.X)) / _hud.Scale.Y : 0;
        _ending.Position = new Vector2(size.X / 2 - 64, size.Y / 2 - 50 - lift).Round();
        if (_endTime - delta >= 2) return;
        float alpha = Math.Min(1, _endTime / 2);
        foreach (var child in _ending.GetChildren().OfType<Control>())
        {
            child.Modulate = new Color(Colors.White, child is Button ? alpha * alpha : alpha);
            if (child is Button button) button.Disabled = alpha < .25f;
        }
    }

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
