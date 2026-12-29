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
    private Control _list = null!;
    private string? _deletingSlot;
    private MenuLayer? _startMenu, _details, _confirmation;

    private MenuLayer ShowSaveLayer(string path, out Control view)
    {
        view = GD.Load<PackedScene>($"res://scenes/ui/{path}.tscn").Instantiate<Control>();
        var layer = MenuLayer.Open(this, view.Name + "Layer");
        layer.Mount(view);
        return layer;
    }

    private static void StyleSaveText(Control view)
    {
        // 存档行会随排序重建。只覆盖当前实例，保留场景中的字号、颜色和布局。
        foreach (var control in view.FindChildren("*", "Control", owned: false).OfType<Control>())
            if (control is Label or Button { Text.Length: > 0 })
                SpdTypography.StyleLabel(control, dialog: control.GetThemeFontSize("font_size") == 9);
    }

    private static void BindAction(Control view, string name, Action action, string? text = null)
    {
        var button = view.GetNode<Button>("%" + name);
        if (text != null)
        {
            if (button.GetNodeOrNull<Label>("Content/Caption") is { } caption) caption.Text = text;
            else button.Text = text;
        }
        void Press()
        {
            SpdUiAudio.PlayClick(view);
            action();
        }
        button.Pressed += Press;
        button.TreeExiting += () => button.Pressed -= Press;
    }

    private static string SaveAge(string stamp)
    {
        if (!DateTimeOffset.TryParse(stamp, out var saved)) return "—";
        var age = DateTimeOffset.UtcNow - saved;
        if (age.TotalDays > 99 * 30) return " ";
        if (age.TotalMinutes < 1) return T("scenes.startscene.one_minute_ago");
        var (key, value) = age.TotalDays >= 60 ? ("months", age.TotalDays / 30) :
            age.TotalDays >= 2 ? ("days", age.TotalDays) :
            age.TotalHours >= 2 ? ("hours", age.TotalHours) : ("minutes", age.TotalMinutes);
        return T($"scenes.startscene.{key}_ago").Replace("%d", ((int)value).ToString());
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
        _list.GetNode<Label>("%StartTitle").Text = T("scenes.startscene.title");
        BindAction(_list, "BackButton", _startMenu.Close);
        BindAction(_list, "NewAdventureButton", StartNewAdventure, T("scenes.startscene.new"));
        BindAction(_list, "SortButton", () =>
        {
            DesktopPreferences.SortByLevel = !DesktopPreferences.SortByLevel;
            DesktopPreferences.Save();
            RefreshSlots();
        });
        StyleSaveText(_list);
        RefreshSlots();
    }

    private void RefreshSlots()
    {
        var rows = _list.GetNode<VBoxContainer>("%Slots");
        foreach (var old in rows.GetChildren())
        {
            rows.RemoveChild(old);
            old.QueueFree();
        }
        var template = GD.Load<PackedScene>("res://scenes/ui/menu/start_menu/save_slot.tscn");
        foreach (var slot in OrderedSlots())
        {
            var row = template.Instantiate<Button>();
            row.Name = "SavedRun_" + slot.SlotId;
            rows.AddChild(row);
            // 存档名和时间跟随字体偏好，楼层与等级始终使用自带描边的位图数字。
            StyleSaveText(row.GetNode<Control>("Summary/Names"));
            SpdTypography.ApplyBitmap(row.GetNode<Label>("%Depth"));
            SpdTypography.ApplyBitmap(row.GetNode<Label>("%Level"));
            if (slot.Summary is { } summary)
            {
                var hero = SpdHeroCatalog.All.First(h => h.Id == summary.HeroClassId);
                FillSlot(row, summary, hero);
                row.Pressed += () => { SpdUiAudio.PlayClick(row); ShowSaveDetails(summary, hero); };
            }
            else
            {
                row.GetNode<Label>("%HeroName").Text = Local("存档异常", "存檔異常", "Save error");
                row.GetNode<Label>("%SavedAt").Text = slot.SlotId;
                row.GetNode<Control>("Summary/DepthBadge").Hide();
                row.GetNode<Control>("Summary/LevelBadge").Hide();
                row.Pressed += () => OpenCorruptSaveModal(slot.SlotId, slot.ErrorCode, slot.DiagnosticMessage);
            }
        }
        _list.GetNode<Button>("%NewAdventureButton").Visible = _slots.Count < SlotIds.Length;
        var sort = _list.GetNode<Button>("%SortButton");
        sort.Visible = _slots.Count >= 2;
        // 单槽按画布居中，多槽给标题和底部排序留出空间。删除后也重新计算。
        _list.GetNode<CenterContainer>("ListCenter").OffsetTop = sort.Visible ? 16 : 0;
        _list.GetNode<VBoxContainer>("%Entries").AddThemeConstantOverride("separation", sort.Visible ? 4 : 8);
        sort.Text = T(DesktopPreferences.SortByLevel ? "scenes.startscene.sort_level" : "scenes.startscene.sort_recent");
    }

    private static void FillSlot(Button view, SaveSlotSummary save, SpdHeroDefinition hero)
    {
        view.GetNode<TextureRect>("%Avatar").Texture = SpdHeroCatalog.GetHudAvatar(hero);
        view.GetNode<TextureRect>("%LevelIcon").Texture =
            GD.Load<Texture2D>($"res://resource/art/items/{HeroPreview.ClassIcon(hero.Id)}.tres");
        view.GetNode<Label>("%HeroName").Text = save.HeroNameZh == hero.TitleZh
            ? TitleCase(T("actors.hero.heroclass." + hero.Id))
            : save.HeroNameZh;
        view.GetNode<Label>("%SavedAt").Text = SaveAge(save.SavedAtUtc);
        if (save.CustomSeed != null) view.GetNode<TextureRect>("%DepthIcon").Modulate = new Color(1, 1.5f, .67f);
        view.GetNode<Label>("%Depth").Text = save.Depth.ToString();
        view.GetNode<Label>("%Level").Text = save.HeroLevel.ToString();
    }

    private static string SaveText(string key) => T("windows.wndgameinprogress." + key);

    private void ShowSaveDetails(SaveSlotSummary save, SpdHeroDefinition hero)
    {
        _details = ShowSaveLayer("panel/saved_run/saved_run_panel", out var view);
        view.GetNode<TextureRect>("%Portrait").Texture = SpdHeroCatalog.GetHudAvatar(hero);
        var name = view.GetNode<Label>("%Name");
        name.Visible = save.HeroNameZh != hero.TitleZh;
        name.Text = save.HeroNameZh;
        view.GetNode<Label>("%ClassLevel").Text = SaveText("title")
            .Replace("%1$d", save.HeroLevel.ToString()).Replace("%2$s", T("actors.hero.heroclass." + hero.Id)).ToUpperInvariant();
        void Stat(string name, string key, string value)
        {
            var label = view.GetNode<Label>("%" + name + "Title");
            label.Text = SaveText(key).Trim('_');
            view.GetNode<Label>("%" + name).Text = value;
        }
        Stat("Strength", "str", RunDetails.Strength(save.BaseStrength, save.Strength));
        Stat("Health", "health", RunDetails.Health(save.Hp, save.MaxHp, save.Shield));
        Stat("Experience", "exp", $"{save.Exp}/{save.MaxExp}");
        Stat("Gold", "gold", RunDetails.Collected(save.GoldCollected, save.IncompleteGoldHistory));
        Stat("Deepest", "depth", save.DeepestDepth.ToString());
        view.GetNode<Label>("%SeedTitle").Text = SaveText(save.CustomSeed == null ? "dungeon_seed" : "custom_seed").Trim('_');
        RunDetails.Seed(view.GetNode<Label>("%Seed"), save.Seed, save.CustomSeed, view.GetNode<Label>("%SeedTitle"));
        BindAction(view, "ContinueSavedRunButton", () =>
        {
            if (_loadRequestId.HasValue || _deleteRequestId.HasValue) return;
            _details.Busy = true;
            view.GetNode<Button>("%ContinueSavedRunButton").Disabled = true;
            view.GetNode<Button>("%DeleteSavedRunButton").Disabled = true;
            _loadRequestId = RequestId.NewId();
            this.SendCommandDetached(new LoadSavedRunCommand(_loadRequestId.Value, save.SlotId));
        }, SaveText("continue"));
        BindAction(view, "DeleteSavedRunButton", () => ConfirmDeletion(save.SlotId), SaveText("erase"));
        StyleSaveText(view);
    }

    private void ConfirmDeletion(string slotId)
    {
        _confirmation = ShowSaveLayer("panel/saved_run/confirm_panel", out var view);
        view.GetNode<Label>("%Prompt").Text = SaveText("erase_warn_title");
        view.GetNode<Label>("%Description").Text = SaveText("erase_warn_body");
        BindAction(view, "CancelButton", _confirmation.Close, SaveText("erase_warn_no"));
        BindAction(view, "ConfirmButton", () =>
        {
            if (_deleteRequestId.HasValue || _loadRequestId.HasValue) return;
            _confirmation.Busy = true;
            view.GetNode<Button>("%ConfirmButton").Disabled = true;
            view.GetNode<Button>("%CancelButton").Disabled = true;
            _deletingSlot = slotId;
            _deleteRequestId = RequestId.NewId();
            this.SendCommandDetached(new DeleteSaveSlotCommand(_deleteRequestId.Value, slotId));
        }, SaveText("erase_warn_yes"));
        StyleSaveText(view);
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
