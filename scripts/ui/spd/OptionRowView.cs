using Godot;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>选项和旁侧说明各有独立的点击区域。长按沿用页面的手势取消机制。</summary>
public sealed partial class OptionRowView : Control
{
    [Signal] public delegate void ChosenEventHandler(bool held);
    [Signal] public delegate void InfoRequestedEventHandler();

    private Button _action = null!;
    private Label _caption = null!;
    private Button? _more;
    private TextureRect? _infoIcon;

    internal void Bind(string key, string text, bool enabled, ItemSpriteRect? icon, bool hasInfo,
        Action<Button, Action, Action>? bindHold = null)
    {
        if (_action != null) throw new InvalidOperationException("Option row already bound.");
        _action = GetNode<Button>("Action");
        _action.Name = key;
        _caption = _action.GetNode<Label>("Caption");
        _caption.Text = text;
        _caption.Position = new(icon.HasValue ? 19 : 2, 0);
        if (icon is { } symbol) InventoryIcon(_action, symbol, 2, 1);

        void Choose(bool held)
        {
            if (enabled && Active(_action)) EmitSignal(SignalName.Chosen, held);
        }
        BindButton(_action, enabled ? () => { if (bindHold == null) Choose(false); } : null);
        if (enabled) bindHold?.Invoke(_action, () => Choose(false), () => Choose(true));
        if (hasInfo)
        {
            _more = Btn(this, key + "Info", "", 0, 0, 18, 18, () =>
            {
                if (_more != null && Active(_more)) EmitSignal(SignalName.InfoRequested);
            }, "");
            _infoIcon = Art(_more, "info", 2, 2, 14);
        }
        Fit(Size.X);
    }

    private bool Active(Button button) => !IsQueuedForDeletion() && !button.Disabled &&
        !button.IsQueuedForDeletion() && button.IsVisibleInTree() && IsAncestorOf(button);

    internal void Fit(float width)
    {
        float actionWidth = width - (_more == null ? 0 : 18);
        float available = Math.Max(1, actionWidth - _caption.Position.X - 2);
        int fontSize = Math.Max(7, SpdTypography.FitDialogSize(_caption.Text, available));
        _caption.AddThemeFontSizeOverride("font_size", fontSize);
        SpdTypography.StyleLabel(_caption, dialog: true);
        _caption.Size = new(available, 18);
        float height = Math.Max(18, _caption.GetMinimumSize().Y + 4);
        CustomMinimumSize = new(0, height);
        _action.Size = new(actionWidth, height);
        _caption.Size = new(available, height);
        if (_more == null) return;
        _more.Position = new(actionWidth, 0);
        _more.Size = new(18, height);
        _infoIcon!.Position = new(2, (height - 14) / 2);
    }
}
