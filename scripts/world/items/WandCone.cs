/*
 * Shattered Pixel Dungeon 4.0.3, mechanics/ConeAOE.java,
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
    // 先对弧线采样，再逐条射线求障碍物前的格子。中心射线只提供方向。
    public static HashSet<int> Cells(GridSize size, ReadOnlySpan<TerrainType> terrain, BallisticaResult core,
        int range, float degrees, BallisticaFlags flags)
    {
        var from = size.CellToPoint(core.SourcePos);
        var to = size.CellToPoint(core.CollisionPos);
        var dx = to.X - from.X;
        var dy = to.Y - from.Y;
        const float radians = MathF.PI / 180;
        var direction = (float)Math.Atan2(dy, dx) / radians;
        var radius = Math.Min(range, MathF.Sqrt(dx * dx + dy * dy)) + .5f;
        var ends = new HashSet<int>();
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
                ends.Add(size.PointToCell(Math.Clamp(col, 0, size.Width - 1), Math.Clamp(row, 0, size.Height - 1)));
            }
        }

        var cells = new HashSet<int>();
        foreach (int end in ends)
        {
            var ray = Ballistica.Cast(size, terrain, [], core.SourcePos, end, flags);
            for (var i = 1; i <= ray.Distance; i++) cells.Add(ray.Path[i]);
        }
        return cells;
    }
}
