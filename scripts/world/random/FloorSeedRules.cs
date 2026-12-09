/*
 * Derived from Shattered Pixel Dungeon (fixed commit 0fbf411d7e785c4cd99e2459d5361e2c534d65f6):
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/Dungeon.java (blob 1c025059ec848fbd0ea2e6da344c870b7045afca, seedForDepth)
 *   SPD-classes/src/main/java/com/watabou/utils/Random.java (blob 38c1fe541f00b77376cf5492a84972a80b11338a)
 *
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * Licensed under GNU General Public License v3.0 or later (GPL-3.0-or-later).
 */

using MyShatteredPixelDungeon.scripts.model.world;

namespace MyShatteredPixelDungeon.scripts.world.random;

public static class FloorSeedRules
{
    private const int MinDepth = 1;
    private const int MaxDepth = 30;
    private const long DepthStridePerBranch = 30L;

    public static long ForFloor(long rawRunSeed, FloorId floor)
    {
        if (floor.Depth < MinDepth || floor.Depth > MaxDepth)
        {
            throw new ArgumentOutOfRangeException(
                nameof(floor),
                floor,
                $"Floor depth must be in [{MinDepth}, {MaxDepth}] for floor seed derivation.");
        }

        if (floor.Branch < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(floor),
                floor,
                "Floor branch must be non-negative for floor seed derivation.");
        }

        var lookAhead = floor.Depth + DepthStridePerBranch * floor.Branch;
        if (lookAhead > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(
                nameof(floor),
                floor,
                $"Floor look-ahead offset (depth + 30 * branch = {lookAhead}) exceeds int.MaxValue.");
        }

        // 等价于 S01 Dungeon.seedForDepth: push(runSeed) -> 跳过 k 次 Long（2k 次 next(32)）-> 取一次 Long -> pop。
        var initialState = Java48RandomCore.InitialStateFromRawSeed(rawRunSeed);
        var jumpedState = Java48RandomCore.JumpAhead(initialState, 2UL * (ulong)lookAhead);
        var tempStream = new JavaRandomStream(jumpedState, advanceCount: 0UL);
        return tempStream.NextLong();
    }
}
