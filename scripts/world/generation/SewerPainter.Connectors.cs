// GPL-3.0-or-later. Shattered Pixel Dungeon 4.0.3 (0fbf411d), levels/rooms/connection.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using MyShatteredPixelDungeon.scripts.world.grid;
using static MyShatteredPixelDungeon.scripts.world.generation.DungeonRoomKind;
using static MyShatteredPixelDungeon.scripts.world.grid.TerrainType;

namespace MyShatteredPixelDungeon.scripts.world.generation;

public sealed partial class SewerPainter
{
    private TerrainType TunnelFloor => _options.Feeling == SewerFeeling.Chasm ? EmptySp : Empty;

    private static bool SpansChasm(DungeonRoom r) => r.Kind is Bridge or RingBridge or Walkway;

    private void PaintConnector(DungeonRoom room, GridPoint[] doors)
    {
        if (room.Kind == MazeTunnel)
        {
            PaintMaze(room, doors);
            return;
        }
        if (SpansChasm(room) && Math.Min(room.Width, room.Height) > 3)
            Fill(room.InnerLeft, room.InnerTop, room.InnerRight, room.InnerBottom, Chasm);

        var entries = doors.Select(p => new GridPoint(Math.Clamp(p.X, room.InnerLeft, room.InnerRight),
            Math.Clamp(p.Y, room.InnerTop, room.InnerBottom))).ToArray();
        if (room.Kind == Walkway) PaintPerimeter(room, entries, 1, TunnelFloor);
        else PaintTunnel(room, doors, entries);

        if (!SpansChasm(room)) return;
        foreach (var other in _rooms.Values)
        {
            if (!SpansChasm(other) || !room.TrySharedWall(other, out var shared)) continue;
            for (int i = 0; i < shared.Count; i++) Set(shared.Candidate(i), Chasm);
        }
    }

    private void PaintTunnel(DungeonRoom room, GridPoint[] doors, GridPoint[] entries)
    {
        // 参考实现对整数坐标之和取小数部分，结果恒为零，但仍抽样两次。
        int radius = room.Kind is RingTunnel or RingBridge ? 1 : 0;
        int x = Math.Clamp(doors.Sum(p => p.X) / doors.Length, room.InnerLeft + radius, room.InnerRight - radius);
        int y = Math.Clamp(doors.Sum(p => p.Y) / doors.Length, room.InnerTop + radius, room.InnerBottom - radius);
        _random.NextFloat();
        _random.NextFloat();
        for (int i = 0; i < entries.Length; i++)
        {
            var p = entries[i];
            var end = new GridPoint(Math.Clamp(p.X, x - radius, x + radius), Math.Clamp(p.Y, y - radius, y + radius));
            var bend = p.X != doors[i].X ? new GridPoint(end.X, p.Y) : new GridPoint(p.X, end.Y);
            Line(p, bend, TunnelFloor);
            Line(bend, end, TunnelFloor);
        }
        if (radius == 1)
        {
            Fill(x - 1, y - 1, x + 1, y + 1, TunnelFloor);
            Set(new(x, y), Wall);
        }
        else if (room.Width >= 7 && room.Height >= 7 && doors.Length >= 4)
        {
            int corner = _random.NextInt(4);
            int dx = corner is 0 or 3 ? -1 : 1;
            int dy = corner < 2 ? -1 : 1;
            if (_map[_frame.Size.PointToCell(x + dx, y)] == TunnelFloor &&
                _map[_frame.Size.PointToCell(x, y + dy)] == TunnelFloor)
                Set(new(x + dx, y + dy), TunnelFloor);
        }
    }

    private void Line(GridPoint a, GridPoint b, TerrainType tile)
    {
        if (a.X != b.X && a.Y != b.Y) throw new InvalidOperationException("Expected an axis-aligned line.");
        Fill(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y), tile);
    }

    private void PaintPerimeter(DungeonRoom r, GridPoint[] entries, int inset, TerrainType tile)
    {
        int l = r.Left + inset, t = r.Top + inset, right = r.Right - inset, bottom = r.Bottom - inset;
        GridPoint[] corners = [new(l, t), new(right, t), new(right, bottom), new(l, bottom)];
        List<GridPoint> joined = [entries[0]];
        var pending = entries.Skip(1).ToList();
        while (pending.Count > 0)
        {
            var best = (from a in joined from b in pending select (a, b)).MinBy(pair => Distance(pair.a, pair.b));
            Join(best.a, best.b);
            joined.Add(best.b);
            pending.Remove(best.b);
        }

        int Distance(GridPoint a, GridPoint b)
        {
            if (((a.X == l || a.X == right) && a.Y == b.Y) || ((a.Y == t || a.Y == bottom) && a.X == b.X))
                return Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));
            return Math.Min(a.X + b.X - 2 * l, 2 * right - a.X - b.X)
                 + Math.Min(a.Y + b.Y - 2 * t, 2 * bottom - a.Y - b.Y) + 4 * (inset - 1);
        }

        void Join(GridPoint a, GridPoint b)
        {
            if ((a.X == b.X && (a.X == l || a.X == right)) || (a.Y == b.Y && (a.Y == t || a.Y == bottom)))
            {
                Line(a, b, tile);
                return;
            }
            foreach (var c in corners)
            {
                if ((a.X == c.X || a.Y == c.Y) && (b.X == c.X || b.Y == c.Y))
                {
                    Line(a, c, tile);
                    Line(c, b, tile);
                    return;
                }
            }
            bool vertical = a.Y == t || a.Y == bottom;
            int side = vertical ? (a.X + b.X <= l + right ? l : right)
                                : (a.Y + b.Y <= t + bottom ? t : bottom);
            var start = vertical ? new GridPoint(side, a.Y) : new GridPoint(a.X, side);
            var end = vertical ? new GridPoint(side, b.Y) : new GridPoint(b.X, side);
            Line(a, start, tile);
            Line(start, end, tile);
            Line(end, b, tile);
        }
    }
}
