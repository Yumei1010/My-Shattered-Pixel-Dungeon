// GPL-3.0-or-later. Shattered Pixel Dungeon 4.0.3 (0fbf411d), levels/rooms/{special,secret}.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using MyShatteredPixelDungeon.scripts.world.grid;
using static MyShatteredPixelDungeon.scripts.world.grid.TerrainType;
using S = MyShatteredPixelDungeon.scripts.world.generation.SewerRoomStyle;
using C = MyShatteredPixelDungeon.scripts.world.generation.RoomContentKind;
using B = MyShatteredPixelDungeon.scripts.world.generation.FloorBonusSpawnKind;

namespace MyShatteredPixelDungeon.scripts.world.generation;

public sealed partial class SewerPainter
{
    private readonly List<B> _bonuses = [];

    private bool[,] PaintMaze(DungeonRoom room, GridPoint[] doors)
    {
        var maze = room.Kind == DungeonRoomKind.MazeTunnel
            ? MazeGenerator.GenerateConnection(room, doors, _random)
            : MazeGenerator.Generate(room, doors, _random);
        for (int x = 1; x < room.Width - 1; x++)
        for (int y = 1; y < room.Height - 1; y++)
            Set(new(room.Left + x, room.Top + y), maze[x, y] ? Wall : Empty);
        return maze;
    }

    private void PaintVault(GridPoint center, GridPoint door)
    {
        // Generator 的分类牌堆用独立子流。强化和诅咒在楼层流上，必须先于台座抽取。
        VaultPrize Roll(VaultCategory category)
        {
            int level = 0;
            if (category != VaultCategory.Artifact && _random.NextInt(3) == 0)
                level = _random.NextInt(5) == 0 ? 2 : 1;
            return new(category, level, _random.NextFloat() < 0.3f, false);
        }

        Span<VaultCategory> categories = [VaultCategory.Wand, VaultCategory.Ring, VaultCategory.Artifact];
        for (int i = categories.Length - 1; i > 0; i--)
        {
            int j = _random.NextInt(i + 1);
            (categories[i], categories[j]) = (categories[j], categories[i]);
        }
        var first = Roll(categories[0]);
        var second = Roll(categories[1]);
        ReadOnlySpan<GridPoint> offsets = [new(-1, -1), new(0, -1), new(1, -1), new(1, 0),
            new(1, 1), new(0, 1), new(-1, 1), new(-1, 0)];
        bool NearDoor(GridPoint p) => Math.Abs(p.X - door.X) <= 1 && Math.Abs(p.Y - door.Y) <= 1;
        GridPoint a, b;
        do
        {
            var delta = offsets[_random.NextInt(8)];
            a = new(center.X + delta.X, center.Y + delta.Y);
            b = new(center.X - delta.X, center.Y - delta.Y);
        } while (NearDoor(a) || NearDoor(b));
        Set(a, Pedestal);
        Set(b, Pedestal);
        Reserve(a, C.CrystalChest, vault: first);
        Reserve(b, C.CrystalChest, vault: second with { Mimic = _random.NextFloat() < .1f * (1 + .5f * _options.Trinkets.Skull) * (1 + .5f * _options.Trinkets.Tooth) });
    }

    private void PaintSideRoom(DungeonRoom r, GridPoint door)
    {
        var style = Style(r.Id);
        var parent = _layout.Connections(r.Id).Single();
        var key = Key(parent, r.Id);
        var gate = style switch
        {
            _ when r.Kind == DungeonRoomKind.Secret => PassageKind.SecretDoor,
            S.Armory or S.Crypt or S.CrystalChoice or S.CrystalVault or S.Garden or S.Laboratory
                or S.Library or S.MagicWell or S.Runestone or S.Statue or S.Treasury => PassageKind.LockedDoor,
            S.Pit => PassageKind.CrystalDoor,
            S.Storage => PassageKind.Barricade,
            S.Sacrifice => PassageKind.Empty,
            _ => PassageKind.Door
        };
        _passages[key] = _passages[key] with { Kind = gate };
        if (gate == PassageKind.LockedDoor && style != S.CrystalVault) _bonuses.Add(B.IronKey);
        if (gate == PassageKind.CrystalDoor) _bonuses.Add(B.CrystalKey);
        if (gate == PassageKind.Barricade) _bonuses.Add(B.PotionLiquidFlame);

        Inset(r, 0, Wall);
        Inset(r, 1, EmptySp);
        var axis = new DoorAxis(r, door);
        var entry = axis.At(1, axis.Offset);
        var far = axis.At(axis.Depth - 2, axis.Span / 2);
        var center = r.Center;
        GridPoint Corner() => axis.At(axis.Depth - 2, _random.NextInt(2) == 0 ? 1 : axis.Span - 2);
        void Prize(GridPoint p, C kind = C.SkeletonHeap)
        {
            Set(p, Pedestal);
            Reserve(p, kind);
        }

        switch (style)
        {
            case S.WeakFloor:
                Inset(r, 1, Chasm);
                for (int i = 1; i < axis.Span - 1; i++)
                    Line(axis.At(1, i), axis.At(_random.IntRange(1, axis.Depth - 4), i), EmptySp);
                int offset = _random.NextInt(2) == 0 ? (axis.Horizontal ? 2 : 1) : axis.Span - 2;
                var drop = axis.At(axis.Depth - (door.Y == r.Bottom ? 3 : 2), offset);
                Set(drop, Chasm);
                Reserve(drop, C.DistantWell);
                break;
            case S.Pit:
                Inset(r, 1, Empty);
                Set(Corner(), EmptyWell);
                Reserve(PickCenter(r), C.SkeletonHeap);
                break;
            case S.Crypt:
            case S.Statue:
                Inset(r, 1, Empty);
                int line = axis.Depth - 2;
                Set(axis.At(line, 1), Statue);
                Set(axis.At(line, axis.Span - 2), Statue);
                if (style == S.Statue) Line(axis.At(line, 1), axis.At(line, axis.Span - 2), Statue);
                Reserve(axis.At(line - 1, axis.Along(PickCenter(r))), style == S.Crypt ? C.TombPrize : C.AnimatedStatue);
                break;
            case S.Pool:
                Inset(r, 1, Water);
                Line(axis.At(1, 1), axis.At(1, axis.Span - 2), EmptySp);
                Prize(far, C.Chest);
                for (int i = 0; i < 3; i++) Reserve(TakeFreeCell(r, Water), C.Piranha);
                _bonuses.Add(B.PotionInvisibility);
                break;
            case S.Armory:
                Inset(r, 1, Empty);
                Set(Corner(), Statue);
                Reserve(TakeFreeCell(r, Empty), C.WeaponOrArmor);
                Reserve(TakeFreeCell(r, Empty), C.MissileItem);
                break;
            case S.CrystalChoice:
                PaintCrystalChoice(r, axis);
                break;
            case S.CrystalVault:
                Inset(r, 2, Empty);
                PaintVault(center, door);
                _bonuses.Add(B.CrystalKey);
                _bonuses.Add(B.IronKey);
                break;
            case S.CrystalPath:
                PaintCrystalPath(r, axis);
                break;
            case S.MagicWell:
            case S.SecretWell:
                Inset(r, 1, style == S.SecretWell ? Wall : Empty);
                var well = style == S.SecretWell ? axis.At(axis.Depth - 3, axis.Offset) : PickCenter(r);
                if (style == S.SecretWell)
                {
                    Fill(well.X - 1, well.Y - 1, well.X + 1, well.Y + 1, Chasm);
                    Line(entry, well, Empty);
                }
                Set(well, Well);
                Reserve(well, _random.NextInt(2) == 0 ? C.WellHealth : C.WellAwareness);
                break;
            case S.Garden:
            case S.SecretGarden:
                PaintGarden(r, style == S.SecretGarden);
                break;
            case S.Library:
                Fill(r.InnerLeft, r.InnerTop, r.InnerRight, r.InnerTop, Bookshelf);
                Set(entry, EmptySp);
                Reserve(center, C.Scroll);
                break;
            case S.SecretLibrary:
                Inset(r, 1, Bookshelf);
                FillEllipse(r, 2, EmptySp);
                Line(entry, axis.At((axis.Depth - 3) / 2, axis.Offset), EmptySp);
                Reserve(center, C.Scroll);
                break;
            case S.Laboratory:
            case S.SecretLaboratory:
                var pot = style == S.Laboratory ? Corner() : PickCenter(r);
                Set(pot, Alchemy);
                Reserve(pot, C.AlchemyPot);
                Reserve(TakeFreeCell(r, EmptySp), C.Potion);
                break;
            case S.Storage:
                Reserve(center, C.FoodItem);
                Reserve(far, C.Potion);
                break;
            case S.SecretLarder:
                var bush = PickCenter(r);
                Fill(bush.X - 1, bush.Y - 1, bush.X + 1, bush.Y + 1, Water);
                Set(bush, Grass);
                Reserve(TakeFreeCell(r, EmptySp), C.FoodItem);
                break;
            case S.Treasury:
                Inset(r, 1, Empty);
                Set(PickCenter(r), Statue);
                for (int i = 0; i < 3; i++) Reserve(TakeFreeCell(r, Empty), C.GoldPile);
                break;
            case S.SecretHoard:
                PaintHoard(r);
                break;
            case S.SecretMaze:
                var maze = PaintMaze(r, [door]);
                var target = MazeGenerator.FarthestCell(maze, new(door.X - r.Left, door.Y - r.Top));
                Reserve(new(target.X + r.Left, target.Y + r.Top), C.Chest);
                break;
            case S.SecretChestChasm:
                Inset(r, 1, Chasm);
                foreach (var x in new[] { r.Left, r.Right })
                foreach (var y in new[] { r.Top, r.Bottom })
                {
                    int dx = x == r.Left ? 1 : -1, dy = y == r.Top ? 1 : -1;
                    var keyPoint = new GridPoint(x + dx, y + dy);
                    var chest = new GridPoint(x + 3 * dx, y + 3 * dy);
                    Set(keyPoint, EmptySp);
                    Set(chest, EmptySp);
                    Reserve(keyPoint, C.GoldenKey);
                    Reserve(chest, C.LockedChest);
                }
                _bonuses.Add(B.PotionLevitation);
                break;
            case S.SecretArtillery:
                Set(PickCenter(r), StatueSp);
                Reserve(TakeFreeCell(r, EmptySp), C.MissileItem);
                Reserve(TakeFreeCell(r, EmptySp), C.MissileItem);
                break;
            case S.Sacrifice:
                PaintSacrifice(r, axis);
                break;
            case S.Sentry:
                PaintSentry(r, axis);
                _bonuses.Add(B.PotionHaste);
                break;
            case S.MagicalFire:
            case S.SecretRunestone:
                Inset(r, 1, Empty);
                int divide = axis.Distance(PickCenter(r));
                for (int i = divide; i <= axis.Depth - 2; i++)
                    Line(axis.At(i, 1), axis.At(i, axis.Span - 2),
                        style == S.SecretRunestone && i == divide ? Bookshelf : EmptySp);
                _bonuses.Add(style == S.MagicalFire ? B.PotionFrost : B.PotionLiquidFlame);
                if (style == S.SecretRunestone) Reserve(entry, C.Scroll);
                Reserve(far, C.SkeletonHeap);
                break;
            case S.SecretSummoning:
                float reveal = 0;
                for (int y = r.InnerTop; y <= r.InnerBottom; y++)
                for (int x = r.InnerLeft; x <= r.InnerRight; x++)
                    AddTrap(Cell(new(x, y)), SewerTrapType.Summoning, RevealNext(ref reveal));
                Reserve(PickCenter(r), C.SkeletonHeap);
                break;
            case S.ToxicGas:
                Inset(r, 1, Empty);
                Set(PickCenter(r), Statue);
                for (int i = 0; i < Math.Min(r.Width, r.Height) - 2; i++)
                {
                    var vent = SampleFree(r, 2, p => _map[Cell(p)] == Empty);
                    AddTrap(Cell(vent), SewerTrapType.ToxicVent, true, false);
                }
                Reserve(TakeFreeCell(r, Empty), C.SkeletonHeap);
                _bonuses.Add(B.PotionPurity);
                break;
            case S.Traps:
                if (_random.NextInt(4) == 0)
                    Inset(r, 1, Chasm);
                else
                {
                    var trap = _random.NextInt(3) switch
                    {
                        0 => SewerTrapType.Gripping, 1 => SewerTrapType.Teleportation, _ => SewerTrapType.Flock
                    };
                    for (int i = 1; i < axis.Depth - 2; i++)
                    for (int j = 1; j < axis.Span - 1; j++) AddTrap(Cell(axis.At(i, j)), trap, true);
                    Line(axis.At(axis.Depth - 2, 1), axis.At(axis.Depth - 2, axis.Span - 2), Empty);
                }
                Set(far, _random.NextInt(3) == 0 ? Empty : Pedestal);
                Reserve(far, C.Chest);
                _bonuses.Add(B.PotionLevitation);
                break;
            case S.Runestone:
                Inset(r, 1, Chasm);
                Line(entry, axis.At(2, axis.Offset), EmptySp);
                Inset(r, 2, Empty);
                Reserve(center, C.SkeletonHeap);
                break;
            case S.SecretHoneypot:
                Inset(r, 1, Empty);
                Reserve(center, C.SkeletonHeap);
                break;
            default:
                throw new NotSupportedException($"No sewer side-room painter for {style}.");
        }
    }
}
