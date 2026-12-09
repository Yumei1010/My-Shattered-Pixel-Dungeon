/*
 * Ported / derived from Shattered Pixel Dungeon (fixed commit 0fbf411d7e785c4cd99e2459d5361e2c534d65f6):
 *   SPD-classes/src/main/java/com/watabou/utils/Random.java (blob 38c1fe541f00b77376cf5492a84972a80b11338a)
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/Dungeon.java (blob 1c025059ec848fbd0ea2e6da344c870b7045afca)
 *
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * Licensed under GNU General Public License v3.0 or later (GPL-3.0-or-later).
 * MX3 seed mixer by Jon Maiga (CC0) as attributed in upstream Random.java.
 * 48-bit LCG recurrence follows the public java.util.Random algorithm specification.
 */

using System.Globalization;

namespace MyShatteredPixelDungeon.scripts.world.random;

internal static class Java48RandomCore
{
    internal const string AlgorithmId = "spd-java48-mx3-v1";
    internal const int CurrentSchemaVersion = 1;
    internal const int State48HexLength = 12;
    internal const int Int64HexLength = 16;

    private const ulong Multiplier = 0x5DEECE66DUL;
    private const ulong Addend = 0xBUL;
    private const ulong Mask48 = (1UL << 48) - 1UL;
    private const ulong Mx3Constant = 0xBEA225F9EB34556DUL;

    internal static ulong ScrambleSeed(long rawSeed)
    {
        unchecked
        {
            var seed = (ulong)rawSeed;
            seed ^= seed >> 32;
            seed *= Mx3Constant;
            seed ^= seed >> 29;
            seed *= Mx3Constant;
            seed ^= seed >> 32;
            seed *= Mx3Constant;
            seed ^= seed >> 29;
            return seed;
        }
    }

    internal static ulong InitialStateFromRawSeed(long rawSeed)
    {
        var mixed = ScrambleSeed(rawSeed);
        return (mixed ^ Multiplier) & Mask48;
    }

    internal static bool TryNextBits(ref ulong state, ref ulong advanceCount, int bits, out int result)
    {
        if (advanceCount == ulong.MaxValue)
        {
            result = 0;
            return false;
        }

        unchecked
        {
            state = (state * Multiplier + Addend) & Mask48;
            advanceCount++;
            result = (int)(state >> (48 - bits));
            return true;
        }
    }

    /// <summary>
    /// 48 位仿射 LCG 快速跳转 O(log steps)；仅限内部 FloorSeedRules 使用，不作为公开随机 API。
    /// </summary>
    internal static ulong JumpAhead(ulong state48, ulong steps)
    {
        unchecked
        {
            var multiplier = Multiplier;
            var addend = Addend;
            var accumulatedMultiplier = 1UL;
            var accumulatedAddend = 0UL;

            while (steps != 0UL)
            {
                if ((steps & 1UL) != 0UL)
                {
                    accumulatedMultiplier = (accumulatedMultiplier * multiplier) & Mask48;
                    accumulatedAddend = (accumulatedAddend * multiplier + addend) & Mask48;
                }

                addend = ((multiplier + 1UL) * addend) & Mask48;
                multiplier = (multiplier * multiplier) & Mask48;
                steps >>= 1;
            }

            return (accumulatedMultiplier * (state48 & Mask48) + accumulatedAddend) & Mask48;
        }
    }

    internal static string FormatState48Hex(ulong state48) =>
        (state48 & Mask48).ToString("X12", CultureInfo.InvariantCulture);

    internal static string FormatUInt64Hex(ulong value) =>
        value.ToString("X16", CultureInfo.InvariantCulture);

    internal static string FormatInt64Hex(long value) =>
        unchecked((ulong)value).ToString("X16", CultureInfo.InvariantCulture);

    internal static bool TryParseStrictUpperHex(string? text, int expectedLength, out ulong value)
    {
        value = 0UL;
        if (text is null || text.Length != expectedLength)
            return false;

        ulong acc = 0UL;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            uint nibble;
            if (c >= '0' && c <= '9')
                nibble = (uint)(c - '0');
            else if (c >= 'A' && c <= 'F')
                nibble = (uint)(c - 'A' + 10);
            else
                return false;

            acc = (acc << 4) | nibble;
        }

        value = acc;
        return true;
    }

    internal static void ParseAndValidateStreamState(
        RandomStreamState state,
        string paramName,
        out ulong state48,
        out ulong advanceCount)
    {
        ArgumentNullException.ThrowIfNull(state, paramName);

        if (!string.Equals(state.AlgorithmId, AlgorithmId, StringComparison.Ordinal))
        {
            throw new ArgumentException(
                $"Unsupported random algorithm id '{state.AlgorithmId ?? "<null>"}'; expected '{AlgorithmId}'.",
                paramName);
        }

        if (!TryParseStrictUpperHex(state.State48Hex, State48HexLength, out state48))
        {
            throw new ArgumentException(
                $"State48Hex must be a {State48HexLength}-character uppercase hexadecimal string.",
                paramName);
        }

        if (!TryParseStrictUpperHex(state.AdvanceCountHex, Int64HexLength, out advanceCount))
        {
            throw new ArgumentException(
                $"AdvanceCountHex must be a {Int64HexLength}-character uppercase hexadecimal string.",
                paramName);
        }
    }

    internal static void ParseAndValidateSaveStackState(
        RandomStackState stackState,
        string paramName,
        out long rootSeed,
        out ulong state48,
        out ulong advanceCount)
    {
        ArgumentNullException.ThrowIfNull(stackState, paramName);

        if (stackState.SchemaVersion != CurrentSchemaVersion)
        {
            throw new ArgumentException(
                $"Unsupported random stack schema version {stackState.SchemaVersion}; expected {CurrentSchemaVersion}.",
                paramName);
        }

        if (!TryParseStrictUpperHex(stackState.RootSeedHex, Int64HexLength, out var rootSeedBits))
        {
            throw new ArgumentException(
                $"RootSeedHex must be a {Int64HexLength}-character uppercase hexadecimal string.",
                paramName);
        }

        if (stackState.Frames.IsDefault)
        {
            throw new ArgumentException("Random stack frames array must be initialized.", paramName);
        }

        if (stackState.Frames.Length != 1)
        {
            throw new ArgumentException(
                $"Save/restore random stack must contain exactly 1 frame at safepoint depth 1 (actual={stackState.Frames.Length}).",
                paramName);
        }

        var baseFrame = stackState.Frames[0];
        if (baseFrame is null)
        {
            throw new ArgumentException("Random stack base frame must not be null.", paramName);
        }

        ParseAndValidateStreamState(baseFrame, paramName, out state48, out advanceCount);
        rootSeed = unchecked((long)rootSeedBits);
    }

    internal static OverflowException CreateCountOverflowException(string methodName) =>
        new($"Random stream advance count reached ulong.MaxValue and cannot complete '{methodName}' without wrapping.");
}
