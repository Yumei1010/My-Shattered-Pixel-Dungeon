// GPL-3.0-or-later. Shattered Pixel Dungeon 4.0.3 (0fbf411d), RegularLevel and rooms/standard.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using System.Collections.Immutable;
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.generation.SewerRoomStyle;

namespace MyShatteredPixelDungeon.scripts.world.generation;

public enum SewerRoomStyle
{
    Plain, SewerPipe, Ring, WaterBridge, RegionDecoPatch, CircleBasin,
    Plants, Aquarium, Platform, Burned, Fissure, GrassyGrave, Striped, Study, SuspiciousChest, Minefield
}

/// <summary>下水道普通层的楼梯和普通房。楼层特性由上游确定，房型不在布局重试中重抽。</summary>
public sealed class SewerRoomFactory
{
    private readonly int _depth;
    private readonly bool _largeFloor;

    public SewerRoomFactory(int depth, bool largeFloor = false)
    {
        if (depth is < 1 or > 4)
            throw new ArgumentOutOfRangeException(nameof(depth), "Expected a regular sewer floor (1–4).");
        _depth = depth;
        _largeFloor = largeFloor;
    }

    public ImmutableArray<SewerRoomSpec> Create(IRandomStream random)
    {
        ArgumentNullException.ThrowIfNull(random);
        var rooms = ImmutableArray.CreateBuilder<SewerRoomSpec>();
        rooms.Add(Stairs(random, DungeonRoomKind.Entrance, _depth >= 3));
        rooms.Add(Stairs(random, DungeonRoomKind.Exit, _depth >= 2));
        int remaining = RollStandardBudget(random, _largeFloor);
        int rejected = 0;
        while (remaining > 0)
        {
            var style = StandardStyle(random);
            // 构造时先抽一次完整尺寸档，之后才按剩余配额重抽。无可用档时不抽第二次。
            _ = RollCategory(random, style, 3);
            if (RollCategory(random, style, remaining) is not { } category)
            {
                if (++rejected >= 256) throw new InvalidOperationException("Standard room selection exhausted.");
                continue;
            }
            var room = new SewerRoomSpec(DungeonRoomKind.Standard, category, style);
            rooms.Add(room);
            remaining -= room.StandardCost;
        }
        return rooms.ToImmutable();
    }

    private static SewerRoomSpec Stairs(IRandomStream rng, DungeonRoomKind kind, bool expanded)
    {
        var style = rng.NextFloat(expanded ? 10 : 7) switch
        {
            < 4 => WaterBridge, < 7 => RegionDecoPatch, < 9 => Ring, _ => CircleBasin
        };
        rng.NextFloat(); // 楼梯只有一个有效尺寸档，仍执行抽样。
        return new(kind, style is Ring or CircleBasin ? RoomSizeCategory.Large : RoomSizeCategory.Normal, style);
    }

    private SewerRoomStyle StandardStyle(IRandomStream rng)
    {
        ReadOnlySpan<SewerRoomStyle> variants = _depth == 1
            ? [Plants, Platform, Fissure, Striped, Study]
            : [Plants, Aquarium, Platform, Burned, Fissure, GrassyGrave, Striped, Study, SuspiciousChest, Minefield];
        float value = rng.NextFloat(40 + variants.Length);
        return value switch
        {
            < 16 => SewerPipe, < 24 => Ring, < 32 => WaterBridge, < 36 => RegionDecoPatch,
            < 40 => CircleBasin, _ => variants[(int)value - 40]
        };
    }

    private static RoomSizeCategory? RollCategory(IRandomStream rng, SewerRoomStyle style, int remaining)
    {
        var (normal, large, giant) = style switch
        {
            SewerPipe => (3, 2, 1),
            Ring => (9, 3, 1),
            CircleBasin => (0, 3, 1),
            Plants or Aquarium => (3, 1, 0),
            Platform or Fissure => (6, 3, 1),
            Burned or Minefield => (4, 1, 0),
            Striped or Study => (2, 1, 0),
            _ => (1, 0, 0)
        };
        if (remaining < 3) giant = 0;
        if (remaining < 2) large = 0;
        int total = normal + large + giant;
        if (total == 0) return null;
        var value = rng.NextFloat(total);
        if (value < normal) return RoomSizeCategory.Normal;
        return value < normal + large ? RoomSizeCategory.Large : RoomSizeCategory.Giant;
    }

    public static int RollStandardBudget(IRandomStream random, bool largeFloor) =>
        largeFloor ? 9 : random.NextFloat(5f) switch { < 1f => 4, < 4f => 5, _ => 6 };

    public static SewerRoomSpec RollConnector(IRandomStream random) => new(random.NextFloat(26f) switch
    {
        < 20f => DungeonRoomKind.Tunnel,
        < 21f => DungeonRoomKind.Bridge,
        < 23f => DungeonRoomKind.Walkway,
        < 25f => DungeonRoomKind.RingTunnel,
        _ => DungeonRoomKind.RingBridge
    });
}
