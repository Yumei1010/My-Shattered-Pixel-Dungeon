using Godot;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.events;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using static MyShatteredPixelDungeon.scripts.ui.spd.SaveWidgets;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class DeleteSaveView : PanelContainer
{
    [Signal] public delegate void ConfirmRequestedEventHandler();
    [Signal] public delegate void CancelRequestedEventHandler();

    public override void _Ready()
    {
        GetNode<Label>("%Prompt").Text = SaveText("erase_warn_title");
        GetNode<Label>("%Description").Text = SaveText("erase_warn_body");
        BindAction(this, "ConfirmButton", () => EmitSignal(SignalName.ConfirmRequested), SaveText("erase_warn_yes"));
        BindAction(this, "CancelButton", () => EmitSignal(SignalName.CancelRequested), SaveText("erase_warn_no"));
        StyleSaveText(this);
    }

    internal void DisableActions()
    {
        GetNode<Button>("%ConfirmButton").Disabled = true;
        GetNode<Button>("%CancelButton").Disabled = true;
    }
}
