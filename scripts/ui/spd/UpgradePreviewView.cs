// SPD 4.0.3 (0fbf411d), WndUpgrade. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>显示已筛选的属性对照和提示。确认或返回只通知本次预览的宿主。</summary>
public sealed partial class UpgradePreviewView : ItemDialogView
{
    [Signal] public delegate void UpgradeRequestedEventHandler();
    [Signal] public delegate void BackRequestedEventHandler();

    internal sealed record Stat(string Caption, string Before, string After);
    internal sealed record Notice(string Text, bool Positive);

    private ScrollContainer _viewport = null!;
    private VBoxContainer _rows = null!;

    internal void Bind(ItemSnapshot target, ItemSpriteRect sprite, int current, int next, string title,
        string message, string tooltip, string upgrade, string back, IReadOnlyList<Stat> stats, IReadOnlyList<Notice> notices)
    {
        if (_viewport != null) throw new InvalidOperationException("Upgrade preview already bound.");
        InventoryIcon(this, sprite, 5, 5);
        FitTitle(GetNode<Label>("ItemTitle"), title);
        _viewport = GetNode<ScrollContainer>("Choices");
        _rows = Rows(_viewport);
        Rich(_rows, message);
        var icons = Row(_rows, 20);
        var tileColor = ItemSlotView.InventoryBackground(target, equipped: false);
        for (int i = 0; i < 2; i++)
        {
            int level = i == 0 ? current : next;
            var tile = Divider(icons, 66 + i * 30, 1, 18, 18);
            tile.Color = tileColor;
            InventoryIcon(tile, target.SpriteRect, 1, 1);
            var color = !target.FullyIdentified && i == 0 ? Colors.White :
                new Color(target.Bonuses.CurseInfused ? "8800ff" : "44ff44");
            string text = target.FullyIdentified ? (level == 0 ? "" : level.ToString("+0;-0")) : (i == 0 ? "?" : "+1?");
            RightItemDigits(tile, i == 0 ? "CurrentLevel" : "NextLevel", text, color, top: tile.Size.Y - 7, inset: 0);
        }

        foreach (var stat in stats)
        {
            var row = Row(_rows, 8);
            var caption = Text(row, stat.Caption, 0, 0, 60, 8, 6);
            caption.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            caption.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
            float height = Math.Max(8, caption.GetMinimumSize().Y);
            row.CustomMinimumSize = new(0, height);
            Text(row, stat.Before, 60, 0, 30, height, 6);
            Text(row, stat.After, 90, 0, 30, height, 6);
        }
        foreach (var notice in notices)
            Rich(_rows, notice.Text).AddThemeColorOverride("default_color", new Color(notice.Positive ? "00ff00" : "ff8800"));

        var offer = GetNode<Button>("ConfirmUpgrade");
        offer.TooltipText = tooltip;
        BindAction(offer, upgrade, sprite, SignalName.UpgradeRequested);
        BindAction(GetNode<Button>("UpgradeBack"), back, null, SignalName.BackRequested);
        _rows.MinimumSizeChanged += Fit;
        Fit();
    }

    private void BindAction(Button button, string text, ItemSpriteRect? sprite, StringName signal)
    {
        BindButton(button, () => { if (Active(button)) EmitSignal(signal); });
        int size = 9;
        while (size > 6 && MenuWidgets.Font.GetStringSize(text, fontSize: size).X > 40) size--;
        float x = Mathf.Floor(Math.Max(1, (button.Size.X - 18 - MenuWidgets.Font.GetStringSize(text, fontSize: size).X) / 2));
        var icon = sprite is { } image ? InventoryIcon(button, image, x, 0) : Art(button, "exit", x, 0, 16);
        icon.StretchMode = TextureRect.StretchModeEnum.KeepCentered;
        Text(button, text, x + 18, 0, button.Size.X - x - 18, 16, size, align: HorizontalAlignment.Left);
    }

    protected override void Fit()
    {
        if (_rows == null || !IsInsideTree()) return;
        float height = Math.Min(_rows.GetCombinedMinimumSize().Y, Math.Max(24, DetailHeight(AvailableSize) - 48));
        _viewport.Size = new(120, height);
        Size = new(132, height + 48);
    }
}
