// GPL-3.0-or-later. Geometry reference: Shattered Pixel Dungeon 4.0.3 (0fbf411d), Builder.java.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.world.generation;

internal sealed class RoomPlacement(RoomLayout graph, IRandomStream random, int initialCount)
{
    // 初始房间按洗牌槽位排序，连接房按加入顺序排序。等距碰撞取最先者。
    private readonly SortedDictionary<int, DungeonRoom> _placed = [];

    public static (float X, float Y) Center(DungeonRoom r) =>
        ((r.Left + r.Right) * 0.5f, (r.Top + r.Bottom) * 0.5f);

    public static float Heading(DungeonRoom from, (float X, float Y) target)
    {
        var (x, y) = Center(from);
        var slope = (target.Y - y) / (target.X - x);
        var angle = (float)((Math.Atan(slope) + Math.PI / 2) * (180 / Math.PI));
        return target.X < x ? angle - 180f : angle;
    }

    public void Start(int id, SewerRoomSpec spec)
    {
        var max = spec.Dimensions.Max;
        if (!spec.TryRollSize(random, max, max, out var size))
            throw new InvalidOperationException("Invalid initial room dimensions.");
        var room = DungeonRoom.FromSize(id, spec.Kind, 0, 0, size.Width, size.Height);
        if (!graph.TryPlace(room, spec)) throw new InvalidOperationException("Invalid layout anchor.");
        _placed.Add(id, room);
    }

    public void Remove(int id)
    {
        _placed.Remove(id);
        graph.TryRemove(id);
    }

    public bool Attach(int parent, int id, SewerRoomSpec spec, float angle, List<int>? collisionOrder = null)
    {
        var source = graph[parent];
        angle %= 360f;
        if (angle < 0) angle += 360f;
        var (cx, cy) = Center(source);
        var slope = Math.Tan(angle / (180 / Math.PI) + Math.PI / 2);
        var intercept = cy - slope * cx;
        var vertical = Math.Abs(slope) >= 1;
        var positive = vertical ? angle is >= 90 and <= 270 : angle < 180;
        var edge = vertical
            ? (positive ? source.Bottom : source.Top)
            : (positive ? source.Right : source.Left);
        double Cross(double axis) => vertical ? (axis - intercept) / slope : slope * axis + intercept;
        var lower = vertical ? source.Left : source.Top;
        var upper = vertical ? source.Right : source.Bottom;
        var along = Math.Clamp(Round(Cross(edge)), lower + 1, upper - 1);
        var pin = vertical ? new GridPoint(along, edge) : new GridPoint(edge, along);
        var free = FindSpace(pin, spec.Dimensions.Max, collisionOrder);
        if (!spec.TryRollSize(random, free.Width, free.Height, out var size)) return false;

        // 法向贴墙，切向先保留至少三个共边格，再限制到可用空间。
        var depth = (vertical ? size.Height : size.Width) - 1;
        var span = (vertical ? size.Width : size.Height) - 1;
        var origin = positive ? edge : edge - depth;
        var start = Round((float)Cross(origin + depth * 0.5f) - span * 0.5f);
        start = Math.Clamp(start, lower + 2 - span, upper - 2);
        start = vertical ? Math.Clamp(start, free.Left, free.Right - span)
                         : Math.Clamp(start, free.Top, free.Bottom - span);
        var room = DungeonRoom.FromSize(id, spec.Kind, vertical ? start : origin,
            vertical ? origin : start, size.Width, size.Height);
        // 初始房已在碰撞列表内。连接失败后保留试放矩形参与下次裁剪，不写入拓扑。
        if (id < initialCount) _placed[id] = room;
        if (!graph.TryPlace(room, spec)) return false;
        if (!graph.TryConnect(id, parent, random))
        {
            graph.TryRemove(id);
            return false;
        }
        _placed[id] = room;
        return true;
    }

    private static int Round(double value) => (int)Math.Floor(value + 0.5);

    private DungeonRoom FindSpace(GridPoint p, int radius, List<int>? order)
    {
        var area = new DungeonRoom(-1, default, p.X - radius, p.Y - radius, p.X + radius, p.Y + radius);
        IEnumerable<DungeonRoom> obstacles = order is null ? _placed.Values : order.Select(id => graph[id]);
        while (true)
        {
            var best = int.MaxValue;
            DungeonRoom nearest = default;
            foreach (var r in obstacles)
            {
                if (!area.IntersectsArea(r)) continue;
                if (r.ContainsInterior(p.X, p.Y)) return default;
                var dx = p.X - Math.Clamp(p.X, r.Left, r.Right);
                var dy = p.Y - Math.Clamp(p.Y, r.Top, r.Bottom);
                var distance = dx * dx + dy * dy;
                if (distance >= best) continue;
                best = distance;
                nearest = r;
            }
            if (best == int.MaxValue) return area;

            // 两个方向都可裁剪时保留面积较大的一侧。只有等面积才消耗随机数。
            int lossX = p.X <= nearest.Left ? area.Right - nearest.Left
                      : p.X >= nearest.Right ? nearest.Right - area.Left : -1;
            int lossY = p.Y <= nearest.Top ? area.Bottom - nearest.Top
                      : p.Y >= nearest.Bottom ? nearest.Bottom - area.Top : -1;
            var cutX = lossX < 0 ? int.MaxValue : lossX * area.Height;
            var cutY = lossY < 0 ? int.MaxValue : lossY * area.Width;
            if (cutX < cutY || (cutX == cutY && random.NextInt(2) == 0))
                area = p.X <= nearest.Left ? area with { Right = nearest.Left } : area with { Left = nearest.Right };
            else
                area = p.Y <= nearest.Top ? area with { Bottom = nearest.Top } : area with { Top = nearest.Bottom };
        }
    }
}
