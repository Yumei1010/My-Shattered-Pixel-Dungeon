// GPL-3.0-or-later. Shattered Pixel Dungeon 4.0.3 (0fbf411d), rooms/special and rooms/secret.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using MyShatteredPixelDungeon.scripts.world.grid;
using static MyShatteredPixelDungeon.scripts.world.grid.TerrainType;
using C = MyShatteredPixelDungeon.scripts.world.generation.RoomContentKind;

namespace MyShatteredPixelDungeon.scripts.world.generation;

public sealed partial class SewerPainter
{
    // 以入口墙为深度零点，沿墙坐标始终按从左到右或从上到下递增。
    private readonly record struct DoorAxis(DungeonRoom Room, GridPoint Door)
    {
        public bool Horizontal => Door.X == Room.Left || Door.X == Room.Right;
        public int Span => Horizontal ? Room.Height : Room.Width;
        public int Depth => Horizontal ? Room.Width : Room.Height;
        public int Offset => Along(Door);
        public int Along(GridPoint p) => Horizontal ? p.Y - Room.Top : p.X - Room.Left;
        public int Distance(GridPoint p) => Horizontal ? Math.Abs(p.X - Door.X) : Math.Abs(p.Y - Door.Y);
        public GridPoint At(int depth, int along) => Horizontal
            ? new(Door.X == Room.Left ? Room.Left + depth : Room.Right - depth, Room.Top + along)
            : new(Room.Left + along, Door.Y == Room.Top ? Room.Top + depth : Room.Bottom - depth);
    }

    private GridPoint TakeFreeCell(DungeonRoom room, TerrainType tile)
    {
        var candidates = new List<GridPoint>();
        for (int y = room.InnerTop; y <= room.InnerBottom; y++)
        for (int x = room.InnerLeft; x <= room.InnerRight; x++)
        {
            var point = new GridPoint(x, y);
            int cell = Cell(point);
            if (_map[cell] == tile && !_content.Any(c => c.Cell == cell)) candidates.Add(point);
        }
        if (candidates.Count == 0) throw new InvalidOperationException($"No free {tile} in room {room.Id}.");
        return candidates[_random.NextInt(candidates.Count)];
    }

    private void FillEllipse(DungeonRoom r, int margin, TerrainType tile)
    {
        int width = r.Width - 2 * margin, height = r.Height - 2 * margin;
        for (int i = 0; i < height; i++)
        {
            double y = (2.0 * i + 1 - height) / height;
            double radius = width * Math.Sqrt(1 - y * y) / 2;
            int count = width % 2 == 0 ? 2 * (int)Math.Floor(radius + 0.5) : 2 * (int)radius + 1;
            int start = r.Left + margin + (width - count) / 2;
            Fill(start, r.Top + margin + i, start + count - 1, r.Top + margin + i, tile);
        }
    }

    private void PaintCrystalChoice(DungeonRoom r, DoorAxis axis)
    {
        Inset(r, 1, Wall);
        int split = axis.Along(PickCenter(r));
        int a = (split + 1) / 2, b = (split + axis.Span - 1) / 2;
        for (int i = 1; i <= 2; i++) Line(axis.At(i, 1), axis.At(i, axis.Span - 2), Empty);
        for (int i = 4; i <= axis.Depth - 2; i++)
        {
            Line(axis.At(i, 1), axis.At(i, split - 1), EmptySp);
            Line(axis.At(i, split + 1), axis.At(i, axis.Span - 2), EmptySp);
        }
        Set(axis.At(3, a), CrystalDoor);
        Set(axis.At(3, b), CrystalDoor);
        if (_random.NextInt(2) == 0) (a, b) = (b, a);
        Reserve(axis.At(axis.Depth - 2, a), C.SkeletonHeap);
        Reserve(axis.At(axis.Depth - 2, b), C.WeaponOrArmor);
        _bonuses.Add(FloorBonusSpawnKind.CrystalKey);
    }

    private void PaintSacrifice(DungeonRoom r, DoorAxis axis)
    {
        Inset(r, 1, Chasm);
        var center = PickCenter(r);
        int along = axis.Along(center), deep = axis.Distance(center);
        if (along == axis.Offset) along += _random.NextInt(2) == 0 ? -1 : 1;
        center = axis.At(deep, along);
        Line(axis.At(1, axis.Offset), axis.At(deep - 2, axis.Offset), EmptySp);
        Line(axis.At(deep - 1, axis.Offset), axis.At(deep - 1, along), EmptySp);
        foreach (var point in new[] { axis.At(deep, along - 2), axis.At(deep, along + 2),
                     axis.At(deep - 2, along), axis.At(deep + 2, along) })
            if (r.ContainsInterior(point.X, point.Y)) Set(point, Statue);
        Fill(center.X - 1, center.Y - 1, center.X + 1, center.Y + 1, Embers);
        Set(center, Pedestal);
        Reserve(center, C.SacrificeAltar);
    }

    private void PaintSentry(DungeonRoom r, DoorAxis axis)
    {
        int center = axis.Along(PickCenter(r));
        for (int retry = 0; center == axis.Offset; retry++)
        {
            if (retry >= 128) throw new InvalidOperationException($"No sentry center for room {r.Id}.");
            center = axis.Along(PickCenter(r));
        }
        bool low = axis.Offset > center;
        int target = low ? (1 + center) / 2 : (axis.Span - 1 + center) / 2;
        Line(axis.At(1, 1), axis.At(1, axis.Span - 2), Empty);
        Line(axis.At(2, low ? 1 : center + 1), axis.At(2, low ? center - 1 : axis.Span - 2), Empty);
        for (int i = 1; i <= axis.Depth - 4; i++)
        {
            var p = axis.At(i, center);
            Set(p, _map[Cell(p)] == EmptySp ? StatueSp : Statue);
        }
        var sentry = axis.At(axis.Depth - 2, center);
        var prize = axis.At(1, target);
        Set(sentry, Pedestal);
        Set(prize, Pedestal);
        Reserve(sentry, C.SentryTurret);
        Reserve(prize, C.Chest);
    }

    private void PaintCrystalPath(DungeonRoom r, DoorAxis axis)
    {
        Inset(r, 1, Wall);
        int length = axis.Depth >= 9 ? 2 : 1;
        int width = axis.Span >= 9 ? 2 : 1;
        int last = 2 * length + 3;
        Line(axis.At(1, axis.Offset), axis.At(2 * length + 1, axis.Offset), Empty);
        for (int row = 0; row < 3; row++)
        {
            int start = 1 + row * (length + 1);
            int end = row == 2 ? axis.Depth - 2 : start + length - 1;
            foreach (int sign in new[] { -1, 1 })
            {
                int side = axis.Offset + sign;
                int inner = row == 2 ? side : side + sign;
                for (int i = start; i <= end; i++)
                    Line(axis.At(i, inner), axis.At(i, side + sign * width), EmptySp);
                Set(row == 2 ? axis.At(last - 1, side + sign) : axis.At(start, side), CrystalDoor);
                if (row == 2) Set(axis.At(start, inner), Pedestal);
                Reserve(axis.At(start, inner), sign < 0 ? C.Potion : C.Scroll);
            }
            _bonuses.Add(FloorBonusSpawnKind.CrystalKey);
        }
    }

    private GridPoint SampleFree(DungeonRoom r, int margin, Func<GridPoint, bool> available)
    {
        for (int i = 0; i < 1024; i++)
        {
            var p = PickPoint(r, margin);
            if (available(p)) return p;
        }
        throw new InvalidOperationException($"No available position in room {r.Id}.");
    }

    private void PaintGarden(DungeonRoom r, bool secret)
    {
        var used = new HashSet<GridPoint>();
        void Plant(C kind)
        {
            var p = SampleFree(r, 1, used.Add);
            Set(p, Grass);
            Reserve(p, kind);
        }
        if (!secret)
        {
            Inset(r, 1, HighGrass);
            Inset(r, 2, Grass);
            int bushes = _random.NextInt(3);
            bool both = bushes == 2 && _random.NextInt(5) == 0;
            if (bushes == 0 || both) Plant(C.SungrassPlant);
            if (bushes == 1 || both) Plant(C.BlandfruitBush);
            return;
        }
        var grass = TerrainPatch.Create(r.Width - 2, r.Height - 2, 0.5f, 0, _random);
        int index = 0;
        for (int y = r.InnerTop; y <= r.InnerBottom; y++)
        for (int x = r.InnerLeft; x <= r.InnerRight; x++)
            Set(new(x, y), grass[index++] ? HighGrass : Grass);
        Plant(C.StarflowerPlant);
        Plant(C.SeedPod);
        Plant(C.DewCatcher);
        Plant(_random.NextInt(2) == 0 ? C.SeedPod : C.DewCatcher);
    }

    private void PaintHoard(DungeonRoom r)
    {
        Inset(r, 1, Empty);
        var trap = _random.NextInt(2) == 0 ? SewerTrapType.Rockfall : SewerTrapType.PoisonDart;
        int count = (r.Width - 2) * (r.Height - 2) / 2;
        var used = new HashSet<GridPoint>();
        for (int i = 0; i < count; i++)
        {
            var point = SampleFree(r, 1, used.Add);
            int amount = _random.IntRange(30 + _options.Depth * 10, 60 + _options.Depth * 20);
            Reserve(point, C.GoldPile, (int)MathF.Floor(amount * (8f / count) + 0.5f));
        }
        for (int x = r.Left; x <= r.Right; x++)
        for (int y = r.Top; y <= r.Bottom; y++)
            if (_random.NextInt(2) == 0 && r.ContainsInterior(x, y))
                AddTrap(Cell(new(x, y)), trap, true);
    }
}
