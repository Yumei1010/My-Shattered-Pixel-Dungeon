using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class AlchemyView : Control
{
    [Signal] public delegate void LayoutRequestedEventHandler();
    internal AlchemyBackdrop Background => GetNode<AlchemyBackdrop>("AlchemyBubbles");
    internal WorkbenchView? Content { get; private set; }

    internal WorkbenchView Rebuild(Vector2 size)
    {
        if (Content != null)
        {
            RemoveChild(Content);
            Content.QueueFree();
        }
        Content = UiScenes.Add<WorkbenchView>(this, "panel/dungeon/workbench");
        Content.Size = size;
        return Content;
    }

    private void ResizeSurface() => EmitSignal(SignalName.LayoutRequested);

    public override void _EnterTree()
    {
        if (GetParentControl() is { } surface) surface.Resized += ResizeSurface;
    }

    public override void _ExitTree()
    {
        if (GetParentControl() is { } surface) surface.Resized -= ResizeSurface;
    }
}
