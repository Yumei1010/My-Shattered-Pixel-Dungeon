using Godot;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>背包格、快捷栏和 HUD 按钮共用一个延迟提示，以父控件的逻辑坐标定位。</summary>
public sealed partial class ItemHintView : PanelContainer
{
    private sealed record Watcher(Action Enter, Action Exit, Action Remove)
    {
        public string Text = "";
    }

    private readonly Dictionary<Button, Watcher> _watchers = new();
    private Button? _target;
    private Func<string>? _text;
    private bool _wrap;
    private double _elapsed;
    internal bool HasTarget => _target != null;

    internal void Watch(Button button, string text, bool wrap = false)
    {
        if (!_watchers.TryGetValue(button, out var watcher))
        {
            watcher = new(() => Begin(button, () => _watchers[button].Text, wrap),
                () => End(button), () => Unwatch(button));
            _watchers.Add(button, watcher);
            button.TooltipText = "";
            button.MouseEntered += watcher.Enter;
            button.MouseExited += watcher.Exit;
            button.TreeExiting += watcher.Remove;
        }
        watcher.Text = text;
    }

    private void Unwatch(Button button)
    {
        End(button);
        if (!_watchers.Remove(button, out var watcher) || !IsInstanceValid(button)) return;
        button.MouseEntered -= watcher.Enter;
        button.MouseExited -= watcher.Exit;
        button.TreeExiting -= watcher.Remove;
    }

    public override void _ExitTree()
    {
        Clear();
        foreach (var button in _watchers.Keys.ToArray()) Unwatch(button);
    }

    internal void Begin(Button source, Func<string> text, bool wrap = false)
    {
        Clear();
        _target = source;
        _text = text;
        _wrap = wrap;
    }

    internal void End(Button source)
    {
        if (_target == source) Clear();
    }

    internal void Clear()
    {
        _target = null;
        _text = null;
        _elapsed = 0;
        Hide();
    }

    internal void Advance(double delta)
    {
        if (_target is not { } target || _text == null) return;
        if (!IsInstanceValid(target) || target.IsQueuedForDeletion() || !target.IsVisibleInTree() ||
            IsQueuedForDeletion() || GetParentControl() is not { } hud || !hud.IsVisibleInTree())
        {
            Clear();
            return;
        }
        _elapsed += delta;
        if (_elapsed < .3) return;
        string text = _text();
        if (string.IsNullOrEmpty(text)) { Clear(); return; }
        var caption = GetNode<Label>("Caption");
        if (!Visible || caption.Text != text)
        {
            SpdTypography.StyleLabel(caption);
            caption.AutowrapMode = _wrap ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off;
            if (_wrap)
            {
                // 楼层说明先确定换行宽度，再按行数测量高度。
                caption.CustomMinimumSize = caption.Size = new(75, 0);
                caption.AddThemeConstantOverride("line_spacing", -2);
            }
            else
            {
                caption.CustomMinimumSize = Vector2.Zero;
                caption.RemoveThemeConstantOverride("line_spacing");
            }
            caption.Text = text;
            Show();
            ResetSize();
        }
        var rect = hud.GetGlobalTransform().AffineInverse() * target.GetGlobalRect();
        var above = rect.Position - new Vector2(0, Size.Y + 1);
        if (above.Y < 0) above.Y = rect.End.Y + (_wrap ? -1 : 1);
        Position = above.Clamp(Vector2.Zero, (hud.Size - Size).Max(Vector2.Zero)).Round();
    }
}
