// GPL-3.0-or-later. Shattered Pixel Dungeon 4.0.3 (0fbf411d), SewerLevel and levels/rooms.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.world.generation;

public enum RoomSizeCategory { Normal, Large, Giant }

public readonly record struct SewerRoomSpec(DungeonRoomKind Kind, RoomSizeCategory Category = RoomSizeCategory.Normal,
    SewerRoomStyle Style = SewerRoomStyle.Plain)
{
    // 错误消息也会打印非法组合，不能让 record 的默认格式化再访问 Dimensions。
    public override string ToString() => $"{Kind}/{Category}/{Style}";

    public (int Min, int Max) Dimensions
    {
        get
        {
            if (Kind == DungeonRoomKind.BossArena)
                return (10, 14);
            if (Kind == DungeonRoomKind.Special)
                return Style switch
                {
                    SewerRoomStyle.CrystalVault => (7, 7),
                    SewerRoomStyle.Pit => (6, 9),
                    SewerRoomStyle.Traps => (6, 8),
                    SewerRoomStyle.Pool or SewerRoomStyle.Runestone => (6, 10),
                    SewerRoomStyle.CrystalChoice or SewerRoomStyle.CrystalPath or SewerRoomStyle.MagicalFire
                        or SewerRoomStyle.Sacrifice or SewerRoomStyle.Sentry or SewerRoomStyle.Shop
                        or SewerRoomStyle.ToxicGas => (7, 10),
                    SewerRoomStyle.WeakFloor or SewerRoomStyle.Crypt or SewerRoomStyle.Armory
                        or SewerRoomStyle.Statue or SewerRoomStyle.Garden or SewerRoomStyle.Library
                        or SewerRoomStyle.Storage or SewerRoomStyle.Treasury or SewerRoomStyle.MagicWell
                        or SewerRoomStyle.Laboratory or SewerRoomStyle.DemonSpawner => (5, 10),
                    _ => throw new InvalidOperationException($"Unsupported special room style: {Style}.")
                };
            if (Kind == DungeonRoomKind.Secret)
                return Style switch
                {
                    SewerRoomStyle.RatKing => (7, 7),
                    SewerRoomStyle.SecretMaze => (14, 18),
                    SewerRoomStyle.SecretChestChasm => (8, 9),
                    SewerRoomStyle.SecretSummoning => (5, 8),
                    SewerRoomStyle.SecretLibrary => (7, 10),
                    SewerRoomStyle.SecretLarder => (6, 10),
                    SewerRoomStyle.SecretGarden or SewerRoomStyle.SecretLaboratory or SewerRoomStyle.SecretWell
                        or SewerRoomStyle.SecretRunestone or SewerRoomStyle.SecretArtillery
                        or SewerRoomStyle.SecretHoneypot or SewerRoomStyle.SecretHoard => (5, 10),
                    _ => throw new InvalidOperationException($"Unsupported secret room style: {Style}.")
                };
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

    public int DoorInset => Style is SewerRoomStyle.SewerPipe or SewerRoomStyle.SecretWell ? 2 : 1;

    public int MinimumLinks => Kind is DungeonRoomKind.Standard or DungeonRoomKind.Entrance
        or DungeonRoomKind.Exit or DungeonRoomKind.BossArena or DungeonRoomKind.Special or DungeonRoomKind.Secret ? 1 : 2;

    public int MaxConnections => Kind switch
    {
        DungeonRoomKind.Special or DungeonRoomKind.Secret => 1,
        DungeonRoomKind.MazeTunnel => 2,
        _ => 16
    };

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
        if ((Style == SewerRoomStyle.DemonSpawner && other.Kind == DungeonRoomKind.Exit)
            || (other.Style == SewerRoomStyle.DemonSpawner && Kind == DungeonRoomKind.Exit))
            return false;
        return true;
    }

    public bool HasRestrictedDoors => Style is SewerRoomStyle.Sentry or SewerRoomStyle.CrystalPath;

    public bool AllowsDoorAt(DungeonRoom room, GridPoint point)
    {
        if (Style == SewerRoomStyle.CrystalPath)
        {
            int dx = point.X - room.Left, dy = point.Y - room.Top;
            return Math.Abs(2 * dx - room.Width + 1) < 2 || Math.Abs(2 * dy - room.Height + 1) < 2;
        }
        if (Style == SewerRoomStyle.Sentry)
        {
            // SentryRoom.canConnect：奇数尺寸房间禁止门开在正中线，避免哨兵直接封死入口。
            if (room.Width % 2 == 1 && point.X == room.Center.X) return false;
            if (room.Height % 2 == 1 && point.Y == room.Center.Y) return false;
        }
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
