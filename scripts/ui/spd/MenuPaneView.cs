using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class MenuPaneView : Control
{
    [Signal] public delegate void JournalRequestedEventHandler();
    [Signal] public delegate void PauseRequestedEventHandler();
    [Signal] public delegate void DepthRequestedEventHandler();

    internal void Bind()
    {
        GetNode<Button>("PauseMenuButton").Pressed += () => EmitSignal(SignalName.PauseRequested);
        GetNode<Button>("HudJournalButton").Pressed += () => EmitSignal(SignalName.JournalRequested);
        GetNode<Button>("DepthButton").Pressed += () => EmitSignal(SignalName.DepthRequested);
    }
}
