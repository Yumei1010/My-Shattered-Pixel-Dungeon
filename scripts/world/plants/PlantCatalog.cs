/*
 * Ported from Shattered Pixel Dungeon (fixed commit 0fbf411d7e785c4cd99e2459d5361e2c534d65f6):
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/plants/*.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/tiles/TerrainFeaturesTilemap.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/Generator.java
 *
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * Licensed under GNU General Public License v3.0 or later (GPL-3.0-or-later).
 */

using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.world.plants;

/// <summary>
/// 12 种种子植物、无味果树及两种再生植物（枚举值与 terrain_features.png 第 7 行图块列号严格一致）。
/// </summary>
public enum PlantKind
{
    Rotberry = 0,
    Firebloom = 1,
    Swiftthistle = 2,
    Sungrass = 3,
    Icecap = 4,
    Stormvine = 5,
    Sorrowmoss = 6,
    Mageroyal = 7,
    Earthroot = 8,
    Starflower = 9,
    Fadeleaf = 10,
    Blindweed = 11,
    BlandfruitBush = 12,
    Dewcatcher = 13,
    Seedpod = 14
}

public sealed class PlantRuntimeState
{
    public required int Cell { get; init; }
    public required PlantKind Kind { get; init; }
}

public static class PlantCatalog
{
    public const int TerrainFeaturesPlantRow = 7;

    public static int GetAtlasCol(PlantKind kind) => (int)kind;

    public static (int Col, int Row) GetAtlasTileCoords(PlantKind kind) => ((int)kind, TerrainFeaturesPlantRow);

    public static string GetNameZh(PlantKind kind) => kind switch
    {
        PlantKind.Dewcatcher => "集露草",
        PlantKind.Seedpod => "种子荚",
        PlantKind.BlandfruitBush => "无味果树",
        PlantKind.Rotberry => "腐莓灌木",
        PlantKind.Firebloom => "烈焰花",
        PlantKind.Swiftthistle => "迅捷蓟",
        PlantKind.Sungrass => "阳草",
        PlantKind.Icecap => "冰冠花",
        PlantKind.Stormvine => "风暴藤",
        PlantKind.Sorrowmoss => "悲伤苔",
        PlantKind.Mageroyal => "魔皇草",
        PlantKind.Earthroot => "地根草",
        PlantKind.Starflower => "星花",
        PlantKind.Fadeleaf => "消逝叶",
        PlantKind.Blindweed => "致盲草",
        _ => kind.ToString()
    };

    public static string ToKindId(PlantKind kind) => kind switch
    {
        PlantKind.Dewcatcher => "dewcatcher",
        PlantKind.Seedpod => "seedpod",
        PlantKind.BlandfruitBush => "blandfruit_bush",
        PlantKind.Rotberry => "rotberry",
        PlantKind.Firebloom => "firebloom",
        PlantKind.Swiftthistle => "swiftthistle",
        PlantKind.Sungrass => "sungrass",
        PlantKind.Icecap => "icecap",
        PlantKind.Stormvine => "stormvine",
        PlantKind.Sorrowmoss => "sorrowmoss",
        PlantKind.Mageroyal => "mageroyal",
        PlantKind.Earthroot => "earthroot",
        PlantKind.Starflower => "starflower",
        PlantKind.Fadeleaf => "fadeleaf",
        PlantKind.Blindweed => "blindweed",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unsupported PlantKind.")
    };

    public static bool TryParseKindId(string? id, out PlantKind kind)
    {
        switch (id)
        {
            case "dewcatcher": kind = PlantKind.Dewcatcher; return true;
            case "blandfruit_bush": kind = PlantKind.BlandfruitBush; return true;
            case "seedpod": kind = PlantKind.Seedpod; return true;
            case "rotberry": kind = PlantKind.Rotberry; return true;
            case "firebloom": kind = PlantKind.Firebloom; return true;
            case "swiftthistle": kind = PlantKind.Swiftthistle; return true;
            case "sungrass": kind = PlantKind.Sungrass; return true;
            case "icecap": kind = PlantKind.Icecap; return true;
            case "stormvine": kind = PlantKind.Stormvine; return true;
            case "sorrowmoss": kind = PlantKind.Sorrowmoss; return true;
            case "mageroyal": kind = PlantKind.Mageroyal; return true;
            case "earthroot": kind = PlantKind.Earthroot; return true;
            case "starflower": kind = PlantKind.Starflower; return true;
            case "fadeleaf": kind = PlantKind.Fadeleaf; return true;
            case "blindweed": kind = PlantKind.Blindweed; return true;
            default: kind = default; return false;
        }
    }

    public static string ToSeedDefinitionId(PlantKind kind) => kind switch
    {
        PlantKind.Rotberry => ItemDefinitionId.SeedRotberry,
        PlantKind.Firebloom => ItemDefinitionId.SeedFirebloom,
        PlantKind.Swiftthistle => ItemDefinitionId.SeedSwiftthistle,
        PlantKind.Sungrass => ItemDefinitionId.SeedSungrass,
        PlantKind.Icecap => ItemDefinitionId.SeedIcecap,
        PlantKind.Stormvine => ItemDefinitionId.SeedStormvine,
        PlantKind.Sorrowmoss => ItemDefinitionId.SeedSorrowmoss,
        PlantKind.Mageroyal => ItemDefinitionId.SeedMageroyal,
        PlantKind.Earthroot => ItemDefinitionId.SeedEarthroot,
        PlantKind.Starflower => ItemDefinitionId.SeedStarflower,
        PlantKind.Fadeleaf => ItemDefinitionId.SeedFadeleaf,
        PlantKind.Blindweed => ItemDefinitionId.SeedBlindweed,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unsupported PlantKind.")
    };

    public static IEnumerable<PlantKind> SeedPlants =>
        Enum.GetValues<PlantKind>().Where(k => k is not (PlantKind.Dewcatcher or PlantKind.Seedpod or PlantKind.BlandfruitBush));

    private static readonly Dictionary<string, PlantKind> BySeed =
        SeedPlants.ToDictionary(ToSeedDefinitionId, StringComparer.Ordinal);

    public static bool TryFromSeedDefinitionId(string? definitionId, out PlantKind kind) =>
        BySeed.TryGetValue(definitionId ?? string.Empty, out kind);

    public static PlantKind RollStandardPlant(IRandomStream rng) => BySeed[SeedRules.RollStandard(rng)];

    internal static PlantKind RollDefaultSeed(IRandomStream rng) => BySeed[SeedRules.RollDefault(rng)];
}
