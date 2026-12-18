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
    public float SpawnProgress { get; set; }
    public int SpawnDepth { get; set; }

    internal bool Valid() => Wand is >= 0 and <= 50 && Thrown is >= 0 and <= 50 &&
        CenserLeft is null or >= -100 and <= 360 && CheckDelay is >= 0 and <= 3 &&
        SpawnProgress is >= 0 and < 1 && SpawnDepth is >= 0 and <= 4 &&
        (Pending == null || Pending is { Depth: >= 1 and <= 5, Cell: >= 0, Gas: >= 0 and < 9 });
}

public sealed record CenserShot(int Depth, int Cell, int Gas);
