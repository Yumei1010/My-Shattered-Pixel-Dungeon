// SPD 4.0.3 (0fbf411d), PiranhaSprite, PhantomPiranhaSprite, MimicSprite, CharSprite, MobSprite, IceBlock and Ripple. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using System.Collections.Immutable;
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class SpdDungeonCanvas
{
    // 生成的 SpriteFrames 每槽时长均为 1，重复帧保留独立时槽。
    private sealed class ActorClip(SpriteFrames frames, StringName name)
    {
        private readonly float _fps = (float)frames.GetAnimationSpeed(name);
        private readonly Texture2D[] _slots = Enumerable.Range(0, frames.GetFrameCount(name))
            .Select(i => frames.GetFrameTexture(name, i)).ToArray();

        public readonly bool Loops = frames.GetAnimationLoopMode(name) != SpriteFrames.LoopMode.None;
        public float Duration => _fps > 0 ? _slots.Length / _fps : HeroStepDuration;
        public Texture2D Last => _slots[^1];
        public Texture2D Sample(float elapsed)
        {
            int frame = Math.Max(0, (int)(elapsed * _fps));
            return _slots[Loops ? frame % _slots.Length : Math.Min(frame, _slots.Length - 1)];
        }
    }

    private sealed class ActorAction(ActorClip clip, bool facingLeft, MobSnapshot? dead = null, int rippleCell = -1)
    {
        public readonly ActorClip Clip = clip;
        public readonly bool FacingLeft = facingLeft;
        public readonly MobSnapshot? Dead = dead;
        public readonly int RippleCell = rippleCell;
        public float FadeStart => Dead?.Kind == MobKind.Ward ? 0 : Clip.Duration;
        public float FadeDuration => Dead?.Kind == MobKind.Ward ? 2f : CorpseFade;
        public float Elapsed;
    }

    private const float CorpseFade = 3f;
    internal const float PushDuration = .15f;
    private readonly Dictionary<ActorId, int> _pushOrigins = [];
    private readonly Dictionary<int, MobSnapshot> _fatalPushes = [];
    private bool _heroPushed, _heroLunging, _awaitingHeroDeath;
    private static float PushProgress(float t) => 1 - (1 - t) * (1 - t);
    private const float RippleDuration = .5f;
    private readonly List<(int Cell, float Age)> _ripples = [];
    private Texture2D _rippleTexture = null!;
    public int RippleCount => _ripples.Count;

    private readonly Dictionary<ActorArt, SpriteFrames> _actorFrames = [];
    private readonly Dictionary<(ActorArt, string), ActorClip> _actorClips = [];
    private readonly Dictionary<ActorId, ActorAction> _actorActions = [];
    private readonly Dictionary<ActorId, float> _idleStarted = [];
    private readonly Dictionary<ActorId, ImmutableArray<int>> _mobPaths = [];
    private float _mobStep, _mobDuration;
    private float _runTime;
    private bool _heroLooksLeft;
    internal bool ContinueStride { get; set; }

    // Hero.ready 只在真正停步时切换 idle，不能在两次移动回执之间闪回站姿。
    private void AdvanceHeroMotion(float dt)
    {
        if (_heroMoveT < 1)
        {
            float progress = Math.Min(1, _heroMoveT + dt / (_heroPushed ? PushDuration : HeroStepDuration));
            if (!_heroPushed) _runTime += (progress - _heroMoveT) * HeroStepDuration;
            _heroMoveT = progress;
            _heroVisualPos = _heroFromPos.Lerp(_heroToPos, _heroPushed ? PushProgress(progress) : progress);
            if (progress >= 1) _heroPushed = false;
        }
        if (_heroMoveT >= 1 && !ContinueStride && _runTime > 0)
        {
            _runTime = 0;
            _idleStarted[_snapshot!.Hero.ActorId] = _animClock;
        }
    }

    // CharSprite.turnTo 只在横向有位移时改变朝向。开箱和对话不会改变业务快照的朝向。
    private void StartHeroPose(HeroSnapshot hero, int dx)
    {
        if (dx != 0) _heroLooksLeft = dx < 0;
        _actorActions.Remove(hero.ActorId);
        _runTime = 0;
        _idleStarted[hero.ActorId] = _animClock;
    }

    private ActorClip Clip(ActorArt art, string name)
    {
        if (_actorClips.TryGetValue((art, name), out var clip)) return clip;
        if (!_actorFrames.TryGetValue(art, out var frames))
            _actorFrames[art] = frames = art.Load();
        return _actorClips[(art, name)] = new ActorClip(frames, frames.HasAnimation(name) ? name : "idle");
    }

    private static ActorArt HeroArt(HeroSnapshot hero)
    {
        foreach (var buff in hero.Buffs.AsSpan())
            if (buff.Kind == BuffKind.HeroDisguise) return ActorArt.Hero(hero, buff.DisguiseClassId);
        return ActorArt.Hero(hero, null);
    }

    internal bool HasMobMovement => _mobPaths.Count > 0 || _pushOrigins.Count > 0;

    internal float AttackerMoveTime(MobSnapshot mob) =>
        _mobPaths.TryGetValue(mob.ActorId, out var path)
            ? Math.Max(0, (path.Length - 1) * HeroStepDuration - _mobStep) : 0;

    internal static MobSnapshot? Attacker(DungeonFeedbackEvent cue, DungeonViewSnapshot before, DungeonViewSnapshot after)
    {
        if (cue.TriggeredTrap != null || cue.Kind is not (DungeonFeedbackKind.MobAttackHit or DungeonFeedbackKind.MobAttackMiss) ||
            cue.DamageSource is not (DungeonDamageSource.Unknown or DungeonDamageSource.Magic)) return null;
        var mob = after.VisibleMobs.FirstOrDefault(m => m.Cell == cue.SourceCell && after.Visible[m.Cell])
            ?? before.VisibleMobs.FirstOrDefault(m => m.Cell == cue.SourceCell && before.Visible[m.Cell]);
        return cue.DamageSource == DungeonDamageSource.Magic && mob?.Kind is not (MobKind.Sentry or MobKind.Ward)
            ? null : mob;
    }

    // SentrySprite.zap 与 WardSprite.zap 同帧触发回调，射线和闪光不阻塞输入。
    private void FireSentryRay(MobSnapshot mob, DungeonViewSnapshot before, DungeonViewSnapshot after, int target)
    {
        var from = MobRect(mob, CellToCenter(after.Size, mob.Cell) * _tileZoom, MobTexture(mob)).GetCenter() / _tileZoom;
        var to = SpriteCenter(after.Hero.Cell == target || after.VisibleMobs.Any(m => m.Cell == target)
            ? after : before, target);
        CastRay("death_ray", from, to, mob.Cell + target * 31 + after.TurnCount);
        _impacts.Add(new Impact(mob.Cell, mob.ActorId, false, 0, 0, Colors.White));
        var sparks = SpawnField(after, mob.Cell, "ward_up", "ward_up", .04f, true, 2, actor: mob.ActorId);
        TrackActorEmitter(sparks, mob, MapOrigin);
        _bursts.Add(sparks);
    }

    // GnollTricksterSprite.attack 让飞镖抵达时结算命中，施法动画独立播放。
    private float FireTricksterDart(MobSnapshot mob, DungeonViewSnapshot snap, int target)
    {
        return LaunchProjectile(snap, SpriteCenter(snap, mob.Cell), RaisedTileCenter(snap.Size, target),
            ItemDefinitionId.ParalyticDart);
    }

    internal float StartActorFeedback(DungeonFeedbackEvent feedback, DungeonViewSnapshot before, DungeonViewSnapshot after)
    {
        if (before.RunId != after.RunId || before.FloorId != after.FloorId) return 0;
        var hero = before.Hero;
        var source = feedback.SourceCell;
        var target = feedback.TargetCell;
        int dx = target % before.Size.Width - source % before.Size.Width;
        bool Facing(bool wasLeft) => dx == 0 ? wasLeft : dx < 0;

        float Play(ActorId actorId, ActorClip clip, bool facingLeft, MobSnapshot? dead = null, int rippleCell = -1)
        {
            _actorActions[actorId] = new(clip, facingLeft, dead, rippleCell);
            return clip.Duration;
        }

        switch (feedback.Kind)
        {
            case DungeonFeedbackKind.TalismanScan:
            case DungeonFeedbackKind.ProjectileThrown:
            case DungeonFeedbackKind.WandZapped:
            case DungeonFeedbackKind.HeroAttackHit:
            case DungeonFeedbackKind.HeroSurpriseHit:
            case DungeonFeedbackKind.HeroAttackMiss:
                if (source != hero.Cell && !feedback.IsRapierLunge) break;
                string gesture = feedback.Kind is DungeonFeedbackKind.ProjectileThrown or DungeonFeedbackKind.WandZapped
                    or DungeonFeedbackKind.TalismanScan
                    ? "zap" : "attack";
                StartHeroPose(hero, dx);
                return Play(hero.ActorId, Clip(HeroArt(hero), gesture), _heroLooksLeft);

            case DungeonFeedbackKind.HeroDied when !after.Hero.IsAlive:
                _awaitingHeroDeath = false;
                return Play(hero.ActorId, Clip(HeroArt(after.Hero), "die"), _heroLooksLeft);

            case DungeonFeedbackKind.MobAttackHit:
            case DungeonFeedbackKind.MobAttackMiss:
                var mob = Attacker(feedback, before, after);
                if (mob == null || !after.Size.ContainsCell(target)) break;
                SyncEmote(mob, feedback.AttackEmote);
                if (mob.Kind is MobKind.Sentry or MobKind.Ward)
                {
                    FireSentryRay(mob, before, after, target);
                    return 0;
                }
                var art = ActorArt.Mob(mob, hero);
                if (mob.Kind == MobKind.GnollTrickster && !after.Size.AreAdjacent(source, target))
                {
                    Play(mob.ActorId, Clip(art, "cast"), Facing(mob.FacingLeft));
                    return FireTricksterDart(mob, after, target);
                }
                var strike = Clip(art, mob.Kind == MobKind.Goo && feedback.IsGooSlam ? "pump_attack" : "attack");
                // 空缺攻击片段回退到循环待机，不能把整个待机周期当成前摇。
                if (strike.Loops) return 0;
                return Play(mob.ActorId, strike, Facing(mob.FacingLeft),
                    rippleCell: mob.Kind == MobKind.Piranha && after.Visible[source] ? source : -1);

            case DungeonFeedbackKind.MobDied:
                // 只为明确阵亡且前一帧可见的目标保留短暂影像。离开视野不等于死亡。
                var victim = _fatalPushes.Remove(target, out var pushed) ? pushed :
                    before.VisibleMobs.FirstOrDefault(m => m.Cell == target && before.Visible[m.Cell]);
                if (victim is null || after.VisibleMobs.Any(m => m.ActorId == victim.ActorId)) break;
                return Play(victim.ActorId, Clip(ActorArt.Mob(victim, hero), "die"), victim.FacingLeft, victim);
        }
        return 0;
    }

    internal float StartMobMovement(DungeonViewSnapshot before, DungeonViewSnapshot after, int blastCell,
        ImmutableArray<DungeonFeedbackEvent> feedback)
    {
        _mobPaths.Clear();
        _pushOrigins.Clear();
        _fatalPushes.Clear();
        _awaitingHeroDeath = !after.Hero.IsAlive && feedback.Any(f => f.Kind == DungeonFeedbackKind.HeroDied);
        _heroPushed = blastCell >= 0 && before.Hero.Cell != after.Hero.Cell &&
            before.Size.AreAdjacent(before.Hero.Cell, blastCell);
        _mobStep = 0;
        _mobDuration = _heroPushed ? PushDuration : 0;
        if (before.RunId != after.RunId || before.FloorId != after.FloorId) return 0;
        // 撞死的怪物已从本轮快照移除。由碰撞事件的起止格衔接击退和死亡动作。
        if (blastCell >= 0)
            foreach (var hit in feedback)
            {
                if (hit.DamageSource != DungeonDamageSource.Collision || hit.HeroDamage != null ||
                    !after.Size.ContainsCell(hit.TargetCell) || !after.Visible[hit.TargetCell] ||
                    !feedback.Any(f => f.Kind == DungeonFeedbackKind.MobDied && f.TargetCell == hit.TargetCell)) continue;
                var victim = before.VisibleMobs.FirstOrDefault(m => m.Cell == hit.SourceCell && before.Visible[m.Cell]);
                if (victim == null || after.VisibleMobs.Any(m => m.ActorId == victim.ActorId)) continue;
                _fatalPushes[hit.TargetCell] = victim with { Cell = hit.TargetCell };
                _pushOrigins[victim.ActorId] = victim.Cell;
                _mobDuration = PushDuration;
            }
        foreach (var mob in after.VisibleMobs)
        {
            var old = before.VisibleMobs.FirstOrDefault(m => m.ActorId == mob.ActorId);
            if (old is null || old.IsHiddenMimic || mob.IsHiddenMimic) continue;
            ImmutableArray<int> path = default;
            foreach (var walk in after.VisibleWalks.AsSpan())
                if (walk.ActorId == mob.ActorId && walk.Cells[0] == old.Cell && walk.Cells[^1] == mob.Cell)
                {
                    path = walk.Cells;
                    break;
                }
            if (path.IsDefault)
            {
                if (blastCell >= 0 && old.Cell != mob.Cell && before.Visible[old.Cell] && after.Visible[mob.Cell] &&
                    before.Size.ChebyshevDistance(old.Cell, blastCell) <= 1)
                {
                    _pushOrigins[mob.ActorId] = old.Cell;
                    _mobDuration = Math.Max(_mobDuration, PushDuration);
                    continue;
                }
                if (!after.Size.AreAdjacent(old.Cell, mob.Cell)) continue;
                path = [old.Cell, mob.Cell];
            }
            _mobPaths[mob.ActorId] = path;
            if (!old.Flying)
                for (int step = 0; step + 1 < path.Length; step++)
                {
                    int cell = path[step];
                    if (before.Visible[cell] && before.Terrain[cell] is TerrainType.Water or TerrainType.CustomDecoWater)
                        _ripples.Add((cell, -step * HeroStepDuration));
                }
            _mobDuration = Math.Max(_mobDuration, HeroStepDuration * (path.Length - 1));
        }
        return _mobDuration;
    }

    internal void AdvanceActors(float dt)
    {
        bool interacting = _interaction != null;
        AdvanceInteractions(dt);
        if (interacting && _interaction == null && _snapshot is { } view)
            _idleStarted[view.Hero.ActorId] = _animClock + dt;
        if (HasMobMovement)
        {
            _mobStep += dt;
            if (_mobStep >= PushDuration) _pushOrigins.Clear();
            if (_mobStep >= _mobDuration) _mobPaths.Clear();
        }
        for (int i = _ripples.Count - 1; i >= 0; i--)
        {
            var (cell, age) = _ripples[i];
            if (age + dt >= RippleDuration || _snapshot is null || !_snapshot.Visible[cell])
                _ripples.RemoveAt(i);
            else _ripples[i] = (cell, age + dt);
        }
        foreach (var (id, action) in _actorActions)
        {
            action.Elapsed += dt;
            if (action.Elapsed < (action.Dead == null ? action.Clip.Duration : action.FadeStart + action.FadeDuration)) continue;
            _actorActions.Remove(id);
            if (action.Dead != null) _idleStarted.Remove(id);
            else _idleStarted[id] = _animClock + dt;
            if (action.RippleCell >= 0) _ripples.Add((action.RippleCell, 0));
        }
    }

    // PiranhaSprite.onComplete 在咬击收尾时触发，GameScene 把 Ripple 放在水面与地板之间。
    private void DrawRipples(float tilePx)
    {
        foreach (var (cell, age) in _ripples)
        {
            if (age < 0 || _snapshot is null || !_snapshot.Visible[cell]) continue;
            DrawRipple(CellCenter(cell), age / RippleDuration);
        }
        foreach (var (cell, cycle) in _sinkRipples)
        {
            float t = (_animClock - cycle.Start) / RippleDuration;
            if (t < 1) DrawRipple(CellCenter(cell) + Vector2.Down * (tilePx / 2), t);
        }

        void DrawRipple(Vector2 center, float t)
        {
            var size = Vector2.One * (tilePx * t);
            DrawTextureRect(_rippleTexture, new Rect2(center - size / 2, size), false, new Color(1f, 1f, 1f, 1f - t));
        }
    }

    internal void ClearActorFeedback()
    {
        _interaction = null;
        _heroIcon = null;
        _identificationTime = 2;
        _scrollEffects.Clear();
        _appearTime = .4f;
        _landings.Clear();
        _runTime = 0;
        _actorActions.Clear();
        _idleStarted.Clear();
        _ripples.Clear();
        _pushOrigins.Clear();
        _fatalPushes.Clear();
        _awaitingHeroDeath = _heroPushed = _heroLunging = false;
        _mobPaths.Clear();
        _mobStep = _mobDuration = 0;
    }

    private Vector2 MobCenter(MobSnapshot mob)
    {
        if (_pushOrigins.TryGetValue(mob.ActorId, out int origin))
            return CellCenter(origin).Lerp(CellCenter(mob.Cell), PushProgress(_mobStep / PushDuration)).Round();
        if (!_mobPaths.TryGetValue(mob.ActorId, out var path)) return CellCenter(mob.Cell).Round();
        float progress = _mobStep / HeroStepDuration;
        int i = (int)progress;
        if (i >= path.Length - 1) return CellCenter(mob.Cell).Round();
        return CellCenter(path[i]).Lerp(CellCenter(path[i + 1]), progress - i).Round();
    }

    // CharSprite、IceBlock：状态更换时才重置计时和停住的动作帧。
    private sealed class ActorAppearance
    {
        public MobSnapshot? Mob;
        public float? InvisibleAt, FrozenAt, ShieldEndedAt;
        public bool Paused;
        public Texture2D? Frame, IceMask;
        public Sprite2D? Shield, Light;
        public float LightStartedAt;
        public float? LightEndedAt;
    }

    private readonly Dictionary<ActorId, ActorAppearance> _appearances = [];

    private void UpdateAppearance(ActorId actor, int cell, ReadOnlySpan<BuffSnapshot> buffs,
        MobSnapshot? mob, HeroSnapshot hero)
    {
        static bool Stealth(ItemSnapshot? item) =>
            item is { DefinitionId: ItemDefinitionId.CloakOfShadows, Artifact.Active: true };
        bool invisible = mob == null && (Stealth(hero.EquippedArtifact1) || Stealth(hero.EquippedArtifact2));
        bool shielded = mob == null && (hero.Warrior is { Barrier: > 0 } || hero.BlockingShield > 0);
        bool frozen = false, paused = false, illuminated = false;
        foreach (var buff in buffs)
        {
            invisible |= buff.Kind is BuffKind.Invisibility or BuffKind.Shadows;
            shielded |= buff.Kind is BuffKind.Barrier or BuffKind.Blocking;
            illuminated |= buff.Kind == BuffKind.Illuminated;
            frozen |= buff.Kind == BuffKind.Frost;
            paused |= buff.Kind is BuffKind.Paralysis or BuffKind.Frost;
        }
        if (!_appearances.TryGetValue(actor, out var state))
        {
            if (!invisible && !shielded && !paused && !illuminated) return;
            _appearances.Add(actor, state = new ActorAppearance());
        }
        state.Mob = mob;
        state.InvisibleAt = invisible ? state.InvisibleAt ?? _animClock : null;
        state.Paused = paused;
        if (!paused) state.Frame = null;
        if (frozen) state.FrozenAt ??= _animClock;
        else if (state.FrozenAt.HasValue)
        {
            state.FrozenAt = null;
            state.IceMask = null;
            _impacts.Add(new Impact(cell, null, false, 5, -MathF.PI / 2, new Color("b2d6ff"), MathF.PI));
            SpdUiAudio.PlaySfx(this, "shatter.mp3");
        }
        if (shielded)
        {
            state.Shield ??= SpawnShield(actor);
            state.ShieldEndedAt = null;
        }
        else if (state.Shield != null) state.ShieldEndedAt ??= _animClock;
        if (illuminated)
        {
            if (state.Light == null || state.LightEndedAt.HasValue) state.LightStartedAt = _animClock;
            state.Light ??= SpawnLight(actor);
            state.LightEndedAt = null;
        }
        else if (state.Light != null) state.LightEndedAt ??= _animClock;
        if (!invisible && !paused && state.Shield == null && state.Light == null) _appearances.Remove(actor);
    }

    private float ActorAlpha(ActorAppearance? state, float normal) =>
        state?.InvisibleAt is { } start ? Mathf.Lerp(1f, .4f, Mathf.Clamp((_animClock - start) / .4f, 0, 1)) : normal;

    private void DrawFrozenFrame(Texture2D frame, Rect2 rect, Color tint, ActorAppearance state, float start)
    {
        // 仅在停帧时提取一次轮廓，冰色与本体共用遮挡顺序。分两次混合时保留隐身透明度。
        if (state.IceMask == null)
        {
            using var image = frame.GetImage();
            if (image == null || image.IsEmpty())
            {
                DrawTextureRect(frame, rect, false, tint);
                return;
            }
            image.Convert(Image.Format.Rgba8);
            byte[] rgba = image.GetData();
            // 顶点颜色超过 1 会被兼容渲染器截断，先在停帧上计算 IceBlock 的完整染色。
            static byte Ice(byte channel, float tint) => (byte)Math.Min(255f, MathF.Round(.4f * channel + .6f * 255 * tint));
            for (int i = 0; i < rgba.Length; i += 4)
            {
                rgba[i] = Ice(rgba[i], .83f);
                rgba[i + 1] = Ice(rgba[i + 1], 1.17f);
                rgba[i + 2] = Ice(rgba[i + 2], 1.33f);
            }
            using var mask = Image.CreateFromData(image.GetWidth(), image.GetHeight(), false, Image.Format.Rgba8, rgba);
            state.IceMask = ImageTexture.CreateFromImage(mask);
        }
        float phase = Mathf.Clamp((_animClock - start) * 2f, 0, 1);
        if (phase < 1)
            DrawTextureRect(frame, rect, false, new Color(tint, tint.A * (1 - phase) / (1 - phase * tint.A)));
        DrawTextureRect(state.IceMask, rect, false, new Color(tint, phase * tint.A));
    }

    private void DrawHeroSprite(HeroSnapshot hero, Vector2 center)
    {
        var art = HeroArt(hero);
        bool flying = false;
        foreach (var buff in hero.Buffs.AsSpan())
            flying |= buff.Kind == BuffKind.Levitation;
        var appearance = _appearances.GetValueOrDefault(hero.ActorId);
        var tint = Colors.White;
        var action = _actorActions.GetValueOrDefault(hero.ActorId);
        var interaction = action == null && hero.IsAlive && _heroMoveT >= 1f ? _interaction : null;
        var frame = action != null ? action.Clip.Sample(action.Elapsed)
            : !hero.IsAlive && !_awaitingHeroDeath ? Clip(art, "die").Last
            : interaction != null ? interaction.Frame
            : flying || _heroMoveT < 1f && _heroLunging
                ? Clip(art, "fly").Sample(_animClock)
            : !_heroPushed && (_heroMoveT < 1f || ContinueStride && _runTime > 0)
                ? Clip(art, "run").Sample(_runTime)
            : Clip(art, "idle").Sample(_animClock - _idleStarted.GetValueOrDefault(hero.ActorId));
        if (Flashing(hero.ActorId)) tint = new Color(12, 12, 12);
        if (hero.IsAlive) tint.A = ActorAlpha(appearance, _appearTime / .4f);
        if (appearance is { Paused: true }) frame = appearance.Frame ??= frame;
        DrawActor(frame, ActorRect(center, HeroWidth, HeroHeight), tint,
            action?.FacingLeft ?? interaction?.FacingLeft ?? _heroLooksLeft, appearance);
    }

    private Texture2D MobTexture(MobSnapshot mob)
    {
        if (_appearances.GetValueOrDefault(mob.ActorId) is { Paused: true } appearance)
            return appearance.Frame ??= MobFrame(mob);
        return MobFrame(mob);
    }

    private Texture2D MobFrame(MobSnapshot mob)
    {
        if (_actorActions.TryGetValue(mob.ActorId, out var action))
            return action.Clip.Sample(action.Elapsed);
        var art = ActorArt.Mob(mob, _snapshot?.Hero);
        if (_mobPaths.TryGetValue(mob.ActorId, out var path) && _mobStep < (path.Length - 1) * HeroStepDuration)
            return Clip(art, "run").Sample(_mobStep);
        if (mob.IsHiddenMimic) return Clip(art, mob.Stealthy ? "advanced_hiding" : "hiding").Sample(_animClock);
        if (mob.Kind == MobKind.Goo && mob.PumpedUp > 0) return Clip(art, "pump").Sample(_animClock);
        // CharSprite.showSleep 每帧调用 idle，但已播放的循环动画不会从头开始。
        return Clip(art, "idle").Sample(_animClock - _idleStarted.GetValueOrDefault(mob.ActorId));
    }

    // MagicMissile.boltFromChar 与 MissileSprite 使用角色中心，空地使用抬高的格中心。
    internal Vector2 SpriteCenter(DungeonViewSnapshot snap, int cell)
    {
        var center = CellToCenter(snap.Size, cell);
        if (cell == snap.Hero.Cell) return center + HeroAnchor;
        var mob = snap.VisibleMobs.FirstOrDefault(m => m.Cell == cell && !m.IsHiddenMimic && snap.Visible[cell]);
        return mob == null ? RaisedTileCenter(snap.Size, cell)
            : MobRect(mob, center * _tileZoom, MobTexture(mob)).GetCenter() / _tileZoom;
    }

    private Rect2 MobRect(MobSnapshot mob, Vector2 center, Texture2D frame)
    {
        var size = frame.GetSize();
        var adjustment = mob.Kind switch
        {
            MobKind.Mimic or MobKind.GoldenMimic => 1f,
            MobKind.Piranha => 6f - TileBaseSize * 0.2f,
            MobKind.Lotus => 6f,
            MobKind.Sentry => MathF.Sin(_animClock),
            MobKind.Ward when mob.WardTier <= 3 => size.Y / 2f - FeetOffset,
            _ => 0f
        };
        return ActorRect(center + Vector2.Down * (adjustment * _tileZoom), (int)size.X, (int)size.Y);
    }

    private void DrawDyingMobs(DungeonViewSnapshot snap)
    {
        foreach (var mob in _fatalPushes.Values) DrawMobSprite(mob, MobCenter(mob));
        foreach (var action in _actorActions.Values)
        {
            if (action.Dead is not { } mob || !snap.Size.ContainsCell(mob.Cell) || !snap.Visible[mob.Cell]) continue;
            var center = CellCenter(mob.Cell);
            DrawMobSprite(mob, center);
        }
    }

    private void DrawMobSprite(MobSnapshot mob, Vector2 center)
    {
        var frame = MobTexture(mob);
        var tint = Flashing(mob.ActorId) ? new Color(12, 12, 12) : Colors.White;
        var appearance = _appearances.GetValueOrDefault(mob.ActorId);
        tint.A = ActorAlpha(appearance, ActorArt.Opacity(mob));
        var action = _actorActions.GetValueOrDefault(mob.ActorId);
        if (action?.Dead != null)
            tint.A *= 1 - Mathf.Clamp((action.Elapsed - action.FadeStart) / action.FadeDuration, 0, 1);
        bool facingLeft = action?.FacingLeft ?? mob.FacingLeft;
        DrawActor(frame, MobRect(mob, center, frame), tint, facingLeft, appearance, mob);
    }

    private bool Flashing(ActorId actor)
    {
        foreach (var hit in _impacts)
            if (hit.Victim == actor && hit.Elapsed < .05f) return true;
        return false;
    }

    private void DrawActor(Texture2D frame, Rect2 rect, Color tint, bool facingLeft, ActorAppearance? appearance, MobSnapshot? mob = null)
    {
        if (facingLeft)
        {
            DrawSetTransform(rect.GetCenter(), 0f, new Vector2(-1f, 1f));
            rect = new Rect2(-rect.Size / 2, rect.Size);
        }

        // CharSprite.draw 复用当前帧的透明轮廓，阴影随动作、朝向和隐身一起变化。
        if (mob?.Kind is not (MobKind.Piranha or MobKind.Lotus))
        {
            var (width, height, offset) = mob switch
            {
                { Kind: MobKind.Mimic or MobKind.GoldenMimic } => (1f, .25f, -.4f),
                { Kind: MobKind.Ward, WardTier: <= 3 } => (1f, 1f, .25f),
                _ => (1.2f, .25f, .25f)
            };
            var size = rect.Size * new Vector2(width, height);
            var topLeft = new Vector2(rect.GetCenter().X - size.X / 2, rect.End.Y - size.Y + offset * _tileZoom);
            DrawTextureRect(frame, new Rect2(topLeft, size), false, new Color(0, 0, 0, .6f * tint.A));
        }
        if (appearance is { FrozenAt: { } start } && tint.R <= 1)
            DrawFrozenFrame(frame, rect, tint, appearance, start);
        else DrawTextureRect(frame, rect, false, tint);
        if (facingLeft) DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }
}
