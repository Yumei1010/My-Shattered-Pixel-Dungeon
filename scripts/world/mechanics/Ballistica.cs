/*
 * Ported from Shattered Pixel Dungeon (fixed commit 0fbf411d7e785c4cd99e2459d5361e2c534d65f6):
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/mechanics/Ballistica.java
 *
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * Licensed under GNU General Public License v3.0 or later (GPL-3.0-or-later).
 */

using System.Collections.Immutable;
using MyShatteredPixelDungeon.scripts.world.grid;

namespace MyShatteredPixelDungeon.scripts.world.mechanics;

[Flags]
public enum BallisticaFlags
{
    WontStop = 0,
    StopTarget = 1,
    StopChars = 2,
    StopSolid = 4,
    IgnoreSoftSolid = 8,

    Projectile = StopTarget | StopChars | StopSolid,
    MagicBolt = StopChars | StopSolid
}

/// <summary>
/// 无 Godot 依赖的原版 Ballistica Bresenham 投射轨迹与碰撞判定结果。
/// </summary>
public sealed class BallisticaResult
{
    public required int SourcePos { get; init; }
    public required int TargetPos { get; init; }
    public required int CollisionPos { get; init; }
    public required int Distance { get; init; }
    public required ImmutableArray<int> Path { get; init; }

    public ReadOnlySpan<int> SubPathToCollision() =>
        Path.AsSpan(0, Math.Min(Distance + 1, Path.Length));
}

/// <summary>
/// 按原版 Ballistica.java 实现的确定性直线投射算法（支持硬墙停在前格、关闭门停在门格、角色拦截与穿软障碍）。
/// </summary>
public static class Ballistica
{
    public static BallisticaResult Cast(
        GridSize size,
        ReadOnlySpan<TerrainType> terrain,
        ReadOnlySpan<bool> occupiedByChar,
        int from,
        int to,
        BallisticaFlags flags = BallisticaFlags.Projectile,
        ReadOnlySpan<int> barriers = default)
    {
        if (!size.IsValid)
            throw new ArgumentException("GridSize must be valid.", nameof(size));
        if (terrain.Length != size.Length)
            throw new ArgumentException("Terrain length must match GridSize.", nameof(terrain));
        if (!occupiedByChar.IsEmpty && occupiedByChar.Length != size.Length)
            throw new ArgumentException("Occupied mask length must match GridSize.", nameof(occupiedByChar));
        if (!size.ContainsCell(from))
            throw new ArgumentOutOfRangeException(nameof(from));
        if (!size.ContainsCell(to))
            throw new ArgumentOutOfRangeException(nameof(to));

        var path = new List<int>(16);
        int? collisionPos = null;

        if (from == to)
        {
            path.Add(from);
            return new BallisticaResult
            {
                SourcePos = from,
                TargetPos = to,
                CollisionPos = from,
                Distance = 0,
                Path = [.. path]
            };
        }

        var stopTarget = (flags & BallisticaFlags.StopTarget) != 0;
        var stopChars = (flags & BallisticaFlags.StopChars) != 0;
        var stopTerrain = (flags & BallisticaFlags.StopSolid) != 0;
        var ignoreSoftSolid = (flags & BallisticaFlags.IgnoreSoftSolid) != 0;

        var w = size.Width;
        var x0 = from % w;
        var y0 = from / w;
        var x1 = to % w;
        var y1 = to / w;

        var dx = x1 - x0;
        var dy = y1 - y0;

        var stepX = dx > 0 ? 1 : -1;
        var stepY = dy > 0 ? 1 : -1;
        dx = Math.Abs(dx);
        dy = Math.Abs(dy);

        int stepAX, stepAY, stepBX, stepBY, dA, dB;
        if (dx > dy)
        {
            stepAX = stepX;
            stepAY = 0;
            stepBX = 0;
            stepBY = stepY;
            dA = dx;
            dB = dy;
        }
        else
        {
            stepAX = 0;
            stepAY = stepY;
            stepBX = stepX;
            stepBY = 0;
            dA = dy;
            dB = dx;
        }

        var cx = x0;
        var cy = y0;
        var err = dA / 2;

        while (cx >= 0 && cx < size.Width && cy >= 0 && cy < size.Height)
        {
            var cell = cy * w + cx;
            var tFlags = TerrainRules.GetBaseFlags(terrain[cell]);
            var passable = (tFlags & TerrainFlags.Passable) != 0;
            var avoid = (tFlags & TerrainFlags.Avoid) != 0;
            var solid = (tFlags & TerrainFlags.Solid) != 0;
            var hasChar = !occupiedByChar.IsEmpty && occupiedByChar[cell];

            // 1. 进入硬实体格（不可通行、非避障且无角色）前停在上一格（对应原版 collide(path.get(path.size()-1))）。
            if (collisionPos is null && stopTerrain && cell != from && !hasChar &&
                ((!passable && !avoid) || barriers.Contains(cell)))
            {
                collisionPos = path.Count > 0 ? path[^1] : from;
            }

            path.Add(cell);

            // 2. 格内实体检查（如关闭门同时具备 Passable | Solid，除非设置 IgnoreSoftSolid，否则停在门格）。
            if (collisionPos is null && stopTerrain && cell != from && solid)
            {
                if (!(ignoreSoftSolid && (passable || avoid)))
                    collisionPos = cell;
            }

            // 3. 角色拦截检查。
            if (collisionPos is null && cell != from && stopChars && hasChar)
            {
                collisionPos = cell;
            }

            // 4. 目标格停止检查。
            if (collisionPos is null && cell == to && stopTarget)
            {
                collisionPos = cell;
            }

            cx += stepAX;
            cy += stepAY;
            err += dB;
            if (err >= dA)
            {
                err -= dA;
                cx += stepBX;
                cy += stepBY;
            }
        }

        int finalCollision;
        int dist;
        if (collisionPos is { } hit)
        {
            finalCollision = hit;
            dist = path.IndexOf(hit);
            if (dist < 0)
                dist = 0;
        }
        else if (path.Count > 0)
        {
            dist = path.Count - 1;
            finalCollision = path[dist];
        }
        else
        {
            path.Add(from);
            finalCollision = from;
            dist = 0;
        }

        return new BallisticaResult
        {
            SourcePos = from,
            TargetPos = to,
            CollisionPos = finalCollision,
            Distance = dist,
            Path = [.. path]
        };
    }
}
