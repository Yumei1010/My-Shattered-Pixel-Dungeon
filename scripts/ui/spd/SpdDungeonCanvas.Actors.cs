// SPD 4.0.3 (0fbf411d), PiranhaSprite, PhantomPiranhaSprite, MimicSprite, CharSprite and Ripple. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using System.Collections.Immutable;
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.generation;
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

        public float Duration => _fps > 0 ? _slots.Length / _fps : HeroStepDuration;
        public Texture2D Last => _slots[^1];
        public Texture2D Sample(float elapsed) => _slots[(int)(elapsed * _fps) % _slots.Length];
        public Texture2D Step(float progress, bool otherFoot) =>
            _slots[(int)((progress + (otherFoot ? 1 : 0)) * .5f * _slots.Length) % _slots.Length];
    }

    private sealed class ActorAction(ActorClip clip, bool facingLeft, MobSnapshot? dead = null, int rippleCell = -1)
    {
        public readonly ActorClip Clip = clip;
        public readonly bool FacingLeft = facingLeft;
        public readonly MobSnapshot? Dead = dead;
        public readonly int RippleCell = rippleCell;
        public Vector2 Strike;
        public float Elapsed;

        public Vector2 SwingOffset
        {
            get
            {
                if (Strike == Vector2.Zero) return Vector2.Zero;
                float t = Elapsed / Clip.Duration;
                // 蓄力、前探、回正都在原有挥击时长内完成。
                float pull = Mathf.Sin(Mathf.Pi * Math.Min(1, t * 3));
                float swing = Mathf.SmoothStep(.26f, .62f, t) * (1 - Mathf.SmoothStep(.7f, 1, t));
                return Strike * (swing * 2.5f - pull * .75f);
            }
        }
    }

    private const float RippleDuration = .5f;
    private readonly List<(int Cell, float Age)> _ripples = [];
    private Texture2D _rippleTexture = null!;
    public int RippleCount => _ripples.Count;

    private readonly Dictionary<ActorArt, SpriteFrames> _actorFrames = [];
    private readonly Dictionary<(ActorArt, string), ActorClip> _actorClips = [];
    private readonly Dictionary<ActorId, ActorAction> _actorActions = [];
    private readonly Dictionary<ActorId, ImmutableArray<int>> _mobPaths = [];
    private float _mobStep, _mobDuration;
    private bool _otherFoot;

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

    internal bool HasMobMovement => _mobPaths.Count > 0;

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
            var action = new ActorAction(clip, facingLeft, dead, rippleCell);
            if (feedback.Kind is DungeonFeedbackKind.HeroAttackHit or DungeonFeedbackKind.HeroSurpriseHit
                    or DungeonFeedbackKind.HeroAttackMiss or DungeonFeedbackKind.MobAttackHit or DungeonFeedbackKind.MobAttackMiss
                && before.Size.AreAdjacent(source, target))
                action.Strike = (CellToCenter(before.Size, target) - CellToCenter(before.Size, source)).Normalized();
            _actorActions[actorId] = action;
            return clip.Duration;
        }

        switch (feedback.Kind)
        {
            case DungeonFeedbackKind.ProjectileThrown:
            case DungeonFeedbackKind.WandZapped:
            case DungeonFeedbackKind.HeroAttackHit:
            case DungeonFeedbackKind.HeroSurpriseHit:
            case DungeonFeedbackKind.HeroAttackMiss:
                if (source != hero.Cell) break;
                string gesture = feedback.Kind is DungeonFeedbackKind.ProjectileThrown or DungeonFeedbackKind.WandZapped
                    ? "zap" : "attack";
                return Play(hero.ActorId, Clip(HeroArt(hero), gesture), Facing(hero.FacingLeft));

            case DungeonFeedbackKind.HeroDied when !after.Hero.IsAlive:
                return Play(hero.ActorId, Clip(HeroArt(after.Hero), "die"), after.Hero.FacingLeft);

            case DungeonFeedbackKind.MobAttackHit:
            case DungeonFeedbackKind.MobAttackMiss:
                var mob = before.VisibleMobs.FirstOrDefault(m => m.Cell == source)
                    ?? after.VisibleMobs.FirstOrDefault(m => m.Cell == source);
                if (mob is null) break;
                var strike = mob.Kind switch
                {
                    MobKind.Goo when feedback.IsGooSlam => "pump_attack",
                    MobKind.Sentry => "zap",
                    MobKind.GnollTrickster => "cast",
                    _ => "attack"
                };
                return Play(mob.ActorId, Clip(ActorArt.Mob(mob, hero), strike), Facing(mob.FacingLeft),
                    rippleCell: mob.Kind == MobKind.Piranha && after.Visible[source] ? source : -1);

            case DungeonFeedbackKind.MobDied:
                // 只为明确阵亡且前一帧可见的目标保留短暂影像。离开视野不等于死亡。
                var victim = before.VisibleMobs.FirstOrDefault(m => m.Cell == target);
                if (victim is null || after.VisibleMobs.Any(m => m.ActorId == victim.ActorId)) break;
                return Play(victim.ActorId, Clip(ActorArt.Mob(victim, hero), "die"), victim.FacingLeft, victim);
        }
        return 0;
    }

    internal float StartMobMovement(DungeonViewSnapshot before, DungeonViewSnapshot after)
    {
        _mobPaths.Clear();
        _mobStep = _mobDuration = 0;
        if (before.RunId != after.RunId || before.FloorId != after.FloorId) return 0;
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
                if (!after.Size.AreAdjacent(old.Cell, mob.Cell)) continue;
                path = [old.Cell, mob.Cell];
            }
            _mobPaths[mob.ActorId] = path;
            _mobDuration = Math.Max(_mobDuration, HeroStepDuration * (path.Length - 1));
        }
        return _mobDuration;
    }

    internal void AdvanceActors(float dt)
    {
        if (_interaction != null)
        {
            _interaction.Time += dt;
            if (_interaction.Progress >= 1) _interaction = null;
        }
        if (_mobPaths.Count > 0)
        {
            _mobStep += dt;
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
            if (action.Elapsed < action.Clip.Duration) continue;
            _actorActions.Remove(id);
            if (action.RippleCell >= 0) _ripples.Add((action.RippleCell, 0));
        }
    }

    // PiranhaSprite.onComplete 在咬击收尾时触发，GameScene 把 Ripple 放在水面与地板之间。
    private void DrawRipples(float tilePx)
    {
        foreach (var (cell, age) in _ripples)
        {
            if (_snapshot is null || !_snapshot.Visible[cell]) continue;
            float t = age / RippleDuration;
            var size = Vector2.One * (tilePx * t);
            DrawTextureRect(_rippleTexture, new Rect2(CellCenter(cell) - size / 2, size), false,
                new Color(1f, 1f, 1f, 1f - t));
        }
    }

    internal void ClearActorFeedback()
    {
        _interaction = null;
        _otherFoot = false;
        _actorActions.Clear();
        _ripples.Clear();
        _mobPaths.Clear();
        _mobStep = _mobDuration = 0;
    }

    private Vector2 MobCenter(MobSnapshot mob)
    {
        if (!_mobPaths.TryGetValue(mob.ActorId, out var path)) return CellCenter(mob.Cell).Round();
        float progress = _mobStep / HeroStepDuration;
        int i = (int)progress;
        if (i >= path.Length - 1) return CellCenter(mob.Cell).Round();
        return CellCenter(path[i]).Lerp(CellCenter(path[i + 1]), progress - i).Round();
    }

    private void DrawHeroSprite(HeroSnapshot hero, Vector2 center)
    {
        var art = HeroArt(hero);
        bool invisible = false, flying = false;
        foreach (var buff in hero.Buffs.AsSpan())
        {
            invisible |= buff.Kind == BuffKind.Invisibility;
            flying |= buff.Kind == BuffKind.Levitation;
        }
        static bool Stealth(ItemSnapshot? item) => item is { DefinitionId: ItemDefinitionId.CloakOfShadows, Artifact.Active: true };
        invisible |= Stealth(hero.EquippedArtifact1) || Stealth(hero.EquippedArtifact2);
        var tint = !hero.IsAlive ? new Color(0.6f, 0.45f, 0.45f, 0.85f)
            : invisible ? new Color(0.85f, 0.92f, 1f, 0.5f) : Colors.White;
        var action = _actorActions.GetValueOrDefault(hero.ActorId);
        var interaction = action == null && hero.IsAlive && _heroMoveT >= 1f ? _interaction : null;
        var frame = action != null ? action.Clip.Sample(action.Elapsed)
            : !hero.IsAlive ? Clip(art, "die").Last
            : interaction != null ? interaction.Frame
            : flying ? Clip(art, "fly").Sample(_animClock)
            : _heroMoveT < 1f ? Clip(art, "run").Step(_heroMoveT, _otherFoot)
            : Clip(art, "idle").Sample(_animClock);
        center += (action?.SwingOffset ?? interaction?.Offset ?? Vector2.Zero) * _tileZoom;
        if (hero.IsAlive) ApplyImpact(hero.ActorId, hero.Cell, ref center, ref tint);
        DrawActor(frame, ActorRect(center, HeroWidth, HeroHeight), tint, action?.FacingLeft ?? interaction?.FacingLeft ?? hero.FacingLeft);
        if (interaction?.Held != null) DrawHeldItem(interaction, center, tint);
    }

    private Texture2D MobTexture(MobSnapshot mob)
    {
        if (_actorActions.TryGetValue(mob.ActorId, out var action))
            return action.Clip.Sample(action.Elapsed);
        var art = ActorArt.Mob(mob, _snapshot?.Hero);
        if (_mobPaths.TryGetValue(mob.ActorId, out var path) && _mobStep < (path.Length - 1) * HeroStepDuration)
            return Clip(art, "run").Sample(_mobStep);
        if (mob.IsHiddenMimic) return Clip(art, mob.Stealthy ? "advanced_hiding" : "hiding").Sample(_animClock);
        if (mob.Kind == MobKind.Goo && mob.PumpedUp > 0) return Clip(art, "pump").Sample(_animClock);
        // CharSprite.showSleep 每帧调用 idle，但已播放的循环动画不会从头开始。
        return Clip(art, "idle").Sample(_animClock);
    }

    private Rect2 MobRect(MobSnapshot mob, Vector2 center, Texture2D frame)
    {
        var size = frame.GetSize();
        var adjustment = mob.Kind switch
        {
            MobKind.Mimic or MobKind.GoldenMimic => 1f,
            MobKind.Piranha => 6f - TileBaseSize * 0.2f,
            MobKind.Lotus => 6f,
            MobKind.Ward when mob.WardTier <= 3 => size.Y / 2f - FeetOffset,
            _ => 0f
        };
        return ActorRect(center + Vector2.Down * (adjustment * _tileZoom), (int)size.X, (int)size.Y);
    }

    private void DrawDyingMobs(DungeonViewSnapshot snap)
    {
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
        var action = _actorActions.GetValueOrDefault(mob.ActorId);
        center += (action?.SwingOffset ?? Vector2.Zero) * _tileZoom;
        var tint = Colors.White;
        ApplyImpact(mob.ActorId, mob.Cell, ref center, ref tint);
        tint.A = ActorArt.Opacity(mob);
        bool facingLeft = action?.FacingLeft ?? mob.FacingLeft;
        DrawActor(frame, MobRect(mob, center, frame), tint, facingLeft, mob);
    }

    private void ApplyImpact(ActorId actor, int cell, ref Vector2 center, ref Color tint)
    {
        for (int i = _impacts.Count - 1; i >= 0; i--)
        {
            var hit = _impacts[i];
            if (hit.Victim != actor || hit.Elapsed >= .14f) continue;
            if (hit.Elapsed < .05f) tint = new Color(12, 12, 12, tint.A);
            if (hit.Count > 0 && hit.Cell == cell)
            {
                float t = hit.Elapsed / .14f;
                float recoil = Mathf.SmoothStep(0, .25f, t) * (1 - Mathf.SmoothStep(.25f, 1, t));
                center += Vector2.FromAngle(hit.Direction) * (1.5f * _tileZoom * recoil);
            }
            break;
        }
    }

    private void DrawActor(Texture2D frame, Rect2 rect, Color tint, bool facingLeft, MobSnapshot? mob = null)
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
        DrawTextureRect(frame, rect, false, tint);
        if (facingLeft) DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }
}
