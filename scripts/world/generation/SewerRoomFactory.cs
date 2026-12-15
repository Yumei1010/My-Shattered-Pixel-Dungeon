// GPL-3.0-or-later. Shattered Pixel Dungeon 4.0.3 (0fbf411d), RegularLevel and rooms/standard.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using System.Collections.Immutable;
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.generation.SewerRoomStyle;

namespace MyShatteredPixelDungeon.scripts.world.generation;

public enum SewerRoomStyle
{
    Plain, SewerPipe, Ring, WaterBridge, RegionDecoPatch, CircleBasin,
    Plants, Aquarium, Platform, Burned, Fissure, GrassyGrave, Striped, Study, SuspiciousChest, Minefield,
    SewerBossEntrance, SewerBossExit, DiamondGoo, WalledGoo, ThinPillarsGoo, ThickPillarsGoo, RatKing,
    // 23 种原版特殊房（levels/rooms/special/*.java）
    WeakFloor, Crypt, Pool, Armory, Sentry, Statue, CrystalVault, CrystalChoice, Sacrifice,
    Runestone, Garden, Library, Storage, Treasury, MagicWell, ToxicGas, MagicalFire, Traps, CrystalPath,
    Laboratory, Pit, Shop, DemonSpawner,
    // 其余 12 种原版秘密房（levels/rooms/secret/*.java，RatKing 见上）
    SecretGarden, SecretLaboratory, SecretLibrary, SecretLarder, SecretWell, SecretRunestone,
    SecretArtillery, SecretChestChasm, SecretHoneypot, SecretHoard, SecretMaze, SecretSummoning
}

/// <summary>下水道普通层的楼梯、普通房及可选的跨层特殊房与秘密房。房型不在布局重试中重抽。</summary>
public sealed class SewerRoomFactory
{
    private readonly int _depth;
    private readonly bool _largeFloor;
    private readonly ImmutableArray<SewerRoomSpec> _sideRooms;

    public SewerRoomFactory(int depth, bool largeFloor = false, ImmutableArray<SewerRoomSpec> sideRooms = default)
    {
        if (depth is < 1 or > 4)
            throw new ArgumentOutOfRangeException(nameof(depth), "Expected a regular sewer floor (1–4).");
        _depth = depth;
        _largeFloor = largeFloor;
        _sideRooms = sideRooms.IsDefault ? [] : sideRooms;
        foreach (var room in _sideRooms)
        {
            bool supported = room.Kind switch
            {
                DungeonRoomKind.Special => room.Style is Pit or Laboratory
                    || RunSpecialRoomDeckState.EquipSpecials.Contains(room.Style)
                    || RunSpecialRoomDeckState.ConsumableSpecials.Contains(room.Style),
                DungeonRoomKind.Secret => RunSpecialRoomDeckState.AllSecrets.Contains(room.Style),
                _ => false
            };
            if (!supported || room.Category != RoomSizeCategory.Normal)
                throw new ArgumentException($"Invalid sewer side room: {room}.", nameof(sideRooms));
        }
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

        rooms.AddRange(_sideRooms);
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

    /// <summary>按原版 SewerBossLevel.initRooms() 顺序与权重生成第 5 层 Boss 竞技场初始房集合。</summary>
    public static ImmutableArray<SewerRoomSpec> CreateBossRooms(IRandomStream random)
    {
        ArgumentNullException.ThrowIfNull(random);
        var rooms = ImmutableArray.CreateBuilder<SewerRoomSpec>(7);

        // SewerBossEntranceRoom / SewerBossExitRoom 继承 StandardRoom，构造时执行一次 setSizeCat() 抽样。
        random.NextFloat();
        rooms.Add(new(DungeonRoomKind.Entrance, RoomSizeCategory.Normal, SewerBossEntrance));
        random.NextFloat();
        rooms.Add(new(DungeonRoomKind.Exit, RoomSizeCategory.Normal, SewerBossExit));

        // SewerBossLevel.standardRooms(true) == 3，使用 StandardRoom.chances[5] = {16, 8, 8, 4} 且强制 Normal。
        for (var i = 0; i < 3; i++)
        {
            var value = random.NextFloat(36f);
            var style = value switch
            {
                < 16f => SewerPipe,
                < 24f => Ring,
                < 32f => WaterBridge,
                _ => RegionDecoPatch
            };
            _ = RollCategory(random, style, 3);
            _ = RollCategory(random, style, 1);
            rooms.Add(new(DungeonRoomKind.Standard, RoomSizeCategory.Normal, style));
        }

        // GooBossRoom.randomGooRoom()：4 变体等权 + sizeCatProbs() = {0, 1, 0} 抽样一次。
        var gooStyle = random.NextInt(4) switch
        {
            0 => DiamondGoo,
            1 => WalledGoo,
            2 => ThinPillarsGoo,
            _ => ThickPillarsGoo
        };
        random.NextFloat();
        rooms.Add(new(DungeonRoomKind.BossArena, RoomSizeCategory.Large, gooStyle));

        // RatKingRoom 继承 SecretRoom（非 StandardRoom），构造不消耗随机数。
        rooms.Add(new(DungeonRoomKind.Secret, RoomSizeCategory.Normal, RatKing));
        return rooms.ToImmutable();
    }
}
