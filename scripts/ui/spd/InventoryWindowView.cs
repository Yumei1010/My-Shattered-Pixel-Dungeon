// SPD 4.0.3 (0fbf411d), InventoryPane, QuickSlotButton, WndBag, WndQuickBag. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;
using static MyShatteredPixelDungeon.scripts.ui.spd.InventoryLayout;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>每次打开绑定一份选物快照。切包只更新格子内容，保留同一组节点和信号。</summary>
public sealed partial class InventoryWindowView : InventoryView
{
    [Signal] public delegate void BagChangedEventHandler(int bagId);

    private readonly List<Button> _tabs = [];
    private readonly ItemSlotView[] _slots = new ItemSlotView[EquipmentPlaceholders.Length + HeroBelongingsState.BackpackCapacity];
    private HeroSnapshot _hero = null!;
    private ItemSnapshot?[] _pages = [];
    private Func<ItemSnapshot?, bool> _allow = null!;
    private Func<ItemSnapshot, int>? _available;
    private string? _itemPrefix;

    public override void _Ready()
    {
        var grid = GetNode<GridContainer>("Grid");
        for (int i = 0; i < _slots.Length; i++)
        {
            var slot = _slots[i] = UiScenes.Create<ItemSlotView>("component/dungeon/item_slot");
            slot.Name = "BagSlot" + i;
            slot.CustomMinimumSize = new(28, 28);
            slot.Disabled = true;
            grid.AddChild(slot);
            BindSlot(slot);
        }
    }

    internal void Bind(HeroSnapshot hero, int preferredBag, string prompt, Func<ItemSnapshot?, bool> allow,
        Func<ItemSnapshot, int>? available = null, string? itemPrefix = null)
    {
        if (_pages.Length != 0) throw new InvalidOperationException("Inventory window already bound.");
        _hero = hero;
        _pages = BagPages(hero);
        _allow = allow;
        _available = available;
        _itemPrefix = itemPrefix;
        SetHeader(hero, prompt);
        int width = 150 / _pages.Length;
        foreach (var (index, bag) in _pages.Index())
        {
            var tab = Btn(this, "BagTab" + index, "", 3 + index * width, 166, width, 17,
                () => SelectPage(index), "tab_unselected");
            _tabs.Add(tab);
            Art(tab, BagTabIcon(bag), width / 2 - 5, 3, 10);
        }
        SelectPage(Math.Max(0, Array.FindIndex(_pages, i => i?.ItemId == preferredBag)));
    }

    private void SetHeader(HeroSnapshot hero, string prompt)
    {
        float Currency(string name, int value, Color color, int right, int top)
        {
            var label = ItemDigits(this, value.ToString(), 0, top, name, color);
            label.Position = new(right - label.Size.X, top);
            return label.Position.X;
        }
        float left;
        if (hero.AlchemyEnergy == 0)
        {
            left = Currency("BagGold", hero.Gold, SpdUiAtlas.TitleGold, 134, 8);
            Art(this, "items/gold", 135, 4, 16);
        }
        else
        {
            float gold = Currency("BagGold", hero.Gold, SpdUiAtlas.TitleGold, 141, 5);
            float energy = Currency("BagEnergy", hero.AlchemyEnergy, new Color("44ccff"), 141, 12);
            left = Math.Min(gold, energy);
            Art(this, "coin_sml", 143, 5, 7);
            Art(this, "energy_sml", 142, 12, 8);
        }
        Caption(this, "Prompt", prompt, dialog: true).Size = new(left - 8, 14);
    }

    internal void SelectPage(int index)
    {
        if (index < 0 || index >= _pages.Length || !IsInsideTree() || IsQueuedForDeletion()) return;
        int bagId = _pages[index]?.ItemId ?? 0;
        for (int i = 0; i < _tabs.Count; i++) Skin(_tabs[i], i == index ? "tab_selected" : "tab_unselected");
        var items = _hero.Backpack.Where(i => i.ContainerId == bagId && i.Category != ItemCategory.Bag &&
                (_available == null || _available(i) > 0))
            .OrderBy(i => DisplayOrder(i.Category)).ToList();
        var equipment = EquipmentSlots(_hero);
        int waterIndex = bagId == WaterskinPage(_hero) && items.Count < HeroBelongingsState.BackpackCapacity
            ? (index == 0 ? 0 : 1) + items.TakeWhile(i => DisplayOrder(i.Category) < DisplayOrder(ItemCategory.Potion)).Count()
            : -1;
        if (index != 0) items.Insert(0, _pages[index]!);

        // 炼金和复活选择器按实例号查找节点。先释放旧名称，避免重排时同名。
        if (_itemPrefix != null)
            for (int i = equipment.Length; i < _slots.Length; i++) _slots[i].Name = "BagSlot" + i;
        for (int i = 0; i < _slots.Length; i++)
        {
            var slot = _slots[i];
            if (i < equipment.Length)
            {
                RenderSlot(slot, _hero, equipment[i], _allow, EquipmentPlaceholders[i], equipped: true, dimEmpty: true);
                continue;
            }
            int offset = i - equipment.Length;
            bool water = offset == waterIndex;
            if (waterIndex >= 0 && offset > waterIndex) offset--;
            var item = water ? null : items.ElementAtOrDefault(offset);
            if (item != null && _itemPrefix != null) slot.Name = _itemPrefix + item.ItemId;
            // 数量副本只用于展示。页面按实例号解析原始物品再确认。
            RenderSlot(slot, _hero, item, _allow, water: water, available: _available, dimEmpty: true);
        }
        EmitSignal(SignalName.BagChanged, bagId);
    }
}
