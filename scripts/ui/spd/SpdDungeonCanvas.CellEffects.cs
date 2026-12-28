// SPD 4.0.3 (0fbf411d), CheckedCell, ScrollOfMagicMapping, Speck, Bomb and FlockTrap. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.traps;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class SpdDungeonCanvas
{
    private enum CellEffectKind { Search, Discovery, Wool, BlastWave, Arrival }
    private sealed class CellEffect(int cell, CellEffectKind kind, float delay = 0)
    {
        public readonly int Cell = cell;
        public readonly CellEffectKind Kind = kind;
        public float Age = -delay;
    }

    private readonly List<CellEffect> _cellEffects = [];
    private Texture2D? _wool, _discovery;

    private static IEnumerable<int> VisibleSquare(DungeonViewSnapshot snap, int cell, int radius)
    {
        var p = snap.Size.CellToPoint(cell);
        for (int y = Math.Max(0, p.Y - radius); y <= Math.Min(p.Y + radius, snap.Size.Height - 1); y++)
        for (int x = Math.Max(0, p.X - radius); x <= Math.Min(p.X + radius, snap.Size.Width - 1); x++)
        {
            int pos = snap.Size.PointToCell(x, y);
            if (snap.Visible[pos]) yield return pos;
        }
    }

    private void ShowSearch(DungeonViewSnapshot snap, int source, int radius)
    {
        foreach (int cell in VisibleSquare(snap, source, radius)) CheckCell(snap, source, cell);
    }

    private void CheckCell(DungeonViewSnapshot snap, int source, int cell)
    {
        if (cell == source) return;
        float delay = MathF.Pow(snap.Size.EuclideanDistance(source, cell) - 1, .67f) / 10;
        _cellEffects.Add(new(cell, CellEffectKind.Search, delay));
    }

    // 回收后释放的陷阱不在地面列表中，连锁引爆也会改变地形。以触发事件为准。
    private void ShowTrap(DungeonViewSnapshot snap, DungeonViewSnapshot before, int cell, TrapKind kind)
    {
        if (!snap.Size.ContainsCell(cell)) return;
        bool Seen(int pos) => before.Visible[pos] || snap.Visible[pos];
        bool Open(int pos) => (TerrainRules.GetBaseFlags(before.Terrain[pos]) & TerrainFlags.Solid) == 0;
        var view = before.Visible[cell] ? before : snap;
        switch (kind)
        {
            case TrapKind.Explosive:
                if (Seen(cell)) _bursts.Add(SpawnField(view, cell, "blast", "blast", .04f, true, 30));
                foreach (int pos in VisibleSquare(view, cell, 1))
                {
                    var flags = TerrainRules.GetBaseFlags(before.Terrain[pos]);
                    if ((flags & (TerrainFlags.Solid | TerrainFlags.Flammable)) != TerrainFlags.Solid)
                        _bursts.Add(SpawnField(view, pos, "smoke", "smoke", .04f, false, 4));
                }
                break;
            case TrapKind.Flock:
            case TrapKind.Summoning:
                foreach (var mob in snap.VisibleMobs)
                {
                    if (!snap.Visible[mob.Cell] || before.VisibleMobs.Any(m => m.ActorId == mob.ActorId)) continue;
                    int distance = snap.Size.ChebyshevDistance(cell, mob.Cell);
                    if (kind == TrapKind.Flock && mob.Kind == MobKind.Sheep && distance <= 2)
                        _cellEffects.Add(new(mob.Cell, CellEffectKind.Wool));
                    if (kind == TrapKind.Summoning && mob.Kind != MobKind.Sheep && distance == 1)
                        ShowArrivalLight(mob.Cell);
                }
                break;
            case TrapKind.Teleportation:
            case TrapKind.Gateway:
                // 英雄的到达光效由 HeroTeleported 处理，怪物按身份追踪落点。
                var moved = before.VisibleMobs.FirstOrDefault(m => m.Cell == cell);
                if (moved != null && snap.VisibleMobs.FirstOrDefault(m => m.ActorId == moved.ActorId) is { } dest &&
                    dest.Cell != cell && snap.Visible[dest.Cell]) ShowArrivalLight(dest.Cell);
                break;
            case TrapKind.Alarm when Seen(cell):
                _bursts.Add(SpawnField(view, cell, "spark", "scream", .3f, false, centered: true, pourCount: 3));
                break;
            case TrapKind.Gripping when Seen(cell):
                var center = snap.Hero.Cell == cell || snap.VisibleMobs.Any(m => m.Cell == cell)
                    ? SpriteCenter(snap, cell) : CellToCenter(snap.Size, cell);
                CastRay("wound", center, center, cell);
                break;
            case TrapKind.Chilling when Seen(cell):
                Splash(cell, new Color("b2d6ff"));
                break;
            case TrapKind.Ooze:
            case TrapKind.Burning:
            case TrapKind.Shocking:
                foreach (int pos in VisibleSquare(view, cell, 1).Where(Open))
                {
                    if (kind == TrapKind.Ooze) Splash(pos, Colors.Black);
                    else if (kind == TrapKind.Burning)
                        _bursts.Add(SpawnField(view, pos, "flame", "flame", .04f, true, 5));
                    else _bursts.Add(SpawnField(view, pos, "spark", "spark", .05f, true, pourCount: 8));
                }
                break;
            case TrapKind.Toxic or TrapKind.Confusion when Seen(cell):
                bool confusion = kind == TrapKind.Confusion;
                _bursts.Add(SpawnField(view, cell, "toxic", confusion ? "confusion" : "toxic", .08f, confusion, pourCount: 8));
                break;
            case TrapKind.Rockfall:
                foreach (int pos in VisibleSquare(view, cell, 2).Where(Open))
                {
                    var rocks = SpawnField(view, pos, "spark", "rock", .07f, false, pourCount: 10);
                    rocks.Position += Vector2.Up * TileBaseSize;
                    _bursts.Add(rocks);
                }
                break;
            // 飞镖由 ProjectileThrown 单独演出，毒气喷口由持续的地面气体驱动。
        }

        void Splash(int pos, Color tint) => _impacts.Add(new Impact(pos, null, false, 5,
            -MathF.PI / 2, tint, MathF.PI, CellToCenter(snap.Size, pos)));
    }

    private void ShowArrivalLight(int cell)
    {
        for (int i = 0; i < 3; i++) _cellEffects.Add(new(cell, CellEffectKind.Arrival, .2f * i));
    }

    private void DrawCellEffects(bool aboveFog)
    {
        foreach (var fx in _cellEffects)
        {
            if (fx.Age < 0 || aboveFog != (fx.Kind == CellEffectKind.Search)) continue;
            var center = CellCenter(fx.Cell);
            if (aboveFog)
            {
                float alpha = .8f - fx.Age;
                var size = Vector2.One * (TileBaseSize * _tileZoom * alpha);
                _statusLayer.DrawRect(new Rect2(center - size / 2, size), new Color(1 / 3f, 2 / 3f, 1, alpha));
                continue;
            }
            if (fx.Kind == CellEffectKind.BlastWave)
            {
                float phase = fx.Age / .2f;
                if (phase < 1)
                {
                    var waveSize = _rippleTexture.GetSize() * (3 * phase * _tileZoom);
                    DrawTextureRect(_rippleTexture, new Rect2(center - waveSize / 2, waveSize), false,
                        new Color(1, 1, 1, 1 - phase));
                }
                continue;
            }
            bool arrival = fx.Kind == CellEffectKind.Arrival;
            if (arrival) center += HeroAnchor * _tileZoom;
            bool wool = fx.Kind == CellEffectKind.Wool;
            var texture = wool ? _wool ??= GD.Load<Texture2D>("res://resource/art/specks/wool.tres")
                : _discovery ??= GD.Load<Texture2D>("res://resource/art/specks/light.tres");
            for (int i = 0; i < (arrival ? 1 : 4); i++)
            {
                float t = fx.Age - (wool ? 0 : i * .1f);
                if (t is < 0 or >= .5f) continue;
                float p = 2 * t;
                float angle = (fx.Cell + i) * 2.4f + (arrival ? fx.Age * 3 : 0);
                var offset = Vector2.FromAngle(angle) * (3 + i);
                if (wool) offset.Y -= 50 * t;
                float scale = wool ? 1 - p : 1 - MathF.Abs(2 * p - 1);
                DrawSetTransform(center + offset * _tileZoom, angle + t * (wool ? i * 3 - 4 : MathF.PI / 2),
                    Vector2.One * (_tileZoom * scale));
                DrawTexture(texture, -texture.GetSize() / 2, new Color(1, 1, 1, wool ? 1 : 1 - p));
            }
            DrawSetTransform(Vector2.Zero, 0, Vector2.One);
        }
    }
}
