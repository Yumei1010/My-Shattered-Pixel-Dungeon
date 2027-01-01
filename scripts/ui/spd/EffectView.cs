// SPD 4.0.3 (0fbf411d), StatusPane.update and Visual.tint. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class EffectView : Button
{
    [Signal] public delegate void InspectRequestedEventHandler();
    internal void Bind(DungeonPage.Effect effect, bool compact, int gap)
    {
        var button = this;
        if (effect.Id != null) button.Name = effect.Id;
        if (compact) button.SetMeta("effect_key", effect.Id ?? effect.Name);
        var icon = button.GetNode<TextureRect>("Glyph");
        icon.Texture = effect.Icon.Texture;
        icon.Modulate = effect.Icon.Tint;
        if (!compact)
        {
            button.MouseFilter = MouseFilterEnum.Pass;
            var name = button.GetNode<Label>("Name");
            SpdTypography.StyleLabel(name);
            name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            name.Text = effect.Name;
        }
        if (compact && effect.Value.Length > 0)
        {
            // 加入树并设置位图字体后再测量，避免默认字体把多位数字挤出滚动区。
            var value = button.GetNode<Label>("Value");
            SpdTypography.ApplyBitmap(value);
            value.Text = effect.Value;
            var color = effect.CounterTint ?? (effect.Id is "WarriorShield" or "Barrier" ? Colors.Green : Colors.White);
            value.Modulate = new Color(color, .7f);
            float width = value.GetThemeFont("font").GetStringSize(effect.Value, fontSize: 8).X;
            float right = 16 + Math.Min(0, gap);
            float scale = width > right ? .5f : 1;
            value.Scale = Vector2.One * scale;
            value.Size = new(width, 8);
            value.Position = new(right - width * scale, 16 - 8 * scale);
        }
        button.TooltipText = effect.Name;
        Pressed += () => EmitSignal(SignalName.InspectRequested);
    }
}
