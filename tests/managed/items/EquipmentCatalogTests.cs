#if DEBUG
using System.Text.Json;
using MyShatteredPixelDungeon.scripts.world.items;

namespace MyShatteredPixelDungeon.Tests.items;

// 用冻结清单驱动检查，避免从已注册集合出发而漏掉整类物品。
public sealed class EquipmentCatalogTests
{
    internal static JsonElement[] Entries(string section, bool secondary = false, string package = "P3-02")
    {
        using var stream = typeof(ItemCatalog).Assembly.GetManifestResourceStream("SewerLab.Catalog")!;
        using var catalog = JsonDocument.Parse(stream);
        return catalog.RootElement.GetProperty(section).EnumerateArray()
            .Where(e => secondary
                ? e.GetProperty("secondary_p3_owners").EnumerateArray().Any(owner => owner.GetString() == package)
                : e.GetProperty("p3_owner").GetString() == package)
            .Select(e => e.Clone()).ToArray();
    }

    [Fact]
    public void PrimaryAndSecondaryEquipmentMatchesFrozenCatalog()
    {
        var entries = Entries("playable_entries");
        Assert.Equal(74, entries.Length);
        var variant = Assert.Single(entries, e => e.GetProperty("is_variant").GetBoolean());
        Assert.Equal("broken_seal__glyph", variant.GetProperty("id").GetString());
        Assert.Equal(ItemDefinitionId.BrokenSeal, variant.GetProperty("base_entry_id").GetString());
        var secondary = Entries("playable_entries", secondary: true);
        Assert.Equal(new[] { "mages_staff", "mages_staff__imbued", "pickaxe" },
            secondary.Select(e => e.GetProperty("id").GetString()).Order(StringComparer.Ordinal));
        foreach (var row in entries.Concat(secondary))
        {
            string key = row.GetProperty("is_variant").GetBoolean() ? "base_entry_id" : "id";
            var def = ItemCatalog.Get(row.GetProperty(key).GetString()!);
            var state = row.GetProperty("lifecycle");
            Assert.True(def.Stackable == state.GetProperty("stackable").GetBoolean(), def.Id);
            Assert.True(def.Upgradable == state.GetProperty("upgradable").GetBoolean(), def.Id);
            if (state.GetProperty("tier") is { ValueKind: JsonValueKind.Number } tier)
                Assert.True(def.Tier == tier.GetInt32(), def.Id);
            if (def.Category is ItemCategory.Weapon or ItemCategory.SpiritBow)
                Assert.True(def.IsUniqueWeapon == state.GetProperty("unique").GetBoolean(), def.Id);
        }
    }

    [Fact]
    public void AllModifierIdsResolveToTheCorrectFamilyAndCurseStatus()
    {
        var entries = Entries("equipment_modifiers");
        Assert.Equal(48, entries.Length);
        foreach (var entry in entries)
        {
            var id = entry.GetProperty("id").GetString()!;
            var grade = Enum.Parse<GlyphGrade>(entry.GetProperty("rarity_tier").GetString()!, true);
            if (entry.GetProperty("kind").GetString()!.StartsWith("armor_", StringComparison.Ordinal))
                Assert.True(ArmorGlyphRules.IsValid(new ArmorGlyph(id, grade)), id);
            else
            {
                var mod = new WeaponModifier(id);
                Assert.True(WeaponModifierRules.Valid(ItemCatalog.Get(ItemDefinitionId.Greatsword), mod), id);
                Assert.Equal(grade == GlyphGrade.Curse, WeaponModifierRules.IsCurse(mod));
            }
        }
    }
}
#endif
