/*
 * Shattered Pixel Dungeon 4.0.3, items/trinkets, 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
namespace MyShatteredPixelDungeon.scripts.world.items;

public sealed record TrinketTimers
{
    public int Wand { get; set; }
    public int Thrown { get; set; }
    public int? CenserLeft { get; set; }
    public int CheckDelay { get; set; }
    public CenserShot? Pending { get; set; }
    internal bool Valid(int currentDepth) => Wand is >= 0 and <= 50 && Thrown is >= 0 and <= 50 &&
        CenserLeft is null or >= -100 and <= 360 && CheckDelay is >= 0 and <= 3 &&
        (CenserLeft.HasValue || CheckDelay == 0 && Pending == null) &&
        (Pending == null || Pending.Depth == currentDepth && Pending is { Depth: >= 1 and <= 5, Cell: >= 0, Gas: >= 0 and < 9 });
}

public sealed record CenserShot(int Depth, int Cell, int Gas);
