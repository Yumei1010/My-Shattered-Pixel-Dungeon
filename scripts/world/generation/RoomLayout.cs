// GPL-3.0-or-later. Shattered Pixel Dungeon 4.0.3 (0fbf411d), levels/rooms/Room.java.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using MyShatteredPixelDungeon.scripts.world.grid;

namespace MyShatteredPixelDungeon.scripts.world.generation;

/// <summary>一次布局尝试独占一张图。失败后丢弃整图，保留外部随机流。</summary>
public sealed class RoomLayout
{
    private readonly Dictionary<int, (DungeonRoom Room, SewerRoomSpec Spec)> _rooms = [];
    // Painter 依连边插入顺序抽门，撤销后新边仍须排在末尾。
    private readonly OrderedDictionary<(int Low, int High), GridPoint?> _edges = [];

    public RoomLayout(int standardBudget)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(standardBudget);
        RemainingBudget = standardBudget;
    }

    public int RemainingBudget { get; private set; }
    public int RoomCount => _rooms.Count;
    public IEnumerable<int> RoomIds => _rooms.Keys;
    public int EdgeCount => _edges.Count;
    public DungeonRoom this[int id] => _rooms[id].Room;
    public SewerRoomSpec Spec(int id) => _rooms[id].Spec;

    public bool TryPlace(DungeonRoom room, RoomSizeCategory category = RoomSizeCategory.Normal) =>
        TryPlace(room, new SewerRoomSpec(room.Kind, category));

    public bool TryPlace(DungeonRoom room, SewerRoomSpec spec)
    {
        if (!spec.Fits(room) || spec.StandardCost > RemainingBudget || _rooms.ContainsKey(room.Id))
            return false;

        foreach (var (other, _) in _rooms.Values)
        {
            if (room.IntersectsArea(other)) return false;
            if (room.Kind is DungeonRoomKind.Entrance or DungeonRoomKind.Exit && room.Kind == other.Kind)
                return false;
        }

        _rooms.Add(room.Id, (room, spec));
        RemainingBudget -= spec.StandardCost;
        return true;
    }

    public bool TryRemove(int id)
    {
        if (!_rooms.Remove(id, out var entry)) return false;
        foreach (var key in _edges.Keys.Where(k => k.Low == id || k.High == id).ToArray())
            _edges.Remove(key);
        RemainingBudget += entry.Spec.StandardCost;
        return true;
    }

    private static (int Low, int High) Key(int a, int b) => a < b ? (a, b) : (b, a);

    public IEnumerable<int> Connections(int id)
    {
        foreach (var (low, high) in _edges.Keys)
        {
            if (low == id) yield return high;
            else if (high == id) yield return low;
        }
    }

    private bool HasCapacity(int id, RoomSide side)
    {
        var maxTotal = Spec(id).MaxConnections;
        var maxSide = Math.Min(4, maxTotal);
        var total = 0;
        var onSide = 0;
        foreach (var other in Connections(id))
        {
            if (++total >= maxTotal) return false;
            if (this[id].TrySharedWall(this[other], out var wall) && wall.Side == side && ++onSide >= maxSide)
                return false;
        }
        return true;
    }

    // 额外连边按几何邻接抽样，实际连边与选门再应用双方的角点间距。
    public bool TryDoorRange(int a, int b, out SharedWall range)
    {
        range = default;
        if (!_rooms.TryGetValue(a, out var first) || !_rooms.TryGetValue(b, out var second)
            || !first.Room.TrySharedWall(second.Room, out var wall)) return false;
        bool vertical = wall.Side is RoomSide.Left or RoomSide.Right;
        int start = Math.Max((vertical ? first.Room.Top : first.Room.Left) + first.Spec.DoorInset,
                             (vertical ? second.Room.Top : second.Room.Left) + second.Spec.DoorInset);
        int end = Math.Min((vertical ? first.Room.Bottom : first.Room.Right) - first.Spec.DoorInset,
                           (vertical ? second.Room.Bottom : second.Room.Right) - second.Spec.DoorInset);
        if (start > end) return false;
        range = wall with { First = start, Last = end };
        return true;
    }

    public bool TryGetDoorCandidates(int a, int b, List<GridPoint> candidates)
    {
        candidates.Clear();
        if (!TryDoorRange(a, b, out var range)) return false;
        var first = _rooms[a];
        var second = _rooms[b];
        for (int i = 0; i < range.Count; i++)
        {
            var pt = range.Candidate(i);
            if (first.Spec.AllowsDoorAt(first.Room, pt) && second.Spec.AllowsDoorAt(second.Room, pt))
                candidates.Add(pt);
        }
        return candidates.Count > 0;
    }

    public bool TryConnect(int a, int b)
    {
        if (a == b || !_rooms.ContainsKey(a) || !_rooms.ContainsKey(b) || _edges.ContainsKey(Key(a, b)))
            return false;
        var first = this[a];
        var second = this[b];
        if (!Spec(a).CanConnectTo(Spec(b))) return false;
        if (!TryDoorRange(a, b, out var forward) || !second.TrySharedWall(first, out var reverse)
            || !HasCapacity(a, forward.Side) || !HasCapacity(b, reverse.Side)) return false;
        if (Spec(a).HasRestrictedDoors || Spec(b).HasRestrictedDoors)
        {
            var valid = new List<GridPoint>(forward.Count);
            if (!TryGetDoorCandidates(a, b, valid)) return false;
        }

        _edges.Add(Key(a, b), null);
        return true;
    }

    // 返回值区分无连接和已连接但尚未选门。
    public bool TryGetConnection(int a, int b, out GridPoint? door) =>
        _edges.TryGetValue(Key(a, b), out door);

    public bool TrySetDoor(int a, int b, GridPoint point)
    {
        if (!TryGetConnection(a, b, out var door) || door.HasValue
            || !TryDoorRange(a, b, out var wall) || !wall.Contains(point)
            || !Spec(a).AllowsDoorAt(this[a], point) || !Spec(b).AllowsDoorAt(this[b], point)) return false;
        _edges[Key(a, b)] = point;
        return true;
    }

    public RoomFrame GetFrame(int padding = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(padding);
        if (RoomCount == 0) throw new InvalidOperationException("Cannot frame an empty layout.");
        var left = _rooms.Values.Min(r => r.Room.Left);
        var top = _rooms.Values.Min(r => r.Room.Top);
        var right = _rooms.Values.Max(r => r.Room.Right);
        var bottom = _rooms.Values.Max(r => r.Room.Bottom);
        checked
        {
            return new(new GridSize(right - left + 1 + 2 * padding, bottom - top + 1 + 2 * padding),
                new GridPoint(padding - left, padding - top));
        }
    }

    public bool IsTopologyComplete()
    {
        if (RemainingBudget != 0 || !_rooms.Values.Any(r => r.Room.Kind == DungeonRoomKind.Entrance)
            || !_rooms.Values.Any(r => r.Room.Kind == DungeonRoomKind.Exit)) return false;

        var seen = new HashSet<int>();
        var pending = new Stack<int>();
        pending.Push(_rooms.Keys.First());
        while (pending.TryPop(out var id))
        {
            if (!seen.Add(id)) continue;
            var degree = 0;
            foreach (var next in Connections(id))
            {
                pending.Push(next);
                degree++;
            }
            if (degree < _rooms[id].Spec.MinimumLinks) return false;
        }
        return seen.Count == RoomCount;
    }
}

public readonly record struct RoomFrame(GridSize Size, GridPoint Offset)
{
    public GridPoint ToGrid(GridPoint point) =>
        new(checked(point.X + Offset.X), checked(point.Y + Offset.Y));

    public DungeonRoom ToGrid(DungeonRoom room) =>
        DungeonRoom.FromSize(room.Id, room.Kind, checked(room.Left + Offset.X),
            checked(room.Top + Offset.Y), room.Width, room.Height);
}
