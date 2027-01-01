using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.command;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.events;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.framework.command;
using MyShatteredPixelDungeon.scripts.persistence;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class TitlePage
{
    private bool _playPending;
    private RequestId? _deleteRequestId;
    private static readonly string[] SlotIds = Enumerable.Range(1, 6).Select(i => $"slot_{i}").ToArray();
    private StartMenuView _list = null!;
    private string? _deletingSlot;
    private MenuLayer? _startMenu, _details, _confirmation;

    private MenuLayer ShowSaveLayer<TView>(string path, out TView view) where TView : Control
    {
        view = UiScenes.Create<TView>(path);
        var layer = MenuLayer.Open(this, view.Name + "Layer");
        layer.Mount(view);
        return layer;
    }

    private IEnumerable<SaveSlotSummaryReadyEvent> OrderedSlots() => _slots.Values
        .OrderByDescending(slot => DesktopPreferences.SortByLevel ? slot.Summary?.HeroLevel ?? 0 : 0)
        .ThenByDescending(slot => DateTimeOffset.TryParse(slot.Summary?.SavedAtUtc, out var time) ? time : DateTimeOffset.MinValue)
        .ThenBy(slot => slot.SlotId, StringComparer.Ordinal);

    private void StartNewAdventure()
    {
        var free = SlotIds.FirstOrDefault(id => !_slots.ContainsKey(id));
        if (free == null) return;
        SpdSessionNavigation.ActiveNaturalSeeds = _slots.Values.Select(s => s.Summary)
            .OfType<SaveSlotSummary>().Where(s => s.CustomSeed == null).Select(s => s.Seed).ToHashSet();
        SpdSessionNavigation.CustomSeedInput = string.Empty;
        if (SpdSessionNavigation.Progress.Has(cqrs.persistence.PlayerBadges.Victory) &&
            DesktopPreferences.RankingSeed is { } seed && !SpdSessionNavigation.ActiveNaturalSeeds.Contains(seed))
            SpdSessionNavigation.CustomSeedInput = DungeonSeed.Code(seed);
        SpdSessionNavigation.SlotId = free;
        GetTree().ChangeSceneToFile(SpdSessionNavigation.HeroSelectPagePath);
    }

    private void OpenStartMenu()
    {
        _uiLayer.Hide();
        _startMenu = ShowSaveLayer("menu/start_menu/start_menu", out _list);
        _startMenu.Dismissed = _uiLayer.Show;
        _list.BackRequested += _startMenu.Close;
        _list.NewAdventureRequested += StartNewAdventure;
        _list.SlotSelected += id =>
        {
            if (!_slots.TryGetValue(id, out var slot)) return;
            if (slot.Summary is { } save)
                ShowSaveDetails(save, SpdHeroCatalog.All.First(h => h.Id == save.HeroClassId));
            else OpenCorruptSaveModal(id, slot.ErrorCode, slot.DiagnosticMessage);
        };
        _list.SortRequested += () =>
        {
            DesktopPreferences.SortByLevel = !DesktopPreferences.SortByLevel;
            DesktopPreferences.Save();
            RefreshSlots();
        };
        RefreshSlots();
    }

    private void RefreshSlots() =>
        _list.Refresh(OrderedSlots().ToArray(), SlotIds.Length, DesktopPreferences.SortByLevel);

    private void ShowSaveDetails(SaveSlotSummary save, SpdHeroDefinition hero)
    {
        _details = ShowSaveLayer("panel/saved_run/saved_run_panel", out SavedRunView view);
        view.Bind(save, hero);
        view.DeleteRequested += () => ConfirmDeletion(save.SlotId);
        view.ContinueRequested += () =>
        {
            if (_loadRequestId.HasValue || _deleteRequestId.HasValue) return;
            _details.Busy = true;
            view.DisableActions();
            _loadRequestId = RequestId.NewId();
            this.SendCommandDetached(new LoadSavedRunCommand(_loadRequestId.Value, save.SlotId));
        };
    }

    private void ConfirmDeletion(string slotId)
    {
        _confirmation = ShowSaveLayer("panel/saved_run/confirm_panel", out DeleteSaveView view);
        view.CancelRequested += _confirmation.Close;
        view.ConfirmRequested += () =>
        {
            if (_deleteRequestId.HasValue || _loadRequestId.HasValue) return;
            _confirmation.Busy = true;
            view.DisableActions();
            _deletingSlot = slotId;
            _deleteRequestId = RequestId.NewId();
            this.SendCommandDetached(new DeleteSaveSlotCommand(_deleteRequestId.Value, slotId));
        };
    }

    private void CompleteDeletion(SaveSlotSummaryReadyEvent result)
    {
        if (result.SlotId != _deletingSlot) return;
        _deleteRequestId = null;
        _deletingSlot = null;
        _confirmation!.Busy = false;
        _confirmation.Close();
        if (result.ErrorCode != SaveErrorCode.NotFound || result.HasSave)
        {
            MenuLayer.Open(this).Detail(Local("删除失败", "刪除失敗", "Delete failed"), "warning",
                Local("无法删除存档，请检查文件权限并重试。", "無法刪除存檔，請檢查檔案權限並重試。",
                    "Could not delete the save. Check file permissions and try again."));
            return;
        }
        _slots.Remove(result.SlotId);
        if (IsInstanceValid(_details)) _details!.Close();
        _details = null;
        RefreshSlots();
    }
}
