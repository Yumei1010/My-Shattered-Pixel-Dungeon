// SPD 4.0.3 (0fbf411d), sprites/GooSprite.updateEmitters. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.mechanics;
using MyShatteredPixelDungeon.scripts.world.visibility;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public static class GooTelegraph
{
    // 预警和释放共用双向弹道。按快照计算，避免每帧重建视野或对隔墙格误报。
    public static IEnumerable<int> Cells(DungeonViewSnapshot snapshot, int source, int radius)
    {
        var size = snapshot.Size;
        if (radius is < 1 or > 2 || !size.ContainsCell(source) || !snapshot.Visible[source]) yield break;
        var blocking = TerrainRules.BuildLosBlockingMask(TerrainRules.BuildFlagMap(size, snapshot.Terrain.AsSpan()));
        var sight = ShadowCaster.CastShadow(size, source, blocking, 8);
        var center = size.CellToPoint(source);
        const BallisticaFlags flags = BallisticaFlags.StopTarget | BallisticaFlags.StopSolid | BallisticaFlags.IgnoreSoftSolid;
        bool Reaches(int from, int to) =>
            Ballistica.Cast(size, snapshot.Terrain.AsSpan(), [], from, to, flags).CollisionPos == to;

        for (int y = center.Y - radius; y <= center.Y + radius; y++)
        for (int x = center.X - radius; x <= center.X + radius; x++)
        {
            if (!size.ContainsPoint(x, y)) continue;
            int cell = size.PointToCell(x, y);
            if (sight[cell] && snapshot.Visible[cell] && Reaches(source, cell) && Reaches(cell, source))
                yield return cell;
        }
    }
}
