// GPL-3.0-or-later. Shattered Pixel Dungeon 4.0.3 (0fbf411d), SewerPipeRoom and StandardBridgeRoom.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using MyShatteredPixelDungeon.scripts.world.grid;
using static MyShatteredPixelDungeon.scripts.world.grid.TerrainType;

namespace MyShatteredPixelDungeon.scripts.world.generation;

public sealed partial class SewerPainter
{
    // 楼梯附近可能将水改为空地，仍需按原始水道边界排除生成位置。
    private readonly Dictionary<int, DungeonRoom> _bridgeSpace = [];

    private GridPoint? PaintWaterBridge(DungeonRoom room, GridPoint[] doors, bool stairs)
    {
        int balance = (room.Width - room.Height) / 2;
        foreach (var door in doors)
            balance += door.X == room.Left || door.X == room.Right ? 1 : -1;
        bool across = balance > 0 || (balance == 0 && _random.NextInt(2) == 0);

        // 统一到桥面轴与河道轴，在不挡门的最大间隔内开水道。
        int Along(GridPoint p) => across ? p.X : p.Y;
        int near = across ? room.InnerLeft : room.InnerTop;
        int far = across ? room.InnerRight : room.InnerBottom;
        int low = across ? room.InnerTop : room.InnerLeft;
        int high = across ? room.InnerBottom : room.InnerRight;
        var boundaries = doors.Select(Along).Where(x => x >= near && x <= far)
            .Append(near).Append(far).Order().ToArray();
        int start = near, end = near;
        for (int i = 1; i < boundaries.Length; i++)
        {
            if (boundaries[i] - boundaries[i - 1] <= end - start) continue;
            start = boundaries[i - 1];
            end = boundaries[i];
        }
        int limit = (across ? room.Width : room.Height) >= 8 ? 3 : 2;
        while (end - start - 1 > limit)
        {
            if (_random.NextInt(2) == 0) start++;
            else end--;
        }
        if (end > start + 1)
            _bridgeSpace[room.Id] = across ? room with { Left = start, Right = end }
                : room with { Top = start, Bottom = end };
        int bridge = _random.NormalIntRange(low + 1, high - 1);
        for (int u = start + 1; u < end; u++)
        for (int v = low; v <= high; v++)
            Set(across ? new(u, v) : new(v, u), v == bridge ? EmptySp : Water);

        if (!stairs) return null;
        for (int attempt = 0; attempt < 4096; attempt++)
        {
            var point = PickPoint(room, 2);
            if (Along(point) <= start || Along(point) >= end) return point;
        }
        throw new InvalidOperationException($"No staircase outside bridge in room {room.Id}.");
    }

    private void PaintPipe(DungeonRoom room, GridPoint[] doors, RoomSizeCategory category)
    {
        GridPoint center;
        if (doors.Length == 1) center = PickCenter(room);
        else
        {
            center = new(Math.Clamp(doors.Sum(d => d.X) / doors.Length, room.Left + 2, room.Right - 2),
                Math.Clamp(doors.Sum(d => d.Y) / doors.Length, room.Top + 2, room.Bottom - 2));
            _random.NextFloat();
            _random.NextFloat();
        }

        if (doors.Length == 1 || (doors.Length == 2 && category == RoomSizeCategory.Normal))
        {
            foreach (var door in doors)
            {
                var entry = Inside(room, door, 2);
                var turn = entry.X == door.X ? new GridPoint(entry.X, center.Y) : new GridPoint(center.X, entry.Y);
                Line(entry, turn, Water);
                Line(turn, center, Water);
            }
        }
        else
        {
            var entries = doors.Select(p => Inside(room, p, 2)).ToList();
            if (doors.Length == 2) entries.Add(Inside(room, ExtraPipeEnd(room, doors), 2));
            PaintPerimeter(room, [.. entries], 2, Water);
        }

        var offsets = Neighbors();
        for (int y = room.InnerTop; y <= room.InnerBottom; y++)
        for (int x = room.InnerLeft; x <= room.InnerRight; x++)
        {
            int cell = x + y * Width;
            if (_map[cell] != Water) continue;
            foreach (int offset in offsets)
                if (_map[cell + offset] == Wall) _map[cell + offset] = Empty;
        }
        foreach (int id in _layout.Connections(room.Id))
        {
            if (Style(id) != SewerRoomStyle.SewerPipe) continue;
            var p = _passages[Key(room.Id, id)].Position;
            Fill(p.X - 1, p.Y - 1, p.X + 1, p.Y + 1, Empty);
            if (p.X == room.Left || p.X == room.Right) Fill(p.X - 1, p.Y, p.X + 1, p.Y, Water);
            else Fill(p.X, p.Y - 1, p.X, p.Y + 1, Water);
        }
    }

    private GridPoint ExtraPipeEnd(DungeonRoom r, GridPoint[] doors)
    {
        for (int i = 0; i < 1024; i++)
        {
            GridPoint p = _random.NextInt(2) == 0
                ? new(_random.NextInt(2) == 0 ? r.Left : r.Right, _random.IntRange(r.Top + 2, r.Bottom - 2))
                : new(_random.IntRange(r.Left + 2, r.Right - 2), _random.NextInt(2) == 0 ? r.Top : r.Bottom);
            if (doors.All(d => d.X != p.X && d.Y != p.Y)) return p;
        }
        throw new InvalidOperationException($"Unable to place extra pipe in room {r.Id}.");
    }
}
