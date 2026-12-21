using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.actor;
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
/// 英雄/怪物平滑移动与待机动画、上层墙顶与垂檐遮挡、分层战争迷雾及浮动战斗飘字。
/// 纯视图组件，不持有或修改任何业务 Model，仅渲染不可变 DungeonViewSnapshot 并向上发出格点点击信号。
/// </summary>
public sealed partial class SpdDungeonCanvas : Control
{
    private const int TileBaseSize = DungeonTileSheetRules.TilePixelSize; // 16
    internal const float HeroStepDuration = 0.10f;
    private const float PopupLifetime = 0.95f;
    private const float WandBeamDuration = 0.24f;

    // 与原版 tiles_sewers.png 外墙实心底色一致使用纯黑，消除已探索墙角与虚空边界色差。
    private static readonly Color VoidBackdrop = Colors.Black;

    private Texture2D _sewerTiles = null!;
    private Texture2D _terrainFeatures = null!;
    private Texture2D _waterTexture = null!;

    private DungeonViewSnapshot? _snapshot;
    // 英雄视觉平滑插值与攻击突刺
    private Vector2 _heroVisualPos;
    private Vector2 _heroFromPos;
    private Vector2 _heroToPos;
    private float _heroMoveT = 1f;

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
        public required float Duration { get; init; }
        public required string DefinitionId { get; init; }
        public float Elapsed { get; set; }
    }

    private Texture2D _sleepIcon = null!;
    private Texture2D _surpriseIcon = null!;
    private Texture2D _alertIcon = null!;
    private readonly Dictionary<ActorId, float> _alerts = [];
    private sealed record Impact(int Cell, ActorId? Victim, bool Surprise, int Count, float Direction, Color Blood)
    {
        public float Elapsed;
    }
    private readonly List<Impact> _impacts = [];

    private void DrawImpacts()
    {
        foreach (var hit in _impacts)
        {
            var center = CellCenter(hit.Cell) - new Vector2(0, 6 * _tileZoom);
            var t = hit.Elapsed;
            if (hit.Surprise)
            {
                var remaining = 1 - t;
                var size = _surpriseIcon.GetSize() * _tileZoom * new Vector2(1 + remaining / 4, 1 + remaining);
                DrawTextureRect(_surpriseIcon, new Rect2(center - size / 2, size), false, new Color(1, 1, 1, MathF.Sqrt(remaining)));
            }
            // Splash 的扇形沿攻击方向展开。确定性取样只依赖粒子序号，不消耗回合随机流。
            for (var i = 0; i < hit.Count; i++)
            {
                float life = .5f + (i * .31f + .19f) % .5f;
                if (t >= life) continue;
                var angle = hit.Direction + ((i + .5f) / hit.Count - .5f) * MathF.PI / 2;
                var velocity = Vector2.FromAngle(angle) * (40 + (i * 23 + 12) % 40);
                var offset = (velocity * t + Vector2.Down * (50 * t * t)) * _tileZoom;
                var size = Vector2.One * (4 * (1 - t / life) * _tileZoom);
                DrawRect(new Rect2((center + offset - size / 2).Round(), size), hit.Blood);
            }
        }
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

    public DungeonViewSnapshot? CurrentSnapshot => _snapshot;
    internal int ProjectileCount => _projectiles.Count;
    public int HoveredCell => _hoveredCell ?? -1;
    public int TileZoom => _tileZoom;
    public bool IsAiming => _isAiming;
    public int AimTargetCell { get; private set; } = -1;

    internal void MarkAimTarget(int cell)
    {
        AimTargetCell = cell;
        QueueRedraw();
    }

    public void SetAimingMode(bool aiming, BallisticaFlags collisionFlags = BallisticaFlags.Projectile, bool isWand = false,
        int projectingRange = 0, WandAim wandAim = default, bool allowUnexplored = false)
    {
        CancelGesture();
        _isAiming = aiming;
        AimTargetCell = -1;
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
        TextureRepeat = TextureRepeatEnum.Enabled;
        ClipContents = true;
        MouseFilter = MouseFilterEnum.Stop;
        MouseExited += ClearHover;
        Resized += CancelGesture;

        _sleepIcon = GD.Load<Texture2D>("res://resource/art/icons/sleep.tres");
        _alertIcon = GD.Load<Texture2D>("res://resource/art/icons/alert.tres");
        _rippleTexture = GD.Load<Texture2D>("res://resource/art/effects/ripple.tres");
        _surpriseIcon = GD.Load<Texture2D>("res://resource/art/effects/exclamation.tres");
        _sewerTiles = GD.Load<Texture2D>(SpdUiAtlas.EnvironmentRoot + "tiles_sewers.png");
        _terrainFeatures = GD.Load<Texture2D>(SpdUiAtlas.EnvironmentRoot + "terrain_features.png");
        _waterTexture = GD.Load<Texture2D>(SpdUiAtlas.EnvironmentRoot + "water0.png");
        CreateEnvironmentLayers();
        _statusLayer.Draw += DrawStatuses;
        AddChild(_statusLayer);
    }

    public void ApplySnapshot(DungeonViewSnapshot snapshot, bool snapCamera = false)
    {
        var previous = _snapshot;
        if (!ReferenceEquals(previous, snapshot)) CancelGesture();
        _snapshot = snapshot;
        if (_followEnemy is { } followed)
        {
            _followEnemy = previous?.Hero.Cell == snapshot.Hero.Cell && !snapshot.IsGameOver
                ? snapshot.VisibleMobs.FirstOrDefault(m => m.ActorId == followed.ActorId && snapshot.Visible[m.Cell])
                : null;
            if (_followEnemy == null) RecenterOnHero();
        }

        var newHeroTile = CellToCenter(snapshot.Size, snapshot.Hero.Cell);
        var floorChanged = previous is null || previous.FloorId != snapshot.FloorId || previous.RunId != snapshot.RunId;

        UpdateEnvironment(snapshot, floorChanged);
        _alerts.Clear();
        if (!floorChanged && !snapCamera)
            foreach (var mob in snapshot.VisibleMobs)
                if (!mob.IsSleeping && snapshot.Visible[mob.Cell] &&
                    previous!.VisibleMobs.Any(old => old.ActorId == mob.ActorId && old.IsSleeping && previous.Visible[old.Cell]))
                    _alerts[mob.ActorId] = _animClock;
        if (floorChanged)
        {
            HealthTarget = null;
            ClearActorFeedback();
        }
        if (floorChanged || snapCamera)
        {
            _shake.Clear();
            _heroVisualPos = newHeroTile;
            _heroFromPos = newHeroTile;
            _heroToPos = newHeroTile;
            _heroMoveT = 1f;
            RecenterOnHero();
            _wandBeams.Clear();
            _projectiles.Clear();
            _popups.Clear();
        }
        else if (previous!.Hero.Cell != snapshot.Hero.Cell)
        {
            _heroFromPos = _heroVisualPos;
            _heroToPos = newHeroTile;
            _heroMoveT = 0f;
            _manualCamera = false;
        }

        QueueRedraw();
    }

    internal void ClearFeedback()
    {
        _shake.Clear();
        _wandBeams.Clear();
        _projectiles.Clear();
        _popups.Clear();
        _impacts.Clear();
        _alerts.Clear();
        ClearBursts();
        _cellEffects.Clear();
        _heroVisualPos = _heroToPos;
        _heroMoveT = 1f;
        ClearActorFeedback();
        QueueRedraw();
    }

    internal void ShowFeedback(DungeonViewSnapshot snapshot, DungeonFeedbackEvent fb, float flight = 0,
        DungeonViewSnapshot? before = null)
    {
        if (before?.FloorId == snapshot.FloorId && before.RunId == snapshot.RunId)
        {
            if (fb.IsGooSlam) ShowGooSlam(snapshot, fb.SourceCell);
            var trap = fb.Kind == DungeonFeedbackKind.TrapTriggered && before.Size.ContainsCell(fb.TargetCell) &&
                before.Visible[fb.TargetCell] && !snapshot.KnownTraps.IsDefaultOrEmpty
                ? snapshot.KnownTraps.FirstOrDefault(t => t.Cell == fb.TargetCell)?.Kind : null;
            _shake.Observe(fb, before.Hero.Cell, trap, MenuDisplay.ScreenShake);
        }
        if (fb.Kind is DungeonFeedbackKind.HeroAttackHit or DungeonFeedbackKind.HeroSurpriseHit or DungeonFeedbackKind.MobAttackHit
            && snapshot.Size.ContainsCell(fb.TargetCell) && snapshot.Visible[fb.TargetCell])
        {
            // 粒子在命中格，闪白跟随受击者。迟到事件无法确认旧格归属，不能闪到后来者。
            bool hero = snapshot.Hero.Cell == fb.TargetCell;
            var mob = before?.VisibleMobs.FirstOrDefault(m => m.Cell == fb.TargetCell)
                ?? snapshot.VisibleMobs.FirstOrDefault(m => m.Cell == fb.TargetCell);
            ActorId? victim = before == null ? null : hero ? snapshot.Hero.ActorId : mob?.ActorId;
            float angle = (CellCenter(fb.TargetCell) - CellCenter(fb.SourceCell)).Angle();
            var color = !hero && mob?.Kind == MobKind.Goo ? Colors.Black : new Color("bb0000");
            int count = CombatVisualRules.SplashCount(fb.Amount, hero ? snapshot.Hero.MaxHp : mob?.MaxHp ?? 0);
            _impacts.Add(new Impact(fb.TargetCell, victim, fb.Kind == DungeonFeedbackKind.HeroSurpriseHit, count, angle, color));
        }
        switch (fb.Kind)
        {
            case DungeonFeedbackKind.HeroAttackHit:
                SpawnPopup(snapshot.Size, fb.TargetCell, string.IsNullOrEmpty(fb.Label) ? $"-{fb.Amount}" : fb.Label, new Color(1.0f, 0.82f, 0.45f, 1f));
                break;
            case DungeonFeedbackKind.HeroSurpriseHit:
                SpawnPopup(snapshot.Size, fb.TargetCell, $"-{fb.Amount}", new Color(1f, .25f, .12f));
                break;
            case DungeonFeedbackKind.HeroAttackMiss:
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
            case DungeonFeedbackKind.SearchPulse:
                if (before != null) ShowSearch(before, fb.SourceCell, fb.Amount);
                break;
            case DungeonFeedbackKind.SecretFound:
                if (before != null && snapshot.Visible[fb.TargetCell])
                    _cellEffects.Add(new(fb.TargetCell, CellEffectKind.Discovery));
                break;
            case DungeonFeedbackKind.TrapTriggered:
                if (before != null && ShowTrap(snapshot, before, fb.TargetCell)) break;
                SpawnPopup(snapshot.Size, fb.TargetCell, string.IsNullOrEmpty(fb.Label) ? "触发陷阱!" : fb.Label, new Color(1.0f, 0.56f, 0.22f, 1f));
                break;
            case DungeonFeedbackKind.BossPumpUp:
                if (fb.Amount == 1 && before != null && snapshot.Visible[fb.SourceCell])
                    SpawnPopup(snapshot.Size, fb.SourceCell, MenuWidgets.T("actors.mobs.goo.!!!"), Color.FromHtml("ff8800"));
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
                if (flight > 0 && snapshot.Size.ContainsCell(fb.SourceCell) && snapshot.Size.ContainsCell(fb.TargetCell))
                {
                    _projectiles.Add(new ProjectileFlight
                    {
                        Duration = flight,
                        FromWorld = CellToCenter(snapshot.Size, fb.SourceCell) + Vector2.Up * 6,
                        ToWorld = CellToCenter(snapshot.Size, fb.TargetCell) + Vector2.Up * 6,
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
                _heroVisualPos = _heroFromPos = _heroToPos = CellToCenter(snapshot.Size, snapshot.Hero.Cell);
                _heroMoveT = 1f;
                SpawnPopup(snapshot.Size, fb.TargetCell, "传送!", new Color(0.68f, 0.88f, 1.0f, 1f));
                break;
            case DungeonFeedbackKind.BossEnraged:
            case DungeonFeedbackKind.BossLocked:
                SpawnPopup(snapshot.Size, fb.SourceCell, fb.Label, new Color(1f, 0.35f, 0.25f));
                break;
            case DungeonFeedbackKind.FloorChanged:
                SpawnPopup(snapshot.Size, snapshot.Hero.Cell, fb.Label, SpdUiAtlas.TitleGold);
                break;
            case DungeonFeedbackKind.HeroDied:
                SpawnPopup(snapshot.Size, fb.TargetCell, "阵亡", new Color(1.0f, 0.22f, 0.22f, 1f));
                break;
        }

        QueueRedraw();
    }

    internal void AdvancePresentation(float dt)
    {
        ClearBursts(completedOnly: true);
        for (int i = _cellEffects.Count - 1; i >= 0; i--)
            if ((_cellEffects[i].Age += dt) >= .8f) _cellEffects.RemoveAt(i);
        AdvanceActors(dt);
        for (int i = _impacts.Count - 1; i >= 0; i--)
            if ((_impacts[i].Elapsed += dt) >= 1) _impacts.RemoveAt(i);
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

            UpdateCamera(dt);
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
            if (_projectiles[i].Elapsed >= _projectiles[i].Duration)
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

    private static Rect2 TileSource(int index, int columns) => new(
        index % columns * TileBaseSize, index / columns * TileBaseSize, TileBaseSize, TileBaseSize);

    public override void _Draw()
    {
        var viewSize = Size;
        DrawRect(new Rect2(Vector2.Zero, viewSize), VoidBackdrop);

        if (_snapshot is not { } snap)
            return;

        var tilePx = TileBaseSize * _tileZoom;
        var origin = MapOrigin;

        var mapW = snap.Size.Width;
        var mapH = snap.Size.Height;
        var minX = Math.Clamp((int)MathF.Floor(-origin.X / tilePx) - 1, 0, mapW - 1);
        var maxX = Math.Clamp((int)MathF.Ceiling((viewSize.X - origin.X) / tilePx) + 1, 0, mapW - 1);
        var minY = Math.Clamp((int)MathF.Floor(-origin.Y / tilePx) - 1, 0, mapH - 1);
        var maxY = Math.Clamp((int)MathF.Ceiling((viewSize.Y - origin.Y) / tilePx) + 1, 0, mapH - 1);

        AlignEnvironment(origin);
        var terrainSpan = snap.Terrain.AsSpan();
        var varianceSpan = snap.TileVariance.AsSpan();
        // GameScene 的水面是一整张循环底图，桥边和炼金锅的透明像素也能透出水面。
        var waterScroll = -(_animClock * 5f % _waterTexture.GetHeight());
        var mapSize = new Vector2(mapW, mapH);
        DrawTextureRectRegion(_waterTexture, new Rect2(origin, mapSize * tilePx),
            new Rect2(new Vector2(0, waterScroll), mapSize * TileBaseSize), clipUV: false);
        DrawRipples(tilePx);

        // 线性雾层在格界两侧各混合 1/4 格。静态地形和墙檐按视口绘制，不能在未知格边界硬裁切。
        for (var y = minY; y <= maxY; y++)
        {
            for (var x = minX; x <= maxX; x++)
            {
                var pos = y * mapW + x;
                var dst = new Rect2(origin.X + x * tilePx, origin.Y + y * tilePx, tilePx, tilePx);

                var tileIdx = DungeonTileSheetRules.ResolveTerrainTile(snap.Size, terrainSpan, varianceSpan, pos, snap.Depth);
                if (tileIdx != DungeonTileSheetRules.NullTile && tileIdx != DungeonTileSheetRules.Water)
                {
                    DrawTextureRectRegion(_sewerTiles, dst, TileSource(tileIdx, DungeonTileSheetRules.SheetColumns));
                }

                int grid = DungeonTileSheetRules.ResolveGridTile(mapW, terrainSpan, pos, MenuDisplay.GridLevel);
                if (grid >= 0) DrawTextureRectRegion(_gridTexture, dst, TileSource(grid, 4));
                int shadow = _occlusion[pos];
                if (shadow > 0) DrawTextureRectRegion(_occlusionTexture, dst, TileSource(shadow, 8));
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
                DrawTextureRectRegion(_terrainFeatures, dst, src);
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
                DrawTextureRectRegion(_terrainFeatures, dst, src);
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

                var r = GroundHeapCatalog.GetSpriteRect(heap.Kind);
                DrawTextureRectRegion(SpdUiAtlas.ItemsTexture, GroundRect(heap.Cell, r.Width, r.Height),
                    new Rect2(r.X, r.Y, r.Width, r.Height));
            }
        }

        // 3. 地面物品（金币、露珠、治疗药水、口粮）
        foreach (var item in snap.KnownItems)
        {
            var ix = item.Cell % mapW;
            var iy = item.Cell / mapW;
            if (ix < minX || ix > maxX || iy < minY || iy > maxY)
                continue;

            var vis = snap.Visible[item.Cell];
            var tint = Colors.White;
            if (item.Hidden) tint.A *= .15f;
            var (src, w, h) = GetGroundItemRect(item);
            var rect = GroundRect(item.Cell, w, h);
            if (vis && item.IsLit)
                DrawCircle(rect.GetCenter(), tilePx * 0.4f, new Color(1, 0.18f, 0.02f, 0.45f + 0.2f * MathF.Sin(_animClock * 9)));
            DrawTextureRectRegion(SpdUiAtlas.ItemsTexture, rect, src, tint);
        }

        // 4. 可见怪物
        DrawDyingMobs(snap, tilePx);
        foreach (var mob in snap.VisibleMobs)
        {
            if (mob.IsHiddenMimic && mob.Variant == MobVariant.EbonyMimic) continue;
            var mx = mob.Cell % mapW;
            var my = mob.Cell / mapW;
            if (mx < minX || mx > maxX || my < minY || my > maxY)
                continue;

            var center = MobCenter(mob);
            DrawMobSprite(mob, center, tilePx);
            if (_isAiming && mob.Cell == AimTargetCell)
                DrawTextureRect(SpdUiAtlas.AimTarget, new Rect2(center - Vector2.One * tilePx / 2, Vector2.One * tilePx), false);

        }

        // 5. 英雄
        var heroScreen = origin + HeroVisualCenter * _tileZoom;
        DrawActorShadow(heroScreen, tilePx);
        DrawHeroSprite(snap.Hero, heroScreen);

        // 6. 上层墙顶、门檐与高草遮挡层（画在角色上方，还原原版 2.5D 遮挡立体感）
        for (var y = minY; y <= maxY; y++)
        {
            for (var x = minX; x <= maxX; x++)
            {
                var pos = y * mapW + x;
                var overhangIdx = DungeonTileSheetRules.ResolveWallOverhangTile(snap.Size, terrainSpan, varianceSpan, pos);
                if (overhangIdx == DungeonTileSheetRules.NullTile)
                    continue;

                var dst = new Rect2(origin.X + x * tilePx, origin.Y + y * tilePx, tilePx, tilePx);
                DrawTextureRectRegion(_sewerTiles, dst, TileSource(overhangIdx, DungeonTileSheetRules.SheetColumns));
            }
        }

        foreach (var (cell, tile) in _blockers)
        {
            int x = cell % mapW, y = cell / mapW;
            if (x < minX || x > maxX || y < minY || y > maxY) continue;
            DrawTextureRectRegion(_blockTexture, new Rect2(origin + new Vector2(x, y) * tilePx,
                Vector2.One * tilePx), new Rect2(tile * TileBaseSize, 0, TileBaseSize, TileBaseSize));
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
            var t = Math.Clamp(proj.Elapsed / proj.Duration, 0f, 1f);
            var worldPos = proj.FromWorld.Lerp(proj.ToWorld, t);
            var screenPos = origin + worldPos * _tileZoom;
            var lookupId = proj.DefinitionId is "dart" or "poison_dart" ? ItemDefinitionId.Dart : proj.DefinitionId;
            var arrow = lookupId == SpiritBowRules.Arrow;
            var rect = arrow ? new ItemSpriteRect(128, 16, 11, 11)
                : ItemCatalog.TryGet(lookupId, out var pDef) ? pDef.SpriteRect : new ItemSpriteRect(48, 144, 12, 10);
            var drawW = rect.Width * _tileZoom;
            var drawH = rect.Height * _tileZoom;
            var angle = (proj.ToWorld - proj.FromWorld).Angle() + MathF.PI * 0.25f + (arrow || DartRules.IsDart(lookupId) ? 0 : proj.Elapsed * MathF.Tau * 2f);
            var projTint = proj.DefinitionId == "poison_dart" ? new Color(0.55f, 1.0f, 0.55f, 1f) : Colors.White;
            DrawSetTransform(screenPos, angle, Vector2.One);
            DrawTextureRectRegion(SpdUiAtlas.ItemsTexture, new Rect2(-drawW * 0.5f, -drawH * 0.5f, drawW, drawH), new Rect2(rect.X, rect.Y, rect.Width, rect.Height), projTint);
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }

        DrawCellEffects(false);
        DrawImpacts();

        _statusLayer.QueueRedraw();
    }

    internal ActorId? HealthTarget { get; set; }
    private readonly Node2D _statusLayer = new() { Name = "ActorIndicators" };

    private void DrawStatuses()
    {
        if (_snapshot is not { } snap) return;
        DrawCellEffects(true);
        var origin = MapOrigin;
        int tilePx = TileBaseSize * _tileZoom;
        foreach (var mob in snap.VisibleMobs)
        {
            if (mob.IsHiddenMimic || !snap.Visible[mob.Cell]) continue;
            var center = MobCenter(mob);
            if (_alerts.TryGetValue(mob.ActorId, out float woke) && _animClock - woke < 1)
            {
                var bounds = MobRect(mob, center, MobTexture(mob));
                var size = _alertIcon.GetSize() * (_tileZoom * (1 + Mathf.PingPong((_animClock - woke) * 2, .3f)));
                var position = new Vector2(bounds.End.X, bounds.Position.Y) - Vector2.One * (2.5f * _tileZoom)
                    - size * new Vector2(.25f, .75f);
                _statusLayer.DrawTextureRect(_alertIcon, new Rect2(position.Round(), size.Round()), false);
            }
            else if (mob.IsSleeping && (!mob.IsPassiveNpc || mob.Kind == MobKind.RatKing))
            {
                var bounds = MobRect(mob, center, MobTexture(mob));
                float phase = Mathf.PingPong((_animClock + mob.ActorId.Value) * .5f, .2f);
                var size = _sleepIcon.GetSize() * ((1 + phase) * _tileZoom);
                var anchor = new Vector2(bounds.End.X, bounds.Position.Y - 4 * _tileZoom);
                _statusLayer.DrawTextureRect(_sleepIcon, new Rect2((anchor - size / 2).Round(), size.Round()), false);
            }

            bool target = mob.ActorId == HealthTarget;
            if (target || mob.Hp < mob.MaxHp)
            {
                var rect = MobRect(mob, center, MobTexture(mob));
                float width = target ? rect.Size.X : rect.Size.X * 2 / 3;
                var pos = new Vector2(center.X - width / 2, rect.Position.Y - (target ? 3 : 2) * _tileZoom).Round();
                float height = (target ? 2 : 1) * _tileZoom;
                _statusLayer.DrawRect(new Rect2(pos, new Vector2(width, height)), new Color("aa0000"));
                float hp = MathF.Ceiling(width * mob.Hp / Math.Max(1, mob.MaxHp));
                _statusLayer.DrawRect(new Rect2(pos, new Vector2(hp, height)), new Color("00ee00"));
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
                    _statusLayer.DrawTextureRectRegion(SpdUiAtlas.LargeBuffsTexture, new Rect2(startX + bi * (iconSize + 2f), iconY, iconSize, iconSize), atlas.Region, SpdUiAtlas.GetBuffTint(b.Kind));
                }
            }
        }

        // 7. 浮动战斗/拾取/升级飘字
        foreach (var popup in _popups)
        {
            var progress = Math.Clamp(popup.Elapsed / PopupLifetime, 0f, 1f);
            var alpha = progress < 0.7f ? 1f : 1f - (progress - 0.7f) / 0.3f;
            var screenPos = origin + popup.WorldPos * _tileZoom + new Vector2(0f, -tilePx * 0.45f - progress * 28f);
            var shadowCol = new Color(0f, 0f, 0f, alpha * 0.9f);
            var fgCol = new Color(popup.Color.R, popup.Color.G, popup.Color.B, alpha);
            _statusLayer.DrawStringOutline(SpdTypography.Text, screenPos + new Vector2(-24f, 0f), popup.Text, HorizontalAlignment.Center, 64f, 15, SpdTypography.ScreenOutline(15), shadowCol);
            _statusLayer.DrawString(SpdTypography.Text, screenPos + new Vector2(-24f, 0f), popup.Text, HorizontalAlignment.Center, 64f, 15, fgCol);
        }
    }

    private void DrawActorShadow(Vector2 center, float tilePx)
    {
        var shadowRect = new Rect2(center.X - tilePx * 0.30f, center.Y + tilePx * 0.24f, tilePx * 0.60f, tilePx * 0.18f);
        DrawRect(shadowRect, new Color(0f, 0f, 0f, 0.36f));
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

    internal void SpawnPopup(GridSize size, int cell, string text, Color color)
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
