using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.mechanics;
using MyShatteredPixelDungeon.scripts.world.plants;
using MyShatteredPixelDungeon.scripts.world.tiles;
using MyShatteredPixelDungeon.scripts.world.traps;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>
/// 桌面端实时地牢主画布：
/// 按原版双层地形渲染管线绘制 water0.png 流动积水、tiles_sewers.png 下层地形、地面物品、
/// 英雄/怪物平滑移动与待机动画、上层墙顶与垂檐遮挡、战争迷雾（未探索全黑/已探索暗蓝记忆）及浮动战斗飘字。
/// 纯视图组件，不持有或修改任何业务 Model，仅渲染不可变 DungeonViewSnapshot 并向上发出格点点击信号。
/// </summary>
public sealed partial class SpdDungeonCanvas : Control
{
    private const int TileBaseSize = DungeonTileSheetRules.TilePixelSize; // 16
    private const float HeroStepDuration = 0.10f;
    private const float PopupLifetime = 0.95f;
    private const float ProjectileDuration = 0.16f;
    private const float WandBeamDuration = 0.24f;

    private static readonly Color FogMemoryModulate = new(0.36f, 0.39f, 0.48f, 1.0f);
    // 与原版 tiles_sewers.png 外墙实心底色一致使用纯黑，消除已探索墙角与虚空边界色差。
    private static readonly Color VoidBackdrop = Colors.Black;

    private Texture2D _sewerTiles = null!;
    private Texture2D _terrainFeatures = null!;
    private Texture2D _waterTexture = null!;
    private Texture2D _ratSheet = null!;
    private Texture2D _snakeSheet = null!;
    private Texture2D _gnollSheet = null!;
    private Texture2D _crabSheet = null!;
    private Texture2D _swarmSheet = null!;
    private Texture2D _gooSheet = null!;
    private Texture2D _piranhaSheet = null!;
    private Texture2D _mimicSheet = null!;
    private Texture2D _wraithSheet = null!;
    private Texture2D _elementalSheet = null!;
    private Texture2D _ghostSheet = null!;
    private Texture2D _statueSheet = null!;
    private Texture2D _wardSheet = null!;
    private Texture2D _lotusSheet = null!;
    private Texture2D _guardianSheet = null!;
    private Texture2D _beeSheet = null!;
    private Texture2D _sheepSheet = null!;
    private Texture2D _ratKingSheet = null!;
    private readonly Dictionary<string, Texture2D> _heroSheets = [];

    private DungeonViewSnapshot? _snapshot;
    private int _tileZoom = 3; // 3x -> 48x48 logical pixels per tile

    private Vector2 _cameraWorld;
    private bool _cameraInitialized;
    private Vector2 _panOffset;
    private bool _isPanning;

    // 英雄视觉平滑插值与攻击突刺
    private Vector2 _heroVisualPos;
    private Vector2 _heroFromPos;
    private Vector2 _heroToPos;
    private float _heroMoveT = 1f;
    private Vector2 _heroLungeOffset;
    private float _heroLungeT = 1f;

    private float _animClock;
    private int? _hoveredCell;
    private bool _isAiming;
    private bool _aimIsWand;
    private bool _aimUnexplored;
    private WandAim _wandAim;
    private int _projectingRange;
    private BallisticaFlags _aimCollisionFlags = BallisticaFlags.Projectile;

    private sealed class WandBeamEffect
    {
        public required Vector2 FromWorld { get; init; }
        public required Vector2 ToWorld { get; init; }
        public required string WandTag { get; init; }
        public float Elapsed { get; set; }
    }

    private sealed class ProjectileFlight
    {
        public required Vector2 FromWorld { get; init; }
        public required Vector2 ToWorld { get; init; }
        public required string DefinitionId { get; init; }
        public float Elapsed { get; set; }
    }

    private sealed class FloatingPopup
    {
        public required Vector2 WorldPos { get; init; }
        public required string Text { get; init; }
        public required Color Color { get; init; }
        public float Elapsed { get; set; }
    }

    private readonly List<WandBeamEffect> _wandBeams = [];
    private readonly List<ProjectileFlight> _projectiles = [];
    private readonly List<FloatingPopup> _popups = [];

    public event Action<int>? CellClicked;
    public event Action? AimCancelled;

    public DungeonViewSnapshot? CurrentSnapshot => _snapshot;
    public int? HoveredCell => _hoveredCell;
    public int TileZoom => _tileZoom;
    public bool IsAiming => _isAiming;

    public void SetAimingMode(bool aiming, BallisticaFlags collisionFlags = BallisticaFlags.Projectile, bool isWand = false,
        int projectingRange = 0, WandAim wandAim = default, bool allowUnexplored = false)
    {
        _isAiming = aiming;
        _aimCollisionFlags = aiming ? collisionFlags : BallisticaFlags.Projectile;
        _aimIsWand = aiming && isWand;
        _aimUnexplored = aiming && allowUnexplored;
        _wandAim = _aimIsWand ? wandAim : default;
        _projectingRange = aiming ? projectingRange : 0;
        MouseDefaultCursorShape = aiming ? CursorShape.Cross : CursorShape.Arrow;
        QueueRedraw();
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        TextureFilter = TextureFilterEnum.Nearest;
        ClipContents = true;
        MouseFilter = MouseFilterEnum.Stop;

        _sewerTiles = GD.Load<Texture2D>(SpdUiAtlas.EnvironmentRoot + "tiles_sewers.png");
        _terrainFeatures = GD.Load<Texture2D>(SpdUiAtlas.EnvironmentRoot + "terrain_features.png");
        _waterTexture = GD.Load<Texture2D>(SpdUiAtlas.EnvironmentRoot + "water0.png");
        _ratSheet = GD.Load<Texture2D>(SpdUiAtlas.SpritesRoot + "rat.png");
        _snakeSheet = GD.Load<Texture2D>(SpdUiAtlas.SpritesRoot + "snake.png");
        _gnollSheet = GD.Load<Texture2D>(SpdUiAtlas.SpritesRoot + "gnoll.png");
        _crabSheet = GD.Load<Texture2D>(SpdUiAtlas.SpritesRoot + "crab.png");
        _swarmSheet = GD.Load<Texture2D>(SpdUiAtlas.SpritesRoot + "swarm.png");
        _gooSheet = GD.Load<Texture2D>(SpdUiAtlas.SpritesRoot + "goo.png");
        _piranhaSheet = GD.Load<Texture2D>(SpdUiAtlas.SpritesRoot + "piranha.png");
        _mimicSheet = GD.Load<Texture2D>(SpdUiAtlas.SpritesRoot + "mimic.png");
        _wraithSheet = GD.Load<Texture2D>(SpdUiAtlas.SpritesRoot + "wraith.png");
        _elementalSheet = GD.Load<Texture2D>(SpdUiAtlas.SpritesRoot + "elemental.png");
        _ghostSheet = GD.Load<Texture2D>(SpdUiAtlas.SpritesRoot + "ghost.png");
        _statueSheet = GD.Load<Texture2D>(SpdUiAtlas.SpritesRoot + "statue.png");
        _wardSheet = GD.Load<Texture2D>(SpdUiAtlas.SpritesRoot + "wards.png");
        _guardianSheet = GD.Load<Texture2D>(SpdUiAtlas.SpritesRoot + "guardian.png");
        _lotusSheet = GD.Load<Texture2D>(SpdUiAtlas.SpritesRoot + "lotus.png");
        _beeSheet = GD.Load<Texture2D>(SpdUiAtlas.SpritesRoot + "bee.png");
        _sheepSheet = GD.Load<Texture2D>(SpdUiAtlas.SpritesRoot + "sheep.png");
        _ratKingSheet = GD.Load<Texture2D>(SpdUiAtlas.SpritesRoot + "ratking.png");
    }

    public void ApplySnapshot(DungeonViewSnapshot snapshot, bool snapCamera = false)
    {
        var previous = _snapshot;
        _snapshot = snapshot;

        var newHeroTile = CellToCenter(snapshot.Size, snapshot.Hero.Cell);
        var floorChanged = previous is null || previous.Depth != snapshot.Depth || previous.RunId != snapshot.RunId;

        if (floorChanged || snapCamera)
        {
            _heroVisualPos = newHeroTile;
            _heroFromPos = newHeroTile;
            _heroToPos = newHeroTile;
            _heroMoveT = 1f;
            _heroLungeOffset = Vector2.Zero;
            _heroLungeT = 1f;
            _cameraWorld = newHeroTile;
            _cameraInitialized = true;
            _panOffset = Vector2.Zero;
            _wandBeams.Clear();
            _projectiles.Clear();
            _popups.Clear();
        }
        else if (previous!.Hero.Cell != snapshot.Hero.Cell)
        {
            _heroFromPos = _heroVisualPos;
            _heroToPos = newHeroTile;
            _heroMoveT = 0f;
            // 英雄移动时自然将手动拖偏镜头拉回居中
            _panOffset *= 0.25f;
        }

        // 解析本轮反馈事件，生成飘字与攻击突刺动画
        foreach (var fb in snapshot.Feedback)
        {
            switch (fb.Kind)
            {
                case DungeonFeedbackKind.HeroAttackHit:
                    TriggerHeroLunge(snapshot.Size, fb.SourceCell, fb.TargetCell);
                    SpawnPopup(snapshot.Size, fb.TargetCell, string.IsNullOrEmpty(fb.Label) ? $"-{fb.Amount}" : fb.Label, new Color(1.0f, 0.82f, 0.45f, 1f));
                    break;
                case DungeonFeedbackKind.HeroSurpriseHit:
                    TriggerHeroLunge(snapshot.Size, fb.SourceCell, fb.TargetCell);
                    SpawnPopup(snapshot.Size, fb.TargetCell, string.IsNullOrEmpty(fb.Label) ? $"突袭 -{fb.Amount}!" : fb.Label, SpdUiAtlas.TitleGold);
                    break;
                case DungeonFeedbackKind.HeroAttackMiss:
                    TriggerHeroLunge(snapshot.Size, fb.SourceCell, fb.TargetCell);
                    SpawnPopup(snapshot.Size, fb.TargetCell, "闪避", SpdUiAtlas.MutedGrey);
                    break;
                case DungeonFeedbackKind.MobAttackHit:
                    SpawnPopup(snapshot.Size, fb.TargetCell, string.IsNullOrEmpty(fb.Label) ? $"-{fb.Amount}" : fb.Label, new Color(1.0f, 0.30f, 0.30f, 1f));
                    break;
                case DungeonFeedbackKind.MobAttackMiss:
                    SpawnPopup(snapshot.Size, fb.TargetCell, "闪避", new Color(0.75f, 0.85f, 0.95f, 1f));
                    break;
                case DungeonFeedbackKind.HeroHealed:
                    SpawnPopup(snapshot.Size, fb.TargetCell, $"+{fb.Amount}", new Color(0.36f, 0.95f, 0.46f, 1f));
                    break;
                case DungeonFeedbackKind.MobHealed:
                    SpawnPopup(snapshot.Size, fb.TargetCell, $"+{fb.Amount}", new Color(0.32f, 0.92f, 0.58f, 1f));
                    break;
                case DungeonFeedbackKind.LevelUp:
                    SpawnPopup(snapshot.Size, fb.TargetCell, $"LV.{fb.Amount}!", SpdUiAtlas.TitleGold);
                    break;
                case DungeonFeedbackKind.SecretFound:
                    SpawnPopup(snapshot.Size, fb.TargetCell, string.IsNullOrEmpty(fb.Label) ? "发现暗门!" : fb.Label, new Color(0.45f, 0.94f, 1.0f, 1f));
                    break;
                case DungeonFeedbackKind.TrapTriggered:
                    SpawnPopup(snapshot.Size, fb.TargetCell, string.IsNullOrEmpty(fb.Label) ? "触发陷阱!" : fb.Label, new Color(1.0f, 0.56f, 0.22f, 1f));
                    break;
                case DungeonFeedbackKind.BossPumpUp:
                    SpawnPopup(snapshot.Size, fb.TargetCell, string.IsNullOrEmpty(fb.Label) ? "蓄力!!!" : fb.Label, new Color(1.0f, 0.25f, 0.38f, 1f));
                    break;
                case DungeonFeedbackKind.BossSlain:
                    SpawnPopup(snapshot.Size, fb.TargetCell, "BOSS 击败!", SpdUiAtlas.TitleGold);
                    break;
                case DungeonFeedbackKind.MobSplit:
                    SpawnPopup(snapshot.Size, fb.TargetCell, "分裂!", new Color(0.86f, 0.94f, 0.42f, 1f));
                    break;
                case DungeonFeedbackKind.ItemPickedUp:
                    if (!string.IsNullOrEmpty(fb.Label))
                        SpawnPopup(snapshot.Size, fb.TargetCell, fb.Label, new Color(0.95f, 0.92f, 0.48f, 1f));
                    break;
                case DungeonFeedbackKind.ItemUpgraded:
                    SpawnPopup(snapshot.Size, fb.TargetCell, string.IsNullOrEmpty(fb.Label) ? "+1!" : fb.Label, SpdUiAtlas.TitleGold);
                    break;
                case DungeonFeedbackKind.ItemIdentified:
                    SpawnPopup(snapshot.Size, fb.TargetCell, "已鉴定", new Color(0.55f, 0.92f, 1.0f, 1f));
                    break;
                case DungeonFeedbackKind.StrengthIncreased:
                    SpawnPopup(snapshot.Size, fb.TargetCell, "力量 +1!", new Color(0.42f, 1.0f, 0.56f, 1f));
                    break;
                case DungeonFeedbackKind.ProjectileThrown:
                    if (snapshot.Size.ContainsCell(fb.SourceCell) && snapshot.Size.ContainsCell(fb.TargetCell))
                    {
                        _projectiles.Add(new ProjectileFlight
                        {
                            FromWorld = CellToCenter(snapshot.Size, fb.SourceCell),
                            ToWorld = CellToCenter(snapshot.Size, fb.TargetCell),
                            DefinitionId = string.IsNullOrEmpty(fb.Label) ? ItemDefinitionId.ThrowingStone : fb.Label
                        });
                    }
                    break;
                case DungeonFeedbackKind.BuffDamage:
                    SpawnPopup(snapshot.Size, fb.TargetCell, string.IsNullOrEmpty(fb.Label) ? $"-{fb.Amount}" : fb.Label, new Color(1.0f, 0.44f, 0.24f, 1f));
                    break;
                case DungeonFeedbackKind.BuffApplied:
                    if (!string.IsNullOrEmpty(fb.Label))
                        SpawnPopup(snapshot.Size, fb.TargetCell, fb.Label, new Color(0.95f, 0.80f, 0.36f, 1f));
                    break;
                case DungeonFeedbackKind.BuffCleared:
                    if (!string.IsNullOrEmpty(fb.Label))
                        SpawnPopup(snapshot.Size, fb.TargetCell, fb.Label, new Color(0.50f, 0.95f, 1.0f, 1f));
                    break;
                case DungeonFeedbackKind.WandZapped:
                    if (snapshot.Size.ContainsCell(fb.SourceCell) && snapshot.Size.ContainsCell(fb.TargetCell))
                    {
                        _wandBeams.Add(new WandBeamEffect
                        {
                            FromWorld = CellToCenter(snapshot.Size, fb.SourceCell),
                            ToWorld = CellToCenter(snapshot.Size, fb.TargetCell),
                            WandTag = fb.Label ?? string.Empty
                        });
                    }
                    break;
                case DungeonFeedbackKind.RingIdentified:
                    SpawnPopup(snapshot.Size, fb.TargetCell, string.IsNullOrEmpty(fb.Label) ? "戒指鉴定!" : fb.Label, new Color(0.60f, 0.94f, 1.0f, 1f));
                    break;
                case DungeonFeedbackKind.PotionShattered:
                    SpawnPopup(snapshot.Size, fb.TargetCell, string.IsNullOrEmpty(fb.Label) ? "碎裂!" : fb.Label, new Color(0.85f, 0.78f, 1.0f, 1f));
                    break;
                case DungeonFeedbackKind.HeroTeleported:
                    _heroVisualPos = newHeroTile;
                    _heroFromPos = newHeroTile;
                    _heroToPos = newHeroTile;
                    _heroMoveT = 1f;
                    SpawnPopup(snapshot.Size, fb.TargetCell, "传送!", new Color(0.68f, 0.88f, 1.0f, 1f));
                    break;
                case DungeonFeedbackKind.HeroDied:
                    SpawnPopup(snapshot.Size, fb.TargetCell, "阵亡", new Color(1.0f, 0.22f, 0.22f, 1f));
                    break;
            }
        }

        QueueRedraw();
    }

    public void AdjustZoom(int delta)
    {
        var next = Math.Clamp(_tileZoom + delta, 2, 4);
        if (next == _tileZoom)
            return;
        _tileZoom = next;
        QueueRedraw();
    }

    public void RecenterOnHero()
    {
        _panOffset = Vector2.Zero;
        if (_snapshot is { } snap)
            _cameraWorld = CellToCenter(snap.Size, snap.Hero.Cell);
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        var dt = (float)delta;
        _animClock += dt;

        if (_snapshot is not null)
        {
            if (_heroMoveT < 1f)
            {
                _heroMoveT = MathF.Min(1f, _heroMoveT + dt / HeroStepDuration);
                var ease = 1f - MathF.Pow(1f - _heroMoveT, 2f);
                _heroVisualPos = _heroFromPos.Lerp(_heroToPos, ease);
            }
            else
            {
                _heroVisualPos = _heroToPos;
            }

            if (_heroLungeT < 1f)
            {
                _heroLungeT = MathF.Min(1f, _heroLungeT + dt / 0.14f);
            }

            if (_cameraInitialized)
            {
                var target = _heroVisualPos + _panOffset;
                _cameraWorld = _cameraWorld.Lerp(target, MathF.Min(1f, dt * (3f + 2f * MenuDisplay.FollowLevel)));
            }
        }

        for (var i = _wandBeams.Count - 1; i >= 0; i--)
        {
            _wandBeams[i].Elapsed += dt;
            if (_wandBeams[i].Elapsed >= WandBeamDuration)
                _wandBeams.RemoveAt(i);
        }

        for (var i = _projectiles.Count - 1; i >= 0; i--)
        {
            _projectiles[i].Elapsed += dt;
            if (_projectiles[i].Elapsed >= ProjectileDuration)
                _projectiles.RemoveAt(i);
        }

        for (var i = _popups.Count - 1; i >= 0; i--)
        {
            _popups[i].Elapsed += dt;
            if (_popups[i].Elapsed >= PopupLifetime)
                _popups.RemoveAt(i);
        }

        QueueRedraw();
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (_snapshot is null)
            return;

        switch (@event)
        {
            case InputEventMouseMotion motion:
                if (_isPanning)
                {
                    _panOffset -= motion.Relative / _tileZoom;
                    _panOffset = new Vector2(
                        Math.Clamp(_panOffset.X, -220f, 220f),
                        Math.Clamp(_panOffset.Y, -180f, 180f));
                    AcceptEvent();
                }
                else
                {
                    _hoveredCell = ScreenToCell(motion.Position);
                }
                break;

            case InputEventMouseButton mb:
                if (mb.ButtonIndex == MouseButton.WheelUp && mb.Pressed)
                {
                    AdjustZoom(+1);
                    AcceptEvent();
                }
                else if (mb.ButtonIndex == MouseButton.WheelDown && mb.Pressed)
                {
                    AdjustZoom(-1);
                    AcceptEvent();
                }
                else if (mb.ButtonIndex is MouseButton.Right or MouseButton.Middle)
                {
                    if (_isAiming && mb.ButtonIndex == MouseButton.Right && mb.Pressed)
                    {
                        AcceptEvent();
                        AimCancelled?.Invoke();
                    }
                    else
                    {
                        _isPanning = mb.Pressed;
                        AcceptEvent();
                    }
                }
                else if (mb.ButtonIndex == MouseButton.Left && mb.Pressed)
                {
                    var clicked = ScreenToCell(mb.Position);
                    if (clicked is { } cell && (_aimUnexplored || _snapshot.Visible[cell] || _snapshot.Visited[cell]))
                    {
                        AcceptEvent();
                        CellClicked?.Invoke(cell);
                    }
                }
                break;
        }
    }

    public override void _Draw()
    {
        var viewSize = Size;
        DrawRect(new Rect2(Vector2.Zero, viewSize), VoidBackdrop);

        if (_snapshot is not { } snap)
            return;

        var tilePx = TileBaseSize * _tileZoom;
        var origin = new Vector2(
            MathF.Round(viewSize.X * 0.5f - _cameraWorld.X * _tileZoom),
            MathF.Round(viewSize.Y * 0.5f - _cameraWorld.Y * _tileZoom));

        var mapW = snap.Size.Width;
        var mapH = snap.Size.Height;
        var minX = Math.Clamp((int)MathF.Floor(-origin.X / tilePx) - 1, 0, mapW - 1);
        var maxX = Math.Clamp((int)MathF.Ceiling((viewSize.X - origin.X) / tilePx) + 1, 0, mapW - 1);
        var minY = Math.Clamp((int)MathF.Floor(-origin.Y / tilePx) - 1, 0, mapH - 1);
        var maxY = Math.Clamp((int)MathF.Ceiling((viewSize.Y - origin.Y) / tilePx) + 1, 0, mapH - 1);

        var terrainSpan = snap.Terrain.AsSpan();
        var varianceSpan = snap.TileVariance.AsSpan();
        var waterScroll = (_animClock * 5.0f) % 16f;

        // 1. 下层地形与动态积水
        for (var y = minY; y <= maxY; y++)
        {
            for (var x = minX; x <= maxX; x++)
            {
                var pos = y * mapW + x;
                var isVisible = snap.Visible[pos];
                var isVisited = snap.Visited[pos];
                if (!isVisible && !isVisited)
                    continue;

                var tint = isVisible ? Colors.White : FogMemoryModulate;
                var dst = new Rect2(origin.X + x * tilePx, origin.Y + y * tilePx, tilePx, tilePx);

                if (terrainSpan[pos] is TerrainType.Water or TerrainType.CustomDecoWater)
                {
                    var u = ((x * 8 + waterScroll) % 16f);
                    var v = ((y * 8 + waterScroll * 0.7f) % 16f);
                    DrawTextureRectRegion(_waterTexture, dst, new Rect2(u, v, 16f, 16f), tint);
                }

                var tileIdx = DungeonTileSheetRules.ResolveTerrainTile(snap.Size, terrainSpan, varianceSpan, pos, snap.Depth);
                if (tileIdx != DungeonTileSheetRules.NullTile && tileIdx != DungeonTileSheetRules.Water)
                {
                    var (col, row) = DungeonTileSheetRules.IndexToAtlasCoords(tileIdx);
                    var src = new Rect2(col * TileBaseSize, row * TileBaseSize, TileBaseSize, TileBaseSize);
                    DrawTextureRectRegion(_sewerTiles, dst, src, tint);
                }

                // 轻微暗格线（仅可见区域，贴近原版桌面轻网格质感）
                if (MenuDisplay.GridLevel > 0 && isVisible && (TerrainRules.GetBaseFlags(terrainSpan[pos]) & TerrainFlags.Passable) != 0)
                {
                    DrawRect(dst, new Color(0f, 0f, 0f, 0.03f * MenuDisplay.GridLevel), filled: false, width: 1f);
                }
            }
        }

        // 1b. 可见/已探索陷阱图块（原版 terrain_features.png 16x16：col=active?color:BLACK(8), row=shape）
        if (!snap.KnownTraps.IsDefaultOrEmpty)
        {
            foreach (var trap in snap.KnownTraps)
            {
                var tx = trap.Cell % mapW;
                var ty = trap.Cell / mapW;
                if (tx < minX || tx > maxX || ty < minY || ty > maxY)
                    continue;

                var (tCol, tRow) = TrapCatalog.GetAtlasTileCoords(trap.Kind, trap.Active);
                var dst = new Rect2(origin.X + tx * tilePx, origin.Y + ty * tilePx, tilePx, tilePx);
                var src = new Rect2(tCol * TileBaseSize, tRow * TileBaseSize, TileBaseSize, TileBaseSize);
                var tint = snap.Visible[trap.Cell] ? Colors.White : FogMemoryModulate;
                DrawTextureRectRegion(_terrainFeatures, dst, src, tint);
            }
        }

        // 1b2. 可见/已探索植物（原版 terrain_features.png 第 7 行）
        if (!snap.KnownPlants.IsDefaultOrEmpty)
        {
            foreach (var plant in snap.KnownPlants)
            {
                var px = plant.Cell % mapW;
                var py = plant.Cell / mapW;
                if (px < minX || px > maxX || py < minY || py > maxY)
                    continue;

                var (pCol, pRow) = PlantCatalog.GetAtlasTileCoords(plant.Kind);
                var dst = new Rect2(origin.X + px * tilePx, origin.Y + py * tilePx, tilePx, tilePx);
                var src = new Rect2(pCol * TileBaseSize, pRow * TileBaseSize, TileBaseSize, TileBaseSize);
                var tint = snap.Visible[plant.Cell] ? Colors.White : FogMemoryModulate;
                DrawTextureRectRegion(_terrainFeatures, dst, src, tint);
            }
        }

        // 1b3. 治疗之井 / 洞察之井泉水微光标识
        if (!snap.KnownWells.IsDefaultOrEmpty)
        {
            foreach (var well in snap.KnownWells)
            {
                var wx = well.Cell % mapW;
                var wy = well.Cell / mapW;
                if (wx < minX || wx > maxX || wy < minY || wy > maxY)
                    continue;

                var vis = snap.Visible[well.Cell];
                var pulse = vis ? 0.55f + 0.25f * MathF.Sin(_animClock * 4.5f + well.Cell) : 0.30f;
                var col = well.Kind == WellKind.Health
                    ? new Color(0.28f, 0.96f, 0.52f, pulse)
                    : new Color(0.36f, 0.80f, 1.00f, pulse);
                var wc = new Vector2(origin.X + (wx + 0.5f) * tilePx, origin.Y + (wy + 0.5f) * tilePx);
                DrawCircle(wc, tilePx * 0.24f, col);
                DrawArc(wc, tilePx * 0.30f, 0f, MathF.Tau, 16, new Color(col.R, col.G, col.B, MathF.Min(1f, pulse + 0.2f)), 1.5f, true);
            }
        }

        // 1c. Boss 粘咕蓄力范围警示格（仅高亮不被石柱阻挡的双向 Ballistica 危险格）
        foreach (var mob in snap.VisibleMobs)
        {
            if (mob.Kind != MobKind.Goo || mob.PumpedUp <= 0)
                continue;
            DrawGooPumpTelegraph(snap, terrainSpan, mob, origin, tilePx);
        }

        // 2. 鼠标悬停指示框 / 远程投掷 Ballistica 弹道实时预览
        if (_isAiming && _hoveredCell is { } aimCell && snap.Size.ContainsCell(aimCell) && aimCell != snap.Hero.Cell
            && (_aimUnexplored || snap.Visible[aimCell] || snap.Visited[aimCell]))
        {
            var occupied = new bool[snap.Size.Length];
            foreach (var m in snap.VisibleMobs)
                if (snap.Size.ContainsCell(m.Cell))
                    occupied[m.Cell] = true;

            var aimFlags = _projectingRange == 0 ? _aimCollisionFlags : WeaponModifierRules.ProjectileFlags(
                _projectingRange, snap.Size.ChebyshevDistance(snap.Hero.Cell, aimCell), occupied[aimCell],
                TerrainRules.GetCellFlags(snap.Size, terrainSpan[aimCell], aimCell));
            if (_aimIsWand && aimFlags == BallisticaFlags.StopTarget && !snap.Visible[aimCell])
                aimFlags = BallisticaFlags.Projectile;
            var trace = Ballistica.Cast(snap.Size, terrainSpan, occupied, snap.Hero.Cell, aimCell, aimFlags);
            var sub = _wandAim.Path(trace);
            var hitMob = occupied[sub[^1]];
            var lineCol = _aimIsWand
                ? (hitMob ? new Color(1.0f, 0.48f, 0.92f, 0.90f) : new Color(0.56f, 0.78f, 1.0f, 0.85f))
                : (hitMob ? new Color(1.0f, 0.35f, 0.25f, 0.85f) : new Color(0.42f, 0.90f, 1.0f, 0.80f));

            if (_wandAim.Degrees > 0)
            {
                var tint = new Color(lineCol, .22f);
                foreach (int c in _wandAim.Area(snap.Size, terrainSpan, trace))
                {
                    if (!snap.Visible[c]) continue;
                    var offset = new Vector2(c % mapW, c / mapW) * tilePx;
                    DrawRect(new Rect2(origin + offset, Vector2.One * tilePx), tint);
                }
            }
            else for (var i = 1; i < sub.Length; i++)
            {
                var c = sub[i];
                var cx = origin.X + (c % mapW + 0.5f) * tilePx;
                var cy = origin.Y + (c / mapW + 0.5f) * tilePx;
                if (i == sub.Length - 1)
                {
                    var hitRect = new Rect2(origin.X + (c % mapW) * tilePx + 2f, origin.Y + (c / mapW) * tilePx + 2f, tilePx - 4f, tilePx - 4f);
                    DrawRect(hitRect, lineCol, filled: false, width: 2.5f);
                }
                else
                {
                    DrawCircle(new Vector2(cx, cy), 4f, lineCol);
                }
            }
        }
        else if (_hoveredCell is { } hov && snap.Size.ContainsCell(hov) && (snap.Visible[hov] || snap.Visited[hov]))
        {
            var hx = hov % mapW;
            var hy = hov / mapW;
            var hRect = new Rect2(origin.X + hx * tilePx + 1f, origin.Y + hy * tilePx + 1f, tilePx - 2f, tilePx - 2f);
            var hasMob = snap.VisibleMobs.Any(m => m.Cell == hov);
            var hColor = hasMob ? new Color(1.0f, 0.32f, 0.25f, 0.85f) : new Color(1.0f, 0.96f, 0.55f, 0.65f);
            DrawRect(hRect, hColor, filled: false, width: 2f);
        }

        // 3a. 地面容器堆（宝箱、金锁宝箱、水晶宝箱、古旧墓碑、骸骨堆）
        if (!snap.KnownHeaps.IsDefaultOrEmpty)
        {
            foreach (var heap in snap.KnownHeaps)
            {
                var hx = heap.Cell % mapW;
                var hy = heap.Cell / mapW;
                if (hx < minX || hx > maxX || hy < minY || hy > maxY)
                    continue;

                var vis = snap.Visible[heap.Cell];
                var tint = vis ? Colors.White : FogMemoryModulate;
                var r = GroundHeapCatalog.GetSpriteRect(heap.Kind);
                var drawW = r.Width * (_tileZoom * 0.88f);
                var drawH = r.Height * (_tileZoom * 0.88f);
                var cx = origin.X + (hx + 0.5f) * tilePx;
                var cy = origin.Y + (hy + 0.55f) * tilePx;
                DrawTextureRectRegion(SpdUiAtlas.ItemsTexture, new Rect2(cx - drawW * 0.5f, cy - drawH * 0.5f, drawW, drawH), new Rect2(r.X, r.Y, r.Width, r.Height), tint);
            }
        }

        // 3. 地面物品（金币、露珠、治疗药水、口粮）
        var itemBob = MathF.Sin(_animClock * 3.2f) * 1.5f;
        foreach (var item in snap.KnownItems)
        {
            var ix = item.Cell % mapW;
            var iy = item.Cell / mapW;
            if (ix < minX || ix > maxX || iy < minY || iy > maxY)
                continue;

            var vis = snap.Visible[item.Cell];
            var tint = vis ? Colors.White : FogMemoryModulate;
            if (item.Hidden) tint.A *= .15f;
            var (src, w, h) = GetGroundItemRect(item);
            var drawW = w * (_tileZoom * 0.78f);
            var drawH = h * (_tileZoom * 0.78f);
            var cx = origin.X + (ix + 0.5f) * tilePx;
            var cy = origin.Y + (iy + 0.55f) * tilePx + (vis ? itemBob : 0f);
            if (vis && item.IsLit)
                DrawCircle(new Vector2(cx, cy), tilePx * 0.4f, new Color(1, 0.18f, 0.02f, 0.45f + 0.2f * MathF.Sin(_animClock * 9)));
            DrawTextureRectRegion(SpdUiAtlas.ItemsTexture, new Rect2(cx - drawW * 0.5f, cy - drawH * 0.5f, drawW, drawH), src, tint);
        }

        // 4. 可见怪物
        var idleTick = ((int)(_animClock * 2.2f)) % 2;
        foreach (var mob in snap.VisibleMobs)
        {
            var mx = mob.Cell % mapW;
            var my = mob.Cell / mapW;
            if (mx < minX || mx > maxX || my < minY || my > maxY)
                continue;

            var center = new Vector2(origin.X + (mx + 0.5f) * tilePx, origin.Y + (my + 0.5f) * tilePx);
            DrawActorShadow(center, tilePx);
            DrawMobSprite(mob, center, idleTick);

            if (mob.PumpedUp > 0)
            {
                var warnText = mob.PumpedUp >= 2 ? "!!!" : "!!";
                var pulseY = MathF.Sin(_animClock * 16f) * 2.5f;
                DrawString(SpdUiAtlas.PixelFont, center + new Vector2(-10f, -tilePx * 0.78f + pulseY), warnText, HorizontalAlignment.Center, 24f, 16, new Color(1.0f, 0.24f, 0.34f, 1f));
            }
            else if (mob.IsSleeping && !mob.IsHiddenMimic && (!mob.IsPassiveNpc || mob.Kind == MobKind.RatKing))
            {
                var zOff = MathF.Sin(_animClock * 2.4f + mob.ActorId.Value) * 3f;
                DrawString(SpdUiAtlas.PixelFont, center + new Vector2(6f, -tilePx * 0.55f + zOff), "z", HorizontalAlignment.Left, -1, 13, new Color(0.75f, 0.88f, 1.0f, 0.85f));
            }

            if (mob.Hp < mob.MaxHp && !mob.IsHiddenMimic)
            {
                var barW = tilePx * 0.78f;
                var barH = 5f;
                var bx = center.X - barW * 0.5f;
                var by = center.Y - tilePx * 0.62f;
                DrawRect(new Rect2(bx - 1f, by - 1f, barW + 2f, barH + 2f), new Color(0.08f, 0.08f, 0.10f, 0.9f));
                DrawRect(new Rect2(bx, by, barW * Math.Clamp(mob.Hp / (float)Math.Max(1, mob.MaxHp), 0f, 1f), barH), new Color(0.86f, 0.18f, 0.16f, 1f));
            }

            if (mob.Kind != MobKind.Sheep && !mob.Buffs.IsDefaultOrEmpty)
            {
                var iconSize = 14f;
                var startX = center.X - (mob.Buffs.Length * (iconSize + 2f) - 2f) * 0.5f;
                var iconY = center.Y - tilePx * 0.92f;
                for (var bi = 0; bi < mob.Buffs.Length; bi++)
                {
                    var b = mob.Buffs[bi];
                    var atlas = SpdUiAtlas.GetBuffIcon(b.Kind);
                    DrawTextureRectRegion(SpdUiAtlas.LargeBuffsTexture, new Rect2(startX + bi * (iconSize + 2f), iconY, iconSize, iconSize), atlas.Region, SpdUiAtlas.GetBuffTint(b.Kind));
                }
            }
        }

        // 5. 英雄（支持平滑滑步 + 近战攻击突刺 + 左右朝向翻转）
        var lungeScale = _heroLungeT < 1f ? MathF.Sin(_heroLungeT * MathF.PI) : 0f;
        var heroScreen = origin + (_heroVisualPos + _heroLungeOffset * lungeScale) * _tileZoom;
        DrawActorShadow(heroScreen, tilePx);
        DrawHeroSprite(snap.Hero, heroScreen, idleTick);

        // 6. 上层墙顶、门檐与高草遮挡层（画在角色上方，还原原版 2.5D 遮挡立体感）
        for (var y = minY; y <= maxY; y++)
        {
            for (var x = minX; x <= maxX; x++)
            {
                var pos = y * mapW + x;
                var isVisible = snap.Visible[pos];
                var isVisited = snap.Visited[pos];
                if (!isVisible && !isVisited)
                    continue;

                var overhangIdx = DungeonTileSheetRules.ResolveWallOverhangTile(snap.Size, terrainSpan, varianceSpan, pos);
                if (overhangIdx == DungeonTileSheetRules.NullTile)
                    continue;

                var tint = isVisible ? Colors.White : FogMemoryModulate;
                var dst = new Rect2(origin.X + x * tilePx, origin.Y + y * tilePx, tilePx, tilePx);
                var (col, row) = DungeonTileSheetRules.IndexToAtlasCoords(overhangIdx);
                var src = new Rect2(col * TileBaseSize, row * TileBaseSize, TileBaseSize, TileBaseSize);
                DrawTextureRectRegion(_sewerTiles, dst, src, tint);
            }
        }

        // 6a. 法杖魔弹/射线/闪电弧/冲击波特效
        foreach (var beam in _wandBeams)
        {
            var alpha = 1f - Math.Clamp(beam.Elapsed / WandBeamDuration, 0f, 1f);
            var p0 = origin + beam.FromWorld * _tileZoom;
            var p1 = origin + beam.ToWorld * _tileZoom;
            var (outerCol, coreCol) = ResolveWandBeamColors(beam.WandTag);
            var outer = new Color(outerCol.R, outerCol.G, outerCol.B, alpha * 0.75f);
            var core = new Color(coreCol.R, coreCol.G, coreCol.B, alpha);

            if (beam.WandTag == ItemDefinitionId.WandLightning)
            {
                var mid = (p0 + p1) * 0.5f + new Vector2(MathF.Sin(_animClock * 42f) * 8f, MathF.Cos(_animClock * 38f) * 8f);
                DrawLine(p0, mid, outer, 6f, true);
                DrawLine(mid, p1, outer, 6f, true);
                DrawLine(p0, mid, core, 2.5f, true);
                DrawLine(mid, p1, core, 2.5f, true);
            }
            else
            {
                DrawLine(p0, p1, outer, beam.WandTag == ItemDefinitionId.WandDisintegration ? 8f : 5.5f, true);
                DrawLine(p0, p1, core, 2.5f, true);
            }

            if (beam.WandTag == ItemDefinitionId.WandBlastWave)
            {
                var radius = (0.35f + (1f - alpha) * 1.15f) * tilePx;
                DrawArc(p1, radius, 0f, MathF.Tau, 24, outer, 3f, true);
            }
            else
            {
                DrawCircle(p1, 5f + (1f - alpha) * 8f, outer);
                DrawCircle(p1, 3f, core);
            }
        }

        // 6b. 远程投掷飞行物动画
        foreach (var proj in _projectiles)
        {
            var t = Math.Clamp(proj.Elapsed / ProjectileDuration, 0f, 1f);
            var worldPos = proj.FromWorld.Lerp(proj.ToWorld, t);
            var screenPos = origin + worldPos * _tileZoom;
            var lookupId = proj.DefinitionId is "dart" or "poison_dart" ? ItemDefinitionId.Dart : proj.DefinitionId;
            var arrow = lookupId == SpiritBowRules.Arrow;
            var rect = arrow ? new ItemSpriteRect(128, 16, 11, 11)
                : ItemCatalog.TryGet(lookupId, out var pDef) ? pDef.SpriteRect : new ItemSpriteRect(48, 144, 12, 10);
            var drawW = rect.Width * (_tileZoom * 0.85f);
            var drawH = rect.Height * (_tileZoom * 0.85f);
            var angle = (proj.ToWorld - proj.FromWorld).Angle() + MathF.PI * 0.25f + (arrow ? 0 : t * MathF.PI * 2f);
            var projTint = proj.DefinitionId == "poison_dart" ? new Color(0.55f, 1.0f, 0.55f, 1f) : Colors.White;
            DrawSetTransform(screenPos, angle, Vector2.One);
            DrawTextureRectRegion(SpdUiAtlas.ItemsTexture, new Rect2(-drawW * 0.5f, -drawH * 0.5f, drawW, drawH), new Rect2(rect.X, rect.Y, rect.Width, rect.Height), projTint);
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }

        // 7. 浮动战斗/拾取/升级飘字
        foreach (var popup in _popups)
        {
            var progress = Math.Clamp(popup.Elapsed / PopupLifetime, 0f, 1f);
            var alpha = progress < 0.7f ? 1f : 1f - (progress - 0.7f) / 0.3f;
            var screenPos = origin + popup.WorldPos * _tileZoom + new Vector2(0f, -tilePx * 0.45f - progress * 28f);
            var shadowCol = new Color(0f, 0f, 0f, alpha * 0.9f);
            var fgCol = new Color(popup.Color.R, popup.Color.G, popup.Color.B, alpha);
            DrawString(SpdUiAtlas.PixelFont, screenPos + new Vector2(-22f, 2f), popup.Text, HorizontalAlignment.Center, 64f, 15, shadowCol);
            DrawString(SpdUiAtlas.PixelFont, screenPos + new Vector2(-24f, 0f), popup.Text, HorizontalAlignment.Center, 64f, 15, fgCol);
        }
    }

    private void DrawActorShadow(Vector2 center, float tilePx)
    {
        var shadowRect = new Rect2(center.X - tilePx * 0.30f, center.Y + tilePx * 0.24f, tilePx * 0.60f, tilePx * 0.18f);
        DrawRect(shadowRect, new Color(0f, 0f, 0f, 0.36f));
    }

    private void DrawHeroSprite(HeroSnapshot hero, Vector2 center, int idleTick)
    {
        var disguise = hero.Buffs.IsDefaultOrEmpty ? null : hero.Buffs.FirstOrDefault(b => b.Kind == BuffKind.HeroDisguise);
        var sheet = GetHeroSheet(disguise?.DisguiseClassId ?? hero.HeroClassId);
        const int fw = 12;
        const int fh = 15;
        var frameCol = hero.IsAlive ? idleTick : 12;
        var rowY = Math.Clamp(hero.ArmorTier, 0, 6) * fh;
        var src = new Rect2(frameCol * fw, rowY, fw, fh);

        var drawW = fw * _tileZoom;
        var drawH = fh * _tileZoom;
        var tint = hero.IsAlive ? Colors.White : new Color(0.6f, 0.45f, 0.45f, 0.85f);
        static bool Stealth(ItemSnapshot? item) => item is { DefinitionId: ItemDefinitionId.CloakOfShadows, Artifact.Active: true };
        if (hero.IsAlive && (hero.Buffs.Any(b => b.Kind == BuffKind.Invisibility)
            || Stealth(hero.EquippedArtifact1) || Stealth(hero.EquippedArtifact2)))
            tint = new Color(0.85f, 0.92f, 1.0f, 0.50f);

        if (hero.FacingLeft)
        {
            DrawSetTransform(center, 0f, new Vector2(-1f, 1f));
            DrawTextureRectRegion(sheet, new Rect2(-drawW * 0.5f, -drawH * 0.5f - _tileZoom * 1.5f, drawW, drawH), src, tint);
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }
        else
        {
            var dst = new Rect2(center.X - drawW * 0.5f, center.Y - drawH * 0.5f - _tileZoom * 1.5f, drawW, drawH);
            DrawTextureRectRegion(sheet, dst, src, tint);
        }
    }

    private void DrawGooPumpTelegraph(
        DungeonViewSnapshot snap,
        ReadOnlySpan<TerrainType> terrainSpan,
        MobSnapshot goo,
        Vector2 origin,
        float tilePx)
    {
        var radius = Math.Clamp(goo.PumpedUp, 1, 2);
        var center = snap.Size.CellToPoint(goo.Cell);
        var emptyOccupied = new bool[snap.Size.Length];
        const BallisticaFlags flags = BallisticaFlags.StopTarget | BallisticaFlags.StopSolid | BallisticaFlags.IgnoreSoftSolid;
        var pulse = 0.24f + 0.14f * MathF.Sin(_animClock * 12f);
        var fill = new Color(0.82f, 0.10f, 0.24f, pulse);
        var border = new Color(1.0f, 0.28f, 0.36f, MathF.Min(1f, pulse + 0.45f));

        for (var dy = -radius; dy <= radius; dy++)
        {
            for (var dx = -radius; dx <= radius; dx++)
            {
                if (dx == 0 && dy == 0)
                    continue;
                var nx = center.X + dx;
                var ny = center.Y + dy;
                if (!snap.Size.ContainsPoint(nx, ny))
                    continue;
                var cell = snap.Size.PointToCell(nx, ny);
                if (!snap.Visible[cell] || (TerrainRules.GetBaseFlags(terrainSpan[cell]) & TerrainFlags.Solid) != 0)
                    continue;

                var fwd = Ballistica.Cast(snap.Size, terrainSpan, emptyOccupied, goo.Cell, cell, flags);
                if (fwd.CollisionPos != cell)
                    continue;
                var bwd = Ballistica.Cast(snap.Size, terrainSpan, emptyOccupied, cell, goo.Cell, flags);
                if (bwd.CollisionPos != goo.Cell)
                    continue;

                var rect = new Rect2(origin.X + nx * tilePx + 2f, origin.Y + ny * tilePx + 2f, tilePx - 4f, tilePx - 4f);
                DrawRect(rect, fill, filled: true);
                DrawRect(rect, border, filled: false, width: 2f);
            }
        }
    }

    private void DrawMobSprite(MobSnapshot mob, Vector2 center, int idleTick)
    {
        var (sheet, fw, fh) = mob.Kind switch
        {
            MobKind.Snake => (_snakeSheet, 12, 11),
            MobKind.Gnoll => (_gnollSheet, 12, 15),
            MobKind.Crab => (_crabSheet, 16, 16),
            MobKind.Swarm => (_swarmSheet, 16, 16),
            MobKind.Goo => (_gooSheet, 20, 14),
            MobKind.Piranha => (_piranhaSheet, 12, 16),
            MobKind.Mimic or MobKind.GoldenMimic => (_mimicSheet, 16, 16),
            MobKind.NewbornFireElemental => (_elementalSheet, 12, 14),
            MobKind.Wraith => (_wraithSheet, 14, 15),
            MobKind.GhostHero => (_ghostSheet, 14, 15),
            MobKind.Statue => (_statueSheet, 12, 15),
            MobKind.EarthGuardian => (_guardianSheet, 12, 15),
            MobKind.Lotus => (_lotusSheet, 19, 16),
            MobKind.Ward => (_wardSheet, 9, 10),
            MobKind.Bee => (_beeSheet, 16, 16),
            MobKind.Sheep => (_sheepSheet, 16, 15),
            MobKind.RatKing => (_ratKingSheet, 16, 17),
            _ => (_ratSheet, 16, 15)
        };

        int frameIdx;
        if (mob.Kind is MobKind.Lotus or MobKind.Ward) frameIdx = 0;
        else if (mob.Kind == MobKind.NewbornFireElemental) frameIdx = (int)(_animClock * 5f) % 3;
        else if (mob.Kind == MobKind.GhostHero) frameIdx = (int)(_animClock * 5f) % 2;
        else if (mob.Kind == MobKind.EarthGuardian) frameIdx = (int)(_animClock * 2) % 7 >= 5 ? 1 : 0;
        else if (mob.Kind == MobKind.Bee)
        {
            ReadOnlySpan<int> idle = [0, 1, 1, 0, 2, 2];
            frameIdx = idle[((int)(_animClock * 12f) + mob.ActorId.Value) % idle.Length];
        }
        else if (mob.Kind == MobKind.Sheep)
        {
            // sheep.tres 的 idle，共 16 帧。按实例错开相位，不消耗业务随机数。
            int phase = ((int)(_animClock * 8f) + mob.ActorId.Value * 7) & 15;
            frameIdx = phase is >= 12 and <= 14 ? phase - 11 : 0;
        }
        else if (mob.Kind is MobKind.Mimic or MobKind.GoldenMimic)
        {
            if (mob.IsHiddenMimic)
            {
                ReadOnlySpan<int> mimicHide = [1, 1, 1, 1, 1, 2];
                frameIdx = mob.Stealthy ? 0 : mimicHide[((int)(_animClock * 1.2f)) % mimicHide.Length];
            }
            else
            {
                ReadOnlySpan<int> mimicIdle = [3, 3, 3, 4, 4];
                frameIdx = mimicIdle[((int)(_animClock * 5f)) % mimicIdle.Length];
            }
        }
        else if (mob.Kind == MobKind.Piranha)
        {
            ReadOnlySpan<int> piranhaIdle = [0, 1, 2, 1];
            frameIdx = mob.IsSleeping ? 0 : piranhaIdle[((int)(_animClock * 6f)) % piranhaIdle.Length];
        }
        else if (mob.Kind == MobKind.Statue)
        {
            ReadOnlySpan<int> statueIdle = [0, 0, 0, 0, 0, 1, 1];
            frameIdx = mob.IsPassiveNpc ? 0 : statueIdle[((int)(_animClock * 2f)) % statueIdle.Length];
        }
        else if (mob.Kind == MobKind.RatKing)
        {
            ReadOnlySpan<int> ratKingIdle = [0, 0, 0, 1];
            frameIdx = mob.IsSleeping ? 0 : ratKingIdle[((int)(_animClock * 2f)) % ratKingIdle.Length];
        }
        else if (mob.IsSleeping)
        {
            frameIdx = 0;
        }
        else if (mob.Kind == MobKind.Crab)
        {
            ReadOnlySpan<int> crabIdle = [0, 1, 0, 2];
            frameIdx = crabIdle[((int)(_animClock * 5f)) % crabIdle.Length];
        }
        else if (mob.Kind == MobKind.Swarm)
        {
            frameIdx = ((int)(_animClock * 12f)) % 6;
        }
        else if (mob.Kind == MobKind.Goo)
        {
            if (mob.PumpedUp > 0)
            {
                ReadOnlySpan<int> pumpFrames = [4, 3, 2, 1, 0];
                frameIdx = pumpFrames[((int)(_animClock * 14f)) % pumpFrames.Length];
            }
            else
            {
                ReadOnlySpan<int> gooIdle = [2, 1, 0, 0, 1];
                frameIdx = gooIdle[((int)(_animClock * 6f)) % gooIdle.Length];
            }
        }
        else
        {
            frameIdx = idleTick;
        }

        int x = frameIdx * fw;
        if (mob.Kind == MobKind.Ward)
            (x, fw, fh) = mob.WardTier switch
            {
                2 => (10, 11, 12), 3 => (22, 15, 16), 4 => (38, 6, 13),
                5 => (45, 6, 15), 6 => (52, 8, 15), _ => (0, 9, 10)
            };
        if (mob.IsHiddenMimic && mob.Variant == MobVariant.EbonyMimic) return;
        int row = mob.Variant switch
        {
            MobVariant.CrystalMimic => 2, MobVariant.EbonyMimic => 3,
            MobVariant.Albino or MobVariant.GnollExile or MobVariant.HermitCrab or MobVariant.PhantomPiranha => 1,
            _ => mob.Kind is MobKind.GoldenMimic or MobKind.NewbornFireElemental ? 1 : 0
        };
        var src = new Rect2(x, row * fh, fw, fh);
        var scaleBoost = mob.Kind == MobKind.Goo && mob.PumpedUp > 0
            ? 1.0f + 0.08f * mob.PumpedUp + 0.05f * MathF.Sin(_animClock * 16f)
            : 1.0f;
        var drawW = fw * _tileZoom * scaleBoost;
        var drawH = fh * _tileZoom * scaleBoost;
        var hoverY = mob.Kind == MobKind.Swarm
            ? -_tileZoom * 2.2f + MathF.Sin(_animClock * 7f + mob.ActorId.Value) * 2.5f
            : -_tileZoom * 1.0f;
        var tint = mob.Kind == MobKind.Goo && mob.IsEnraged
            ? new Color(1.0f, 0.74f, 0.78f, 1f)
            : Colors.White;

        if (mob.FacingLeft)
        {
            DrawSetTransform(center, 0f, new Vector2(-1f, 1f));
            DrawTextureRectRegion(sheet, new Rect2(-drawW * 0.5f, -drawH * 0.5f + hoverY, drawW, drawH), src, tint);
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }
        else
        {
            var dst = new Rect2(center.X - drawW * 0.5f, center.Y - drawH * 0.5f + hoverY, drawW, drawH);
            DrawTextureRectRegion(sheet, dst, src, tint);
        }
    }

    private Texture2D GetHeroSheet(string heroClassId)
    {
        var key = string.IsNullOrWhiteSpace(heroClassId) ? "warrior" : heroClassId.ToLowerInvariant();
        if (_heroSheets.TryGetValue(key, out var cached))
            return cached;

        var tex = GD.Load<Texture2D>($"{SpdUiAtlas.SpritesRoot}{key}.png")
                  ?? GD.Load<Texture2D>(SpdUiAtlas.SpritesRoot + "warrior.png");
        _heroSheets[key] = tex;
        return tex;
    }

    private static (Rect2 Src, int W, int H) GetGroundItemRect(GroundItemSnapshot item)
    {
        if (item.SpriteRect.Width > 0 && item.SpriteRect.Height > 0)
        {
            var r = item.SpriteRect;
            return (new Rect2(r.X, r.Y, r.Width, r.Height), r.Width, r.Height);
        }

        if (ItemCatalog.TryGet(item.DefinitionId, out var def))
        {
            var r = def.SpriteRect;
            return (new Rect2(r.X, r.Y, r.Width, r.Height), r.Width, r.Height);
        }

        return (new Rect2(32, 16, 15, 13), 15, 13);
    }

    private static (Color Outer, Color Core) ResolveWandBeamColors(string wandTag) => wandTag switch
    {
        ItemDefinitionId.WandFireblast => (new Color(1.0f, 0.36f, 0.10f), new Color(1.0f, 0.90f, 0.45f)),
        ItemDefinitionId.WandFrost => (new Color(0.28f, 0.72f, 1.0f), new Color(0.85f, 0.97f, 1.0f)),
        ItemDefinitionId.WandLightning => (new Color(0.45f, 0.82f, 1.0f), new Color(1.0f, 1.0f, 0.75f)),
        ItemDefinitionId.WandDisintegration => (new Color(0.74f, 0.24f, 0.95f), new Color(1.0f, 0.82f, 1.0f)),
        ItemDefinitionId.WandBlastWave => (new Color(0.95f, 0.76f, 0.34f), new Color(1.0f, 0.96f, 0.82f)),
        ItemDefinitionId.WandPrismaticLight => (new Color(0.95f, 0.95f, 0.55f), Colors.White),
        "cursed_wand" => (new Color(0.48f, 0.14f, 0.62f), new Color(0.95f, 0.35f, 0.75f)),
        _ => (new Color(0.38f, 0.80f, 1.0f), Colors.White)
    };

    private int? ScreenToCell(Vector2 screenPos)
    {
        if (_snapshot is not { } snap)
            return null;

        var tilePx = TileBaseSize * _tileZoom;
        var origin = new Vector2(
            MathF.Round(Size.X * 0.5f - _cameraWorld.X * _tileZoom),
            MathF.Round(Size.Y * 0.5f - _cameraWorld.Y * _tileZoom));

        var gx = (int)MathF.Floor((screenPos.X - origin.X) / tilePx);
        var gy = (int)MathF.Floor((screenPos.Y - origin.Y) / tilePx);
        if (!snap.Size.ContainsPoint(gx, gy))
            return null;

        return snap.Size.PointToCell(gx, gy);
    }

    private void TriggerHeroLunge(GridSize size, int fromCell, int toCell)
    {
        if (!size.ContainsCell(fromCell) || !size.ContainsCell(toCell))
            return;
        var from = CellToCenter(size, fromCell);
        var to = CellToCenter(size, toCell);
        var dir = (to - from).Normalized();
        _heroLungeOffset = dir * 6f;
        _heroLungeT = 0f;
    }

    private void SpawnPopup(GridSize size, int cell, string text, Color color)
    {
        if (!size.ContainsCell(cell))
            return;

        _popups.Add(new FloatingPopup
        {
            WorldPos = CellToCenter(size, cell),
            Text = text,
            Color = color
        });
    }

    private static Vector2 CellToCenter(GridSize size, int cell)
    {
        var pt = size.CellToPoint(cell);
        return new Vector2((pt.X + 0.5f) * TileBaseSize, (pt.Y + 0.5f) * TileBaseSize);
    }
}
