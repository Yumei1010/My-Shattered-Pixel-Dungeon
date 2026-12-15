// GPL-3.0-or-later. Shattered Pixel Dungeon 4.0.3 (0fbf411d), SewerBossLevel, rooms/sewerboss, RatKingRoom, PerimeterRoom.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using MyShatteredPixelDungeon.scripts.world.grid;
using static MyShatteredPixelDungeon.scripts.world.grid.TerrainType;

namespace MyShatteredPixelDungeon.scripts.world.generation;

public sealed partial class SewerPainter
{
    private void FillRect(int x, int y, int width, int height, TerrainType value)
    {
        if (width <= 0 || height <= 0) return;
        Fill(x, y, x + width - 1, y + height - 1, value);
    }

    private void FillDiamond(int x, int y, int w, int h, TerrainType value)
    {
        int diamondWidth = w - (h - 2 - h % 2);
        diamondWidth = Math.Max(diamondWidth, w % 2 == 0 ? 2 : 3);
        for (int i = 0; i <= h; i++)
        {
            int rowH = h - 2 * i;
            if (rowH > 0)
                FillRect(x + (w - diamondWidth) / 2, y + i, diamondWidth, rowH, value);
            diamondWidth += 2;
            if (diamondWidth > w) break;
        }
    }

    private int PaintSewerBossEntrance(DungeonRoom room, GridPoint[] doors)
    {
        Inset(room, 0, Wall);
        Inset(room, 1, Empty);
        FillRect(room.Left + 1, room.Top + 1, room.Width - 2, 1, WallDeco);
        FillRect(room.Left + 1, room.Top + 2, room.Width - 2, 1, Water);

        var entrance = PickPoint(room, 3);
        Set(entrance, Entrance);
        foreach (var door in doors)
        {
            if (door.Y == room.Top || door.Y == room.Top + 1)
                Set(Inside(room, door, 1), Water);
        }
        return Cell(entrance);
    }

    private int PaintSewerBossExit(DungeonRoom room)
    {
        Inset(room, 0, Wall);
        Inset(room, 1, Empty);
        var c = PickCenter(room);
        FillRect(c.X - 1, c.Y - 1, 3, 2, Wall);
        FillRect(c.X - 1, c.Y + 1, 3, 1, EmptySp);
        Set(c, LockedExit);
        return Cell(c);
    }

    private void PaintDiamondGoo(DungeonRoom room, GridPoint[] doors)
    {
        Inset(room, 0, Wall);
        FillDiamond(room.Left + 1, room.Top + 1, room.Width - 2, room.Height - 2, Empty);

        foreach (var door in doors)
        {
            int dx = door.X == room.Left ? 1 : door.X == room.Right ? -1 : 0;
            int dy = door.Y == room.Top ? 1 : door.Y == room.Bottom ? -1 : 0;
            var curr = door;
            do
            {
                Set(curr, EmptySp);
                curr = new GridPoint(curr.X + dx, curr.Y + dy);
            } while (_map[Cell(curr)] == Wall);
        }

        FillRect(room.Left + room.Width / 2 - 1, room.Top + room.Height / 2 - 2, 2 + room.Width % 2, 4 + room.Height % 2, Water);
        FillRect(room.Left + room.Width / 2 - 2, room.Top + room.Height / 2 - 1, 4 + room.Width % 2, 2 + room.Height % 2, Water);
        Reserve(PickCenter(room), RoomContentKind.GooBoss);
    }

    private void PaintWalledGoo(DungeonRoom room)
    {
        Inset(room, 0, Wall);
        Inset(room, 1, EmptySp);
        Inset(room, 2, Empty);

        int pillarW = (room.Width - 6) / 2;
        int pillarH = (room.Height - 6) / 2;
        FillRect(room.Left + 2, room.Top + 2, pillarW, 1, Wall);
        FillRect(room.Left + 2, room.Top + 2, 1, pillarH, Wall);

        FillRect(room.Left + 2, room.Bottom - 2, pillarW, 1, Wall);
        FillRect(room.Left + 2, room.Bottom - 1 - pillarH, 1, pillarH, Wall);

        FillRect(room.Right - 1 - pillarW, room.Top + 2, pillarW, 1, Wall);
        FillRect(room.Right - 2, room.Top + 2, 1, pillarH, Wall);

        FillRect(room.Right - 1 - pillarW, room.Bottom - 2, pillarW, 1, Wall);
        FillRect(room.Right - 2, room.Bottom - 1 - pillarH, 1, pillarH, Wall);

        FillRect(room.Left + room.Width / 2 - 1, room.Top + room.Height / 2 - 2, 2 + room.Width % 2, 4 + room.Height % 2, Water);
        FillRect(room.Left + room.Width / 2 - 2, room.Top + room.Height / 2 - 1, 4 + room.Width % 2, 2 + room.Height % 2, Water);
        Reserve(PickCenter(room), RoomContentKind.GooBoss);
    }

    private void PaintThinPillarsGoo(DungeonRoom room, GridPoint[] doors)
    {
        Inset(room, 0, Wall);
        Inset(room, 1, Water);

        int pillarW = (room.Width == 14 ? 4 : 2) + room.Width % 2;
        int pillarH = (room.Height == 14 ? 4 : 2) + room.Height % 2;

        if (room.Height < 12)
        {
            FillRect(room.Left + (room.Width - pillarW) / 2, room.Top + 2, pillarW, 1, Wall);
            FillRect(room.Left + (room.Width - pillarW) / 2, room.Bottom - 2, pillarW, 1, Wall);
        }
        else
        {
            FillRect(room.Left + (room.Width - pillarW) / 2, room.Top + 3, pillarW, 1, Wall);
            FillRect(room.Left + (room.Width - pillarW) / 2, room.Bottom - 3, pillarW, 1, Wall);
        }

        if (room.Width < 12)
        {
            FillRect(room.Left + 2, room.Top + (room.Height - pillarH) / 2, 1, pillarH, Wall);
            FillRect(room.Right - 2, room.Top + (room.Height - pillarH) / 2, 1, pillarH, Wall);
        }
        else
        {
            FillRect(room.Left + 3, room.Top + (room.Height - pillarH) / 2, 1, pillarH, Wall);
            FillRect(room.Right - 3, room.Top + (room.Height - pillarH) / 2, 1, pillarH, Wall);
        }

        FillPerimeterPaths(room, doors, EmptySp);
        Reserve(PickCenter(room), RoomContentKind.GooBoss);
    }

    private void PaintThickPillarsGoo(DungeonRoom room, GridPoint[] doors)
    {
        Inset(room, 0, Wall);
        Inset(room, 1, Water);

        int pillarW = (room.Width - 8) / 2;
        int pillarH = (room.Height - 8) / 2;
        FillRect(room.Left + 2, room.Top + 2, pillarW + 1, pillarH + 1, Wall);
        FillRect(room.Left + 2, room.Bottom - 2 - pillarH, pillarW + 1, pillarH + 1, Wall);
        FillRect(room.Right - 2 - pillarW, room.Top + 2, pillarW + 1, pillarH + 1, Wall);
        FillRect(room.Right - 2 - pillarW, room.Bottom - 2 - pillarH, pillarW + 1, pillarH + 1, Wall);

        FillPerimeterPaths(room, doors, EmptySp);
        Reserve(PickCenter(room), RoomContentKind.GooBoss);
    }

    private void PaintRatKing(DungeonRoom room)
    {
        Inset(room, 0, Wall);
        Inset(room, 1, Empty);
        Inset(room, 2, EmptySp);

        int neighbor = _layout.Connections(room.Id).First();
        var key = Key(room.Id, neighbor);
        _passages[key] = _passages[key] with { Kind = PassageKind.SecretDoor };
        var door = _passages[key].Position;

        var center = PickCenter(room);
        int centerCell = Cell(center);
        ReadOnlySpan<(int Dx, int Dy)> statueOffsets =
        [
            (-2, -2), (0, -2), (2, -2), (2, 0),
            (2, 2), (0, 2), (-2, 2), (-2, 0)
        ];
        foreach (var (dx, dy) in statueOffsets)
        {
            int sx = center.X + dx;
            int sy = center.Y + dy;
            if (Math.Max(Math.Abs(door.X - sx), Math.Abs(door.Y - sy)) >= 2)
                _map[sy * Width + sx] = CustomDeco;
        }

        Reserve(center, RoomContentKind.RatKing);

        // 与原版 Rect.getPoints() 列优先顺序保持逐格一致，逐格消费 Random.IntRange(5, 20)。
        for (int x = room.Left; x <= room.Right; x++)
        for (int y = room.Top; y <= room.Bottom; y++)
        {
            int cell = y * Width + x;
            if (cell != centerCell && _map[cell] is Empty or EmptySp)
            {
                int amount = _random.IntRange(5, 20);
                Reserve(new GridPoint(x, y), RoomContentKind.RatKingGold, amount);
            }
        }
    }

    private void FillPerimeterPaths(DungeonRoom room, GridPoint[] doors, TerrainType floor)
    {
        if (doors.Length == 0) return;

        var pointsToFill = new List<GridPoint>(doors.Length);
        foreach (var door in doors)
        {
            int x = door.X, y = door.Y;
            if (y == room.Top) y++;
            else if (y == room.Bottom) y--;
            else if (x == room.Left) x++;
            else x--;
            pointsToFill.Add(new GridPoint(x, y));
        }

        var pointsFilled = new List<GridPoint>(doors.Length) { pointsToFill[0] };
        pointsToFill.RemoveAt(0);

        ReadOnlySpan<GridPoint> corners =
        [
            new(room.Left + 1, room.Top + 1),
            new(room.Right - 1, room.Top + 1),
            new(room.Right - 1, room.Bottom - 1),
            new(room.Left + 1, room.Bottom - 1)
        ];

        while (pointsToFill.Count > 0)
        {
            GridPoint from = default, to = default;
            int shortest = int.MaxValue;
            foreach (var f in pointsFilled)
            foreach (var t in pointsToFill)
            {
                int dist = PerimeterDistance(room, f, t);
                if (dist < shortest)
                {
                    from = f;
                    to = t;
                    shortest = dist;
                }
            }
            FillBetweenPerimeterPoints(room, corners, from, to, floor);
            pointsFilled.Add(to);
            pointsToFill.Remove(to);
        }
    }

    private static int SpaceBetween(int a, int b) => Math.Abs(a - b) - 1;

    private static int PerimeterDistance(DungeonRoom r, GridPoint a, GridPoint b)
    {
        if (((a.X == r.Left + 1 || a.X == r.Right - 1) && a.Y == b.Y)
            || ((a.Y == r.Top + 1 || a.Y == r.Bottom - 1) && a.X == b.X))
            return Math.Max(SpaceBetween(a.X, b.X), SpaceBetween(a.Y, b.Y));

        return Math.Min(SpaceBetween(r.Left, a.X) + SpaceBetween(r.Left, b.X),
                SpaceBetween(r.Right, a.X) + SpaceBetween(r.Right, b.X))
            + Math.Min(SpaceBetween(r.Top, a.Y) + SpaceBetween(r.Top, b.Y),
                SpaceBetween(r.Bottom, a.Y) + SpaceBetween(r.Bottom, b.Y))
            - 1;
    }

    private void FillBetweenPerimeterPoints(DungeonRoom r, ReadOnlySpan<GridPoint> corners, GridPoint from, GridPoint to, TerrainType floor)
    {
        if (((from.X == r.Left + 1 || from.X == r.Right - 1) && from.X == to.X)
            || ((from.Y == r.Top + 1 || from.Y == r.Bottom - 1) && from.Y == to.Y))
        {
            FillRect(
                Math.Min(from.X, to.X),
                Math.Min(from.Y, to.Y),
                SpaceBetween(from.X, to.X) + 2,
                SpaceBetween(from.Y, to.Y) + 2,
                floor);
            return;
        }

        foreach (var c in corners)
        {
            if ((c.X == from.X || c.Y == from.Y) && (c.X == to.X || c.Y == to.Y))
            {
                Line(from, c, floor);
                Line(c, to, floor);
                return;
            }
        }

        GridPoint side;
        if (from.Y == r.Top + 1 || from.Y == r.Bottom - 1)
        {
            side = SpaceBetween(r.Left, from.X) + SpaceBetween(r.Left, to.X) <=
                   SpaceBetween(r.Right, from.X) + SpaceBetween(r.Right, to.X)
                ? new GridPoint(r.Left + 1, r.Top + r.Height / 2)
                : new GridPoint(r.Right - 1, r.Top + r.Height / 2);
        }
        else
        {
            side = SpaceBetween(r.Top, from.Y) + SpaceBetween(r.Top, to.Y) <=
                   SpaceBetween(r.Bottom, from.Y) + SpaceBetween(r.Bottom, to.Y)
                ? new GridPoint(r.Left + r.Width / 2, r.Top + 1)
                : new GridPoint(r.Left + r.Width / 2, r.Bottom - 1);
        }

        FillBetweenPerimeterPoints(r, corners, from, side, floor);
        FillBetweenPerimeterPoints(r, corners, side, to, floor);
    }
}
