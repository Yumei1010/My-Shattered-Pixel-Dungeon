using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class RandomHeroView : Panel
{
    [Signal] public delegate void ConfirmedEventHandler(bool randomize);
    [Signal] public delegate void CancelledEventHandler();

    internal void Bind(Control surface)
    {
        var box = this;
        void Center() => box.Position = ((surface.Size - box.Size) / 2).Round();
        surface.Resized += Center;
        TreeExiting += () => surface.Resized -= Center;
        Center();
        const string key = "scenes.heroselectscene.randomize_";
        bool randomize = true;
        var hero = box.GetNode<Button>("RandomizeClass");
        Caption(hero, "Caption", T(key + "hero"));
        var check = hero.GetNode<TextureRect>("Icon");
        BindButton(hero, () =>
        {
            randomize = !randomize;
            check.Texture = GD.Load<Texture2D>("res://resource/art/icons/" + (randomize ? "checked" : "unchecked") + ".tres");
        });
        var challenges = BindButton(box.GetNode<Button>("RandomizeChallenges"), null);
        Caption(challenges, "Caption", T(key + "chals"));
        BindButton(GetNode<Button>("RandomizeConfirm"), () => EmitSignal(SignalName.Confirmed, randomize), T(key + "confirm"));
        BindButton(GetNode<Button>("RandomizeCancel"), () => EmitSignal(SignalName.Cancelled), T(key + "cancel"));
    }
}
