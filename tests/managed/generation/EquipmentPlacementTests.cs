using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.items;

namespace MyShatteredPixelDungeon.Tests.generation;

public sealed class EquipmentPlacementTests
{
    // P3-09 补齐法杖、刻笔与房间掉落后的非装备结果。忽略装备内容，仍检查其落点和归属。
    [Theory]
    [InlineData(0L, "D88F1F901C4BA9C279F3A7C57D445E9F30751BEA2666D7A1C7171744346D96BF")]
    [InlineData(301004L, "DBEBDE05EA0924FFFB06AD2B22835AE279F3DA825B95E90B52CFE8C512E69060")]
    [InlineData(20260401L, "5B325588984A03ED10A941B5DF3ED06D29672A9255B5178F49E659188962309C")]
    public void EquipmentDoesNotMoveRoomsActorsOrOtherLoot(long seed, string expected)
    {
        static string Item(GroundItemSpec item) => ItemCatalog.Get(item.ResolvedDefinitionId).Category
            is ItemCategory.Armor or ItemCategory.Weapon or ItemCategory.MissileWeapon
            ? $"equipment/{item.Cell}"
            : $"{item.Cell}/{item.Kind}/{item.ResolvedDefinitionId}/{item.Quantity}/{item.Level}/{item.Identified}/{item.Cursed}";
        SewerGenerationState? prior = null;
        var text = new StringBuilder();
        for (int depth = 1; depth <= 5; depth++)
        {
            var f = SewerFloorGenerator.GenerateNext(seed, depth, prior);
            prior = f.Generation;
            text.Append(JsonSerializer.Serialize(new
            {
                f.Depth, f.EntranceCell, f.ExitCell, f.Terrain, f.TileVariance, f.Rooms,
                // 触媒为 P3-06 追加投放，旧有物品的内容和位置仍按原指纹核验。
                Items = f.GroundItems.Where(i => i.ResolvedDefinitionId != ItemDefinitionId.TrinketCatalyst).Select(Item),
                Mobs = f.MobSpawns.Select(m => new { m.Cell, m.Kind, m.DepthScale, m.HiddenMimic, m.IsPassiveNpc,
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
