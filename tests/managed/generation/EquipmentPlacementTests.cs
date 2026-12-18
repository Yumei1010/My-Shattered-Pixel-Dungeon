using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.items;

namespace MyShatteredPixelDungeon.Tests.generation;

public sealed class EquipmentPlacementTests
{
    // 61d8b25 的非装备结果。忽略装备内容，仍检查其落点和归属。
    [Theory]
    [InlineData(0L, "7062A274ED37EE54394809D4CEEC8222736153555AA0F1132FFC67187DA68FE7")]
    [InlineData(301004L, "A68EA8A890084DFAD8C256F1B93B6AA2B4452D89AE3A1285C2EFA728EDDECA09")]
    [InlineData(20260401L, "B00A8EBC890D49D0F2AAD51A21BF504ABE4B4EDE7D813EAD1EA35777A4638C51")]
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
