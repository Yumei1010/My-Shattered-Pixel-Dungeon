// GPL-3.0-or-later. Shattered Pixel Dungeon 4.0.3 (0fbf411d), RegularPainter and SewerLevel.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using System.Collections.Immutable;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.generation.DungeonRoomKind;
using static MyShatteredPixelDungeon.scripts.world.grid.TerrainType;

namespace MyShatteredPixelDungeon.scripts.world.generation;

public enum PassageKind { Tunnel, Merged, Door, SecretDoor, Water, LockedDoor, CrystalDoor, Barricade, Empty, Wall }

public readonly record struct PaintedPassage(int A, int B, GridPoint Position, PassageKind Kind);

public sealed record SewerBaseMap(RoomFrame Frame, ImmutableArray<TerrainType> Terrain,
    int EntranceCell, int ExitCell, ImmutableArray<int> PaintOrder,
    ImmutableArray<PaintedPassage> Passages, int TrapBudget, long EnvironmentSeed);

/// <summary>绘制结果独占门位与地形。失败或重绘都不修改 Builder 的布局。</summary>
public sealed partial class SewerPainter
{
    private readonly RoomLayout _layout;
    private readonly IRandomStream _random;
    private readonly RoomFrame _frame;
    private readonly int[] _order;
    private readonly Dictionary<int, DungeonRoom> _rooms;
    private readonly Dictionary<(int, int), PaintedPassage> _passages = [];
    private readonly TerrainType[] _map;

    private readonly SewerPaintOptions _options;
    private readonly Dictionary<int, PaintedTrap> _traps = [];
    private readonly List<RoomContent> _content = [];
    private readonly HashSet<int> _burned = [];
    private int Width => _frame.Size.Width;
    private int Height => _frame.Size.Height;

    private SewerPainter(RoomLayout layout, IRandomStream random, SewerPaintOptions options)
    {
        _options = options;
        _layout = layout;
        _random = random;
        _order = layout.RoomIds.Order().ToArray();
        _frame = layout.GetFrame(options.Feeling == SewerFeeling.Chasm ? 2 : 1);
        _rooms = _order.ToDictionary(id => id, id => _frame.ToGrid(layout[id]));
        _map = new TerrainType[_frame.Size.Length];
        Array.Fill(_map, options.Feeling == SewerFeeling.Chasm ? Chasm : Wall);
    }

    public static SewerBaseMap PaintBase(RoomLayout layout, IRandomStream random, int depth,
        bool hideEntranceDoors = false)
    {
        var options = new SewerPaintOptions(depth, HideEntranceDoors: hideEntranceDoors);
        return Create(layout, random, options, allowBossDepth: false).PaintRooms();
    }

    public static PaintedSewerFloor PaintFloor(RoomLayout layout, IRandomStream random, SewerPaintOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var painter = Create(layout, random, options, allowBossDepth: options.Depth == 5);
        var rooms = painter.PaintRooms();
        painter.PaintEnvironment(new JavaRandomStream(rooms.EnvironmentSeed), rooms.TrapBudget);
        var geometry = layout.RoomIds.Order().Select(id => new PaintedRoom(painter._rooms[id], layout.Spec(id)));
        return new(rooms, [.. geometry], [.. painter._map],
            [.. painter._traps.Values.OrderBy(t => t.Cell)], [.. painter._content], [.. painter._bonuses]);
    }

    private static SewerPainter Create(RoomLayout layout, IRandomStream random, SewerPaintOptions options, bool allowBossDepth)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(options);
        options.Validate(allowBossDepth);
        if (!layout.IsTopologyComplete()) throw new ArgumentException("Incomplete room graph.", nameof(layout));
        foreach (int id in layout.RoomIds)
        {
            var spec = layout.Spec(id);
            if (!Enum.IsDefined(spec.Style) || (spec.Kind is DungeonRoomKind.Entrance or DungeonRoomKind.Exit
                && spec.Style is not (SewerRoomStyle.Plain or SewerRoomStyle.WaterBridge or SewerRoomStyle.Ring
                    or SewerRoomStyle.CircleBasin or SewerRoomStyle.RegionDecoPatch
                    or SewerRoomStyle.SewerBossEntrance or SewerRoomStyle.SewerBossExit)))
                throw new NotSupportedException($"Missing room painter for {spec}.");
        }
        return new SewerPainter(layout, random, options);
    }

    private SewerBaseMap PaintRooms()
    {
        var traps = _options.Depth == 5 ? 0 : _random.NormalIntRange(2, 3);
        for (int i = _order.Length - 1; i > 0; i--)
        {
            int j = _random.NextInt(i + 1);
            (_order[i], _order[j]) = (_order[j], _order[i]);
        }

        int entrance = -1, exit = -1;
        foreach (int id in _order)
        {
            var room = _rooms[id];
            var doors = _layout.Connections(id).Select(n => PlaceDoor(id, n)).ToArray();
            if (IsConnector(room))
            {
                PaintConnector(room, doors);
                continue;
            }

            if (room.Kind is (Special or DungeonRoomKind.Secret) && Style(id) != SewerRoomStyle.RatKing)
            {
                PaintSideRoom(room, doors.Single());
                continue;
            }

            var stairs = PaintStandard(room, doors);
            if (room.Kind == DungeonRoomKind.Entrance) entrance = stairs;
            if (room.Kind == DungeonRoomKind.Exit) exit = stairs;
        }

        if (entrance < 0 || exit < 0) throw new InvalidOperationException("Missing stairs after room painting.");
        ResolvePassages(_options.Depth, _options.HideEntranceDoors);
        return new(_frame, [.. _map], entrance, exit, [.. _order],
            [.. _passages.Values.OrderBy(p => p.A).ThenBy(p => p.B)], traps, _random.NextLong());
    }

    private static bool IsConnector(DungeonRoom room) =>
        room.Kind is DungeonRoomKind.Tunnel or Bridge or RingTunnel or RingBridge or Walkway or MazeTunnel;

    private static (int, int) Key(int a, int b) => a < b ? (a, b) : (b, a);

    private GridPoint PlaceDoor(int a, int b)
    {
        var key = Key(a, b);
        if (_passages.TryGetValue(key, out var existing)) return existing.Position;
        if (!_layout.TryGetConnection(a, b, out var fixedDoor) || !_layout.TryDoorRange(a, b, out var range))
            throw new InvalidOperationException($"Missing door candidates between rooms {a} and {b}.");
        if (!fixedDoor.HasValue && (_layout.Spec(a).HasRestrictedDoors || _layout.Spec(b).HasRestrictedDoors))
        {
            var candidates = new List<GridPoint>();
            if (!_layout.TryGetDoorCandidates(a, b, candidates))
                throw new InvalidOperationException($"No valid door between rooms {a} and {b}.");
            fixedDoor = candidates[_random.NextInt(candidates.Count)];
        }
        var point = _frame.ToGrid(fixedDoor ?? range.Candidate(_random.NextInt(range.Count)));
        var kind = IsConnector(_rooms[a]) && IsConnector(_rooms[b]) ? PassageKind.Tunnel : PassageKind.Door;
        if (Style(a) == SewerRoomStyle.SewerPipe && Style(b) == SewerRoomStyle.SewerPipe)
            kind = PassageKind.Water;
        if (_rooms[a].Kind == MazeTunnel || _rooms[b].Kind == MazeTunnel)
            kind = PassageKind.SecretDoor;
        _passages.Add(key, new(key.Item1, key.Item2, point, kind));
        return point;
    }

    private void ResolvePassages(int depth, bool hideEntranceDoors)
    {
        float chance = depth == 1 ? 0 : depth / 20f;
        if (_options.Feeling == SewerFeeling.Secrets) chance = (chance + 0.5f) / 2;
        var merged = new HashSet<int>();
        var resolved = new HashSet<(int, int)>();
        foreach (var a in _order)
        foreach (var b in _layout.Connections(a))
        {
            var key = Key(a, b);
            if (!resolved.Add(key)) continue;
            var passage = _passages[key];
            var first = _rooms[a];
            var second = _rooms[b];
            bool entrance = first.Kind == DungeonRoomKind.Entrance || second.Kind == DungeonRoomKind.Entrance;
            bool canMergePair = first.Kind is DungeonRoomKind.Entrance or DungeonRoomKind.Exit or DungeonRoomKind.Standard
                && second.Kind is DungeonRoomKind.Entrance or DungeonRoomKind.Exit or DungeonRoomKind.Standard;
            if (canMergePair && (!entrance || depth > 2)
                && !merged.Contains(a) && !merged.Contains(b)
                && TryMerge(first, second, passage.Position))
            {
                if (_layout.Spec(a).Category == RoomSizeCategory.Normal) merged.Add(a);
                if (_layout.Spec(b).Category == RoomSizeCategory.Normal) merged.Add(b);
                _passages[key] = passage with { Kind = PassageKind.Merged };
                continue;
            }
            if (passage.Kind != PassageKind.Door)
            {
                Set(passage.Position, passage.Kind switch
                {
                    PassageKind.Tunnel => TunnelFloor,
                    PassageKind.Water => Water,
                    PassageKind.SecretDoor => SecretDoor,
                    PassageKind.LockedDoor => LockedDoor,
                    PassageKind.CrystalDoor => CrystalDoor,
                    PassageKind.Barricade => Barricade,
                    PassageKind.Empty => Empty,
                    PassageKind.Wall => Wall,
                    _ => Door
                });
                continue;
            }
            var hidden = _random.NextFloat() < chance && (_options.Feeling == SewerFeeling.Secrets
                ? CanHide(a, b, true) && CanHide(b, a, true)
                : CanHide(a, b, false));
            if (entrance && depth <= 2 && hideEntranceDoors) hidden = true;
            if (hidden) _passages[key] = passage with { Kind = PassageKind.SecretDoor };
            Set(passage.Position, hidden ? SecretDoor : Door);
        }
    }

    private bool CanHide(int source, int target, bool allowSeparateRegions)
    {
        var visited = new HashSet<int> { source };
        var pending = new Stack<int>();
        int standard = IsConnector(_rooms[source]) ? 0 : 1;
        pending.Push(source);
        while (pending.TryPop(out int id))
        {
            foreach (int next in _layout.Connections(id))
            {
                if (id == source && next == target) continue;
                if (_passages[Key(id, next)].Kind is PassageKind.SecretDoor or PassageKind.Water || !visited.Add(next)) continue;
                if (allowSeparateRegions)
                {
                    if (!IsConnector(_rooms[next]) && ++standard >= 2) return true;
                }
                else if (next == target) return true;
                pending.Push(next);
            }
        }
        return false;
    }

    private void Set(GridPoint point, TerrainType value) => _map[_frame.Size.PointToCell(point)] = value;

    private void Fill(int left, int top, int right, int bottom, TerrainType value)
    {
        for (int y = top; y <= bottom; y++)
            Array.Fill(_map, value, _frame.Size.PointToCell(left, y), right - left + 1);
    }
}
