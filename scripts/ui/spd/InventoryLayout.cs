// SPD 4.0.3 (0fbf411d), InventoryPane, QuickSlotButton, WndBag, WndQuickBag. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

internal static class InventoryLayout
{
    internal static ItemSnapshot? OwnedItem(HeroSnapshot hero, int id) =>
        EquipmentSlots(hero).FirstOrDefault(item => item?.ItemId == id)
        ?? hero.Backpack.FirstOrDefault(item => item.ItemId == id);

    // 原版 Generator.Category.order 对容器按图集编号排序，不能取获得顺序。
    internal static IEnumerable<ItemSnapshot> OrderedBags(HeroSnapshot hero) =>
        hero.Backpack.Where(i => i.Category == ItemCategory.Bag).OrderBy(i => i.SpriteRect.Y).ThenBy(i => i.SpriteRect.X);

    internal static string BagTabIcon(ItemSnapshot? bag) => bag?.DefinitionId switch
    {
        ItemDefinitionId.VelvetPouch => "seed_pouch",
        ItemDefinitionId.ScrollHolder => "scroll_holder",
        ItemDefinitionId.PotionBandolier => "potion_bandolier",
        ItemDefinitionId.MagicalHolster => "wand_holster",
        _ => "backpack"
    };

    internal static ItemSnapshot?[] BagPages(HeroSnapshot hero) => [null, .. OrderedBags(hero)];

    // 水袋由露珠计数表示，没有可存放 ContainerId 的物品实例。
    internal static int WaterskinPage(HeroSnapshot hero)
    {
        if (hero.WaterskinLost) return -1;
        var belt = hero.Backpack.FirstOrDefault(i => i.DefinitionId == ItemDefinitionId.PotionBandolier);
        return belt != null && hero.Backpack.Count(i => i.ContainerId == belt.ItemId) < belt.Capacity ? belt.ItemId : 0;
    }

    internal static readonly string[] EquipmentPlaceholders =
        ["weapon_holder", "armor_holder", "artifact_holder", "something", "ring_holder"];

    // HUD、物品菜单和目标选择按同一顺序解析中间的共享槽。
    internal static ItemSnapshot?[] EquipmentSlots(HeroSnapshot hero) =>
        [hero.EquippedWeapon, hero.EquippedArmor, hero.EquippedArtifact1,
            hero.EquippedArtifact2 ?? hero.EquippedRing2, hero.EquippedRing1];

    internal static int DisplayOrder(ItemCategory category) => category switch
    {
        ItemCategory.Trinket or ItemCategory.Catalyst => 0,
        ItemCategory.Weapon => 1,
        ItemCategory.Armor => 2,
        // 灵能弓没有归入原版 MissileWeapon，按特殊物品排在消耗品后面。
        ItemCategory.MissileWeapon => 3,
        ItemCategory.Wand => 4,
        ItemCategory.Ring => 5,
        ItemCategory.Artifact => 6,
        ItemCategory.Food => 7,
        ItemCategory.Potion or ItemCategory.Brew or ItemCategory.Elixir => 8,
        ItemCategory.Seed => 9,
        ItemCategory.Scroll => 10,
        ItemCategory.Runestone => 11,
        _ => 12
    };
}
