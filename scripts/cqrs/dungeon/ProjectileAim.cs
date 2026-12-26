// SPD 4.0.3 (0fbf411d), QuickSlotButton.autoAim, InventoryPane, Hero.checkVisibleMobs. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.mechanics;

namespace MyShatteredPixelDungeon.scripts.cqrs.dungeon;

// 预览只用当前投影。真正的碰撞仍由投掷命令按完整楼层结算。
public sealed class ProjectileAim(DungeonViewSnapshot snapshot, BallisticaFlags collision = BallisticaFlags.Projectile,
    int projectingRange = 0, bool wand = false)
{
    private readonly bool[] _occupied = Occupied(snapshot);

    private static bool[] Occupied(DungeonViewSnapshot snap)
    {
        var cells = new bool[snap.Size.Length];
        foreach (var mob in snap.VisibleMobs) cells[mob.Cell] = true;
        return cells;
    }

    public bool HasActor(int cell) => _occupied[cell];

    public BallisticaResult Trace(int cell)
    {
        var snap = snapshot;
        var barriers = snap.VisibleEternalFire.AsSpan();
        var flags = projectingRange == 0 ? collision : WeaponModifierRules.ProjectileFlags(
            projectingRange, snap.Size.ChebyshevDistance(snap.Hero.Cell, cell), _occupied[cell],
            barriers.Contains(cell) ? TerrainFlags.None : TerrainRules.GetCellFlags(snap.Size, snap.Terrain[cell], cell));
        if (wand && flags == BallisticaFlags.StopTarget && !snap.Visible[cell]) flags = BallisticaFlags.Projectile;
        return Ballistica.Cast(snap.Size, snap.Terrain.AsSpan(), _occupied, snap.Hero.Cell, cell, flags, barriers);
    }

    public int? Find(int target) => Find(snapshot.Size, target, cell => Trace(cell).CollisionPos);

    // 先试直射，再按格号检查目标周围两格，候选格本身无需可通行。
    public static int? Find(GridSize size, int target, Func<int, int> collisionCell)
    {
        var p = size.CellToPoint(target);
        if (collisionCell(target) == target) return target;
        for (int y = Math.Max(0, p.Y - 2); y <= Math.Min(size.Height - 1, p.Y + 2); y++)
        for (int x = Math.Max(0, p.X - 2); x <= Math.Min(size.Width - 1, p.X + 2); x++)
        {
            int cell = size.PointToCell(x, y);
            if (cell != target && collisionCell(cell) == target) return cell;
        }
        return null;
    }
}
