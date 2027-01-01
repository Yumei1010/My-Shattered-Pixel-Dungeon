// SPD 4.0.3 (0fbf411d), WndChooseSubclass and WndChooseAbility. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>职业与护甲能力共用可滚动的说明列表。随机选择和取消独立于列表下标。</summary>
public sealed partial class QuestChoiceView : ItemDialogView
{
    [Signal] public delegate void ChoiceRequestedEventHandler(int index);
    [Signal] public delegate void InfoRequestedEventHandler(int index);
    [Signal] public delegate void RandomRequestedEventHandler();
    [Signal] public delegate void CancelRequestedEventHandler();

    internal sealed record Entry(string Name, string Description);
    private ScrollContainer _scroll = null!;
    private VBoxContainer _rows = null!;

    internal void Bind(ItemSpriteRect sprite, string title, string message, string? randomTitle, string cancel,
        IReadOnlyList<Entry> entries)
    {
        if (_scroll != null) throw new InvalidOperationException("Quest choice already bound.");
        InventoryIcon(this, sprite, 6, 6);
        Caption(this, "ItemTitle", title);
        if (randomTitle != null)
        {
            var shuffle = GetNode<Button>("QuestRandom");
            BindButton(shuffle, () => { if (Active(shuffle)) EmitSignal(SignalName.RandomRequested); });
            shuffle.TooltipText = randomTitle;
            Art(shuffle, "shuffle", 1, 1, 14);
            shuffle.Show();
        }
        var back = GetNode<Button>("QuestCancel");
        BindButton(back, () => { if (Active(back)) EmitSignal(SignalName.CancelRequested); }, cancel);
        _scroll = GetNode<ScrollContainer>("Choices");
        _rows = Rows(_scroll);
        Rich(_rows, message);
        foreach (var (index, entry) in entries.Index()) AddChoice(entry, index);
        _rows.MinimumSizeChanged += Fit;
        Fit();
    }

    private void AddChoice(Entry entry, int index)
    {
        var row = Row(_rows, 20);
        Button button = null!;
        button = Btn(row, entry.Name, "", 0, 0, 110, 20, () =>
        {
            if (Active(button)) EmitSignal(SignalName.ChoiceRequested, index);
        }, "red_button");
        var caption = Rich(button, entry.Description);
        caption.Position = new(3, 2);
        caption.Size = new(104, 16);
        Button more = null!;
        more = Btn(row, entry.Name + "Info", "", 110, 0, 20, 20, () =>
        {
            if (Active(more)) EmitSignal(SignalName.InfoRequested, index);
        }, "");
        var icon = Art(more, "info", 3, 3, 14);
        void FitRow()
        {
            float height = Math.Max(20, caption.GetContentHeight() + 4);
            row.CustomMinimumSize = new(0, height);
            button.Size = new(110, height);
            more.Size = new(20, height);
            icon.Position = new(3, Mathf.Floor((height - 14) / 2));
        }
        caption.MinimumSizeChanged += FitRow;
        FitRow();
    }

    protected override void Fit()
    {
        if (_rows == null || !IsInsideTree()) return;
        float height = Math.Min(_rows.GetCombinedMinimumSize().Y, Math.Max(36, AvailableSize.Y - 62));
        _scroll.Size = new(130, height);
        Size = new(142, 50 + height);
    }
}
