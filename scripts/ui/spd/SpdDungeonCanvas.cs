using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.actor;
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
/// 英雄/怪物平滑移动与待机动画、上层墙顶与垂檐遮挡、分层战争迷雾及浮动战斗飘字。
/// 纯视图组件，不持有或修改任何业务 Model，仅渲染不可变 DungeonViewSnapshot 并向上发出格点点击信号。
/// </summary>
public sealed partial class SpdDungeonCanvas : Control
{
    private const int TileBaseSize = DungeonTileSheetRules.TilePixelSize; // 16
    internal const float HeroStepDuration = 0.10f;

    // 与原版 tiles_sewers.png 外墙实心底色一致使用纯黑，消除已探索墙角与虚空边界色差。
    private static readonly Color VoidBackdrop = Colors.Black;

    private Texture2D _sewerTiles = null!;
    private Texture2D _terrainFeatures = null!;
    private Texture2D _waterTexture = null!;
    private Texture2D _weakFloor = null!, _ratRoom = null!, _sewerBoss = null!, _carpet = null!;
    private readonly Dictionary<int, (Texture2D Atlas, Rect2 Source)> _roomFloors = [];
    private readonly Dictionary<int, (Texture2D Atlas, Rect2 Source)> _roomWalls = [];
    private readonly List<int> _ratStatues = [];
    private int _ratPillow = -1;

    private DungeonViewSnapshot? _snapshot;
    // 英雄视觉位置及步态
    private Vector2 _heroVisualPos;
    private Vector2 _heroFromPos;
    private Vector2 _heroToPos;
    private float _heroMoveT = 1f;

    private float _animClock;
    private int? _hoveredCell;
    private bool _isAiming;
    private bool _aimIsWand;
    private bool _aimUnexplored;
    private bool _aimAtEdge;
    private WandAim _wandAim;
    private int _projectingRange;
    private BallisticaFlags _aimCollisionFlags = BallisticaFlags.Projectile;

    private sealed class ProjectileFlight
    {
        public required Vector2 FromWorld { get; init; }
        public required Vector2 ToWorld { get; init; }
        public required float Duration { get; init; }
        public required string DefinitionId { get; init; }
        public ItemSpriteRect? Appearance { get; init; }
        public float Elapsed { get; set; }
    }

    private Texture2D _sleepIcon = null!;
    private Texture2D _surpriseIcon = null!;
    private Texture2D _alertIcon = null!;
    private Texture2D _lostIcon = null!;
    private readonly Dictionary<ActorId, (float Start, bool Lost)> _alerts = [];
    private sealed record Impact(int Cell, ActorId? Victim, bool Surprise, int Count, float Direction, Color Blood,
        float Cone = MathF.PI / 2, Vector2? Origin = null)
    {
        public float Elapsed;
    }
    private readonly List<Impact> _impacts = [];

    private void DrawImpacts()
    {
        foreach (var hit in _impacts)
        {
            var center = hit.Origin is { } origin ? MapOrigin + origin * _tileZoom
                : CellCenter(hit.Cell) - new Vector2(0, 6 * _tileZoom);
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
                var angle = hit.Direction + ((i + .5f) / hit.Count - .5f) * hit.Cone;
                var velocity = Vector2.FromAngle(angle) * (40 + (i * 23 + 12) % 40);
                var offset = (velocity * t + Vector2.Down * (50 * t * t)) * _tileZoom;
                var size = Vector2.One * (4 * (1 - t / life) * _tileZoom);
                DrawRect(new Rect2((center + offset - size / 2).Round(), size), hit.Blood);
            }
        }
    }

    private readonly List<ProjectileFlight> _projectiles = [];

    public DungeonViewSnapshot? CurrentSnapshot => _snapshot;
    internal int ProjectileCount => _projectiles.Count;
    public int HoveredCell => _hoveredCell ?? -1;
    public int TileZoom => _tileZoom;
    public bool IsAiming => _isAiming;
    public int AimTargetCell { get; private set; } = -1;

    public int AimRequestCell { get; private set; } = -1;

    internal void MarkAimTarget(int cell, int requestCell)
    {
        AimTargetCell = cell;
        AimRequestCell = requestCell;
        QueueRedraw();
    }

    public void SetAimingMode(bool aiming, BallisticaFlags collisionFlags = BallisticaFlags.Projectile, bool isWand = false,
        int projectingRange = 0, WandAim wandAim = default, bool allowUnexplored = false, bool aimAtEdge = false)
    {
        CancelGesture();
        _isAiming = aiming;
        AimTargetCell = AimRequestCell = -1;
        _aimCollisionFlags = aiming ? collisionFlags : BallisticaFlags.Projectile;
        _aimIsWand = aiming && isWand;
        _aimUnexplored = aiming && allowUnexplored;
        _aimAtEdge = aiming && aimAtEdge;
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
        _lostIcon = GD.Load<Texture2D>("res://resource/art/icons/lost.tres");
        _rippleTexture = GD.Load<Texture2D>("res://resource/art/effects/ripple.tres");
        _surpriseIcon = GD.Load<Texture2D>("res://resource/art/effects/exclamation.tres");
        _sewerTiles = GD.Load<Texture2D>(SpdUiAtlas.EnvironmentRoot + "tiles_sewers.png");
        _terrainFeatures = GD.Load<Texture2D>(SpdUiAtlas.EnvironmentRoot + "terrain_features.png");
        _waterTexture = GD.Load<Texture2D>(SpdUiAtlas.EnvironmentRoot + "water0.png");
        const string custom = SpdUiAtlas.EnvironmentRoot + "custom_tiles/";
        _weakFloor = GD.Load<Texture2D>(custom + "weak_floor.png");
        _ratRoom = GD.Load<Texture2D>(custom + "rat_king_room.png");
        _sewerBoss = GD.Load<Texture2D>(custom + "sewer_boss.png");
        _carpet = GD.Load<Texture2D>(custom + "carpet.png");
        CreateEnvironmentLayers();
        _scrollLight.Draw += DrawScrollLight;
        AddChild(_scrollLight);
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
        UpdateRoomTiles(snapshot);
        if (floorChanged) _drinkFlares.Clear();
        // Mob.act 在下一次行动时清除警觉。悬停、打开背包和原地等待输入不消耗表情。
        if (floorChanged || snapCamera || previous!.TurnCount != snapshot.TurnCount) _alerts.Clear();
        if (!floorChanged && !snapCamera)
            foreach (var mob in snapshot.VisibleMobs)
            {
                if (mob.IsSleeping || mob.IsHiddenMimic || mob.IsPassiveNpc || !snapshot.Visible[mob.Cell]) continue;
                var old = previous!.VisibleMobs.FirstOrDefault(m => m.ActorId == mob.ActorId);
                if (old == null || !previous.Visible[old.Cell]) continue;
                if (old.IsSleeping || !old.IsHunting && mob.IsHunting) _alerts[mob.ActorId] = (_animClock, false);
                else if (old.IsHunting && mob.IsWandering) _alerts[mob.ActorId] = (_animClock, true);
            }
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
        _projectiles.Clear();
        _popups.Clear();
        _impacts.Clear();
        _alerts.Clear();
        ClearBursts();
        _cellEffects.Clear();
        _drinkFlares.Clear();
        _heroVisualPos = _heroToPos;
        _heroMoveT = 1f;
        ClearActorFeedback();
        QueueRedraw();
    }

    internal float ShowFeedback(DungeonViewSnapshot snapshot, DungeonFeedbackEvent fb, float flight = 0,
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
            && fb.DamageSource == DungeonDamageSource.Unknown
            && snapshot.Size.ContainsCell(fb.TargetCell) && snapshot.Visible[fb.TargetCell])
        {
            // 粒子在命中格，闪白跟随受击者。迟到事件无法确认旧格归属，不能闪到后来者。
            bool hero = snapshot.Hero.Cell == fb.TargetCell;
            var mob = before?.VisibleMobs.FirstOrDefault(m => m.Cell == fb.TargetCell)
                ?? snapshot.VisibleMobs.FirstOrDefault(m => m.Cell == fb.TargetCell);
            ActorId? victim = before == null ? null : hero ? snapshot.Hero.ActorId : mob?.ActorId;
            var center = SpriteCenter(hero ? snapshot : before ?? snapshot, fb.TargetCell);
            float angle = snapshot.Size.ContainsCell(fb.SourceCell)
                ? (center - SpriteCenter(hero ? snapshot : before ?? snapshot, fb.SourceCell)).Angle()
                : -MathF.PI / 2;
            var color = !hero && mob?.Kind == MobKind.Goo ? Colors.Black : new Color("bb0000");
            int count = CombatVisualRules.SplashCount(fb.DisplayAmount, hero ? snapshot.Hero.MaxHp : mob?.MaxHp ?? 0);
            _impacts.Add(new Impact(fb.TargetCell, victim, fb.Kind == DungeonFeedbackKind.HeroSurpriseHit, count, angle, color, Origin: center));
        }
        switch (fb.Kind)
        {
            case DungeonFeedbackKind.HeroAttackHit:
            case DungeonFeedbackKind.HeroSurpriseHit:
            case DungeonFeedbackKind.HeroAttackMiss:
            case DungeonFeedbackKind.MobAttackHit:
            case DungeonFeedbackKind.MobAttackMiss:
            case DungeonFeedbackKind.BuffDamage:
                if (fb.Kind == DungeonFeedbackKind.BuffDamage && snapshot.Size.ContainsCell(fb.TargetCell) &&
                    snapshot.Visible[fb.TargetCell] && fb.EffectBuff is BuffKind.Poison or BuffKind.Corrosion)
                {
                    bool poison = fb.EffectBuff == BuffKind.Poison;
                    var profile = poison ? "poison_splash" : "corrosion_splash";
                    _bursts.Add(SpawnField(snapshot, fb.TargetCell, profile, profile, .04f, poison, 5, true));
                }
                else if (fb.Kind == DungeonFeedbackKind.BuffDamage && fb.EffectBuff == BuffKind.Bleeding &&
                    snapshot.Size.ContainsCell(fb.TargetCell) && snapshot.Visible[fb.TargetCell])
                {
                    var victim = before ?? snapshot;
                    var mob = victim.VisibleMobs.FirstOrDefault(m => m.Cell == fb.TargetCell);
                    int maximum = victim.Hero.Cell == fb.TargetCell ? victim.Hero.MaxHp : mob?.MaxHp ?? 0;
                    int count = maximum > 0 ? Math.Min(10, 10 * fb.Amount / maximum) : 0;
                    if (count > 0)
                        _impacts.Add(new Impact(fb.TargetCell, null, false, count, -MathF.PI / 2,
                            mob?.Kind == MobKind.Goo ? Colors.Black : new Color("bb0000"),
                            MathF.PI / 6, SpriteCenter(victim, fb.TargetCell)));
                }
                SpawnCombatPopup(snapshot, fb, before);
                break;
            case DungeonFeedbackKind.HeroHealed:
            case DungeonFeedbackKind.MobHealed:
            case DungeonFeedbackKind.ExperienceGained:
                SpawnCombatPopup(snapshot, fb, before);
                break;
            case DungeonFeedbackKind.LevelUp:
                SpawnPopup(snapshot.Size, fb.TargetCell, MenuWidgets.T("actors.hero.hero.level_up"), Colors.Lime);
                break;
            case DungeonFeedbackKind.HeroMoved:
                if (before != null && before.Hero.Cell == fb.SourceCell && before.Terrain[fb.SourceCell] == TerrainType.Water &&
                    !before.Hero.Buffs.Any(b => b.Kind == BuffKind.Levitation)) _ripples.Add((fb.SourceCell, 0));
                break;
            case DungeonFeedbackKind.PlantGrown:
            case DungeonFeedbackKind.PlantWithered:
            case DungeonFeedbackKind.GrassTrampled:
                if (before != null) ShowPlantFeedback(before, snapshot, fb);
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
            case DungeonFeedbackKind.MobSplit:
                SpawnPopup(snapshot.Size, fb.TargetCell, "分裂!", new Color(0.86f, 0.94f, 0.42f, 1f));
                break;
            case DungeonFeedbackKind.ItemPickedUp when fb.PickedUpItemId == null && fb.OpenedHeap == null:
                if (!string.IsNullOrEmpty(fb.Label))
                    SpawnPopup(snapshot.Size, fb.TargetCell, fb.Label, new Color(0.95f, 0.92f, 0.48f, 1f));
                break;
            case DungeonFeedbackKind.ItemUpgraded when _interaction?.Kind == Gesture.Read && fb.Amount > 0:
                break;
            case DungeonFeedbackKind.ItemUpgraded:
                SpawnPopup(snapshot.Size, fb.TargetCell, string.IsNullOrEmpty(fb.Label) ? "+1!" : fb.Label, SpdUiAtlas.TitleGold);
                break;
            case DungeonFeedbackKind.ItemIdentified when snapshot.Hero.PendingScroll != null:
                break;
            case DungeonFeedbackKind.ItemIdentified when _interaction?.Kind == Gesture.Runestone:
                _identificationOrigin = HeroVisualCenter + HeroAnchor + Vector2.Up * TileBaseSize;
                _identificationTime = 0;
                break;
            case DungeonFeedbackKind.ItemIdentified when _interaction?.Kind is not (Gesture.Drink or Gesture.Read):
                SpawnPopup(snapshot.Size, fb.TargetCell, "已鉴定", new Color(0.55f, 0.92f, 1.0f, 1f));
                break;
            case DungeonFeedbackKind.StrengthIncreased:
                SpawnPopup(snapshot.Size, fb.TargetCell, "1", Colors.Lime, "strength");
                break;
            case DungeonFeedbackKind.ProjectileThrown:
                if (flight > 0 && snapshot.Size.ContainsCell(fb.SourceCell) && snapshot.Size.ContainsCell(fb.TargetCell))
                {
                    _projectiles.Add(new ProjectileFlight
                    {
                        Duration = flight,
                        FromWorld = SpriteCenter(before ?? snapshot, fb.SourceCell),
                        ToWorld = SpriteCenter(before ?? snapshot, fb.TargetCell),
                        Appearance = before?.Hero.Backpack.FirstOrDefault(i => i.DefinitionId == fb.Label)?.SpriteRect,
                        DefinitionId = string.IsNullOrEmpty(fb.Label) ? ItemDefinitionId.ThrowingStone : fb.Label
                    });
                }
                break;
            case DungeonFeedbackKind.BuffApplied when fb.EffectBuff == BuffKind.Ooze:
                if (snapshot.Size.ContainsCell(fb.TargetCell) && snapshot.Visible[fb.TargetCell])
                {
                    SpawnPopup(snapshot.Size, fb.TargetCell, MenuWidgets.T("actors.buffs.ooze.name"), Color.FromHtml("ff8800"));
                    _impacts.Add(new Impact(fb.TargetCell, null, false, 5, -MathF.PI / 2, Colors.Black, MathF.PI));
                }
                break;
            case DungeonFeedbackKind.BuffApplied when fb.EffectBuff == BuffKind.Barrier:
                SpawnPopup(snapshot.Size, fb.TargetCell, fb.Amount.ToString(), Colors.Lime, "shielding");
                break;
            case DungeonFeedbackKind.BuffApplied when fb.EffectBuff == null &&
                    (_interaction?.Kind == Gesture.Drink || _heroIcon != null && _interaction?.Kind == Gesture.Read) &&
                    fb.SourceCell == snapshot.Hero.Cell && fb.TargetCell == fb.SourceCell:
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
                flight = ShowWand(before ?? snapshot, fb);
                break;
            case DungeonFeedbackKind.RingIdentified:
                SpawnPopup(snapshot.Size, fb.TargetCell, string.IsNullOrEmpty(fb.Label) ? "戒指鉴定!" : fb.Label, new Color(0.60f, 0.94f, 1.0f, 1f));
                break;
            case DungeonFeedbackKind.PotionShattered:
                var splash = before ?? snapshot;
                ShowPotionSplash(splash, fb);
                if (fb.Label == ItemDefinitionId.PotionSnapFreeze && splash.Size.ContainsCell(fb.TargetCell))
                    foreach (int cell in VisibleSquare(splash, fb.TargetCell, 1))
                        if ((TerrainRules.GetBaseFlags(splash.Terrain[cell]) & TerrainFlags.Solid) == 0)
                            _bursts.Add(SpawnField(splash, cell, "spark", "snow", .2f, false, pourCount: 6));
                break;
            case DungeonFeedbackKind.HeroTeleported:
                ShowArrival(snapshot);
                break;
            case DungeonFeedbackKind.BossEnraged:
            case DungeonFeedbackKind.BossLocked:
                SpawnPopup(snapshot.Size, fb.SourceCell, fb.Label, new Color(1f, 0.35f, 0.25f));
                break;
            case DungeonFeedbackKind.HeroDied:
                SpawnPopup(snapshot.Size, fb.TargetCell, "阵亡", new Color(1.0f, 0.22f, 0.22f, 1f));
                break;
        }

        QueueRedraw();
        return flight;
    }

    internal void AdvancePresentation(float dt)
    {
        ClearBursts(completedOnly: true);
        for (int i = _cellEffects.Count - 1; i >= 0; i--)
            if ((_cellEffects[i].Age += dt) >= .8f) _cellEffects.RemoveAt(i);
        _appearTime = Math.Min(.4f, _appearTime + dt);
        AdvanceActors(dt);
        for (int i = _impacts.Count - 1; i >= 0; i--)
            if ((_impacts[i].Elapsed += dt) >= 1) _impacts.RemoveAt(i);
        _animClock += dt;

        if (_snapshot is not null)
        {
            if (_heroMoveT < 1f)
            {
                // 只累计实际步行时间，连续两步之间等候下一条指令的几帧不重置步态。
                float progress = MathF.Min(1f, _heroMoveT + dt / (_heroPushed ? PushDuration : HeroStepDuration));
                if (!_heroPushed) _runTime += (progress - _heroMoveT) * HeroStepDuration;
                _heroMoveT = progress;
                _lastRunFrame = _animClock;
                _heroVisualPos = _heroFromPos.Lerp(_heroToPos, _heroPushed ? PushProgress(progress) : progress);
                if (progress >= 1f) _heroPushed = false;
            }
            else
            {
                if (_animClock - _lastRunFrame >= HeroStepDuration) _runTime = 0;
                _heroVisualPos = _heroToPos;
            }

            UpdateCamera(dt);
        }

        for (var i = _projectiles.Count - 1; i >= 0; i--)
        {
            _projectiles[i].Elapsed += dt;
            if (_projectiles[i].Elapsed >= _projectiles[i].Duration)
                _projectiles.RemoveAt(i);
        }

        for (var i = _popups.Count - 1; i >= 0; i--)
        {
            if (!_popups[i].Advance(dt))
                _popups.RemoveAt(i);
        }

        QueueRedraw();
    }

    private static Rect2 TileSource(int index, int columns) => new(
        index % columns * TileBaseSize, index / columns * TileBaseSize, TileBaseSize, TileBaseSize);

    // SPD 4.0.3 (0fbf411d), WeakFloorRoom, RatKingRoom, GooBossRoom, SewerBossExitRoom. GPL-3.0-or-later.
    // Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
    private void UpdateRoomTiles(DungeonViewSnapshot snap)
    {
        _roomFloors.Clear();
        _roomWalls.Clear();
        _ratStatues.Clear();
        _ratPillow = -1;
        if (snap.DistantWellCell is { } well)
            _roomFloors[well] = (_weakFloor, TileSource(snap.Depth / 5, 8));
        if (snap.KnownRoomFeatures.IsDefaultOrEmpty) return;
        foreach (var (cell, style, x, y, width, height) in snap.KnownRoomFeatures)
        {
            if (style == SewerRoomStyle.RatKing)
            {
                if (snap.Terrain[cell] == TerrainType.CustomDeco)
                {
                    _roomFloors[cell] = (_ratRoom, TileSource(0, 8));
                    _ratStatues.Add(cell);
                    _roomWalls[cell - snap.Size.Width] = (_ratRoom, TileSource(2, 8));
                }
                else if (x is >= 1 and <= 3 && y is >= 1 and <= 3)
                {
                    int edges = (y == 1 ? 1 : 0) | (x == 3 ? 2 : 0) | (y == 3 ? 4 : 0) | (x == 1 ? 8 : 0);
                    _roomFloors[cell] = (_carpet, TileSource(edges, 16));
                    if (edges == 0) _ratPillow = cell;
                }
            }
            else if (style == SewerRoomStyle.SewerBossExit)
            {
                // 中央保留实际的锁门或开门图块，门框上沿随墙檐遮挡角色。
                int tile = y switch
                {
                    0 => 16 + x,
                    1 or 2 when x == 1 => -1,
                    1 => 19 + x / 2,
                    2 => 21 + x / 2,
                    _ => 20 + y
                };
                if (tile >= 0) (y < 2 ? _roomWalls : _roomFloors)[cell] = (_sewerBoss, TileSource(tile, 16));
            }
            else
            {
                // 粘咕巢穴四角留空。奇数宽高在中央延展，边缘保持圆角。
                int dx = Math.Min(x, width - 1 - x), dy = Math.Min(y, height - 1 - y);
                if (dx == 0 && dy == 0) continue;
                int tile = dx + dy == 1 ? (x < width / 2 ? 0 : 1) + (y < height / 2 ? 0 : 2)
                    : x == 0 ? 4 : y == 0 ? 5 : x == width - 1 ? 6 : y == height - 1 ? 7 : 8;
                _roomFloors[cell] = (_sewerBoss, TileSource(tile, 16));
            }
        }
    }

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
        // 只在伸手前保留目标格的旧外观。输入和寻路始终用最新快照。
        var reach = _interaction is { Kind: Gesture.Reach } ? _interaction : null;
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

                var tileIdx = reach?.Target == pos && reach.DoorTile != DungeonTileSheetRules.NullTile
                    ? reach.DoorTile : DungeonTileSheetRules.ResolveTerrainTile(snap.Size, terrainSpan, varianceSpan, pos, snap.Depth);
                if (tileIdx != DungeonTileSheetRules.NullTile && tileIdx != DungeonTileSheetRules.Water)
                {
                    DrawTextureRectRegion(_sewerTiles, dst, TileSource(tileIdx, DungeonTileSheetRules.SheetColumns));
                }

                if (_roomFloors.Count > 0 && _roomFloors.TryGetValue(pos, out var floor))
                    DrawTextureRectRegion(floor.Atlas, dst, floor.Source);
                if (_ratPillow == pos) DrawTextureRectRegion(_ratRoom, dst, TileSource(3, 8));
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
                DrawTextureRectRegion(_terrainFeatures, GrowingPlantRect(plant.Cell, dst), src);
            }
        }

        foreach (int statue in _ratStatues)
        {
            int x = statue % mapW, y = statue / mapW;
            if (x < minX || x > maxX || y < minY || y > maxY) continue;
            DrawTextureRectRegion(_ratRoom, new Rect2(origin + new Vector2(x, y) * tilePx,
                Vector2.One * tilePx), TileSource(1, 8));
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

        // 普通投掷只显示已有的目标准星。法杖保留方向和范围预览。
        if (_aimIsWand && _hoveredCell is { } aimCell && snap.Size.ContainsCell(aimCell) && aimCell != snap.Hero.Cell
            && (_aimUnexplored || snap.Visible[aimCell] || snap.Visited[aimCell]))
        {
            var aim = new ProjectileAim(snap, _aimCollisionFlags, _projectingRange, _aimIsWand);
            var trace = aim.Trace(aimCell);
            var sub = _wandAim.Path(trace);
            var lineCol = aim.HasActor(sub[^1]) ? new Color(1.0f, 0.48f, 0.92f, 0.90f) : new Color(0.56f, 0.78f, 1.0f, 0.85f);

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

        // 3a. 地面容器堆（宝箱、金锁宝箱、水晶宝箱、古旧墓碑、骸骨堆）
        void DrawHeap(int cell, GroundHeapKind kind)
        {
            var r = GroundHeapCatalog.GetSpriteRect(kind);
            DrawTextureRectRegion(SpdUiAtlas.ItemsTexture, GroundRect(cell, r.Width, r.Height),
                new Rect2(r.X, r.Y, r.Width, r.Height));
        }
        if (reach?.Heap is { } opening) DrawHeap(reach.Target, opening);
        if (!snap.KnownHeaps.IsDefaultOrEmpty)
        {
            foreach (var heap in snap.KnownHeaps)
            {
                var hx = heap.Cell % mapW;
                var hy = heap.Cell / mapW;
                if (hx < minX || hx > maxX || hy < minY || hy > maxY)
                    continue;

                DrawHeap(heap.Cell, heap.Kind);
            }
        }

        // 3. 地面物品（金币、露珠、治疗药水、口粮）
        foreach (var item in snap.KnownItems)
        {
            if (reach?.Heap != null && reach.Target == item.Cell) continue;
            var ix = item.Cell % mapW;
            var iy = item.Cell / mapW;
            if (ix < minX || ix > maxX || iy < minY || iy > maxY)
                continue;

            var vis = snap.Visible[item.Cell];
            var tint = Colors.White;
            if (item.Hidden) tint.A *= .15f;
            var (src, w, h) = GetGroundItemRect(item);
            var rect = GroundRect(item.Cell, w, h);
            foreach (var drop in _landings)
                if (drop.Cell == item.Cell && drop.ItemId == item.ItemId)
                    rect.Position -= Vector2.Down * Mathf.Round(drop.Height * _tileZoom);
            if (vis && item.IsLit)
                DrawCircle(rect.GetCenter(), tilePx * 0.4f, new Color(1, 0.18f, 0.02f, 0.45f + 0.2f * MathF.Sin(_animClock * 9)));
            DrawTextureRectRegion(SpdUiAtlas.ItemsTexture, rect, src, tint);
        }

        DrawDrinkFlares(origin);

        // 4. 可见怪物
        DrawDyingMobs(snap);
        foreach (var mob in snap.VisibleMobs)
        {
            var mx = mob.Cell % mapW;
            var my = mob.Cell / mapW;
            if (mx < minX || mx > maxX || my < minY || my > maxY)
                continue;

            var center = MobCenter(mob);
            DrawMobSprite(mob, center);
        }

        // 5. 英雄
        var heroScreen = origin + HeroVisualCenter * _tileZoom;
        DrawHeroSprite(snap.Hero, heroScreen);
        if (_isAiming && snap.VisibleMobs.FirstOrDefault(m => m.Cell == AimTargetCell &&
                !m.IsHiddenMimic && snap.Visible[m.Cell]) is { } aimed)
        {
            var center = MobRect(aimed, MobCenter(aimed), MobTexture(aimed)).GetCenter();
            var size = SpdUiAtlas.AimTarget.GetSize() * _tileZoom;
            DrawTextureRect(SpdUiAtlas.AimTarget, new Rect2(center - size / 2, size), false);
        }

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

        foreach (var (cell, wall) in _roomWalls)
        {
            int x = cell % mapW, y = cell / mapW;
            if (x < minX || x > maxX || y < minY || y > maxY) continue;
            DrawTextureRectRegion(wall.Atlas, new Rect2(origin + new Vector2(x, y) * tilePx,
                Vector2.One * tilePx), wall.Source);
        }

        foreach (var (cell, tile) in _blockers)
        {
            int x = cell % mapW, y = cell / mapW;
            if (x < minX || x > maxX || y < minY || y > maxY) continue;
            DrawTextureRectRegion(_blockTexture, new Rect2(origin + new Vector2(x, y) * tilePx,
                Vector2.One * tilePx), new Rect2(tile * TileBaseSize, 0, TileBaseSize, TileBaseSize));
        }

        // 远程投掷飞行物按当局外观绘制
        foreach (var proj in _projectiles)
        {
            var t = Math.Clamp(proj.Elapsed / proj.Duration, 0f, 1f);
            var worldPos = proj.FromWorld.Lerp(proj.ToWorld, t);
            var screenPos = origin + worldPos * _tileZoom;
            var lookupId = proj.DefinitionId is "dart" or "poison_dart" ? ItemDefinitionId.Dart : proj.DefinitionId;
            var arrow = lookupId == SpiritBowRules.Arrow;
            var rect = arrow ? new ItemSpriteRect(128, 16, 11, 11)
                : proj.Appearance is { Width: > 0 } appearance ? appearance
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

        _scrollLight.QueueRedraw();
        _statusLayer.QueueRedraw();
    }

    internal ActorId? HealthTarget { get; set; }
    private readonly Node2D _statusLayer = new() { Name = "ActorIndicators" };

    private void DrawStatuses()
    {
        if (_snapshot is not { } snap) return;
        DrawCellEffects(true);
        DrawHeroIcon();
        // GameScene 分整层绘制，邻格飘字也在血条下方。目标条覆盖普通条，表情最后绘制。
        DrawPopups(MapOrigin, snap.Size);
        MobSnapshot? target = null;
        foreach (var mob in snap.VisibleMobs)
        {
            if (mob.IsHiddenMimic || !snap.Visible[mob.Cell]) continue;
            if (mob.ActorId == HealthTarget) target = mob;
            else if (mob.Hp < mob.MaxHp || !mob.Buffs.IsDefaultOrEmpty)
                DrawMobHealth(mob, false);
        }
        if (target != null) DrawMobHealth(target, true);

        foreach (var mob in snap.VisibleMobs)
        {
            if (mob.IsHiddenMimic || !snap.Visible[mob.Cell]) continue;
            var center = MobCenter(mob);
            if (!mob.IsSleeping && _alerts.TryGetValue(mob.ActorId, out var emote))
            {
                var bounds = MobRect(mob, center, MobTexture(mob));
                var icon = emote.Lost ? _lostIcon : _alertIcon;
                float age = _animClock - emote.Start;
                float phase = emote.Lost ? Mathf.PingPong(age, .25f) : Mathf.PingPong(age * 2, .3f);
                var size = icon.GetSize() * (_tileZoom * (1 + phase));
                var position = new Vector2(bounds.End.X, bounds.Position.Y) - Vector2.One * (2.5f * _tileZoom)
                    - size * new Vector2(.25f, .75f);
                _statusLayer.DrawTextureRect(icon, new Rect2(position.Round(), size.Round()), false);
            }
            else if (mob.IsSleeping && (!mob.IsPassiveNpc || mob.Kind == MobKind.RatKing))
            {
                var bounds = MobRect(mob, center, MobTexture(mob));
                float phase = Mathf.PingPong((_animClock + mob.ActorId.Value) * .5f, .2f);
                var size = _sleepIcon.GetSize() * ((1 + phase) * _tileZoom);
                var anchor = new Vector2(bounds.End.X, bounds.Position.Y - 4 * _tileZoom);
                _statusLayer.DrawTextureRect(_sleepIcon, new Rect2((anchor - size / 2).Round(), size.Round()), false);
            }
        }
    }

    private void DrawMobHealth(MobSnapshot mob, bool target)
    {
        var bounds = MobRect(mob, MobCenter(mob), MobTexture(mob));
        if (MobHealthBar.Project(mob, target, bounds.Size.X, _tileZoom) is not { } bar) return;
        var pos = bounds.Position + new Vector2(bar.Inset, -bar.Rise);
        _statusLayer.DrawRect(new Rect2(pos, new Vector2(bar.Width, bar.Height)), new Color("aa0000"));
        if (bar.ProtectedWidth > bar.HealthWidth)
            _statusLayer.DrawRect(new Rect2(pos, new Vector2(bar.ProtectedWidth, bar.Height)), Colors.White);
        _statusLayer.DrawRect(new Rect2(pos, new Vector2(bar.HealthWidth, bar.Height)), new Color("00ee00"));
        if (bar.DotWidth > 0)
        {
            var start = pos + Vector2.Right * (bar.ProtectedWidth - bar.DotWidth);
            _statusLayer.DrawRect(new Rect2(start, new Vector2(bar.DotWidth, bar.Height)), new Color(0, 0, 0, .4f));
        }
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

    private static Vector2 CellToCenter(GridSize size, int cell)
    {
        var pt = size.CellToPoint(cell);
        return new Vector2((pt.X + 0.5f) * TileBaseSize, (pt.Y + 0.5f) * TileBaseSize);
    }
}
