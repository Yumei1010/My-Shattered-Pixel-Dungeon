using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class ToolbarView : HBoxContainer
{
    [Signal] public delegate void ToolRequestedEventHandler(string tool, bool held);
    private readonly List<CanvasItem> _toolIcons = [];

    internal void Bind(Action<Button, Action, Action> gesture)
    {
        foreach (var id in new[] { "Backpack", "Search", "Wait" })
        {
            var button = GetNode<Button>(id + "ToolButton");
            gesture(button, () => EmitSignal(SignalName.ToolRequested, id, false),
                () => EmitSignal(SignalName.ToolRequested, id, true));
            _toolIcons.Add(button.GetNode<TextureRect>("Icon"));
        }
        _toolIcons.Add(GetNode<TextureRect>("BackpackToolButton/Arrow"));
    }

    internal void SetDimmed(bool dimmed)
    {
        foreach (var tool in _toolIcons)
            tool.SelfModulate = new Color(tool.SelfModulate, dimmed ? .4f : 1f);
    }
}
