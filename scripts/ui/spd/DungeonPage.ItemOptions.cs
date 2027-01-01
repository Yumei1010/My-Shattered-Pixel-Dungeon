using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private sealed record ItemOption(string Name, string Text, Action Choose, bool Enabled = true,
        ItemSpriteRect? Icon = null, string? Info = null, Action? Hold = null);

    // 选物仍由背包处理。确认和效果选择共用物品标题、逻辑倍率和可滚动的选项区。
    private void ShowItemOptions(DungeonViewSnapshot snapshot, string name, string title, ItemSpriteRect? icon,
        string message, IEnumerable<ItemOption> options, Action? cancel = null, bool requireChoice = false, int bodyWidth = 144,
        bool infoIcon = false, string? titleIcon = null, bool centerOnScreen = false)
    {
        if (!ReferenceEquals(_latestSnapshot, snapshot) || !HasActiveViewSession) return;
        CancelAutoWalk();
        var layer = MenuLayer.Open(this, name);
        layer.RequireChoice = requireChoice;
        if (layer.Surface.Size.X < layer.Surface.Size.Y) bodyWidth = Math.Min(bodyWidth, 120);
        var panel = InventoryDialog(layer, "item_options", bodyWidth + 12, 56, centerOnScreen);
        var titleX = icon.HasValue || infoIcon || titleIcon != null ? 25 : 6;
        if (titleIcon != null) Art(panel, titleIcon, 6, 6, 16);
        else if (infoIcon) Art(panel, "info", 7, 7, 14);
        else if (icon is { } image) InventoryIcon(panel, image, 6, 6);
        var heading = Caption(panel, "ItemTitle", title, dialog: true);
        heading.Position = new(titleX, 6);
        heading.Size = new(bodyWidth + 6 - titleX, 16);
        heading.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        heading.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
        var scroll = panel.GetNode<ScrollContainer>("Choices");
        scroll.Size = new(bodyWidth, 26);
        var rows = Rows(scroll);
        rows.AddThemeConstantOverride("separation", 2);
        if (!string.IsNullOrWhiteSpace(message))
        {
            var body = Rich(rows, message);
            body.Name = "Message";
            body.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        }

        bool chosen = false;
        bool Current() => ReferenceEquals(_latestSnapshot, snapshot) && HasActiveViewSession && !HasPendingIntentRequest;
        layer.Dismissed += () => { if (!chosen && Current()) cancel?.Invoke(); };
        void Choose(Action action)
        {
            if (chosen || !layer.IsVisibleInTree() || !MenuLayer.IsTop(layer)) return;
            chosen = true;
            layer.Close();
            if (Current()) action();
        }

        foreach (var option in options)
        {
            var row = UiScenes.Add<Control>(rows, "component/dungeon/option_row");
            bool info = !string.IsNullOrWhiteSpace(option.Info);
            int width = info ? bodyWidth - 18 : bodyWidth;
            int inset = option.Icon != null ? 19 : 2;
            var button = row.GetNode<Button>("Action");
            button.Name = option.Name;
            BindButton(button, option.Enabled ? () => { if (option.Hold == null) Choose(option.Choose); } : null);
            if (option.Icon is { } symbol) InventoryIcon(button, symbol, 2, 1);
            if (option.Enabled && option.Hold != null)
                BindHold(button, () => Choose(option.Choose), () => Choose(option.Hold), owner: layer);
            int size = 9;
            int available = width - inset - 2;
            while (size > 7 && SpdTypography.DialogFont(size).GetStringSize(option.Text, fontSize: size).X > available) size--;
            var label = button.GetNode<Label>("Caption");
            label.AddThemeFontSizeOverride("font_size", size);
            label.Text = option.Text;
            SpdTypography.StyleLabel(label, dialog: true);
            label.Position = new(inset, 0);
            label.Size = new(available, 18);
            label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            label.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
            float height = Math.Max(18, label.GetMinimumSize().Y + 4);
            row.CustomMinimumSize = new(0, height);
            button.Size = new(width, height);
            label.Size = new(available, height);
            if (info)
            {
                var more = Btn(row, option.Name + "Info", "", width, 0, 18, height, () =>
                    ShowItemOptions(snapshot, "ItemOptionInfo", TitleCase(option.Text), null, option.Info!,
                        [], bodyWidth: 120, infoIcon: true), "");
                Art(more, "info", 2, (height - 14) / 2, 14);
            }
        }

        void Fit()
        {
            float top = 8 + Math.Max(16, heading.GetMinimumSize().Y);
            float bodyHeight = Math.Max(18, rows.GetCombinedMinimumSize().Y);
            float height = Math.Min(bodyHeight, Math.Max(18, DetailHeight(layer.Surface.Size) - top - 6));
            scroll.Position = new(6, top);
            scroll.Size = new(bodyWidth, height);
            panel.Size = new(bodyWidth + 12, top + height + 6);
        }
        rows.MinimumSizeChanged += Fit;
        heading.MinimumSizeChanged += Fit;
        layer.Resized += Fit;
        Fit();
    }
}
