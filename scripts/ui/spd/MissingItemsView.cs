// SPD 4.0.3 (0fbf411d), WndResurrect. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya, Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class MissingItemsView : Panel
{
    [Signal] public delegate void ConfirmRequestedEventHandler();
    [Signal] public delegate void CancelRequestedEventHandler();
    internal void Bind(Func<string, string> ReviveText)
    {
        var surface = GetParentControl();
        var panel = this;
        FitTitle(panel.GetNode<Label>("Title"), ReviveText("warn_title"));
        var text = BindBody(panel.GetNode<RichTextLabel>("Description"), ReviveText("warn_body"));
        var yes = Btn(panel, "ConfirmMissing", ReviveText("warn_yes"), 6, 46, 140, 18, () =>
        {
            EmitSignal(SignalName.ConfirmRequested);
        }, "red_button");
        var no = Btn(panel, "Reconsider", ReviveText("warn_no"), 6, 66, 140, 18, () => EmitSignal(SignalName.CancelRequested), "red_button");
        void Place()
        {
            int y = 26 + text.GetContentHeight();
            yes.Position = new(6, y);
            no.Position = new(6, y + 20);
            panel.Size = new(152, y + 44);
            panel.Position = ((surface.Size - panel.Size) / 2).Round();
        }
        surface.Resized += Place;
        TreeExiting += () => surface.Resized -= Place;
        text.MinimumSizeChanged += Place;
        Place();
    }
}
