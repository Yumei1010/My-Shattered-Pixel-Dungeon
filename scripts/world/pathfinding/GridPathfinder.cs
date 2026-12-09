/*
 * Ported from Shattered Pixel Dungeon (fixed commit 0fbf411d7e785c4cd99e2459d5361e2c534d65f6):
 *   SPD-classes/src/main/java/com/watabou/utils/PathFinder.java (blob 7a502d2825838470e43e511e7be3f15f603f0392)
 *
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * Licensed under GNU General Public License v3.0 or later (GPL-3.0-or-later).
 */

using System.Collections.Immutable;
using MyShatteredPixelDungeon.scripts.world.grid;

namespace MyShatteredPixelDungeon.scripts.world.pathfinding;

/// <summary>
/// 无静态共享工作区的反向 BFS 单目标寻路器，严格保留原版方向扫描与等长路径打破平局次序。
/// </summary>
public sealed class GridPathfinder
{
    public const int UnreachableDistance = int.MaxValue;

    // 与原版 PathFinder.dir 一致：先正交（左、右、上、下）后对角（左上、右上、左下、右下）。
    private static readonly (int Dx, int Dy)[] DownhillDirections =
    [
        (-1, 0),
        (1, 0),
        (0, -1),
        (0, 1),
        (-1, -1),
        (1, -1),
        (-1, 1),
        (1, 1)
    ];

    // 与原版 PathFinder.dirLR 一致，按左列/中列/右列顺序扩展以防止左右跨行。
    private static readonly (int Dx, int Dy)[] BfsDirections =
    [
        (-1, -1),
        (-1, 0),
        (-1, 1),
        (0, -1),
        (0, 1),
        (1, -1),
        (1, 0),
        (1, 1)
    ];

    public PathResult FindPath(GridSize size, int from, int to, ReadOnlySpan<bool> passable)
    {
        ValidateInputs(size, from, to, passable);

        if (from == to)
            return PathResult.AlreadyAtTarget;

        var distance = new int[size.Length];
        if (!TryBuildTargetedDistanceMap(size, from, to, passable, distance))
            return PathResult.Unreachable;

        var steps = ImmutableArray.CreateBuilder<int>();
        var current = from;
        var width = size.Width;
        var height = size.Height;

        do
        {
            var cx = current % width;
            var cy = current / width;
            var minD = distance[current];
            var nextCell = current;

            for (var i = 0; i < DownhillDirections.Length; i++)
            {
                var (dx, dy) = DownhillDirections[i];
                var nx = cx + dx;
                var ny = cy + dy;
                if ((uint)nx >= (uint)width || (uint)ny >= (uint)height)
                    continue;

                var neighbor = nx + ny * width;
                var candidateD = distance[neighbor];
                if (candidateD < minD)
                {
                    minD = candidateD;
                    nextCell = neighbor;
                }
            }

            if (nextCell == current)
                return PathResult.Unreachable;

            current = nextCell;
            steps.Add(current);
        }
        while (current != to);

        return PathResult.Found(steps.ToImmutable());
    }

    public int? GetStep(GridSize size, int from, int to, ReadOnlySpan<bool> passable)
    {
        ValidateInputs(size, from, to, passable);

        if (from == to)
            return null;

        var distance = new int[size.Length];
        if (!TryBuildTargetedDistanceMap(size, from, to, passable, distance))
            return null;

        var width = size.Width;
        var height = size.Height;
        var fx = from % width;
        var fy = from / width;
        var minD = distance[from];
        var best = from;

        for (var i = 0; i < DownhillDirections.Length; i++)
        {
            var (dx, dy) = DownhillDirections[i];
            var nx = fx + dx;
            var ny = fy + dy;
            if ((uint)nx >= (uint)width || (uint)ny >= (uint)height)
                continue;

            var neighbor = nx + ny * width;
            var candidateD = distance[neighbor];
            if (candidateD < minD)
            {
                minD = candidateD;
                best = neighbor;
            }
        }

        return best == from ? null : best;
    }

    public ImmutableArray<int> BuildDistanceMap(
        GridSize size,
        int target,
        ReadOnlySpan<bool> passable,
        int limit = int.MaxValue)
    {
        ValidateSizeAndMask(size, passable);
        if (!size.ContainsCell(target))
            throw new ArgumentOutOfRangeException(nameof(target), target, $"Target cell must be in [0, {size.Length - 1}].");
        if (limit < 0)
            throw new ArgumentOutOfRangeException(nameof(limit), limit, "Distance limit must be non-negative.");

        var distance = new int[size.Length];
        Array.Fill(distance, UnreachableDistance);

        var queue = new int[size.Length];
        var head = 0;
        var tail = 0;
        var width = size.Width;
        var height = size.Height;

        queue[tail++] = target;
        distance[target] = 0;

        while (head < tail)
        {
            var step = queue[head++];
            var nextDistance = distance[step] + 1;
            if (nextDistance > limit)
                break;

            var sx = step % width;
            var sy = step / width;
            var start = sx == 0 ? 3 : 0;
            var end = sx == width - 1 ? 3 : 0;

            for (var i = start; i < BfsDirections.Length - end; i++)
            {
                var (dx, dy) = BfsDirections[i];
                var ny = sy + dy;
                if ((uint)ny >= (uint)height)
                    continue;

                var neighbor = (sx + dx) + ny * width;
                if (passable[neighbor] && distance[neighbor] > nextDistance)
                {
                    distance[neighbor] = nextDistance;
                    queue[tail++] = neighbor;
                }
            }
        }

        return [.. distance];
    }

    private static bool TryBuildTargetedDistanceMap(
        GridSize size,
        int from,
        int to,
        ReadOnlySpan<bool> passable,
        int[] distance)
    {
        Array.Fill(distance, UnreachableDistance);

        var queue = new int[size.Length];
        var head = 0;
        var tail = 0;
        var width = size.Width;
        var height = size.Height;

        queue[tail++] = to;
        distance[to] = 0;

        var pathFound = false;

        while (head < tail)
        {
            var step = queue[head++];
            if (step == from)
            {
                pathFound = true;
                break;
            }

            var nextDistance = distance[step] + 1;
            var sx = step % width;
            var sy = step / width;
            var start = sx == 0 ? 3 : 0;
            var end = sx == width - 1 ? 3 : 0;

            for (var i = start; i < BfsDirections.Length - end; i++)
            {
                var (dx, dy) = BfsDirections[i];
                var ny = sy + dy;
                if ((uint)ny >= (uint)height)
                    continue;

                var neighbor = (sx + dx) + ny * width;
                // distance[neighbor] > nextDistance 防止 from 被重复入队（避免原版全可通探针的队列数组越界），
                // 同时保留“from 即使 passable=false 也可作为终点被到达”的底层语义。
                if (distance[neighbor] > nextDistance && (neighbor == from || passable[neighbor]))
                {
                    distance[neighbor] = nextDistance;
                    queue[tail++] = neighbor;
                }
            }
        }

        return pathFound;
    }

    private static void ValidateInputs(GridSize size, int from, int to, ReadOnlySpan<bool> passable)
    {
        ValidateSizeAndMask(size, passable);

        if (!size.ContainsCell(from))
            throw new ArgumentOutOfRangeException(nameof(from), from, $"Start cell must be in [0, {size.Length - 1}].");
        if (!size.ContainsCell(to))
            throw new ArgumentOutOfRangeException(nameof(to), to, $"Target cell must be in [0, {size.Length - 1}].");
    }

    private static void ValidateSizeAndMask(GridSize size, ReadOnlySpan<bool> passable)
    {
        if (!size.IsValid)
            throw new ArgumentException("GridSize must have positive width and height.", nameof(size));
        if (passable.Length != size.Length)
            throw new ArgumentException($"Passable mask length ({passable.Length}) must equal grid length ({size.Length}).", nameof(passable));
    }
}
