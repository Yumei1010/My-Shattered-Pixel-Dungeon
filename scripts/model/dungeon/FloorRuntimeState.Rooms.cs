// GPL-3.0-or-later. SPD 4.0.3 (0fbf411d), MagicalFireRoom, ToxicGasRoom, SentryRoom, GardenRoom, SecretGardenRoom.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using System.Collections.Immutable;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.traps;

namespace MyShatteredPixelDungeon.scripts.model.dungeon;

public sealed partial class FloorRuntimeState
{
    internal ImmutableArray<PaintedRoom> Rooms { get; private set; } = [];
    public int? DistantWellCell { get; private set; }
    internal ImmutableArray<int> AlchemyPots { get; private set; } = [];
    internal ImmutableArray<int> Foliage { get; private set; } = [];
    internal ImmutableArray<int> EternalFire { get; private set; } = [];
    internal bool FireExtinguished { get; set; }
    internal int[] GasVents { get; private set; } = [];

    // 静态房间和火线来自初生布局。读档只恢复已改变的状态，不能用当前地形重新推断火线。
    internal void BindRooms(SewerFloorData layout, bool restoring)
    {
        if (layout.Size != Size || layout.Trace == null) return;
        Rooms = layout.Trace.Rooms;
        DistantWellCell = layout.DistantWellCell;
        AlchemyPots = [.. Enumerable.Range(0, Size.Length).Where(c => layout.Terrain[c] == TerrainType.Alchemy)];
        GasVents = layout.Traps.IsDefault ? [] : layout.Traps.Where(t => t.Kind == TrapKind.ToxicVent).Select(t => t.Cell).ToArray();
        var barrier = new List<int>();
        var foliage = new List<int>();
        foreach (var painted in Rooms)
        {
            var r = painted.Bounds;
            bool toxic = painted.Spec.Style == SewerRoomStyle.ToxicGas;
            bool garden = painted.Spec.Style is SewerRoomStyle.Garden or SewerRoomStyle.SecretGarden;
            if (!toxic && !garden && (painted.Spec.Style != SewerRoomStyle.MagicalFire || FireExtinguished)) continue;
            for (int y = r.InnerTop; y <= r.InnerBottom; y++)
            for (int x = r.InnerLeft; x <= r.InnerRight; x++)
            {
                int cell = Size.PointToCell(x, y);
                // 花园范围由房间内壁决定。草被踩平、烧毁或改成水后，原格仍属花园。
                if (garden)
                {
                    foliage.Add(cell);
                    continue;
                }
                if (toxic)
                {
                    if (!restoring) ToxicGas[cell] = 30;
                    continue;
                }
                if (layout.Terrain[cell] != TerrainType.EmptySp) continue;
                bool Front(int dx, int dy) => r.ContainsInterior(x + dx, y + dy) &&
                    layout.Terrain[cell + dx + dy * Size.Width] != TerrainType.EmptySp;
                if (!Front(0, 1) && !Front(0, -1) && !Front(1, 0) && !Front(-1, 0)) continue;
                barrier.Add(cell);
                LiquidFire.TryAdd(cell, 4);
            }
        }
        Foliage = [.. foliage];
        EternalFire = [.. barrier];
        if (!EternalFire.IsEmpty) InvalidateTerrainCache();
    }

    internal void ExtinguishBarrier()
    {
        foreach (int cell in EternalFire) LiquidFire.Remove(cell);
        EternalFire = [];
        FireExtinguished = true;
        InvalidateTerrainCache();
    }

    internal (DungeonRoom Room, float Delay)? SentryZone(int cell)
    {
        var point = Size.CellToPoint(cell);
        foreach (var painted in Rooms)
        {
            var room = painted.Bounds;
            if (painted.Spec.Style != SewerRoomStyle.Sentry || !room.ContainsInterior(point.X, point.Y)) continue;
            int length = point.X == room.InnerLeft || point.X == room.InnerRight ? room.Width : room.Height;
            return (room, 2 * (length - 5) / 3f + .1f);
        }
        return null;
    }
}
