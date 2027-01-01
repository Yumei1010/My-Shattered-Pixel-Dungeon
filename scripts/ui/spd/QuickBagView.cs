// SPD 4.0.3 (0fbf411d), InventoryPane, QuickSlotButton, WndBag, WndQuickBag. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;
using static MyShatteredPixelDungeon.scripts.ui.spd.InventoryLayout;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>快速使用窗口固定一次打开时的物品顺序。调整大小只移动格子，不重复绑定信号。</summary>
public sealed partial class QuickBagView : InventoryView
{
    internal sealed record Contents(HeroSnapshot Hero, ItemSnapshot?[] Items, int EquippedCount);

    private ItemSlotView[] _slots = [];
    private int _columns;
    private float _width;

    internal static Contents Collect(HeroSnapshot hero, ItemSnapshot? bag)
    {
        var carried = hero.Backpack.Where(i => (bag == null || i.ContainerId == bag.ItemId) && i.QuickSlottable &&
            i.Category is not (ItemCategory.Bag or ItemCategory.Artifact)).Cast<ItemSnapshot?>();
        if (!hero.WaterskinLost && (bag == null || bag.ItemId == WaterskinPage(hero))) carried = carried.Prepend(null);
        carried = carried.OrderBy(i => DisplayOrder(i?.Category ?? ItemCategory.Potion));
        var equipment = bag == null ? EquipmentSlots(hero).OfType<ItemSnapshot>().Where(i => i.QuickSlottable)
            .OrderBy(i => DisplayOrder(i.Category)).ToArray() : [];
        var items = equipment.Cast<ItemSnapshot?>().Concat(carried).ToArray();
        return new(hero, items, equipment.Length);
    }

    internal void Bind(Contents contents)
    {
        if (_slots.Length != 0 || contents.Items.Length == 0)
            throw new InvalidOperationException("Quick bag requires one nonempty binding.");
        string title = T("windows.wndquickbag.title");
        _columns = Math.Min(contents.Items.Length, 14);
        _width = Math.Max(_columns * 17 - 1, SpdTypography.DialogFont(8).GetStringSize(title, fontSize: 8).X);
        Caption(this, "Title", title, dialog: true).Size = new(_width, 10);
        _slots = new ItemSlotView[contents.Items.Length];
        var theme = GD.Load<Theme>("res://scenes/ui/panel/dungeon/hud_theme.tres");
        foreach (var (index, item) in contents.Items.Index())
        {
            var slot = _slots[index] = UiScenes.Create<ItemSlotView>("component/dungeon/item_slot");
            slot.Name = "QuickBagSlot" + index;
            slot.Theme = theme;
            AddChild(slot);
            BindSlot(slot);
            RenderSlot(slot, contents.Hero, item, null, water: item == null, equipped: index < contents.EquippedCount);
        }
    }

    internal void Place(Vector2 surface, float center)
    {
        int rows = (_slots.Length + _columns - 1) / _columns;
        int height = Math.Clamp(((int)surface.Y - 100) / rows - 1, 16, 20);
        Size = new(_width + 12, 21 + rows * (height + 1));
        float left = Math.Clamp(center - Size.X / 2, 0, Math.Max(0, surface.X - Size.X));
        Position = new Vector2(left, surface.Y - 24 - Size.Y).Round();
        foreach (var (index, slot) in _slots.Index())
        {
            // 导出场景会缓存 17×24 的最小尺寸。入树后先释放尺寸限制，再定位。
            slot.CustomMinimumSize = new(16, height);
            slot.Size = slot.CustomMinimumSize;
            slot.Position = new(6 + index % _columns * 17, 16 + index / _columns * (height + 1));
        }
    }
}
