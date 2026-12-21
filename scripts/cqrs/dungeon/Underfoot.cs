using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;

namespace MyShatteredPixelDungeon.scripts.cqrs.dungeon;

public static class Underfoot
{
    public static bool CanTrample(TerrainType terrain, bool plant, string heroClassId) =>
        plant || terrain == TerrainType.HighGrass || terrain == TerrainType.FurrowedGrass && heroClassId != "huntress";

    internal static bool HasPlant(DungeonViewSnapshot snap, int cell) =>
        !snap.KnownPlants.IsDefaultOrEmpty && snap.KnownPlants.Any(p => p.Cell == cell);

    public static HeroIntent? StairAction(DungeonViewSnapshot snap, int cell)
    {
        if (snap.IsFloorLocked || HasPlant(snap, cell) || snap.KnownItems.Any(i => i.Cell == cell && !i.Hidden) ||
            (!snap.KnownHeaps.IsDefaultOrEmpty && snap.KnownHeaps.Any(h => h.Cell == cell))) return null;
        if (cell == snap.ExitCell && snap.Depth < 5) return HeroIntent.Descend();
        if (cell == snap.EntranceCell && (snap.Depth > 1 || snap.Hero.Backpack.Any(i => i.DefinitionId == ItemDefinitionId.Amulet)))
            return HeroIntent.Ascend();
        return null;
    }
}
