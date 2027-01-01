using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class MapPromptView : Panel
{
    [Signal] public delegate void CancelRequestedEventHandler();

    internal void Bind(bool throwing)
    {
        var cancel = GetNode<Button>(throwing ? "CancelThrow" : "CancelExamine");
        if (throwing)
        {
            TopLevel = true;
            SetAnchorsPreset(LayoutPreset.TopLeft);
            MouseFilter = MouseFilterEnum.Ignore;
            Skin(cancel, "");
        }
        cancel.Pressed += () => EmitSignal(SignalName.CancelRequested);
    }

    internal void Layout(Control hud, bool throwing, float right)
    {
        var panel = this;
        string cancelName = throwing ? "CancelThrow" : "CancelExamine";
        var prompt = panel.GetNode<Label>("Prompt");
        var cancel = panel.GetNode<Button>(cancelName);
        // Toast 留两侧内边距及文字到关闭图标的间隙，按钮热区独立于图标宽度。
        const int inset = 6, gap = 2;
        float textWidth = SpdTypography.CaptionWidth(prompt);
        float width = textWidth + inset * 2 + gap + cancel.Icon.GetWidth();
        var left = Mathf.Max(0, Mathf.Min((hud.Size.X - width) / 2, right - width));
        panel.Size = new(width, panel.Size.Y);
        var status = hud.GetNode<Control>("StatusPane");
        var top = hud.Size.Y - 60;
        if (left < status.Size.X)
            top = Mathf.Min(top, hud.Size.Y - status.Size.Y - 2 - panel.Size.Y);
        // 奇数逻辑宽度在偶数倍率下可能居于半格。投掷提示按屏幕像素取整，图标与实际命中区一致。
        if (throwing)
        {
            panel.Scale = hud.Scale;
            panel.Position = (new Vector2(left, top) * hud.Scale).Round();
        }
        else panel.Position = new(Mathf.Round(left), top);
        prompt.Position = new(inset, prompt.GetLineCount() == 1 ? 1 : 0);
        prompt.Size = new(textWidth, panel.Size.Y);
        if (throwing)
        {
            cancel.Size = cancel.Icon.GetSize();
            cancel.Position = new(width - inset - cancel.Size.X, (panel.Size.Y - cancel.Size.Y) / 2);
            return;
        }
        cancel.Position = new(Mathf.Max(prompt.Position.X + prompt.Size.X,
            width - inset - (cancel.Size.X + cancel.Icon.GetWidth()) / 2), (panel.Size.Y - cancel.Size.Y) / 2);
    }
}
