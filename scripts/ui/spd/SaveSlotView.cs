using Godot;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.events;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using static MyShatteredPixelDungeon.scripts.ui.spd.SaveWidgets;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class SaveSlotView : Button
{
    [Signal] public delegate void SelectedEventHandler();

    internal void Bind(SaveSlotSummaryReadyEvent slot)
    {
        var row = this;
        // 存档名和时间跟随字体偏好，楼层与等级始终使用自带描边的位图数字。
        StyleSaveText(row.GetNode<Control>("Summary/Names"));
        SpdTypography.ApplyBitmap(row.GetNode<Label>("%Depth"));
        SpdTypography.ApplyBitmap(row.GetNode<Label>("%Level"));
        if (slot.Summary is { } summary)
        {
            var hero = SpdHeroCatalog.All.First(h => h.Id == summary.HeroClassId);
            FillSlot(row, summary, hero);
            row.Pressed += () => { SpdUiAudio.PlayClick(row); EmitSignal(SignalName.Selected); };
        }
        else
        {
            row.GetNode<Label>("%HeroName").Text = Local("存档异常", "存檔異常", "Save error");
            row.GetNode<Label>("%SavedAt").Text = slot.SlotId;
            row.GetNode<Control>("Summary/DepthBadge").Hide();
            row.GetNode<Control>("Summary/LevelBadge").Hide();
            row.Pressed += () => EmitSignal(SignalName.Selected);
        }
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
}
