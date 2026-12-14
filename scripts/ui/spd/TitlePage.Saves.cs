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
    private bool _deleteCorrupt;
    private MenuLayer? _startMenu, _details, _confirmation;

    private MenuLayer ShowSaveLayer(string path, out Control view)
    {
        view = GD.Load<PackedScene>($"res://scenes/ui/{path}.tscn").Instantiate<Control>();
        var layer = MenuLayer.Open(this, view.Name + "Layer");
        layer.Mount(view);
        return layer;
    }

    private static void BindAction(Control view, string name, Action action, string? text = null)
    {
        var button = view.GetNode<Button>("%" + name);
        if (text != null) button.Text = text;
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
        if (age.TotalMinutes < 2) return T("scenes.startscene.one_minute_ago");
        var (key, value) = age.TotalDays >= 30 ? ("months", age.TotalDays / 30) :
            age.TotalDays >= 1 ? ("days", age.TotalDays) :
            age.TotalHours >= 1 ? ("hours", age.TotalHours) : ("minutes", age.TotalMinutes);
        return T($"scenes.startscene.{key}_ago").Replace("%d", ((int)value).ToString());
    }

    private void OpenStartMenu(SaveSlotSummary save)
    {
        var hero = SpdHeroCatalog.All.First(h => h.Id == save.HeroClassId);
        _uiLayer.Hide();
        _startMenu = ShowSaveLayer("menu/start_menu/start_menu", out var view);
        _startMenu.Dismissed = _uiLayer.Show;
        view.GetNode<Label>("%StartTitle").Text = T("scenes.startscene.title");
        view.GetNode<TextureRect>("%Avatar").Texture = SpdHeroCatalog.GetHudAvatar(hero);
        view.GetNode<TextureRect>("%LevelIcon").Texture =
            GD.Load<Texture2D>($"res://resource/art/items/{HeroPreview.ClassIcon(hero.Id)}.tres");
        view.GetNode<Label>("%HeroName").Text = save.HeroNameZh;
        view.GetNode<Label>("%SavedAt").Text = SaveAge(save.SavedAtUtc);
        view.GetNode<Label>("%Depth").Text = save.Depth.ToString();
        view.GetNode<Label>("%Level").Text = save.HeroLevel.ToString();
        BindAction(view, "BackButton", _startMenu.Close);
        BindAction(view, "SavedRunButton", () => ShowSaveDetails(save, hero));
        BindAction(view, "NewAdventureButton", () => ConfirmSaveAction(false), T("scenes.startscene.new"));
    }

    private static string SaveText(string key) => T("windows.wndgameinprogress." + key);

    private void ShowSaveDetails(SaveSlotSummary save, SpdHeroDefinition hero)
    {
        _details = ShowSaveLayer("panel/saved_run/saved_run_panel", out var view);
        view.GetNode<TextureRect>("%Portrait").Texture = SpdHeroCatalog.GetHudAvatar(hero);
        view.GetNode<Label>("%Name").Text = save.HeroNameZh;
        view.GetNode<Label>("%ClassLevel").Text = SaveText("title")
            .Replace("%1$d", save.HeroLevel.ToString()).Replace("%2$s", T("actors.hero.heroclass." + hero.Id));
        void Stat(string name, string key, string value)
        {
            var label = view.GetNode<Label>("%" + name + "Title");
            label.Text = key == "gold" ? Language == "eng" ? "Gold" : Language == "zht" ? "金幣" : "金币" : SaveText(key);
            view.GetNode<Label>("%" + name).Text = value;
        }
        Stat("Strength", "str", save.Strength.ToString());
        Stat("Health", "health", $"{save.Hp}/{save.MaxHp}");
        Stat("Experience", "exp", $"{save.Exp}/{save.MaxExp}");
        Stat("Gold", "gold", save.Gold.ToString());
        Stat("Deepest", "depth", save.DeepestDepth.ToString());
        Stat("Seed", "dungeon_seed", save.Seed.ToString());
        BindAction(view, "ContinueSavedRunButton", () =>
        {
            if (_loadRequestId.HasValue || _deleteRequestId.HasValue) return;
            _details.Busy = true;
            view.GetNode<Button>("%ContinueSavedRunButton").Disabled = true;
            view.GetNode<Button>("%DeleteSavedRunButton").Disabled = true;
            _loadRequestId = RequestId.NewId();
            this.SendCommandDetached(new LoadSavedRunCommand(_loadRequestId.Value), _log);
        }, SaveText("continue"));
        BindAction(view, "DeleteSavedRunButton", () => ConfirmSaveAction(true), SaveText("erase"));
    }

    private void ConfirmSaveAction(bool delete, bool corrupt = false)
    {
        _confirmation = ShowSaveLayer("panel/saved_run/confirm_panel", out var view);
        view.GetNode<Label>("%Prompt").Text = delete ? SaveText("erase_warn_title") : "开始新游戏？";
        view.GetNode<Label>("%Description").Text = delete ? SaveText("erase_warn_body") : "当前只有一个存档槽，新游戏保存时会覆盖已有进度。";
        BindAction(view, "CancelButton", _confirmation.Close, delete ? SaveText("erase_warn_no") : "返回");
        BindAction(view, "ConfirmButton", () =>
        {
            if (!delete)
            {
                GetTree().ChangeSceneToFile(SpdSessionNavigation.HeroSelectPagePath);
                return;
            }
            if (_deleteRequestId.HasValue || _loadRequestId.HasValue) return;
            _confirmation.Busy = true;
            view.GetNode<Button>("%ConfirmButton").Disabled = true;
            view.GetNode<Button>("%CancelButton").Disabled = true;
            _deleteCorrupt = corrupt;
            _deleteRequestId = RequestId.NewId();
            this.SendCommandDetached(new DeleteSaveSlotCommand(_deleteRequestId.Value), _log);
        }, delete ? SaveText("erase_warn_yes") : "继续选人");
    }

    private void CompleteDeletion(SaveSlotSummaryReadyEvent result)
    {
        _deleteRequestId = null;
        _confirmation!.Busy = false;
        _confirmation.Close();
        if (result.ErrorCode != SaveErrorCode.NotFound || result.HasSave)
        {
            MenuLayer.Open(this).Detail("删除失败", "warning", "无法删除存档，请检查文件权限并重试。");
            return;
        }
        _cachedSummary = null;
        _cachedSaveError = SaveErrorCode.NotFound;
        _cachedSaveDiagnostic = string.Empty;
        if (_deleteCorrupt)
        {
            GetTree().ChangeSceneToFile(SpdSessionNavigation.HeroSelectPagePath);
            return;
        }
        _details!.Close();
        _startMenu!.Close();
    }
}
