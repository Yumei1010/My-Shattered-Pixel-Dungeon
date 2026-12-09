using Godot;
using MyShatteredPixelDungeon.scripts.model.random;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>
/// 复刻原版 TitleBackground.java 的多层地牢拱廊与漂浮遗物视差滚动背景；
/// 仅使用独立 CosmeticRandomProvider，绝不触碰规则随机状态。
/// </summary>
public sealed partial class SpdTitleBackground : Control
{
    private const float BaseScrollSpeed = 16f;

    private readonly CosmeticRandomProvider _cosmetic = new(40301);
    private readonly List<ParallaxSprite> _sprites = [];

    private sealed class ParallaxSprite
    {
        public required TextureRect Node { get; init; }
        public required float Speed { get; init; }
        public required float WrapHeight { get; init; }
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        ClipContents = true;
        MouseFilter = MouseFilterEnum.Ignore;

        // 底层深蓝黑地牢氛围底色。
        var backdrop = new ColorRect
        {
            Color = new Color(0.055f, 0.062f, 0.085f, 1.0f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(backdrop);

        var archTex = GD.Load<Texture2D>(SpdUiAtlas.SplashesRoot + "title/archs.png");
        var clusterTex = GD.Load<Texture2D>(SpdUiAtlas.SplashesRoot + "title/back_clusters.png");
        var midTex = GD.Load<Texture2D>(SpdUiAtlas.SplashesRoot + "title/mid_mixed.png");
        var frontTex = GD.Load<Texture2D>(SpdUiAtlas.SplashesRoot + "title/front_small.png");

        // 1. 远景石拱（333x100，3 列 x 2 行）
        SpawnLayer(archTex, 333, 100, 3, 2, count: 7, scaleMin: 1.65f, scaleMax: 1.85f, speed: BaseScrollSpeed * 0.45f,
            modulate: new Color(0.56f, 0.60f, 0.72f, 0.90f), angleRange: 0f, centerBiased: true);

        // 2. 远景碎石与遗物群（按原版 CLUSTER_FILM 450x250 裁切）
        SpawnLayer(clusterTex, 450, 250, 1, 2, count: 5, scaleMin: 0.78f, scaleMax: 1.05f, speed: BaseScrollSpeed * 0.75f,
            modulate: new Color(0.62f, 0.66f, 0.76f, 0.88f), angleRange: 14f, centerBiased: false);

        // 3. 中景大型遗物（273x242，按原版 MID_FILM 网格裁切）
        SpawnLayer(midTex, 273, 242, 7, 4, count: 8, scaleMin: 0.56f, scaleMax: 0.78f, speed: BaseScrollSpeed * 1.15f,
            modulate: new Color(0.84f, 0.86f, 0.92f, 0.95f), angleRange: 18f, centerBiased: false);

        // 4. 近景漂浮小物件（112x116，按原版 SMALL_FILM 网格裁切）
        SpawnLayer(frontTex, 112, 116, 9, 4, count: 11, scaleMin: 0.64f, scaleMax: 0.94f, speed: BaseScrollSpeed * 1.65f,
            modulate: new Color(0.96f, 0.96f, 1.0f, 0.96f), angleRange: 20f, centerBiased: false);

        // 复刻原版 TitleBackground 自上而下轻微加深梯度（顶部通透，底部微暗衬托按钮）。
        var grad = new Gradient();
        grad.SetOffset(0, 0.0f);
        grad.SetColor(0, new Color(0.01f, 0.015f, 0.025f, 0.06f));
        grad.SetOffset(1, 1.0f);
        grad.SetColor(1, new Color(0.01f, 0.015f, 0.025f, 0.44f));
        var gradTex = new GradientTexture2D
        {
            Gradient = grad,
            Width = 4,
            Height = 256,
            FillFrom = new Vector2(0.5f, 0f),
            FillTo = new Vector2(0.5f, 1f)
        };
        var vignette = new TextureRect
        {
            Texture = gradTex,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = MouseFilterEnum.Ignore
        };
        vignette.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(vignette);
    }

    public override void _Process(double delta)
    {
        var dt = (float)delta;
        var viewportHeight = MathF.Max(Size.Y, 600f);
        var viewportWidth = MathF.Max(Size.X, 960f);

        foreach (var item in _sprites)
        {
            var pos = item.Node.Position;
            pos.Y -= item.Speed * dt;
            if (pos.Y + item.WrapHeight < -40f)
            {
                pos.Y = viewportHeight + _cosmetic.NextRange(10f, 110f);
                pos.X = _cosmetic.NextRange(-item.Node.Size.X * 0.25f, viewportWidth - item.Node.Size.X * 0.65f);
            }
            item.Node.Position = pos;
        }
    }

    private void SpawnLayer(
        Texture2D? texture,
        int cellW,
        int cellH,
        int cols,
        int rows,
        int count,
        float scaleMin,
        float scaleMax,
        float speed,
        Color modulate,
        float angleRange,
        bool centerBiased)
    {
        if (texture is null)
            return;

        var totalFrames = Math.Max(1, cols * rows);
        const float viewW = 960f;
        const float viewH = 600f;

        for (var i = 0; i < count; i++)
        {
            var frameIndex = _cosmetic.NextInt(totalFrames);
            var col = frameIndex % cols;
            var row = frameIndex / cols;
            var rx = col * cellW;
            var ry = row * cellH;
            if (rx + cellW > texture.GetWidth() || ry + cellH > texture.GetHeight())
            {
                rx = 0;
                ry = 0;
            }

            var atlas = SpdUiAtlas.CreateAtlas(texture, rx, ry, cellW, cellH);
            var scale = _cosmetic.NextRange(scaleMin, scaleMax);
            var drawW = cellW * scale;
            var drawH = cellH * scale;

            var x = centerBiased
                ? (viewW - drawW) * 0.5f + _cosmetic.NextRange(-120f, 120f)
                : _cosmetic.NextRange(-drawW * 0.25f, viewW - drawW * 0.65f);
            var y = (i / (float)count) * (viewH + drawH) - drawH * 0.35f + _cosmetic.NextRange(-25f, 25f);

            var rect = new TextureRect
            {
                Texture = atlas,
                TextureFilter = TextureFilterEnum.Linear,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.Scale,
                Size = new Vector2(drawW, drawH),
                Position = new Vector2(x, y),
                PivotOffset = new Vector2(drawW * 0.5f, drawH * 0.5f),
                RotationDegrees = angleRange > 0f ? _cosmetic.NextRange(-angleRange, angleRange) : 0f,
                Modulate = modulate,
                MouseFilter = MouseFilterEnum.Ignore
            };
            AddChild(rect);
            _sprites.Add(new ParallaxSprite { Node = rect, Speed = speed, WrapHeight = drawH });
        }
    }
}
