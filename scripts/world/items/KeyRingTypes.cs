/*
 * Ported from Shattered Pixel Dungeon (fixed commit 0fbf411d7e785c4cd99e2459d5361e2c534d65f6):
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/keys/*.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/actors/blobs/WaterOfHealth.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/actors/blobs/WaterOfAwareness.java
 *
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * Licensed under GNU General Public License v3.0 or later (GPL-3.0-or-later).
 */

namespace MyShatteredPixelDungeon.scripts.world.items;

public enum KeyKind
{
    Iron = 1,
    Golden = 2,
    Crystal = 3,
    Worn = 4
}

public enum WellKind
{
    Health = 1,
    Awareness = 2
}

/// <summary>
/// 英雄按层持有的钥匙环（不占用背包格子，与原版 Key / Notes 语义一致）。
/// </summary>
public sealed class HeroKeyRingState
{
    private readonly Dictionary<(int Depth, KeyKind Kind), int> _counts = [];

    public int GetCount(int depth, KeyKind kind) =>
        _counts.TryGetValue((depth, kind), out var count) ? count : 0;

    public bool AddKey(int depth, KeyKind kind, int quantity = 1)
    {
        int existing = GetCount(depth, kind);
        if (depth < 1 || !Enum.IsDefined(kind) || quantity <= 0 || existing > int.MaxValue - quantity)
            return false;
        _counts[(depth, kind)] = existing + quantity;
        return true;
    }

    public bool TryConsumeKey(int depth, KeyKind kind)
    {
        var key = (depth, kind);
        if (!_counts.TryGetValue(key, out var existing) || existing <= 0)
            return false;

        if (existing == 1)
            _counts.Remove(key);
        else
            _counts[key] = existing - 1;
        return true;
    }

    public IEnumerable<(int Depth, KeyKind Kind, int Count)> EnumerateAll() =>
        _counts
            .Where(kv => kv.Value > 0)
            .OrderBy(kv => kv.Key.Depth)
            .ThenBy(kv => (int)kv.Key.Kind)
            .Select(kv => (kv.Key.Depth, kv.Key.Kind, kv.Value));

    public void Restore(IEnumerable<(int Depth, KeyKind Kind, int Count)> entries)
    {
        _counts.Clear();
        foreach (var (depth, kind, count) in entries)
        {
            if (depth >= 1 && count > 0)
                _counts[(depth, kind)] = count;
        }
    }

    public static bool TryFromDefinitionId(string? definitionId, out KeyKind kind)
    {
        switch (definitionId)
        {
            case ItemDefinitionId.IronKey: kind = KeyKind.Iron; return true;
            case ItemDefinitionId.GoldenKey: kind = KeyKind.Golden; return true;
            case ItemDefinitionId.CrystalKey: kind = KeyKind.Crystal; return true;
            case ItemDefinitionId.WornKey: kind = KeyKind.Worn; return true;
            default: kind = default; return false;
        }
    }

    public static string ToDefinitionId(KeyKind kind) => kind switch
    {
        KeyKind.Iron => ItemDefinitionId.IronKey,
        KeyKind.Golden => ItemDefinitionId.GoldenKey,
        KeyKind.Crystal => ItemDefinitionId.CrystalKey,
        KeyKind.Worn => ItemDefinitionId.WornKey,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unsupported KeyKind.")
    };

    public static string ToKeyKindId(KeyKind kind) => kind switch
    {
        KeyKind.Iron => "iron",
        KeyKind.Golden => "golden",
        KeyKind.Crystal => "crystal",
        KeyKind.Worn => "worn",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unsupported KeyKind.")
    };

    public static bool TryParseKeyKindId(string? id, out KeyKind kind)
    {
        switch (id)
        {
            case "iron": kind = KeyKind.Iron; return true;
            case "golden": kind = KeyKind.Golden; return true;
            case "crystal": kind = KeyKind.Crystal; return true;
            case "worn": kind = KeyKind.Worn; return true;
            default: kind = default; return false;
        }
    }

    public static string ToWellKindId(WellKind kind) => kind switch
    {
        WellKind.Health => "health",
        WellKind.Awareness => "awareness",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unsupported WellKind.")
    };

    public static bool TryParseWellKindId(string? id, out WellKind kind)
    {
        switch (id)
        {
            case "health": kind = WellKind.Health; return true;
            case "awareness": kind = WellKind.Awareness; return true;
            default: kind = default; return false;
        }
    }
}
