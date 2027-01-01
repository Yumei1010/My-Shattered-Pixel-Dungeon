using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class GameLogView : Control
{
    internal RichTextLabel Label => GetNode<RichTextLabel>("GameLogLabel");

    internal void Avoid(Control prompt, Vector2 scale)
    {
        var log = this;
        // 小窗口并排空间不足时整块上移，避免将日志挤成单字列。
        var at = prompt.GlobalPosition / scale;
        var lift = prompt.Visible && at.X < log.Size.X ? Mathf.Min(0, at.Y - 2 - log.Position.Y - log.Size.Y) : 0;
        Label.OffsetTop = lift + Math.Min(0, log.Size.Y - Label.GetContentHeight());
        Label.OffsetBottom = lift;
    }
}
