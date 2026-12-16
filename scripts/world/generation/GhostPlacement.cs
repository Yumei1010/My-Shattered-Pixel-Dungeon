// GPL-3.0-or-later. SPD 4.0.3 (0fbf411d), Ghost.interact/process/complete.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.generation.SewerFloorGenerator;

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
        var size = floor.Base.Frame.Size;
        if (visible.Length != size.Length) throw new ArgumentException("Invalid visibility size.", nameof(visible));
        var flags = TerrainRules.BuildFlagMap(size, floor.Terrain.AsSpan());
        var open = TerrainRules.BuildOpenSpaceMask(size, flags);
        var rooms = floor.Rooms.ToList();
        for (int i = 0; i < 30; i++)
        {
            ShufflePlacement(rooms, rng);
            var room = rooms.First(Standard);
            if (room.Bounds.Kind == DungeonRoomKind.Entrance) continue;
            int cell = PickCell(room.Bounds, size, rng);
            if (cell == Cell || cell == floor.Base.ExitCell || visible[cell] || occupied.Contains(cell) ||
                !open[cell] || !AllowsActor(room, floor.Terrain[cell], flags[cell])) continue;
            TargetCell = cell;
            return true;
        }
        return false;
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
