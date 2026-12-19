using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MyShatteredPixelDungeon.scripts.world.generation;

namespace MyShatteredPixelDungeon.Tests.generation;

public sealed class EquipmentPlacementTests
{
    // P3-10 的整局回归指纹，跨语言一致性另由 tests/sewer_run/compare.py 核对。
    [Theory]
    [InlineData(0L, "AC357885545EF3D06A4D901C727111B6CCDE2D16B0640D1A2CF5567D6CE4170C")]
    [InlineData(301004L, "8DB2443531615E404019F137FC8006FFFA7BF2BBAD52E1317C1602F3947A3EE5")]
    [InlineData(20260401L, "452A8A50C02CD06340E4C94B4681F60E885BB1604CC9D69A728E6DFF663D3D19")]
    public void ContinuousGenerationPreservesEquipmentHostsAndProperties(long seed, string expected)
    {
        static string Item(GroundItemSpec item) =>
            $"{item.Cell}/{item.Kind}/{item.ResolvedDefinitionId}/{item.Quantity}/{item.Level}/{item.Identified}/" +
            $"{item.Cursed}/{item.CursedKnown}/{item.Glyph?.Id}/{item.Modifier?.Id}/{item.Hidden}";
        SewerGenerationState? prior = null;
        var text = new StringBuilder();
        for (int depth = 1; depth <= 5; depth++)
        {
            var f = SewerFloorGenerator.GenerateNext(seed, depth, prior);
            prior = f.Generation;
            text.Append(JsonSerializer.Serialize(new
            {
                f.Depth, f.EntranceCell, f.ExitCell, f.Terrain, f.TileVariance, f.Rooms,
                Items = f.GroundItems.Select(Item),
                Mobs = f.MobSpawns.Select(m => new { m.Cell, m.Kind, m.Variant, m.DepthScale, m.HiddenMimic, m.IsPassiveNpc,
                    Loot = m.CarriedLoot.IsDefault ? null : m.CarriedLoot.Select(Item) }),
                Heaps = f.HeapSpawns.IsDefault ? null : f.HeapSpawns.Select(h => new { h.Cell, h.Kind, Loot = h.Items.Select(Item) }),
                Traps = f.Traps.IsDefault ? [] : f.Traps,
                Plants = f.PlantSpawns.IsDefault ? [] : f.PlantSpawns,
                Wells = f.WellSpawns.IsDefault ? [] : f.WellSpawns
            }));
        }
        string actual = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
        Assert.True(actual == expected, $"seed {seed} checksum {actual}");
    }
}
