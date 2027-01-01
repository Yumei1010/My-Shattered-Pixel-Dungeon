/*
 * Adapted from Shattered Pixel Dungeon TitleBackground.java at
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * GNU General Public License v3.0 or later (GPL-3.0-or-later).
 */
using Godot;
using MyShatteredPixelDungeon.scripts.model.random;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>原版七层视差：连续拱廊、其上的暗化梯度和六层漂浮物；随机仅用于表现。</summary>
public sealed partial class SpdTitleBackground : Control
{
    private readonly CosmeticRandomProvider _cosmetic = new(40301);
    private readonly List<TextureRect> _arches = [];
    private readonly List<FloatingLayer> _layers = [];
    // 只收集本次布局创建的资源，不释放 GD.Load 返回的共享底图。
    private readonly List<Resource> _ownedResources = [];
    private readonly List<TextureRect> _offscreen = [];
    private FrameDeck _archDeck = null!;
    private float _baseScale;
    private float _density;
    private bool _ready;

    // 四张共享底图跨标题页复用，避免切页期间反复回收、重建托管包装器。
    private static class Sheets
    {
        private const string Root = SpdUiAtlas.SplashesRoot + "title/";
        public static readonly Texture2D Arches = GD.Load<Texture2D>(Root + "archs.png");
        public static readonly Texture2D Clusters = GD.Load<Texture2D>(Root + "back_clusters.png");
        public static readonly Texture2D Mids = GD.Load<Texture2D>(Root + "mid_mixed.png");
        public static readonly Texture2D Smalls = GD.Load<Texture2D>(Root + "front_small.png");
    }

    private sealed class FrameDeck(Texture2D[] frames, int[] weights, int recentLimit = 0)
    {
        private int[] _remaining = [.. weights];
        private readonly Queue<int> _recent = new();

        public Texture2D Draw(CosmeticRandomProvider random)
        {
            var eligible = Enumerable.Range(0, frames.Length).Where(i => !_recent.Contains(i)).ToArray();
            var total = eligible.Sum(i => _remaining[i]);
            if (total == 0)
            {
                _remaining = [.. weights];
                total = eligible.Sum(i => _remaining[i]);
            }
            var value = random.NextInt(total);
            var selected = eligible[0];
            foreach (var i in eligible)
            {
                value -= _remaining[i];
                if (value < 0) { selected = i; break; }
            }
            _remaining[selected]--;
            if (recentLimit > 0)
            {
                _recent.Enqueue(selected);
                if (_recent.Count > recentLimit) _recent.Dequeue();
            }
            return frames[selected];
        }
    }

    private sealed class FloatingLayer(
        FrameDeck deck, Vector2 cell, float minScale, float maxScale, float brightness,
        float speed, float spacing, bool inset = false, bool halfHeight = false, bool mid1 = false)
    {
        public FrameDeck Deck { get; } = deck;
        public Vector2 Cell { get; } = cell;
        public float MinScale { get; } = minScale;
        public float MaxScale { get; } = maxScale;
        public float Brightness { get; } = brightness;
        public float Speed { get; } = speed;
        public float Spacing { get; } = spacing;
        public bool Inset { get; } = inset;
        public bool HalfHeight { get; } = halfHeight;
        public bool Mid1 { get; } = mid1;
        public List<TextureRect> Sprites { get; } = [];
    }

    public override void _Ready()
    {
        _ready = true;
        Resized += Rebuild;
        Rebuild();
    }

    public override void _ExitTree()
    {
        Resized -= Rebuild;
        _ready = false;
        ClearLayout();
    }

    private void ClearLayout()
    {
        _arches.Clear();
        _layers.Clear();
        _offscreen.Clear();
        foreach (var resource in _ownedResources) resource.Dispose();
        _ownedResources.Clear();
    }

    private FrameDeck CreateDeck(Texture2D texture, int cellW, int cellH, int count, int[]? weights = null, int recentLimit = 0)
    {
        var columns = texture.GetWidth() / cellW;
        var frames = new Texture2D[count];
        for (var i = 0; i < count; i++)
        {
            var frame = SpdUiAtlas.CreateAtlas(texture, (i % columns) * cellW, (i / columns) * cellH, cellW, cellH);
            _ownedResources.Add(frame);
            frames[i] = frame;
        }
        return new FrameDeck(frames, weights ?? Enumerable.Repeat(1, count).ToArray(), recentLimit);
    }

    private void Rebuild()
    {
        if (!_ready || Size.X <= 0 || Size.Y <= 0) return;
        var darkness = GetNode<TextureRect>("ArchDarkness");
        foreach (var child in GetChildren().OfType<TextureRect>())
        {
            if (child == darkness) continue;
            RemoveChild(child);
            child.QueueFree();
        }
        ClearLayout();
        _baseScale = Size.Y / 450f;
        _density = (Size.X / (800 * _baseScale) + 0.5f) / 1.5f;
        _archDeck = CreateDeck(Sheets.Arches, 333, 100, 6, [5, 5, 2, 2, 2, 2]);
        UpdateArches(0);

        MoveChild(darkness, -1);

        var clusters = CreateDeck(Sheets.Clusters, 450, 250, 2, [2, 2]);
        var mids = CreateDeck(Sheets.Mids, 273, 242, 24, recentLimit: 19);
        var smalls = CreateDeck(Sheets.Smalls, 112, 116, 20, recentLimit: 14);
        var speed = 1.33f;
        _layers.Add(new FloatingLayer(clusters, new Vector2(450, 250), 0.5f, 0.5f, 0.5f, speed, 0.5f));
        speed *= 1.5f;
        _layers.Add(new FloatingLayer(clusters, new Vector2(450, 250), 1, 1, 0.75f, speed, 0.5f));
        speed *= 1.33f;
        _layers.Add(new FloatingLayer(smalls, new Vector2(112, 116), 0.75f, 1.25f, 0.8f, speed, 1, inset: true, halfHeight: true));
        speed *= 1.33f;
        _layers.Add(new FloatingLayer(mids, new Vector2(273, 242), 0.75f, 1.25f, 0.9f, speed, 0.75f, mid1: true));
        speed *= 1.33f;
        _layers.Add(new FloatingLayer(mids, new Vector2(273, 242), 1.25f, 1.75f, 1, speed, 0.75f));
        speed *= 1.33f;
        _layers.Add(new FloatingLayer(smalls, new Vector2(112, 116), 2, 2.5f, 1, speed, 1));
        foreach (var layer in _layers) UpdateFloating(layer, 0);
    }

    public override void _Process(double delta)
    {
        if (!_ready || _arches.Count == 0) return;
        var shift = (float)delta * 15 * _baseScale;
        UpdateArches(shift);
        foreach (var layer in _layers) UpdateFloating(layer, shift * layer.Speed);
    }

    private TextureRect CreateSprite(Texture2D texture, float brightness = 1)
    {
        var sprite = UiScenes.Add<TextureRect>(this, "component/common/sprite");
        sprite.Texture = texture;
        sprite.TextureFilter = TextureFilterEnum.Nearest;
        sprite.Modulate = new Color(brightness, brightness, brightness);
        return sprite;
    }

    private void UpdateArches(float shift)
    {
        var offscreen = _offscreen;
        offscreen.Clear();
        float bottom = 0;
        foreach (var arch in _arches)
        {
            arch.Position -= new Vector2(0, shift);
            if (arch.Position.Y + arch.Size.Y < 0) offscreen.Add(arch);
            else bottom = MathF.Max(bottom, arch.Position.Y + arch.Size.Y);
        }
        if (offscreen.Count > 0)
        {
            foreach (var arch in offscreen)
            {
                arch.Texture = _archDeck.Draw(_cosmetic);
                arch.Position = new Vector2(arch.Position.X, bottom - 5 * _baseScale);
            }
            bottom += 100 * _baseScale;
        }
        while (bottom < Size.Y)
        {
            var left = -5 - 33.334f * (1 + _cosmetic.NextInt(8)) * _baseScale;
            while (left < Size.X)
            {
                var arch = CreateSprite(_archDeck.Draw(_cosmetic));
                arch.ZIndex = 0;
                arch.Size = new Vector2(333, 100) * _baseScale;
                arch.Position = new Vector2(left, bottom - 5 * _baseScale);
                _arches.Add(arch);
                left += (333 - 9) * _baseScale;
            }
            bottom += 100 * _baseScale;
        }
    }

    private void UpdateFloating(FloatingLayer layer, float shift)
    {
        var offscreen = _offscreen;
        offscreen.Clear();
        float bottom = 0, lastX = 0;
        foreach (var sprite in layer.Sprites)
        {
            sprite.Position -= new Vector2(0, shift);
            if (sprite.Position.Y + sprite.Size.Y < -20) offscreen.Add(sprite);
            else if (sprite.Position.Y + sprite.Size.Y > bottom)
            {
                bottom = sprite.Position.Y + sprite.Size.Y;
                lastX = sprite.Position.X;
            }
        }
        foreach (var sprite in offscreen)
        {
            PositionFloating(layer, sprite, bottom, lastX, true);
            bottom = sprite.Position.Y + sprite.Size.Y;
            lastX = sprite.Position.X;
        }
        var nominal = layer.Cell.Y < 150 ? 150 : 300;
        var padding = nominal - nominal / 2f / _density;
        while (bottom < Size.Y + padding)
        {
            var sprite = CreateSprite(layer.Deck.Draw(_cosmetic), layer.Brightness);
            // 新拱廊可能在后续帧添加，用层号保持漂浮物始终在其上方。
            sprite.ZIndex = 2 + _layers.IndexOf(layer);
            PositionFloating(layer, sprite, bottom, lastX, false);
            layer.Sprites.Add(sprite);
            bottom = sprite.Position.Y + sprite.Size.Y;
            lastX = sprite.Position.X;
        }
    }

    private void PositionFloating(FloatingLayer layer, TextureRect sprite, float bottom, float lastX, bool recycling)
    {
        if (recycling) sprite.Texture = layer.Deck.Draw(_cosmetic);
        sprite.Size = layer.Cell * (_baseScale * _cosmetic.NextRange(layer.MinScale, layer.MaxScale));
        var width = sprite.Size.X;
        var height = sprite.Size.Y;
        float x;
        var flex = 0f;
        do
        {
            var left = layer.Inset ? width / 3 : -width / 3;
            var right = layer.Inset ? Size.X - 4 * width / 3 : Size.X - 2 * width / 3;
            // 极窄窗口保持合法随机域。
            x = _cosmetic.NextRange(MathF.Min(left, right), MathF.Max(left, right));
            flex++;
        } while (MathF.Abs(x - lastX) < _density * (width * layer.Spacing - flex));
        var minFraction = recycling && layer.Mid1 ? 0.75f : 0.5f;
        var y = bottom - height / (layer.HalfHeight ? 2 : 1) + _cosmetic.NextRange(height * minFraction, height) / _density;
        sprite.Position = new Vector2(x, y);
        sprite.RotationDegrees = _cosmetic.NextRange(-20, 20);
    }
}
