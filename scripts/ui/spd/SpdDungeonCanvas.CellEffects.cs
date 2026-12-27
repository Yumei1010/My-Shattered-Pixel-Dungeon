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
        foreach (int cell in VisibleSquare(snap, source, radius))
        {
            if (cell == source) continue;
            float delay = MathF.Pow(snap.Size.EuclideanDistance(source, cell) - 1, .67f) / 10;
            _cellEffects.Add(new(cell, CellEffectKind.Search, delay));
        }
    }

    private bool ShowTrap(DungeonViewSnapshot snap, DungeonViewSnapshot before, int cell)
    {
        if (snap.KnownTraps.IsDefaultOrEmpty || !snap.Size.ContainsCell(cell)) return false;
        var trap = snap.KnownTraps.FirstOrDefault(t => t.Cell == cell);
        if (trap?.Kind == TrapKind.Explosive)
        {
            if (before.Visible[cell])
                _bursts.Add(SpawnField(before, cell, "blast", "blast", .04f, true, 30));
            foreach (int pos in VisibleSquare(before, cell, 1))
            {
                var flags = TerrainRules.GetBaseFlags(before.Terrain[pos]);
                if ((flags & (TerrainFlags.Solid | TerrainFlags.Flammable)) != TerrainFlags.Solid)
                    _bursts.Add(SpawnField(before, pos, "smoke", "smoke", .04f, false, 4));
            }
            return true;
        }
        if (trap?.Kind != TrapKind.Flock) return false;
        foreach (var sheep in snap.VisibleMobs)
            if (sheep.Kind == MobKind.Sheep && snap.Visible[sheep.Cell] &&
                snap.Size.ChebyshevDistance(cell, sheep.Cell) <= 2 &&
                !before.VisibleMobs.Any(m => m.ActorId == sheep.ActorId))
                _cellEffects.Add(new(sheep.Cell, CellEffectKind.Wool));
        return true;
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
