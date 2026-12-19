// GPL-3.0-or-later. Shattered Pixel Dungeon 4.0.3 (0fbf411d), RegularPainter and levels/rooms/standard.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using MyShatteredPixelDungeon.scripts.world.grid;
using static MyShatteredPixelDungeon.scripts.world.grid.TerrainType;
using StyleId = MyShatteredPixelDungeon.scripts.world.generation.SewerRoomStyle;

namespace MyShatteredPixelDungeon.scripts.world.generation;

public sealed partial class SewerPainter
{
    private StyleId Style(int id) => _layout.Spec(id).Style;
    private int Cell(GridPoint p) => _frame.Size.PointToCell(p);
    private static GridPoint Inside(DungeonRoom r, GridPoint door, int n) =>
        new(door.X == r.Left ? door.X + n : door.X == r.Right ? door.X - n : door.X,
            door.Y == r.Top ? door.Y + n : door.Y == r.Bottom ? door.Y - n : door.Y);

    private GridPoint PickCenter(DungeonRoom r) => new(
        r.Center.X + (r.Width % 2 == 0 ? _random.NextInt(2) : 0),
        r.Center.Y + (r.Height % 2 == 0 ? _random.NextInt(2) : 0));

    private GridPoint PickPoint(DungeonRoom r, int margin) => new(
        _random.IntRange(r.Left + margin, r.Right - margin),
        _random.IntRange(r.Top + margin, r.Bottom - margin));

    private void Inset(DungeonRoom r, int margin, TerrainType tile)
    {
        if (Math.Min(r.Width, r.Height) <= margin * 2) return;
        Fill(r.Left + margin, r.Top + margin, r.Right - margin, r.Bottom - margin, tile);
    }

    private void DrawInside(DungeonRoom r, GridPoint[] doors, int distance, TerrainType tile)
    {
        foreach (var door in doors) Line(Inside(r, door, 1), Inside(r, door, distance), tile);
    }

    private int PaintStandard(DungeonRoom room, GridPoint[] doors)
    {
        var style = Style(room.Id);
        switch (style)
        {
            case StyleId.SewerBossEntrance:
                return PaintSewerBossEntrance(room, doors);
            case StyleId.SewerBossExit:
                return PaintSewerBossExit(room);
            case StyleId.DiamondGoo:
                PaintDiamondGoo(room, doors);
                return -1;
            case StyleId.WalledGoo:
                PaintWalledGoo(room);
                return -1;
            case StyleId.ThinPillarsGoo:
                PaintThinPillarsGoo(room, doors);
                return -1;
            case StyleId.ThickPillarsGoo:
                PaintThickPillarsGoo(room, doors);
                return -1;
            case StyleId.RatKing:
                PaintRatKing(room);
                return -1;
        }

        Inset(room, 0, Wall);
        if (style != StyleId.SewerPipe && style != StyleId.CircleBasin) Inset(room, 1, Empty);
        GridPoint? stairs = null;
        var category = _layout.Spec(room.Id).Category;
        bool transition = room.Kind is DungeonRoomKind.Entrance or DungeonRoomKind.Exit;
        switch (style)
        {
            case StyleId.Plain:
                if (transition) stairs = PickPoint(room, 2);
                break;
            case StyleId.WaterBridge:
                stairs = PaintWaterBridge(room, doors, transition);
                break;
            case StyleId.RegionDecoPatch:
                PaintDecorationPatch(room, doors);
                if (transition) stairs = PickPatchStairs(room);
                break;
            case StyleId.SewerPipe:
                PaintPipe(room, doors, category);
                break;
            case StyleId.CircleBasin:
                PaintBasin(room, doors);
                if (transition) stairs = room.Center;
                break;
            case StyleId.Ring:
                stairs = PaintRing(room, transition);
                break;
            case StyleId.Plants: PaintPlants(room); break;
            case StyleId.Aquarium: PaintAquarium(room); break;
            case StyleId.Platform:
                Inset(room, 1, Chasm);
                SplitPlatform(room.Left + 2, room.Top + 2, room.Right - 2, room.Bottom - 2);
                DrawInside(room, doors, 2, EmptySp);
                break;
            case StyleId.Burned: PaintBurned(room); break;
            case StyleId.Fissure: PaintFissure(room); break;
            case StyleId.GrassyGrave: PaintGraves(room); break;
            case StyleId.Striped: PaintStripes(room, category); break;
            case StyleId.Study: PaintStudy(room, doors, category); break;
            case StyleId.SuspiciousChest:
                var prize = _options.Loot?.Take() ?? _options.Loot?.GoldPile();
                var center = PickCenter(room);
                Set(center, Pedestal);
                bool mimic = _random.NextFloat() < 1f / 3 * (1 + .5f * _options.Trinkets.Tooth);
                Reserve(center, mimic ? RoomContentKind.Mimic : RoomContentKind.Chest, prize: prize,
                    extra: mimic ? _options.Loot?.MimicPrize() : null);
                break;
            case StyleId.Minefield: PaintMinefield(room, category); break;
            default: throw new NotSupportedException($"Unsupported room style {style}.");
        }
        if (!transition) return -1;
        if (stairs is not { } p) throw new InvalidOperationException($"No stairs in room {room.Id}.");
        if (style is StyleId.WaterBridge or StyleId.RegionDecoPatch)
            Fill(p.X - 1, p.Y - 1, p.X + 1, p.Y + 1, Empty);
        var entrance = style is StyleId.CircleBasin or StyleId.Ring ? EntranceSp : Entrance;
        Set(p, room.Kind == DungeonRoomKind.Entrance ? entrance : Exit);
        return Cell(p);
    }

    private bool TryMerge(DungeonRoom a, DungeonRoom b, GridPoint door)
    {
        if (!a.TrySharedWall(b, out var wall) || wall.Count < 2) return false;
        int index = (wall.Side is RoomSide.Left or RoomSide.Right ? door.Y : door.X) - wall.First;
        bool Allowed(int i)
        {
            var p = wall.Candidate(i);
            return Mergeable(a, p) && Mergeable(b, p);
        }
        if (!Allowed(index)) return false;
        int start = index, end = index;
        while (start > 0 && Allowed(start - 1)) start--;
        while (end + 1 < wall.Count && Allowed(end + 1)) end++;
        if (start == end) return false;

        var tile = (Style(a.Id), Style(b.Id)) switch
        {
            (StyleId.GrassyGrave or StyleId.Plants, StyleId.GrassyGrave or StyleId.Plants) => Grass,
            (StyleId.Striped, StyleId.Striped) => EmptySp,
            (StyleId.Platform, StyleId.Platform) => Chasm,
            _ => Empty
        };
        Line(wall.Candidate(start), wall.Candidate(end), tile);
        if (tile == Chasm) Set(door, EmptySp);
        return true;
    }

    private bool Mergeable(DungeonRoom room, GridPoint candidate)
    {
        var tile = _map[Cell(Inside(room, candidate, 1))];
        return Style(room.Id) switch
        {
            StyleId.SewerPipe or StyleId.DiamondGoo or StyleId.WalledGoo or StyleId.ThinPillarsGoo
                or StyleId.ThickPillarsGoo or StyleId.RatKing => false,
            StyleId.WaterBridge => tile != Water,
            StyleId.Burned or StyleId.Minefield => tile == Empty,
            _ => (TerrainRules.GetBaseFlags(tile) & TerrainFlags.Solid) == 0
        };
    }

    private void PaintDecorationPatch(DungeonRoom r, GridPoint[] doors)
    {
        var mask = TerrainPatch.Connected(r, doors, _random);
        for (int i = 0; i < mask.Length; i++)
            if (mask[i]) _map[(r.InnerTop + i / (r.Width - 2)) * Width + r.InnerLeft + i % (r.Width - 2)] = RegionDeco;
    }

    private GridPoint PickPatchStairs(DungeonRoom room)
    {
        for (int attempt = 0; attempt < 4096; attempt++)
        {
            var p = PickPoint(room, 2);
            int i = Cell(p);
            if (attempt < 30 ? _map[i] != RegionDeco :
                _map[i - 1] != RegionDeco || _map[i + 1] != RegionDeco ||
                _map[i - Width] != RegionDeco || _map[i + Width] != RegionDeco) return p;
        }
        throw new InvalidOperationException($"No accessible staircase in patch room {room.Id}.");
    }

    private GridPoint? PaintRing(DungeonRoom room, bool stairs)
    {
        int min = Math.Min(room.Width, room.Height);
        int margin = (min + 3) / 5 + 1;
        Inset(room, margin, Wall);
        if (min < 10) return null;
        Inset(room, margin + 1, stairs ? EmptySp : RegionDecoAlt);
        var center = PickCenter(room);
        bool horizontal = _random.NextInt(2) == 0;
        int side = horizontal ? room.Left + room.Right - 2 * center.X : room.Top + room.Bottom - 2 * center.Y;
        int step = side == 0 ? (_random.NextInt(2) == 0 ? 1 : -1) : Math.Sign(side);
        if (!horizontal) step *= Width;
        int cell = Cell(center);
        _map[cell] = EmptySp;
        if (!stairs)
        {
            if (_options.Loot == null) Reserve(center, RoomContentKind.RingPrize);
            else if (_options.Loot.Take() is { } item) Reserve(center, RoomContentKind.LooseItem, prize: item);
        }
        cell += step;
        while (_map[cell] != Wall)
        {
            _map[cell] = EmptySp;
            cell += step;
        }
        _map[cell] = Door;
        return stairs ? center : null;
    }

    private void PaintBasin(DungeonRoom room, GridPoint[] doors)
    {
        var center = room.Center;
        void Ellipse(int margin, TerrainType tile)
        {
            double rx = room.Width / 2.0 - margin, ry = room.Height / 2.0 - margin;
            for (int y = room.Top + margin; y <= room.Bottom - margin; y++)
            {
                double dy = (y - center.Y) / ry;
                int span = (int)Math.Floor(rx * Math.Sqrt(1 - dy * dy));
                Fill(center.X - span, y, center.X + span, y, tile);
            }
        }
        Ellipse(1, Empty);
        foreach (var door in doors)
        {
            int distance = door.X == room.Left || door.X == room.Right ? room.Width / 2 : room.Height / 2;
            Line(Inside(room, door, 1), Inside(room, door, distance), Empty);
        }
        Ellipse(3, Chasm);
        Fill(room.Left + 3, center.Y, room.Right - 3, center.Y, EmptySp);
        Fill(center.X, room.Top + 3, center.X, room.Bottom - 3, EmptySp);
        if (Math.Max(room.Width, room.Height) > 11)
        {
            Fill(center.X - 1, center.Y - 1, center.X + 1, center.Y + 1, EmptySp);
            Set(center, Wall);
        }
        var mask = TerrainPatch.Create(room.Width - 2, room.Height - 2, 0.5f, 5, _random);
        int k = 0;
        for (int y = room.InnerTop; y <= room.InnerBottom; y++)
        for (int x = room.InnerLeft; x <= room.InnerRight; x++)
        {
            int cell = y * Width + x;
            if (!mask[k++] || _map[cell] != Empty) continue;
            _map[cell] = Water;
            if (_map[cell - Width] == Wall) _map[cell - Width] = WallDeco;
        }
    }
}
