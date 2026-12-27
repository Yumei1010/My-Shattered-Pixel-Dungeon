// SPD 4.0.3 (0fbf411d), MagicMissile, Beam, Lightning, Potion, PotionOfDragonsBreath, ScrollOfTeleportation. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.mechanics;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class SpdDungeonCanvas
{
    private float _appearTime = .4f;
    private WandAim _castAim;
    private readonly Dictionary<ItemSpriteRect, Color> _splashColors = [];

    // 法杖预设也供图鉴预览使用，端点、颜色和发射区域只写入本次施法的副本。
    private float CastRay(string scene, Vector2 from, Vector2 to, int seed, Color? tint = null,
        bool cone = false, float speed = 200, bool force = false)
    {
        if (!_fieldScenes.TryGetValue(scene, out var packed))
            _fieldScenes[scene] = packed = GD.Load<PackedScene>($"res://resource/effects/scenes/{scene}.tscn");
        var ray = packed.Instantiate<Node2D>();
        var preset = ((Resource)ray.Get("preset").AsGodotObject()).Duplicate();
        preset.Set("endpoint", to - from);
        if (tint.HasValue) preset.Set("tint", tint.Value);
        if (force)
        {
            preset.Set("profile", new StringName("force"));
            preset.Set("emission_rect", new Rect2());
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
        Vector2 Raised(int cell) => CellToCenter(snap.Size, cell) + HeroAnchor;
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
                var trace = Ballistica.Cast(snap.Size, terrain, [], source, target, aim.RayFlags);
                var area = aim.Area(snap.Size, terrain, trace);
                float longest = 0;
                // 从扇区边缘取射线，沿途的格子共用粒子轨迹。贴墙时不能把尾焰画到墙后。
                foreach (int cell in area)
                {
                    var p = snap.Size.CellToPoint(cell);
                    var step = (Raised(cell) - from).Normalized().Round();
                    int x = p.X + (int)step.X, y = p.Y + (int)step.Y;
                    if (x >= 0 && x < snap.Size.Width && y >= 0 && y < snap.Size.Height &&
                        area.Contains(snap.Size.PointToCell(x, y))) continue;
                    longest = Math.Max(longest, CastRay(fire ? "missile_flame" : "leaf", from, Raised(cell),
                        seed + cell, cone: true));
                }
                return longest / 2;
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
            case WandCorruption:
            case "cursed_wand":
                return CastRay("missile_ward", from, to, seed, new Color(.55f, .1f, .6f));
            case WandLivingEarth:
                return CastRay("missile_white", from, to, seed, new Color("b98756"));
            case WandBlastWave:
                float delay = CastRay("missile_white", from, to, seed, force: true);
                if (seen) _cellEffects.Add(new(target, CellEffectKind.BlastWave, delay));
                return delay;
            default:
                return CastRay("missile_white", from, to, seed);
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
        _appearTime = 0;
        for (int i = 0; i < 3; i++) _cellEffects.Add(new(cell, CellEffectKind.Arrival, .2f * i));
    }
}
