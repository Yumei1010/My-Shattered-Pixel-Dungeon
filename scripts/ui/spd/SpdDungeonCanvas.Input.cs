using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.tiles;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class SpdDungeonCanvas
{
    private const int HeroWidth = 12;
    private const int HeroHeight = 15;
    private const int FeetOffset = TileBaseSize / 2 - 6;
    private static readonly Vector2 HeroAnchor = new(0, FeetOffset - HeroHeight / 2f);

    private int _defaultZoom = 2;
    private int _tileZoom = 2;
    private float _wheelZoom = 2;
    private Vector2 _cameraWorld;
    private readonly DungeonCameraShake _shake = new();
    private float _cameraLift;
    private bool _manualCamera;
    private MobSnapshot? _followEnemy;
    internal bool FollowingEnemy => _followEnemy != null;
    private MouseButton _pressed;
    private Vector2 _startPoint;
    private Vector2 _lastDragPoint;
    private bool _dragging;
    private Vector2? _pointer;
    private readonly Dictionary<int, Vector2> _mapTouches = new();
    private readonly record struct Pinch(int First, int Second, float Span, int Zoom, Vector2 World);
    private Pinch? _pinch;

    public event Action<int>? CellClicked;
    public event Action<int>? CellRightClicked;
    public event Action? AimCancelled;
    public Func<bool>? CanInteract { get; set; }

    private Vector2 HeroVisualCenter => _heroVisualPos;

    // 震动只加入地图投影。绘制、悬停和松开选格共用取整后的原点。
    private Vector2 ViewCenter => Size * 0.5f - Vector2.Down * _cameraLift;
    private Vector2 CameraShake => new(_shake.Offset.X, _shake.Offset.Y);
    private Vector2 BaseOrigin => ViewCenter - _cameraWorld * _tileZoom;
    private Vector2 MapOrigin => (BaseOrigin - CameraShake * _tileZoom).Round();
    public Vector2 ShakeOffset => MapOrigin - BaseOrigin.Round();

    internal void SetCameraLift(float pixels)
    {
        if (_cameraLift == pixels) return;
        CancelGesture();
        _cameraLift = pixels;
        RefreshHover();
        QueueRedraw();
    }

    private Rect2 ActorRect(Vector2 center, int width, int height) =>
        new((center + new Vector2(-width / 2f, FeetOffset - height) * _tileZoom).Round(),
            new Vector2(width, height) * _tileZoom);

    public Vector2 CellCenter(int cell)
    {
        if (_snapshot is not { } snap || !snap.Size.ContainsCell(cell))
            return new Vector2(-1, -1);
        return MapOrigin + CellToCenter(snap.Size, cell) * _tileZoom;
    }

    // ItemSprite.worldToCamera 以格底上移 5px 为底边，绘制和命中使用同一矩形。
    private Rect2 GroundRect(int cell, int width, int height)
    {
        var size = new Vector2(width, height) * _tileZoom;
        var topLeft = CellCenter(cell) + new Vector2(-size.X / 2, 3 * _tileZoom - size.Y);
        return new Rect2(topLeft.Round(), size);
    }

    public int CellAtPoint(Vector2 position)
    {
        if (_snapshot is not { } snap || !new Rect2(Vector2.Zero, Size).HasPoint(position))
            return -1;
        var tile = (position - MapOrigin) / (TileBaseSize * _tileZoom);
        var x = Mathf.FloorToInt(tile.X);
        var y = Mathf.FloorToInt(tile.Y);
        if (!snap.Size.ContainsPoint(x, y))
            return -1;

        // 精灵伸入相邻格最多 4px 的部分仍归原格，避免大型敌人盖住邻格。
        bool Near(Vector2 center)
        {
            var d = (center - position).Abs();
            return Math.Max(d.X, d.Y) <= 12 * _tileZoom;
        }
        if (Near(CellCenter(snap.Hero.Cell))
            && ActorRect(MapOrigin + HeroVisualCenter * _tileZoom, HeroWidth, HeroHeight).HasPoint(position))
            return snap.Hero.Cell;
        foreach (var mob in snap.VisibleMobs)
        {
            if (mob.IsHiddenMimic && mob.Variant == MobVariant.EbonyMimic) continue;
            var center = MobCenter(mob);
            if (Near(center) && MobRect(mob, center, MobTexture(mob)).HasPoint(position)) return mob.Cell;
        }

        // 地面物品按实际绘制矩形命中。角色始终优先，不能借精灵探测未揭示格。
        for (int i = snap.KnownItems.Length - 1; i >= 0; i--)
        {
            var item = snap.KnownItems[i];
            if (item.Hidden || !Near(CellCenter(item.Cell))) continue;
            var (_, w, h) = GetGroundItemRect(item);
            if (GroundRect(item.Cell, w, h).HasPoint(position)) return item.Cell;
        }
        if (!snap.KnownHeaps.IsDefaultOrEmpty)
        {
            foreach (var heap in snap.KnownHeaps)
            {
                if (!Near(CellCenter(heap.Cell))) continue;
                var sprite = GroundHeapCatalog.GetSpriteRect(heap.Kind);
                if (GroundRect(heap.Cell, sprite.Width, sprite.Height).HasPoint(position)) return heap.Cell;
            }
        }

        var cell = snap.Size.PointToCell(x, y);
        var below = cell + snap.Size.Width;
        if (tile.Y - y >= 0.75f && below < snap.Size.Length
            && DungeonTileSheetRules.IsWallStitchable(snap.Terrain[cell])
            && !DungeonTileSheetRules.IsWallStitchable(snap.Terrain[below]))
            return below;
        return cell;
    }

    public void SetDefaultZoom(int zoom)
    {
        if (zoom == _defaultZoom) return;
        var offset = _tileZoom - _defaultZoom;
        _defaultZoom = Math.Max(1, zoom);
        SetZoom(_defaultZoom + offset);
    }

    public void AdjustZoom(int delta) => SetZoom(_tileZoom + delta);

    private void SetZoom(float value)
    {
        _wheelZoom = Math.Clamp(value, 1, 2 * _defaultZoom);
        var next = Mathf.FloorToInt(_wheelZoom + 0.5f);
        if (next == _tileZoom) return;
        _tileZoom = next;
        _pressed = MouseButton.None;
        _dragging = false;
        RefreshHover();
        QueueRedraw();
    }

    public void FocusCell(int cell)
    {
        if (_snapshot is not { } snap || !snap.Size.ContainsCell(cell)) return;
        CancelGesture();
        _followEnemy = null;
        _manualCamera = cell != snap.Hero.Cell;
        _cameraWorld = CellToCenter(snap.Size, cell) + HeroAnchor;
        QueueRedraw();
    }

    public void RecenterOnHero()
    {
        if (_snapshot is { } snap) FocusCell(snap.Hero.Cell);
    }

    // SPD 4.0.3 (0fbf411d), DangerIndicator.onClick, Camera.panFollow. GPL-3.0-or-later.
    // Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
    // 只有显式切换目标才启动，持续灵视和重载都不主动移动镜头。
    internal void FollowEnemy(MobSnapshot target)
    {
        CancelGesture();
        _manualCamera = false;
        _followEnemy = target;
    }

    private void UpdateCamera(float dt)
    {
        if (!_manualCamera && _pressed == MouseButton.None && _pinch == null)
        {
            var zone = MenuDisplay.FollowLevel switch { 1 => 0.9f, 2 => 0.5f, 3 => 0.2f, _ => 0f };
            var radius = Size * (zone * 0.5f / _tileZoom);
            var target = _heroVisualPos + HeroAnchor;
            if (_followEnemy is { } enemy && _snapshot is { } snap)
            {
                var offset = MobRect(enemy, Vector2.Zero, MobTexture(enemy)).GetCenter() / _tileZoom;
                target = CellToCenter(snap.Size, enemy.Cell) + offset;
            }
            var delta = target - _cameraWorld;
            float intensity = FollowingEnemy ? 5f : 20f;
            _cameraWorld += (delta - delta.Clamp(-radius, radius)) * Math.Min(1f, dt * intensity);
        }
        _shake.Advance(dt);
        RefreshHover();
    }

    private void RefreshHover()
    {
        if (_pointer is not { } point) return;
        var cell = CellAtPoint(point);
        _hoveredCell = cell < 0 ? null : cell;
    }

    private void ClearHover()
    {
        _pointer = null;
        _hoveredCell = null;
    }

    private void CancelPointer()
    {
        _pressed = MouseButton.None;
        _dragging = false;
        ClearHover();
    }

    public void CancelGesture()
    {
        CancelPointer();
        _mapTouches.Clear();
        _pinch = null;
    }

    private void PanTo(Vector2 position, DungeonViewSnapshot snap)
    {
        _manualCamera = true;
        _followEnemy = null;
        var bounds = new Vector2(snap.Size.Width, snap.Size.Height) * TileBaseSize;
        _cameraWorld = position.Clamp(Vector2.Zero, bounds);
    }

    // 只登记在地图上按下的手指，HUD 和弹窗仍由各自的 Control 接收。
    private void TrackTouch(InputEventScreenTouch touch)
    {
        if (touch.Canceled || !touch.Pressed)
        {
            _mapTouches.Remove(touch.Index);
            if (_mapTouches.Count == 0 && _pinch != null)
            {
                _pinch = null;
                _wheelZoom = _tileZoom;
            }
            return;
        }

        _mapTouches[touch.Index] = touch.Position;
        if (_mapTouches.Count != 2) return;
        CancelPointer();
        var first = _mapTouches.Keys.First(id => id != touch.Index);
        var start = _mapTouches[first];
        var midpoint = (start + touch.Position) * 0.5f;
        _pinch = new Pinch(first, touch.Index, Math.Max(1f, start.DistanceTo(touch.Position)),
            _tileZoom, (midpoint - MapOrigin) / _tileZoom);
    }

    private void DragTouch(InputEventScreenDrag drag, DungeonViewSnapshot snap)
    {
        if (!_mapTouches.ContainsKey(drag.Index)) return;
        _mapTouches[drag.Index] = drag.Position;
        if (_pinch is not { } pinch || _mapTouches.Count != 2 ||
            !_mapTouches.TryGetValue(pinch.First, out var a) || !_mapTouches.TryGetValue(pinch.Second, out var b)) return;

        // 两指事件逐个到达。即使倍率取整后相同，也要按最新中点校正投影。
        SetZoom(pinch.Zoom * a.DistanceTo(b) / pinch.Span);
        var midpoint = (a + b) * 0.5f;
        PanTo(pinch.World - (midpoint - ViewCenter) / _tileZoom - CameraShake, snap);
        QueueRedraw();
    }

    public override void _Notification(int what)
    {
        if ((long)what is NotificationWMWindowFocusOut or NotificationApplicationFocusOut
            or NotificationApplicationPaused or NotificationExitTree)
        {
            _shake.Clear();
            if (FollowingEnemy && (long)what != NotificationExitTree) RecenterOnHero();
            CancelGesture();
        }
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (_snapshot is not { } snap || CanInteract?.Invoke() == false)
        {
            CancelGesture();
            return;
        }
        if (@event is InputEventScreenTouch touch)
        {
            TrackTouch(touch);
            return;
        }
        if (@event is InputEventScreenDrag drag)
        {
            DragTouch(drag, snap);
            return;
        }
        // 首指模拟的鼠标松开可能比触屏松开先到。最后一指离开前都不恢复选格。
        if (_pinch != null && @event is InputEventMouse)
        {
            AcceptEvent();
            return;
        }
        if (@event is InputEventMouseMotion motion)
        {
            if (_pressed != MouseButton.None && (_dragging || PastThreshold(motion.Position)))
            {
                if (!_dragging)
                {
                    // 第一帧越界只确立拖动原点，之前的距离属于点击容差。
                    _dragging = true;
                    _followEnemy = null;
                    _lastDragPoint = motion.Position;
                    ClearHover();
                    AcceptEvent();
                    return;
                }
                PanTo(_cameraWorld - (motion.Position - _lastDragPoint) / _tileZoom, snap);
                _lastDragPoint = motion.Position;
                ClearHover();
                AcceptEvent();
            }
            else
            {
                _pointer = motion.Position;
                RefreshHover();
            }
            return;
        }
        if (@event is not InputEventMouseButton button) return;
        var key = button.ButtonIndex;
        if (key is MouseButton.WheelUp or MouseButton.WheelDown)
        {
            if (button.Pressed)
            {
                _pointer = button.Position;
                var step = (key == MouseButton.WheelUp ? 1 : -1) * button.Factor * _tileZoom / 10f;
                SetZoom(_wheelZoom + Math.Max(-1, step));
                AcceptEvent();
            }
            return;
        }
        if (key is not (MouseButton.Right or MouseButton.Left or MouseButton.Middle)) return;
        AcceptEvent();
        if (button.Canceled || button.DoubleClick || (button.Pressed && _pressed != MouseButton.None))
        {
            CancelGesture();
            return;
        }
        if (button.Pressed)
        {
            _pressed = key;
            _startPoint = button.Position;
            return;
        }

        // 先结束手势，再回调页面。模态打开或切场景后不能复用这次按下。
        if (_pressed != key) return;
        var click = !_dragging && !PastThreshold(button.Position);
        CancelGesture();
        if (!click || GetViewport().GuiGetHoveredControl() != this) return;
        if (_isAiming && key == MouseButton.Right)
        {
            AimCancelled?.Invoke();
            return;
        }
        _pointer = button.Position;
        RefreshHover();
        if (_hoveredCell is not { } cell || !(_aimUnexplored || snap.Visible[cell] || snap.Visited[cell])) return;
        if (key == MouseButton.Right) CellRightClicked?.Invoke(cell);
        else CellClicked?.Invoke(cell);
    }

    private bool PastThreshold(Vector2 point) =>
        _startPoint.DistanceTo(point) > _defaultZoom * (TileBaseSize / 2);
}
