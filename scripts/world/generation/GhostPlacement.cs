// GPL-3.0-or-later. SPD 4.0.3 (0fbf411d), Ghost.interact/process/complete.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.generation.SewerFloorGenerator;
using C = MyShatteredPixelDungeon.scripts.world.generation.RoomContentKind;

namespace MyShatteredPixelDungeon.scripts.world.generation;

public enum GhostTarget { FetidRat, GnollTrickster, GreatCrab }

public sealed class GhostPlacement
{
    public int Depth { get; }
    public int Cell { get; }
    public GhostTarget Target => (GhostTarget)(Depth - 2);
    public int? TargetCell { get; private set; }
    public bool Processed { get; private set; }
    public PrizeResponse? Armor { get; private set; }
    public PrizeResponse? Weapon { get; private set; }
    public bool Completed => Processed && Armor is null;

    internal GhostPlacement(int depth, int cell, PrizeResponse armor, PrizeResponse weapon) =>
        (Depth, Cell, Armor, Weapon) = (depth, cell, armor, weapon);

    public bool TryStart(int depth, PaintedSewerFloor floor, IReadOnlySet<int> occupied,
        ReadOnlySpan<bool> visible, IRandomStream rng)
    {
        if (depth != Depth || TargetCell.HasValue || Processed) return false;
        TargetCell = FindTargetCell(floor.Base.Frame.Size, floor.Base.ExitCell, floor.Rooms,
            floor.Terrain.AsSpan(), visible, cell => cell == Cell || occupied.Contains(cell), HasPlant, rng);
        return TargetCell.HasValue;

        bool HasPlant(int cell)
        {
            foreach (var slot in floor.Content)
                if (slot.Cell == cell && slot.Kind is C.Plant or C.SungrassPlant or C.StarflowerPlant
                    or C.BlandfruitBush or C.DewCatcher or C.SeedPod) return true;
            return false;
        }
    }

    internal static MobKind KindForDepth(int depth) => depth switch
    {
        2 => MobKind.FetidRat,
        3 => MobKind.GnollTrickster,
        4 => MobKind.GreatCrab,
        _ => throw new ArgumentOutOfRangeException(nameof(depth))
    };

    internal static int? FindTargetCell(GridSize size, int exit, IEnumerable<PaintedRoom> source,
        ReadOnlySpan<TerrainType> terrain, ReadOnlySpan<bool> visible, Func<int, bool> occupied,
        Func<int, bool> hasPlant, IRandomStream rng)
    {
        if (visible.Length != size.Length) throw new ArgumentException("Invalid visibility size.", nameof(visible));
        var rooms = source.ToList();
        if (!rooms.Any(Standard)) return null;
        var flags = TerrainRules.BuildFlagMap(size, terrain);
        var open = TerrainRules.BuildOpenSpaceMask(size, flags);
        for (int i = 0; i < 30; i++)
        {
            ShufflePlacement(rooms, rng);
            var room = rooms.First(Standard);
            if (room.Bounds.Kind == DungeonRoomKind.Entrance) continue;
            int cell = PickCell(room.Bounds, size, rng);
            if (cell == exit || visible[cell] || occupied(cell) || !open[cell]) continue;
            if (room.Spec.Style == SewerRoomStyle.Plants && hasPlant(cell)) continue;
            // 水桥按绘制时的桥区判定。缺少几何信息时才退回地形判断。
            if (room.Spec.Style == SewerRoomStyle.WaterBridge && !OutsideBridge(room, cell, size.Width)) continue;
            if (!AllowsActor(room, terrain[cell], flags[cell], checkBridgeTerrain: room.BridgeSpace is null)) continue;
            return cell;
        }
        return null;
    }

    public bool Process(int depth, GhostTarget target)
    {
        if (depth != Depth || target != Target || !TargetCell.HasValue || Processed) return false;
        TargetCell = null;
        Processed = true;
        return true;
    }

    public PrizeResponse? Claim(bool armor)
    {
        if (!Processed || Completed) return null;
        var prize = armor ? Armor : Weapon;
        Armor = Weapon = null;
        return prize;
    }
}
