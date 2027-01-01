using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class DungeonHudView : Control
{
    [Signal] public delegate void HeroRequestedEventHandler();
    internal StatusPaneView Status { get; private set; } = null!;
    internal ToolbarView Toolbar { get; private set; } = null!;
    internal MenuPaneView Menu { get; private set; } = null!;
    internal GameLogView Log { get; private set; } = null!;

    internal void Bind()
    {
        Log = GetNode<GameLogView>("GameLogPanel");
        Toolbar = GetNode<ToolbarView>("Dock/DesktopToolbar");
        Status = GetNode<StatusPaneView>("StatusPane");
        Menu = GetNode<MenuPaneView>("MenuPane");
        Menu.Bind();
        Status.Bind();
        Status.HeroRequested += () => EmitSignal(SignalName.HeroRequested);
        GetNode<Button>("HeroBarsButton").Pressed += () => EmitSignal(SignalName.HeroRequested);
    }

    internal void Layout(Vector2 viewport, float zoom)
    {
        SetAnchorsPreset(LayoutPreset.TopLeft);
        Scale = Vector2.One * zoom;
        Size = viewport / zoom;
        Position = Vector2.Zero;
    }
}
