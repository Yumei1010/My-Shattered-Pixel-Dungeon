// GPL-3.0-or-later. Shattered Pixel Dungeon 4.0.3 (0fbf411d), SewerLevel and levels/rooms.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.world.generation;

public enum RoomSizeCategory { Normal, Large, Giant }

public readonly record struct SewerRoomSpec(DungeonRoomKind Kind, RoomSizeCategory Category = RoomSizeCategory.Normal,
    SewerRoomStyle Style = SewerRoomStyle.Plain)
{
    public (int Min, int Max) Dimensions
    {
        get
        {
            if (Kind == DungeonRoomKind.BossArena)
                return (10, 14);
            if (Kind == DungeonRoomKind.Secret && Style == SewerRoomStyle.RatKing)
                return (7, 7);
            if (Kind is not (DungeonRoomKind.Standard or DungeonRoomKind.Entrance or DungeonRoomKind.Exit))
                return (Kind, Category, Style) switch
                {
                    (DungeonRoomKind.RingTunnel or DungeonRoomKind.RingBridge, RoomSizeCategory.Normal, SewerRoomStyle.Plain) => (5, 10),
                    (DungeonRoomKind.Tunnel or DungeonRoomKind.Bridge or DungeonRoomKind.Walkway or DungeonRoomKind.MazeTunnel, RoomSizeCategory.Normal, SewerRoomStyle.Plain) => (3, 10),
                    _ => throw new InvalidOperationException($"Unsupported sewer room: {Kind}/{Category}/{Style}.")
                };
            var (min, max) = Category switch
            {
                RoomSizeCategory.Normal => (4, 10),
                RoomSizeCategory.Large => (10, 14),
                RoomSizeCategory.Giant => (14, 18),
                _ => throw new ArgumentOutOfRangeException(nameof(Category))
            };
            if (Style == SewerRoomStyle.CircleBasin) return (min + 1, max);
            if (Style == SewerRoomStyle.SewerBossEntrance) return (Math.Max(min, 7), max);
            if (Style == SewerRoomStyle.SewerBossExit) return (Math.Max(min, 8), max);
            int floor = Style switch
            {
                SewerRoomStyle.Plain => Kind == DungeonRoomKind.Standard ? 4 : 5,
                _ when Kind != DungeonRoomKind.Standard => 7,
                SewerRoomStyle.SewerPipe or SewerRoomStyle.Ring or SewerRoomStyle.Aquarium or SewerRoomStyle.Study => 7,
                SewerRoomStyle.Platform => 6,
                SewerRoomStyle.WaterBridge or SewerRoomStyle.RegionDecoPatch or SewerRoomStyle.Plants
                    or SewerRoomStyle.Fissure or SewerRoomStyle.SuspiciousChest => 5,
                _ => 4
            };
            return (Math.Max(min, floor), max);
        }
    }

    public int ConnectionWeight => Kind is DungeonRoomKind.Special or DungeonRoomKind.Secret
        ? 1
        : Category switch
        {
            RoomSizeCategory.Normal => 1,
            RoomSizeCategory.Large => 4,
            RoomSizeCategory.Giant => 9,
            _ => throw new ArgumentOutOfRangeException(nameof(Category))
        };

    public int DoorInset => Style == SewerRoomStyle.SewerPipe ? 2 : 1;

    public int MinimumLinks => Kind is DungeonRoomKind.Standard or DungeonRoomKind.Entrance
        or DungeonRoomKind.Exit or DungeonRoomKind.BossArena or DungeonRoomKind.Special or DungeonRoomKind.Secret ? 1 : 2;

    public int MaxConnections => Kind is DungeonRoomKind.Special or DungeonRoomKind.Secret ? 1 : 16;

    public int StandardCost => Kind is DungeonRoomKind.Standard or DungeonRoomKind.BossArena ? Category switch
    {
        RoomSizeCategory.Normal => 1,
        RoomSizeCategory.Large => 2,
        RoomSizeCategory.Giant => 3,
        _ => throw new ArgumentOutOfRangeException(nameof(Category))
    } : 0;

    public bool CanConnectTo(SewerRoomSpec other)
    {
        if ((Kind, other.Kind) is (DungeonRoomKind.Entrance, DungeonRoomKind.Exit)
            or (DungeonRoomKind.Exit, DungeonRoomKind.Entrance))
            return false;
        if ((Style, other.Style) is (SewerRoomStyle.RatKing, SewerRoomStyle.SewerBossEntrance)
            or (SewerRoomStyle.SewerBossEntrance, SewerRoomStyle.RatKing))
            return false;
        return true;
    }

    public bool Fits(DungeonRoom room)
    {
        var (min, max) = Dimensions;
        var width = (long)room.Right - room.Left + 1;
        var height = (long)room.Bottom - room.Top + 1;
        return room.Kind == Kind && width >= min && width <= max && height >= min && height <= max
            && (Style != SewerRoomStyle.CircleBasin || (width % 2 == 1 && height % 2 == 1));
    }

    public bool TryRollSize(IRandomStream random, int availableWidth, int availableHeight,
        out (int Width, int Height) size)
    {
        var (min, max) = Dimensions;
        size = default;
        if (availableWidth < min || availableHeight < min) return false;

        // 在完整区间取样后裁剪，直接缩小采样区间会改变分布。
        size = (Math.Min(availableWidth, random.NormalIntRange(min, max)),
            Math.Min(availableHeight, random.NormalIntRange(min, max)));
        if (Style == SewerRoomStyle.CircleBasin)
            size = ((size.Width - 1) | 1, (size.Height - 1) | 1);
        return true;
    }
}
