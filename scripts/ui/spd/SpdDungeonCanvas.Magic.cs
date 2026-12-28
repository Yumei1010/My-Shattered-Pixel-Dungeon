// SPD 4.0.3 (0fbf411d), EtherealChains, Chains, Pushing, MagicMissile, Beam, Lightning, Potion, PotionOfDragonsBreath, ScrollOfTeleportation. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.mechanics;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class SpdDungeonCanvas
{
    private sealed record Chain(Vector2 From, Vector2 Delta, float Start, float Duration, int Links);
    private Chain? _chain;
    private Texture2D? _link;

    internal void ShakeRootedHero() => _shake.Start(1, 1, MenuDisplay.ScreenShake);

    private float CastChain(DungeonViewSnapshot before, int target)
    {
        _link ??= GD.Load<Texture2D>("res://resource/art/effects/ethereal_chain.tres");
        var from = SpriteCenter(before, before.Hero.Cell);
        var delta = SpriteCenter(before, target) - from;
        float distance = delta.Length();
        _chain = new(from, delta, _animClock, .2f + distance / 320, (int)(distance / 6 + .5f) + 1);
        return _chain.Duration;
    }

    private void DrawChain(Vector2 origin)
    {
        if (_chain is not { } chain || _link == null) return;
        float progress = Math.Clamp((_animClock - chain.Start) / chain.Duration, 0, 1);
        float angle = chain.Delta.Angle() + Mathf.Pi / 2;
        var step = chain.Delta * (progress / chain.Links);
        var size = _link.GetSize();
        // 每节先以中心定位，再绕底边中点旋转。链节同拍展开，不逐个生成。
        var rect = new Rect2(-size.X / 2, -size.Y, size.X, size.Y);
        for (int i = 0; i < chain.Links; i++)
        {
            var pivot = chain.From + step * i + Vector2.Down * (size.Y / 2);
            DrawSetTransform(origin + pivot * _tileZoom, angle, Vector2.One * _tileZoom);
            DrawTextureRect(_link, rect, false);
        }
        DrawSetTransform(Vector2.Zero);
    }

    internal DungeonViewSnapshot PullChain(DungeonViewSnapshot before, int target, int landing)
    {
        _chain = null;
        if (target == landing)
        {
            before = before with { Hero = before.Hero with { Cell = landing }, Feedback = [] };
            ApplySnapshot(before);
            _heroPushed = true;
        }
        else if (before.VisibleMobs.FirstOrDefault(m => m.Cell == target) is { } mob)
        {
            before = before with { VisibleMobs = before.VisibleMobs.Replace(mob, mob with { Cell = landing }), Feedback = [] };
            ApplySnapshot(before);
            _pushOrigins[mob.ActorId] = target;
            _mobDuration = PushDuration;
            _mobStep = 0;
        }
        return before;
    }

    private float _appearTime = .4f;
    private WandAim _castAim;
    private readonly Dictionary<ItemSpriteRect, Color> _splashColors = [];

    // 法杖预设也供图鉴预览使用，端点、颜色和发射区域只写入本次施法的副本。
    private float CastRay(string scene, Vector2 from, Vector2 to, int seed, string? profile = null,
        bool cone = false, float speed = 200, Color? tint = null)
    {
        if (!_fieldScenes.TryGetValue(scene, out var packed))
            _fieldScenes[scene] = packed = GD.Load<PackedScene>($"res://resource/effects/scenes/{scene}.tscn");
        var ray = packed.Instantiate<Node2D>();
        var preset = ((Resource)ray.Get("preset").AsGodotObject()).Duplicate();
        preset.Set("endpoint", to - from);
        if (tint.HasValue) preset.Set("tint", tint.Value);
        if (profile != null)
        {
            preset.Set("profile", new StringName(profile));
            preset.Set("additive", profile is "force" or "rainbow");
            if (profile == "force") preset.Set("emission_rect", new Rect2());
        }
        if (cone)
        {
            preset.Set("emission_interval", .03f);
            preset.Set("emission_rect", new Rect2(-5, -5, 10, 10));
            if (scene == "leaf") preset.Set("kind", "missile");
        }
        bool missile = preset.Get("kind").AsString() == "missile";
        if (missile) preset.Set("travel_speed", speed);
        ray.Set("preset", preset);
        ray.Set("preview_seed", seed);
        ray.Position = from;
        _fieldLayer.AddChild(ray);
        _bursts.Add(ray);
        // 射线瞬时命中，余辉独立消退。魔弹按地图像素计时，不随镜头缩放而变。
        return missile ? from.DistanceTo(to) / speed : 0;
    }

    // 先原地饮用，操作帧播完后才转向所选格。取消演出时与其它互动一起清除。
    private void PrepareDragonsBreath(DungeonViewSnapshot before, int target)
    {
        var hero = before.Hero;
        _interaction = new(Gesture.Drink, Clip(HeroArt(hero), "operate"), hero.FacingLeft, target);
    }

    internal (int Target, float Duration)? PendingDragonsBreath =>
        _interaction is { Kind: Gesture.Drink, Target: >= 0 } drink ? (drink.Target, drink.Duration) : null;

    internal float ShowDragonsBreath(DungeonViewSnapshot before, int target)
    {
        var hero = before.Hero;
        int dx = target % before.Size.Width - hero.Cell % before.Size.Width;
        bool left = dx == 0 ? hero.FacingLeft : dx < 0;
        var art = HeroArt(hero);
        // 斜射时角色会先于火束落地结束施法，待机帧仍需保持朝向。
        _interaction = new(Gesture.Drink, Clip(art, "idle"), left, -1);
        _actorActions[hero.ActorId] = new(Clip(art, "zap"), left);

        var outerRays = new List<int>();
        WandCone.DragonsBreath(before.Size, before.Terrain.AsSpan(), hero.Cell, target, out int impact, outerRays);
        var from = HeroVisualCenter + HeroAnchor;
        Vector2 Raised(int cell) => CellToCenter(before.Size, cell) + Vector2.Up * (.4f * TileBaseSize);
        int seed = hero.Cell + target * 31 + before.TurnCount;
        foreach (int cell in outerRays)
            CastRay("missile_flame", from, Raised(cell), seed++, cone: true);

        // 中央火束以角色中心为优先落点。外弧火束仍在飞行时，中央火束已触发点火。
        var mob = before.VisibleMobs.FirstOrDefault(m => m.Cell == impact);
        var to = impact == hero.Cell ? from : mob == null ? Raised(impact)
            : (MobRect(mob, CellCenter(impact), MobTexture(mob)).GetCenter() - MapOrigin) / _tileZoom;
        return CastRay("missile_flame", from, to, seed, cone: true);
    }

    internal void FinishDragonsBreath() => _interaction = null;

    private float ShowWand(DungeonViewSnapshot snap, DungeonFeedbackEvent cue)
    {
        int source = cue.SourceCell, target = cue.TargetCell;
        if (!snap.Size.ContainsCell(source) || !snap.Size.ContainsCell(target)) return 0;
        Vector2 Raised(int cell) => CellToCenter(snap.Size, cell) + Vector2.Up * (.4f * TileBaseSize);
        var from = SpriteCenter(snap, source);
        var to = SpriteCenter(snap, target);
        int seed = source + target * 31 + snap.TurnCount;
        bool seen = snap.Visible[target];
        if (source == target)
        {
            if (seen) _bursts.Add(SpawnField(snap, target, "spark", "spark", .04f, true, 8, true));
            return 0;
        }

        switch (cue.Label)
        {
            case WandFireblast:
            case WandRegrowth:
                bool fire = cue.Label == WandFireblast;
                var aim = fire ? WandAim.Fireblast(Math.Clamp(cue.Amount, 1, 3)) :
                    _castAim.Degrees > 0 ? _castAim : WandAim.Regrowth(1);
                var terrain = snap.Terrain.AsSpan();
                var trace = Ballistica.Cast(snap.Size, terrain, [], source, target, BallisticaFlags.WontStop);
                var rays = new List<BallisticaResult>();
                WandCone.Cells(snap.Size, terrain, trace, aim.Range, aim.Degrees, aim.RayFlags, rays);
                string scene = fire ? "missile_flame" : "leaf";
                BallisticaResult? longest = null;
                // 两种扇形法杖都向外弧逐条喷射。另发一束至最长射线的中间格，以它的落点为结算时点。
                foreach (var ray in rays)
                {
                    if (longest == null || longest.Distance < ray.Distance) longest = ray;
                    CastRay(scene, from, Raised(ray.CollisionPos), seed++, cone: true);
                }
                if (longest == null) return 0;
                return CastRay(scene, from, SpriteCenter(snap, longest.Path[longest.Distance / 2]), seed, cone: true);
            case WandLightning:
                if (seen) _bursts.Add(SpawnField(snap, target, "spark", "spark", .04f, true, 3, true));
                return CastRay("lightning", from, to, seed);
            case WandDisintegration:
                return CastRay("death_ray", from, to, seed);
            case WandPrismaticLight:
                return CastRay("light_ray", from, to, seed);
            case WandTransfusion:
                return CastRay("health_ray", from, to, seed);
            case WandWarding:
                return CastRay("missile_ward", from, to, seed, speed: Math.Max(200, snap.Size.ChebyshevDistance(source, target) * 20));
            case WandCorrosion:
                return CastRay("missile_corrosion", from, to, seed);
            case WandFrost:
                return CastRay("missile_magic", from, to, seed);
            case HolyTome:
                // MagicMissile.LIGHT_MISSILE 与魔弹使用相同发射器，WhiteParticle.YELLOW 染成淡黄色。
                return CastRay("missile_white", from, to, seed, tint: new Color(1, 1, .25f));
            case WandCorruption:
                return CastRay("missile_white", from, to, seed, "shadow");
            case "cursed_wand":
                return CastRay("missile_white", from, to, seed, "rainbow");
            case WandLivingEarth:
                return CastRay("missile_white", from, to, seed, "earth");
            case WandBlastWave:
                float delay = CastRay("missile_white", from, to, seed, "force");
                if (seen) _cellEffects.Add(new(target, CellEffectKind.BlastWave, delay));
                return delay;
            default:
                return CastRay("missile_white", from, to, seed);
        }
    }

    // WandOfMagicMissile.onZap 调用 CharSprite.burst，在碰撞前的位置散射白色粒子。
    // 不让目标后续追击把粒子带走，也不能把魔法命中当作一次物理闪白。
    internal void ShowMagicImpact(DungeonViewSnapshot before, DungeonViewSnapshot after, DungeonFeedbackEvent cue)
    {
        int cell = cue.TargetCell;
        if (cue.Label is not (WandMagicMissile or WandFrost or WandLivingEarth or HolyTome) ||
            !before.Size.ContainsCell(cell) || !before.Visible[cell]) return;
        var target = before.VisibleMobs.FirstOrDefault(m => m.Cell == cell);
        int bonus = Math.Max(0, cue.Amount / 2);
        if (cue.Label == WandLivingEarth)
        {
            var guardian = before.VisibleMobs.FirstOrDefault(m => m.Kind == MobKind.EarthGuardian);
            if (target != null && target != guardian)
                EarthBurst(cell, "earth_burst", 5 + bonus);
            if (guardian != null || after.Hero.Buffs.Any(b => b.Kind == BuffKind.RockArmor) ||
                after.VisibleMobs.Any(m => m.Kind == MobKind.EarthGuardian))
                EarthBurst(guardian?.Cell ?? before.Hero.Cell, "earth_attract", 8 + bonus);
            return;
        }
        if (target == null || cue.Label == WandFrost && !target.Buffs.IsDefaultOrEmpty &&
            target.Buffs.Any(b => b.Kind is BuffKind.Frost or BuffKind.Chill)) return;
        var color = cue.Label switch
        {
            HolyTome => new Color("ffff44"),
            WandFrost => new Color("99ccff"),
            _ => Colors.White
        };
        _impacts.Add(new Impact(cell, null, false, cue.Label == HolyTome ? 3 : 2 + bonus, -MathF.PI / 2, color, MathF.PI,
            SpriteCenter(before, cell)));

        void EarthBurst(int at, string profile, int count)
        {
            if (!before.Visible[at]) return;
            var effect = SpawnField(before, at, "spark", profile, .05f, false, count, true);
            effect.Position = SpriteCenter(before, at) - Vector2.One * 8;
            _bursts.Add(effect);
        }
    }

    private void ShowPotionSplash(DungeonViewSnapshot snap, DungeonFeedbackEvent cue)
    {
        int cell = cue.TargetCell;
        if (!snap.Size.ContainsCell(cell) || !snap.Visible[cell]) return;
        var color = new Color("00aaff");
        // 使用本局瓶身颜色，未鉴定药水不按真实种类着色。每种外观只读取一次图集。
        var bottle = snap.Hero.Backpack.FirstOrDefault(item => item.DefinitionId == cue.Label);
        if (bottle is { Category: ItemCategory.Potion, SpriteRect: { Width: > 5, Height: > 9 } rect })
        {
            if (!_splashColors.TryGetValue(rect, out color))
            {
                using var atlas = SpdUiAtlas.ItemsTexture.GetImage();
                color = atlas.GetPixel(rect.X + 5, rect.Y + 9);
                _splashColors[rect] = color;
            }
        }
        _impacts.Add(new Impact(cell, null, false, 5, -MathF.PI / 2, color, MathF.PI));
    }

    internal void ShowArrival(DungeonViewSnapshot snap)
    {
        int cell = snap.Hero.Cell;
        _heroVisualPos = _heroFromPos = _heroToPos = CellToCenter(snap.Size, cell);
        _heroMoveT = 1;
        _runTime = 0;
        _manualCamera = false;
        _followEnemy = null;
        _followIntensity = 5f;
        _appearTime = 0;
        ShowArrivalLight(cell);
    }
}
