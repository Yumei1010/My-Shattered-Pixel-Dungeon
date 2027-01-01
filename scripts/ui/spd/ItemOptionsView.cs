using Godot;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>物品选项窗口按输入顺序转发索引。说明正文不参与编号。</summary>
public sealed partial class ItemOptionsView : Panel
{
    [Signal] public delegate void OptionRequestedEventHandler(int index, bool held);
    [Signal] public delegate void InfoRequestedEventHandler(int index);

    internal sealed record Entry(string Name, string Text, bool Enabled = true, ItemSpriteRect? Icon = null,
        bool HasInfo = false, bool CanHold = false);

    private Label _heading = null!;
    private ScrollContainer _scroll = null!;
    private VBoxContainer _rows = null!;
    private int _preferredWidth;
    private int _width;

    internal void Bind(string title, ItemSpriteRect? icon, string message, IReadOnlyList<Entry> entries,
        int bodyWidth = 144, bool infoIcon = false, string? titleIcon = null,
        Action<Button, Action, Action>? bindHold = null)
    {
        if (_heading != null) throw new InvalidOperationException("Item options already bound.");
        _preferredWidth = bodyWidth;
        _heading = Caption(this, "ItemTitle", title, dialog: true);
        _heading.Position = new(icon.HasValue || infoIcon || titleIcon != null ? 25 : 6, 6);
        if (titleIcon != null) Art(this, titleIcon, 6, 6, 16);
        else if (infoIcon) Art(this, "info", 7, 7, 14);
        else if (icon is { } image) InventoryIcon(this, image, 6, 6);

        _scroll = GetNode<ScrollContainer>("Choices");
        _rows = Rows(_scroll);
        if (!string.IsNullOrWhiteSpace(message))
        {
            var body = Rich(_rows, message);
            body.Name = "Message";
            body.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        }

        foreach (var (index, entry) in entries.Index())
        {
            var row = UiScenes.Add<OptionRowView>(_rows, "component/dungeon/option_row");
            row.Bind(entry.Name, entry.Text, entry.Enabled, entry.Icon, entry.HasInfo, entry.CanHold ? bindHold : null);
            bool Active() => !IsQueuedForDeletion() && !row.IsQueuedForDeletion() &&
                row.IsVisibleInTree() && row.GetParent() == _rows;
            row.Chosen += held =>
            {
                if (Active() && entry.Enabled && (!held || entry.CanHold))
                    EmitSignal(SignalName.OptionRequested, index, held);
            };
            row.InfoRequested += () =>
            {
                if (Active() && entry.HasInfo) EmitSignal(SignalName.InfoRequested, index);
            };
        }
        _rows.MinimumSizeChanged += Fit;
        _heading.MinimumSizeChanged += Fit;
        Fit();
    }

    public override void _EnterTree()
    {
        if (GetParentControl() is { } surface) surface.Resized += Fit;
        Fit();
    }

    public override void _ExitTree()
    {
        if (GetParentControl() is { } surface) surface.Resized -= Fit;
    }

    private void Fit()
    {
        if (_rows == null || !IsInsideTree()) return;
        var space = GetParentControl()?.Size ?? GetViewportRect().Size;
        int width = space.X < space.Y ? Math.Min(_preferredWidth, 120) : _preferredWidth;
        if (width != _width)
        {
            _width = width;
            _heading.Size = new(width + 6 - _heading.Position.X, 16);
            foreach (var row in _rows.GetChildren().OfType<OptionRowView>()) row.Fit(width);
        }
        float top = 8 + Math.Max(16, _heading.GetMinimumSize().Y);
        float bodyHeight = Math.Max(18, _rows.GetCombinedMinimumSize().Y);
        float height = Math.Min(bodyHeight, Math.Max(18, DetailHeight(space) - top - 6));
        _scroll.Position = new(6, top);
        _scroll.Size = new(width, height);
        Size = new(width + 12, top + height + 6);
    }
}
