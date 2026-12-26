// SPD 4.0.3 (0fbf411d), AlchemyScene. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

// 纯表现。水面和两层气泡的相位只随显示时钟变化，不消耗单局随机数。
internal partial class AlchemyBackdrop : Control
{
    private Texture2D _water = null!, _shade = null!, _bubble = null!;
    private double _seconds, _lastBurst = -10;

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

    public void Burst() => _lastBurst = _seconds;

    public override void _Process(double delta)
    {
        _seconds += delta;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (Size.X < 1 || Size.Y < 1) return;
        float t = (float)_seconds;
        DrawTextureRectRegion(_water, new Rect2(Vector2.Zero, Size), new Rect2(0, -5 * t, Size.X, Size.Y));
        DrawTextureRect(_shade, new Rect2(Vector2.Zero, Size), false);
        for (int i = 0; i < 15; i++)
            Bubble(i, (t * (.11f + i % 5 * .012f) + i * .618034f) % 1f, 84);
        float since = (float)(_seconds - _lastBurst);
        if (since >= 8) return;
        for (int i = 0; i < 112; i++)
        {
            float age = (since - i % 23 * .067f) / (3f + i % 13 * .27f);
            if (age is > 0 and < 1) Bubble(i + 17, age, Size.Y + 12);
        }
    }

    private void Bubble(int i, float age, float height)
    {
        float x = Size.X * (i * .618034f % 1f) + 3 * Mathf.Sin(14 * age + i);
        float y = Size.Y + 3 - height * age;
        int side = 3 + i % 3;
        DrawTextureRect(_bubble, new Rect2(Mathf.Round(x), Mathf.Round(y), side, side), false,
            new Color(1, 1, 1, Mathf.Min(1, (1 - age) * 6)));
    }
}
