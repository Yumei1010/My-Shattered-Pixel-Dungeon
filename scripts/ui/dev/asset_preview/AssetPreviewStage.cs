using Godot;

namespace MyShatteredPixelDungeon.scripts.ui.dev.asset_preview;

/// <summary>
/// 角色动画预览画布：负责整数像素缩放、16px 格子基准与 CharSprite 默认锚点绘制。
/// </summary>
public partial class AssetPreviewStage : Control
{
    public const int TileSizePx = 16;
    public const int PerspectiveRaisePx = 6;

    private static readonly Color BackgroundColor = new(0.055f, 0.068f, 0.092f, 1.0f);
    private static readonly Color GridLineColor = new(0.16f, 0.2f, 0.27f, 0.8f);
    private static readonly Color TileFillColor = new(0.12f, 0.16f, 0.22f, 0.55f);
    private static readonly Color TileBorderColor = new(0.85f, 0.65f, 0.35f, 0.95f);
    private static readonly Color RaiseGuideColor = new(0.35f, 0.78f, 0.92f, 0.85f);
    private static readonly Color AnchorCrossColor = new(0.96f, 0.36f, 0.36f, 1.0f);

    private Node2D? _anchorPivot;
    private AnimatedSprite2D? _actorSprite;
    private int _pixelScale = 4;
    private Vector2I _frameSize = new(12, 15);
    private bool _showGuides = true;

    public int PixelScale => _pixelScale;
    public Vector2I FrameSize => _frameSize;
    public Vector2 AnchorOffsetLogical => ComputeAnchorOffset(_frameSize);
    public Vector2 AnchorPointPx => ComputeAnchorPoint();

    public override void _Ready()
    {
        ClipContents = true;
        TextureFilter = TextureFilterEnum.Nearest;
        _anchorPivot = GetNode<Node2D>("%AnchorPivot");
        _actorSprite = GetNode<AnimatedSprite2D>("%ActorSprite");
        _actorSprite.Centered = false;
        _actorSprite.TextureFilter = TextureFilterEnum.Nearest;
        Resized += OnStageResized;
        ApplyLayout();
    }

    public override void _ExitTree()
    {
        Resized -= OnStageResized;
        if (IsInstanceValid(_actorSprite))
        {
            _actorSprite!.Stop();
        }
    }

    /// <summary>
    /// 按原版 CharSprite.worldToCamera 推导的静态预览偏移：(-frameWidth / 2, -frameHeight - 6)。
    /// </summary>
    public static Vector2 ComputeAnchorOffset(Vector2I frameSize)
    {
        return new Vector2(-frameSize.X / 2.0f, -frameSize.Y - PerspectiveRaisePx);
    }

    public void Configure(Vector2I frameSize, int pixelScale)
    {
        if (pixelScale is not (1 or 2 or 4))
            throw new ArgumentOutOfRangeException(nameof(pixelScale), pixelScale, "Preview scale must be 1, 2, or 4.");

        _frameSize = frameSize;
        _pixelScale = pixelScale;
        ApplyLayout();
    }

    public void SetPixelScale(int pixelScale)
    {
        Configure(_frameSize, pixelScale);
    }

    public void SetShowGuides(bool showGuides)
    {
        _showGuides = showGuides;
        QueueRedraw();
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), BackgroundColor, filled: true);
        if (!_showGuides) return;

        var anchor = ComputeAnchorPoint();
        var tilePx = TileSizePx * _pixelScale;
        var tileOrigin = new Vector2(anchor.X - tilePx * 0.5f, anchor.Y - tilePx);
        var tileRect = new Rect2(tileOrigin, new Vector2(tilePx, tilePx));

        // 以基准格对齐整块背景网格，确保像素格线与缩放比例严格同步。
        var startX = tileOrigin.X - Mathf.Ceil(tileOrigin.X / tilePx) * tilePx;
        for (var x = startX; x <= Size.X; x += tilePx)
        {
            DrawLine(new Vector2(x, 0), new Vector2(x, Size.Y), GridLineColor, 1.0f);
        }

        var startY = tileOrigin.Y - Mathf.Ceil(tileOrigin.Y / tilePx) * tilePx;
        for (var y = startY; y <= Size.Y; y += tilePx)
        {
            DrawLine(new Vector2(0, y), new Vector2(Size.X, y), GridLineColor, 1.0f);
        }

        // 高亮 16x16 基准格。
        DrawRect(tileRect, TileFillColor, filled: true);
        DrawRect(tileRect, TileBorderColor, filled: false, width: 1.0f);

        // 绘制 6px perspectiveRaise 脚底参考线。
        var raiseY = anchor.Y - PerspectiveRaisePx * _pixelScale;
        DrawLine(new Vector2(tileOrigin.X - 8, raiseY), new Vector2(tileOrigin.X + tilePx + 8, raiseY), RaiseGuideColor, 1.0f);

        // 绘制格子底边中心锚点十字线。
        const float crossRadius = 6.0f;
        DrawLine(new Vector2(anchor.X - crossRadius, anchor.Y), new Vector2(anchor.X + crossRadius, anchor.Y), AnchorCrossColor, 1.5f);
        DrawLine(new Vector2(anchor.X, anchor.Y - crossRadius), new Vector2(anchor.X, anchor.Y + crossRadius), AnchorCrossColor, 1.5f);
    }

    private void OnStageResized()
    {
        ApplyLayout();
    }

    private Vector2 ComputeAnchorPoint()
    {
        var width = Size.X > 0 ? Size.X : CustomMinimumSize.X;
        var height = Size.Y > 0 ? Size.Y : CustomMinimumSize.Y;
        return new Vector2(Mathf.Floor(width * 0.5f), Mathf.Floor(height * 0.72f));
    }

    private void ApplyLayout()
    {
        if (IsInstanceValid(_anchorPivot))
        {
            _anchorPivot!.Position = ComputeAnchorPoint();
            _anchorPivot.Scale = new Vector2(_pixelScale, _pixelScale);
        }

        if (IsInstanceValid(_actorSprite))
        {
            _actorSprite!.Centered = false;
            _actorSprite.TextureFilter = TextureFilterEnum.Nearest;
            _actorSprite.Position = ComputeAnchorOffset(_frameSize);
        }

        QueueRedraw();
    }
}
