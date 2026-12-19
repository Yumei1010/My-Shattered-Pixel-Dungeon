// GPL-3.0-or-later. Shattered Pixel Dungeon 4.0.3, Thief.steal and Belongings.randomUnequipped.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.model.dungeon;

internal static class SewerTheft
{
    internal static bool CanSteal(ItemInstance item) =>
        item.ContainerId == 0 && item.EquipmentLevel < 1 &&
        item.Definition.Category is not (ItemCategory.Bag or ItemCategory.Key or ItemCategory.Trinket
            or ItemCategory.SpiritBow or ItemCategory.Seal or ItemCategory.Crown or ItemCategory.Waterskin) &&
        item.DefinitionId is not (Amulet or CloakOfShadows or HolyTome or CeremonialCandle
            or DwarfToken or DarkGold or VaultBeacon or CorpseDust or Pickaxe or ImpStatue or EscapeCrystal
            or ElixirMight or Embers or PotionStrength or PotionMastery or ScrollUpgrade or StoneOfEnchantment
            or MagicalInfusion or TengusMask or MagesStaff or ScrollEnchantment or TrinketCatalyst);

    internal static ItemInstance? Take(HeroBelongingsState bag, IRandomStream rng, Func<int> allocate)
    {
        // 先抽根背包格，再判断资格。抽中袋子或唯一物品时不重抽。
        var slots = bag.Backpack.Where(item => item.ContainerId == 0).ToArray();
        if (slots.Length == 0) return null;
        var item = slots[rng.NextInt(slots.Length)];
        return CanSteal(item) && bag.TrySplitOrRemoveFromBackpack(item.ItemId, 1, allocate,
            out var loot, convertToPlaceholderOnEmpty: true) ? loot : null;
    }
}
