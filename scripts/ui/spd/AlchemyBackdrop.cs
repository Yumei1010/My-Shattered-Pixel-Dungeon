// SPD 4.0.3 (0fbf411d), AlchemyScene, Speck.BUBBLE. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

// 纯表现。水面和两层气泡的相位只随显示时钟变化，不消耗单局随机数。
internal partial class AlchemyBackdrop : Control
{
    private Texture2D _water = null!, _shade = null!, _bubble = null!;
    private readonly record struct Bubble(double Start, float Lifetime, Vector2 Origin);
    private readonly List<Bubble> _bubbles = new(120);
    private readonly Random _visual = new(0);
    private double _seconds, _nextAmbient;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        TextureRepeat = TextureRepeatEnum.Enabled;
        _water = GD.Load<Texture2D>(SpdUiAtlas.EnvironmentRoot + "water0.png");
        _bubble = GD.Load<Texture2D>("res://resource/art/specks/bubble.tres");
        _shade = new GradientTexture2D
        {
            Width = 1, Height = 256, FillFrom = Vector2.Zero, FillTo = Vector2.Down,
            Gradient = new Gradient
            {
                Offsets = [0, .3f, .5f, .7f, .9f],
                Colors = [new Color(0, 0, 0, .4f), new Color(0, 0, 0, .53f), new Color(0, 0, 0, .67f),
                    new Color(0, 0, 0, .8f), Colors.Black]
            }
        };
    }

    public void Burst()
    {
        // 新制作重启发射器，已出现的气泡继续上浮。
        _bubbles.RemoveAll(b => b.Start > _seconds);
        for (int i = 0; i < 100; i++) EmitBubble(_seconds + i * .01, 0);
    }

    private void EmitBubble(double start, float top)
    {
        var origin = new Vector2(_visual.NextSingle() * Size.X, Mathf.Lerp(top, Size.Y, _visual.NextSingle()));
        _bubbles.Add(new Bubble(start, .8f + .7f * _visual.NextSingle(), origin));
    }

    public override void _Process(double delta)
    {
        _seconds += delta;
        var top = Math.Min(Size.Y, Size.Y * .5f + 56);
        for (; _nextAmbient <= _seconds; _nextAmbient += .1) EmitBubble(_nextAmbient, top);
        for (int i = _bubbles.Count - 1; i >= 0; i--)
            if (_seconds >= _bubbles[i].Start + _bubbles[i].Lifetime) _bubbles.RemoveAt(i);
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (Size.X < 1 || Size.Y < 1) return;
        float t = (float)_seconds;
        DrawTextureRectRegion(_water, new Rect2(Vector2.Zero, Size), new Rect2(0, -5 * t, Size.X, Size.Y));
        DrawTextureRect(_shade, new Rect2(Vector2.Zero, Size), false);
        foreach (var b in _bubbles)
        {
            float age = (float)(_seconds - b.Start);
            if (age < 0) continue;
            var at = b.Origin + Vector2.Up * (15 * age) - _bubble.GetSize() / 2;
            DrawTexture(_bubble, at.Round(), new Color(1, 1, 1, Math.Min(1, 5 * age / b.Lifetime)));
        }
    }
}
