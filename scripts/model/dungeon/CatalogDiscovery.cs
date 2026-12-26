// SPD 4.0.3 (0fbf411d), Item.collect, Item.identify, Catalog.setSeen. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya, Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using MyShatteredPixelDungeon.scripts.world.items;

namespace MyShatteredPixelDungeon.scripts.model.dungeon;

// 只把已知的类型写到图鉴。不能把跨局发现反向写进本局的随机外观表。
internal static class CatalogDiscovery
{
    internal static bool Valid(string? id) => !string.IsNullOrEmpty(id) &&
        (ItemCatalog.TryGet(id, out _) || WeaponModifierRules.Entries.Any(e => e.Id == id)
            || ArmorGlyphRules.Entries.Any(e => e.Id == id));

    internal static IEnumerable<string> Observed(HeroState hero)
    {
        var bag = hero.Belongings;
        if (hero.WaterskinBag == null) yield return ItemDefinitionId.Waterskin;
        if (hero.GoldCollected > 0) yield return ItemDefinitionId.Gold;
        if (hero.AlchemyEnergy > 0) yield return "energy_crystal";
        if (hero.DewCharges > 0) yield return ItemDefinitionId.Dewdrop;
        foreach (var key in hero.KeyRing.EnumerateAll())
            if (key.Count > 0) yield return HeroKeyRingState.ToDefinitionId(key.Kind);
        foreach (string id in bag.IdentifiedTypes)
            if (ItemCatalog.TryGet(id, out _)) yield return id;
        foreach (var item in bag.EnumerateAllOwned())
        {
            if (!item.Identified && !(item.Definition.UsesAppearanceTable && bag.IsTypeIdentified(item.DefinitionId)))
                continue;
            // 祝福、节日外观和调味不形成新的图鉴格。
            string id = item.DefinitionId;
            int suffix = id.IndexOf("__", StringComparison.Ordinal);
            yield return suffix > 0 ? id[..suffix] : id;
            if (item.Seal != null) yield return ItemDefinitionId.BrokenSeal;
            if (item.Identified && item.VisibleModifier is { } modifier) yield return modifier.Id;
            if (item.Identified && item.VisibleGlyph is { } glyph) yield return glyph.Id;
        }
    }
}
