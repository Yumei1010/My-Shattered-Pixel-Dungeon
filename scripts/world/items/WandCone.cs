/*
 * Shattered Pixel Dungeon 4.0.3, mechanics/ConeAOE.java, items/potions/exotic/PotionOfDragonsBreath.java,
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.mechanics;

namespace MyShatteredPixelDungeon.scripts.world.items;

public readonly record struct WandAim(int Range, int Degrees = 0, BallisticaFlags RayFlags = BallisticaFlags.WontStop)
{
    public static WandAim Fireblast(int cost) => new(WandAndRingRules.ComputeFireblastRange(cost), 30 + 20 * cost,
        BallisticaFlags.StopTarget | BallisticaFlags.StopSolid | BallisticaFlags.IgnoreSoftSolid);

    public static WandAim Regrowth(int cost) => new(2 + 2 * cost, 20 + 10 * cost, BallisticaFlags.StopSolid | BallisticaFlags.StopTarget);

    public HashSet<int> Area(GridSize size, ReadOnlySpan<TerrainType> terrain, BallisticaResult core) =>
        WandCone.Cells(size, terrain, core, Range, Degrees, RayFlags);

    public ReadOnlySpan<int> Path(BallisticaResult trace)
    {
        var path = trace.SubPathToCollision();
        return Range > 0 && Range < path.Length ? path[..(Range + 1)] : path;
    }
}

public static class WandCone
{
    public static HashSet<int> Cells(GridSize size, ReadOnlySpan<TerrainType> terrain, BallisticaResult core,
        int range, float degrees, BallisticaFlags flags, List<BallisticaResult>? outerPaths = null) =>
        Collect(size, terrain, core.SourcePos, core.CollisionPos, range, degrees, flags, null, outerPaths);

    public static HashSet<int> DragonsBreath(GridSize size, ReadOnlySpan<TerrainType> terrain, int source,
        int target, out int impact, List<int>? outerRays = null)
    {
        const int range = 6;
        var core = Ballistica.Cast(size, terrain, [], source, target, BallisticaFlags.WontStop);
        // 原版 insideMap 不含地图最外圈。中央弹道独立穿过障碍，飞到半程时才点火。
        int end = core.Distance;
        if (end > 0 && !size.IsInteriorCell(core.Path[end])) end--;
        impact = core.Path[Math.Min(range, end) / 2];
        return Collect(size, terrain, source, core.Path[end], range, 60,
            BallisticaFlags.StopSolid | BallisticaFlags.StopTarget | BallisticaFlags.IgnoreSoftSolid, outerRays);
    }

    // 先对弧线采样，再逐条射线求障碍物前的格子。内圈只补齐效果范围，不发射粒子。
    private static HashSet<int> Collect(GridSize size, ReadOnlySpan<TerrainType> terrain, int source,
        int target, int range, float degrees, BallisticaFlags flags, List<int>? outerRays,
        List<BallisticaResult>? outerPaths = null)
    {
        var from = size.CellToPoint(source);
        var to = size.CellToPoint(target);
        var dx = to.X - from.X;
        var dy = to.Y - from.Y;
        const float radians = MathF.PI / 180;
        var direction = (float)Math.Atan2(dy, dx) / radians;
        var radius = Math.Min(range, MathF.Sqrt(dx * dx + dy * dy)) + .5f;
        var ends = new HashSet<int>();
        var outer = outerRays == null && outerPaths == null ? null : new HashSet<int>();
        for (var angle = direction + degrees / 2; angle >= direction - degrees / 2; angle -= .5f)
        {
            var x = (float)Math.Cos(angle * radians);
            var y = (float)Math.Sin(angle * radians);
            AddRay(radius);
            if (radius >= 4) AddRay(radius - 1);

            void AddRay(float distance)
            {
                var px = from.X + .5f + x * distance;
                var py = from.Y + .5f + y * distance;
                var col = (int)MathF.Floor(px + (px < from.X + .5f ? .5f : -.5f));
                var row = (int)MathF.Floor(py + (py < from.Y + .5f ? .5f : -.5f));
                int cell = size.PointToCell(Math.Clamp(col, 0, size.Width - 1), Math.Clamp(row, 0, size.Height - 1));
                ends.Add(cell);
                if (distance == radius) outer?.Add(cell);
            }
        }

        var cells = new HashSet<int>();
        foreach (int end in ends)
        {
            var ray = Ballistica.Cast(size, terrain, [], source, end, flags);
            if (outer?.Contains(end) == true)
            {
                outerRays?.Add(ray.CollisionPos);
                outerPaths?.Add(ray);
            }
            for (var i = 1; i <= ray.Distance; i++) cells.Add(ray.Path[i]);
        }
        return cells;
    }
}
