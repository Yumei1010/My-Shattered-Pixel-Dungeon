/*
 * Ported from Shattered Pixel Dungeon (fixed commit 0fbf411d7e785c4cd99e2459d5361e2c534d65f6):
 *   SPD-classes/src/main/java/com/watabou/utils/Random.java (blob 38c1fe541f00b77376cf5492a84972a80b11338a)
 *
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * Licensed under GNU General Public License v3.0 or later (GPL-3.0-or-later).
 * 48-bit LCG & rejection sampling follow the public java.util.Random algorithm specification.
 */

namespace MyShatteredPixelDungeon.scripts.world.random;

public sealed class JavaRandomStream : IRandomStream
{
    private const float FloatUnitDivisor = 1 << 24;

    private ulong _state;
    private ulong _advanceCount;

    public JavaRandomStream(long rawSeed)
    {
        _state = Java48RandomCore.InitialStateFromRawSeed(rawSeed);
        _advanceCount = 0UL;
    }

    internal JavaRandomStream(ulong state48, ulong advanceCount)
    {
        _state = state48;
        _advanceCount = advanceCount;
    }

    internal long PeekLong() => new JavaRandomStream(_state, _advanceCount).NextLong();

    public RandomStreamState Capture() =>
        new(
            Java48RandomCore.AlgorithmId,
            Java48RandomCore.FormatState48Hex(_state),
            Java48RandomCore.FormatUInt64Hex(_advanceCount));

    public void Restore(RandomStreamState state)
    {
        Java48RandomCore.ParseAndValidateStreamState(state, nameof(state), out var restoredState, out var restoredCount);
        _state = restoredState;
        _advanceCount = restoredCount;
    }

    public int NextInt()
    {
        var s = _state;
        var c = _advanceCount;
        if (!Java48RandomCore.TryNextBits(ref s, ref c, 32, out var value))
            throw Java48RandomCore.CreateCountOverflowException(nameof(NextInt));

        Commit(s, c);
        return value;
    }

    public int NextInt(int exclusiveMax)
    {
        if (exclusiveMax <= 0)
            return 0;

        var s = _state;
        var c = _advanceCount;
        if (!TryNextIntPositive(ref s, ref c, exclusiveMax, out var value))
            throw Java48RandomCore.CreateCountOverflowException(nameof(NextInt));

        Commit(s, c);
        return value;
    }

    public int NextInt(int min, int exclusiveMax)
    {
        var spanLong = (long)exclusiveMax - min;
        if (spanLong < 0L || spanLong > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(
                nameof(exclusiveMax),
                exclusiveMax,
                $"Range [{min}, {exclusiveMax}) requires min <= exclusiveMax and mathematical span in [0, int.MaxValue].");
        }

        if (spanLong == 0L)
            return min;

        var s = _state;
        var c = _advanceCount;
        if (!TryNextIntPositive(ref s, ref c, (int)spanLong, out var offset))
            throw Java48RandomCore.CreateCountOverflowException(nameof(NextInt));

        Commit(s, c);
        return unchecked(min + offset);
    }

    public int IntRange(int min, int inclusiveMax)
    {
        var spanLong = (long)inclusiveMax - min + 1L;
        if (min > inclusiveMax || spanLong < 1L || spanLong > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(
                nameof(inclusiveMax),
                inclusiveMax,
                $"Inclusive range [{min}, {inclusiveMax}] requires min <= inclusiveMax and mathematical span in [1, int.MaxValue].");
        }

        var s = _state;
        var c = _advanceCount;
        if (!TryNextIntPositive(ref s, ref c, (int)spanLong, out var offset))
            throw Java48RandomCore.CreateCountOverflowException(nameof(IntRange));

        Commit(s, c);
        return unchecked(min + offset);
    }

    public int NormalIntRange(int min, int inclusiveMax)
    {
        var spanLong = (long)inclusiveMax - min + 1L;
        if (min > inclusiveMax || spanLong < 1L || spanLong > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(
                nameof(inclusiveMax),
                inclusiveMax,
                $"Inclusive range [{min}, {inclusiveMax}] requires min <= inclusiveMax and mathematical span in [1, int.MaxValue].");
        }

        // 用局部副本完成两次 Float 抽取，避免计数不足时留下半次推进。
        var s = _state;
        var c = _advanceCount;
        if (!TryNextFloatUnit(ref s, ref c, out var first) ||
            !TryNextFloatUnit(ref s, ref c, out var second))
        {
            throw Java48RandomCore.CreateCountOverflowException(nameof(NormalIntRange));
        }

        var span = (int)spanLong;
        var sum = first + second;
        var scaled = sum * (float)span;
        var halved = scaled / 2f;
        var offset = (int)halved;

        Commit(s, c);
        return unchecked(min + offset);
    }

    public long NextLong()
    {
        // Java Random.nextLong(): ((long)(next(32)) << 32) + next(32)，低 32 位保持有符号 int 语义。
        var s = _state;
        var c = _advanceCount;
        if (!Java48RandomCore.TryNextBits(ref s, ref c, 32, out var high) ||
            !Java48RandomCore.TryNextBits(ref s, ref c, 32, out var low))
        {
            throw Java48RandomCore.CreateCountOverflowException(nameof(NextLong));
        }

        var value = unchecked(((long)high << 32) + low);
        Commit(s, c);
        return value;
    }

    public float NextFloat()
    {
        var s = _state;
        var c = _advanceCount;
        if (!TryNextFloatUnit(ref s, ref c, out var value))
            throw Java48RandomCore.CreateCountOverflowException(nameof(NextFloat));

        Commit(s, c);
        return value;
    }

    public float NextFloat(float max)
    {
        if (!float.IsFinite(max) || max < 0f)
        {
            throw new ArgumentOutOfRangeException(
                nameof(max),
                max,
                "Maximum float bound must be finite and non-negative.");
        }

        var s = _state;
        var c = _advanceCount;
        if (!TryNextFloatUnit(ref s, ref c, out var unit))
            throw Java48RandomCore.CreateCountOverflowException(nameof(NextFloat));

        var value = unit * max;
        Commit(s, c);
        return value;
    }

    public float NextFloat(float min, float max)
    {
        var span = ValidateFiniteFloatRange(min, max);

        var s = _state;
        var c = _advanceCount;
        if (!TryNextFloatUnit(ref s, ref c, out var unit))
            throw Java48RandomCore.CreateCountOverflowException(nameof(NextFloat));

        var scaled = unit * span;
        var value = min + scaled;
        Commit(s, c);
        return value;
    }

    public float NormalFloat(float min, float max)
    {
        var span = ValidateFiniteFloatRange(min, max);

        var s = _state;
        var c = _advanceCount;
        if (!TryNextFloatUnit(ref s, ref c, out var unit1) ||
            !TryNextFloatUnit(ref s, ref c, out var unit2))
        {
            throw Java48RandomCore.CreateCountOverflowException(nameof(NormalFloat));
        }

        // 严格按原版 Float(span) + Float(span) 后除 2 再加 min 的 Single 顺序，不做额外 clamp。
        var draw1 = unit1 * span;
        var draw2 = unit2 * span;
        var sum = draw1 + draw2;
        var half = sum / 2f;
        var value = min + half;

        Commit(s, c);
        return value;
    }

    private void Commit(ulong state, ulong advanceCount)
    {
        _state = state;
        _advanceCount = advanceCount;
    }

    private static float ValidateFiniteFloatRange(float min, float max)
    {
        if (!float.IsFinite(min))
            throw new ArgumentOutOfRangeException(nameof(min), min, "Minimum float bound must be finite.");
        if (!float.IsFinite(max) || max < min)
            throw new ArgumentOutOfRangeException(nameof(max), max, "Maximum float bound must be finite and greater than or equal to min.");

        var span = max - min;
        if (!float.IsFinite(span))
        {
            throw new ArgumentOutOfRangeException(
                nameof(max),
                max,
                "The Single-precision span (max - min) must be finite.");
        }

        return span;
    }

    private static bool TryNextFloatUnit(ref ulong state, ref ulong advanceCount, out float value)
    {
        if (!Java48RandomCore.TryNextBits(ref state, ref advanceCount, 24, out var bits))
        {
            value = 0f;
            return false;
        }

        value = bits / FloatUnitDivisor;
        return true;
    }

    private static bool TryNextIntPositive(ref ulong state, ref ulong advanceCount, int bound, out int value)
    {
        // 2 的幂次快路径与非 2 的幂次拒绝采样均与 java.util.Random.nextInt(int) 完全一致。
        if (unchecked((bound & -bound) == bound))
        {
            if (!Java48RandomCore.TryNextBits(ref state, ref advanceCount, 31, out var raw))
            {
                value = 0;
                return false;
            }

            value = unchecked((int)((bound * (long)raw) >> 31));
            return true;
        }

        int bits;
        int candidate;
        do
        {
            if (!Java48RandomCore.TryNextBits(ref state, ref advanceCount, 31, out bits))
            {
                value = 0;
                return false;
            }

            candidate = bits % bound;
        }
        while (unchecked(bits - candidate + (bound - 1)) < 0);

        value = candidate;
        return true;
    }
}
