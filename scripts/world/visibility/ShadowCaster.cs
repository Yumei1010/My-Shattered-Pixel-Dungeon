/*
 * Ported from Shattered Pixel Dungeon (fixed commit 0fbf411d7e785c4cd99e2459d5361e2c534d65f6):
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/mechanics/ShadowCaster.java
 *   (blob 9855a2e7115836eb333b5b5f842ff59944d88c31)
 *
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * Licensed under GNU General Public License v3.0 or later (GPL-3.0-or-later).
 */

using System.Collections.Immutable;
using MyShatteredPixelDungeon.scripts.world.grid;

namespace MyShatteredPixelDungeon.scripts.world.visibility;

/// <summary>
/// 无静态尺寸共享的八象限阴影投射基础算法，严格按原版 rounding 表、距离 2 补角与最大半径 20 裁剪实现。
/// </summary>
public static class ShadowCaster
{
    public const int MaxDistance = 20;

    private static readonly int[][] Rounding = BuildRoundingTable();
    private static readonly int[] Distance2Rounding = BuildDistance2Rounding(Rounding);

    public static ImmutableArray<int> GetRoundingRow(int distance)
    {
        if (distance < 1 || distance > MaxDistance)
            throw new ArgumentOutOfRangeException(nameof(distance), distance, $"Rounding distance must be in [1, {MaxDistance}].");

        return [.. Rounding[distance]];
    }

    public static ImmutableArray<bool> CastShadow(
        GridSize size,
        int sourceCell,
        ReadOnlySpan<bool> blocking,
        int distance)
    {
        ValidateInputs(size, sourceCell, blocking, distance);

        var buffer = new bool[size.Length];
        CastShadowCore(size, sourceCell, blocking, distance, buffer);
        return [.. buffer];
    }

    public static void CastShadow(
        GridSize size,
        int sourceCell,
        ReadOnlySpan<bool> blocking,
        int distance,
        Span<bool> destination)
    {
        ValidateInputs(size, sourceCell, blocking, distance);
        if (destination.Length != size.Length)
        {
            throw new ArgumentException(
                $"Destination FOV buffer length ({destination.Length}) must equal grid length ({size.Length}).",
                nameof(destination));
        }

        CastShadowCore(size, sourceCell, blocking, distance, destination);
    }

    private static void CastShadowCore(
        GridSize size,
        int sourceCell,
        ReadOnlySpan<bool> blocking,
        int distance,
        Span<bool> fieldOfView)
    {
        fieldOfView.Clear();
        fieldOfView[sourceCell] = true;

        var effectiveDistance = Math.Min(distance, MaxDistance);
        if (effectiveDistance == 0)
            return;

        var sourceX = sourceCell % size.Width;
        var sourceY = sourceCell / size.Width;
        var roundingAtDist = effectiveDistance == 2 ? Distance2Rounding : Rounding[effectiveDistance];

        // 顺时针扫描全部 8 个 45° 象限，顺序与原版 ShadowCaster.castShadow 完全一致。
        ScanOctant(effectiveDistance, roundingAtDist, fieldOfView, blocking, 1, sourceX, sourceY, size.Width, size.Height, 0.0, 1.0, +1, -1, false);
        ScanOctant(effectiveDistance, roundingAtDist, fieldOfView, blocking, 1, sourceX, sourceY, size.Width, size.Height, 0.0, 1.0, -1, +1, true);
        ScanOctant(effectiveDistance, roundingAtDist, fieldOfView, blocking, 1, sourceX, sourceY, size.Width, size.Height, 0.0, 1.0, +1, +1, true);
        ScanOctant(effectiveDistance, roundingAtDist, fieldOfView, blocking, 1, sourceX, sourceY, size.Width, size.Height, 0.0, 1.0, +1, +1, false);
        ScanOctant(effectiveDistance, roundingAtDist, fieldOfView, blocking, 1, sourceX, sourceY, size.Width, size.Height, 0.0, 1.0, -1, +1, false);
        ScanOctant(effectiveDistance, roundingAtDist, fieldOfView, blocking, 1, sourceX, sourceY, size.Width, size.Height, 0.0, 1.0, +1, -1, true);
        ScanOctant(effectiveDistance, roundingAtDist, fieldOfView, blocking, 1, sourceX, sourceY, size.Width, size.Height, 0.0, 1.0, -1, -1, true);
        ScanOctant(effectiveDistance, roundingAtDist, fieldOfView, blocking, 1, sourceX, sourceY, size.Width, size.Height, 0.0, 1.0, -1, -1, false);
    }

    private static void ScanOctant(
        int distance,
        int[] roundingAtDist,
        Span<bool> fov,
        ReadOnlySpan<bool> blocking,
        int row,
        int sourceX,
        int sourceY,
        int width,
        int height,
        double lSlope,
        double rSlope,
        int mX,
        int mY,
        bool mXY)
    {
        var inBlocking = false;

        for (; row <= distance; row++)
        {
            if (rSlope < lSlope)
                return;

            var start = lSlope == 0.0
                ? 0
                : (int)Math.Floor((row - 0.5) * lSlope + 0.499);

            var end = rSlope == 1.0
                ? roundingAtDist[row]
                : Math.Min(roundingAtDist[row], (int)Math.Ceiling((row + 0.5) * rSlope - 0.499));

            for (var col = start; col <= end; col++)
            {
                if (col == end && inBlocking && (int)Math.Ceiling((row - 0.5) * rSlope - 0.499) != end)
                    break;

                var cx = mXY ? sourceX + mY * row : sourceX + mX * col;
                var cy = mXY ? sourceY + mX * col : sourceY + mY * row;
                if ((uint)cx >= (uint)width || (uint)cy >= (uint)height)
                    break;

                var cell = cx + cy * width;
                fov[cell] = true;

                if (blocking[cell])
                {
                    if (!inBlocking)
                    {
                        inBlocking = true;
                        if (col != start)
                        {
                            ScanOctant(
                                distance,
                                roundingAtDist,
                                fov,
                                blocking,
                                row + 1,
                                sourceX,
                                sourceY,
                                width,
                                height,
                                lSlope,
                                (col - 0.5) / (row + 0.5),
                                mX,
                                mY,
                                mXY);
                        }
                    }
                }
                else
                {
                    if (inBlocking)
                    {
                        inBlocking = false;
                        lSlope = (col - 0.5) / (row - 0.5);
                    }
                }
            }

            if (inBlocking)
                return;
        }
    }

    private static void ValidateInputs(GridSize size, int sourceCell, ReadOnlySpan<bool> blocking, int distance)
    {
        if (!size.IsValid)
            throw new ArgumentException("GridSize must have positive width and height.", nameof(size));
        if (blocking.Length != size.Length)
            throw new ArgumentException($"Blocking mask length ({blocking.Length}) must equal grid length ({size.Length}).", nameof(blocking));
        if (!size.ContainsCell(sourceCell))
            throw new ArgumentOutOfRangeException(nameof(sourceCell), sourceCell, $"Source cell must be in [0, {size.Length - 1}].");
        if (distance < 0)
            throw new ArgumentOutOfRangeException(nameof(distance), distance, "FOV distance must be non-negative.");
    }

    private static int[][] BuildRoundingTable()
    {
        var table = new int[MaxDistance + 1][];
        for (var i = 1; i <= MaxDistance; i++)
        {
            table[i] = new int[i + 1];
            for (var j = 1; j <= i; j++)
            {
                // 与 Java Math.round(double) 对齐（半数向正无穷舍入，而非 C# 默认 ToEven）。
                var raw = i * Math.Cos(Math.Asin(j / (i + 0.5d)));
                var javaRounded = (int)Math.Floor(raw + 0.5d);
                table[i][j] = Math.Min(j, javaRounded);
            }
        }
        return table;
    }

    private static int[] BuildDistance2Rounding(int[][] table)
    {
        var d2 = (int[])table[2].Clone();
        d2[2] = 2;
        return d2;
    }
}
