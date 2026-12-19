// GPL-3.0-or-later. Shattered Pixel Dungeon 4.0.3 (0fbf411d), RegularPainter, SewerPainter and SewerLevel.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.grid.TerrainType;

namespace MyShatteredPixelDungeon.scripts.world.generation;

public sealed partial class SewerPainter
{
    private int[] Neighbors() => [-Width - 1, -Width, -Width + 1, -1, 1, Width - 1, Width, Width + 1];

    private IEnumerable<int> EligibleCells(TerrainType layer)
    {
        // 共边格按房间顺序参与候选，不能提前按格号排序或去重。
        foreach (int id in _order)
        {
            var room = _rooms[id];
            var style = Style(id);
            if (room.Kind is DungeonRoomKind.Special or DungeonRoomKind.Secret or DungeonRoomKind.MazeTunnel)
            {
                if (_options.Loot == null || style is SewerRoomStyle.CrystalPath or SewerRoomStyle.RatKing) continue;
                if (layer == Trap && style is SewerRoomStyle.Pit or SewerRoomStyle.ToxicGas or SewerRoomStyle.SecretHoard) continue;
                if (layer == Grass && style is SewerRoomStyle.Pit or SewerRoomStyle.MagicalFire) continue;
                if (layer != Trap && style == SewerRoomStyle.SecretRunestone) continue;
            }
            if (layer == Water && style is SewerRoomStyle.WaterBridge or SewerRoomStyle.SewerPipe
                or SewerRoomStyle.DiamondGoo or SewerRoomStyle.WalledGoo or SewerRoomStyle.RatKing) continue;
            if (layer == Grass && style == SewerRoomStyle.RatKing) continue;
            if (layer == Trap && (style == SewerRoomStyle.RatKing
                || (_options.Depth == 1 && room.Kind == DungeonRoomKind.Entrance))) continue;
            for (int x = room.Left; x <= room.Right; x++)
            for (int y = room.Top; y <= room.Bottom; y++)
            {
                int i = x + y * Width;
                if (_map[i] == Empty && !_burned.Contains(i)) yield return i;
            }
        }
    }

    private void PaintEnvironment(IRandomStream rng, int budget)
    {
        var feeling = _options.Feeling;
        float waterFill = _options.Depth == 5 ? 0.50f : feeling == SewerFeeling.Water ? 0.85f : 0.30f;
        var lake = TerrainPatch.Create(Width, Height, waterFill, 5, rng);
        foreach (var cell in EligibleCells(Water))
            if (lake[cell]) _map[cell] = Water;

        Observe(PaintStage.Water);
        float grassFill = _options.Depth == 5 ? 0.20f : feeling == SewerFeeling.Grass ? 0.80f : 0.20f;
        var grass = TerrainPatch.Create(Width, Height, grassFill, 4, rng);
        var occupied = _content.Where(c => c.Kind != RoomContentKind.Plant).Select(c => c.Cell).ToHashSet();
        var offsets = Neighbors();
        var cells = EligibleCells(Grass).Where(cell => grass[cell]).ToArray();
        foreach (int cell in cells)
        {
            int count = 1;
            foreach (int offset in offsets)
                if (grass[cell + offset]) count++;
            _map[cell] = !occupied.Contains(cell) && rng.NextFloat() < count / 12f ? HighGrass : Grass;
        }

        Observe(PaintStage.Grass);
        ScatterTraps(rng, budget);
        Observe(PaintStage.Traps);
        Decorate(rng);
        Observe(PaintStage.Decoration);
    }

    private void ScatterTraps(IRandomStream rng, int requested)
    {
        var candidates = EligibleCells(Trap).ToList();
        int budget = Math.Min(requested, candidates.Count / 5);
        if (budget == 0) return;
        bool Passable(int i) => (TerrainRules.GetBaseFlags(_map[i]) & TerrainFlags.Passable) != 0;
        var open = candidates.Where(i => (Passable(i - Width) || Passable(i + Width))
            && (Passable(i - 1) || Passable(i + 1))).ToList();

        int count = _options.Feeling == SewerFeeling.Traps ? 5 * budget : budget;
        float reveal = 0;
        for (int i = 0; i < count && candidates.Count > 0; i++)
        {
            var kind = RollTrap(rng);
            bool needsSpace = kind is SewerTrapType.WornDart or SewerTrapType.Gateway;
            var pool = needsSpace && open.Count > 0 ? open : candidates;
            int cell = pool[rng.NextInt(pool.Count)];
            candidates.Remove(cell);
            open.Remove(cell);
            open.Remove(cell - Width);
            open.Remove(cell - 1);
            open.Remove(cell + 1);
            open.Remove(cell + Width);
            reveal += _options.TrapRevealChance;
            bool visible = i >= budget || reveal >= 1;
            if (visible) reveal--;
            AddTrap(cell, kind, visible || kind == SewerTrapType.WornDart);
        }
    }

    private SewerTrapType RollTrap(IRandomStream rng)
    {
        if (_options.Depth == 1)
        {
            rng.NextFloat();
            return SewerTrapType.WornDart;
        }
        return rng.NextFloat(25f) switch
        {
            < 4 => SewerTrapType.Chilling, < 8 => SewerTrapType.Shocking,
            < 12 => SewerTrapType.Toxic, < 16 => SewerTrapType.WornDart,
            < 18 => SewerTrapType.Alarm, < 20 => SewerTrapType.Ooze,
            < 21 => SewerTrapType.Confusion, < 22 => SewerTrapType.Flock,
            < 23 => SewerTrapType.Summoning, < 24 => SewerTrapType.Teleportation,
            _ => SewerTrapType.Gateway
        };
    }

    private void AddTrap(int cell, SewerTrapType kind, bool visible, bool active = true)
    {
        _traps[cell] = new(cell, kind, visible, active);
        _map[cell] = !active ? InactiveTrap : visible ? Trap : SecretTrap;
    }

    private void Decorate(IRandomStream rng)
    {
        for (int i = 0; i < _map.Length - Width; i++)
        {
            if (_map[i] != Wall || _map[i + Width] != Water) continue;
            if (i >= Width && _map[i - Width] != Wall) continue;
            if (rng.NextInt(i < Width ? 4 : 2) == 0) _map[i] = WallDeco;
        }
        for (int i = Width + 1; i < _map.Length - Width - 1; i++)
        {
            if (_map[i] != Empty) continue;
            int walls = (_map[i - 1] == Wall ? 1 : 0) + (_map[i + 1] == Wall ? 1 : 0)
                + (_map[i - Width] == Wall ? 1 : 0) + (_map[i + Width] == Wall ? 1 : 0);
            if (rng.NextInt(16) < walls * walls) _map[i] = EmptyDeco;
        }
    }
}
