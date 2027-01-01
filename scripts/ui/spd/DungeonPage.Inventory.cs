// SPD 4.0.3 (0fbf411d), InventoryPane, QuickSlotButton, WndBag, WndQuickBag. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;
using static MyShatteredPixelDungeon.scripts.ui.spd.InventoryLayout;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    // 水袋不占用背包实例号。空格没有绑定，永远不会进入选择回调。
    private sealed record InventoryPicker(DungeonViewSnapshot Snapshot, string Prompt,
        Func<ItemSnapshot?, bool> Allow, Action<ItemSnapshot?> Choose, Action? Cancel, MenuLayer? Window,
        Func<ItemSnapshot, int>? Available = null, string? ItemPrefix = null, bool Preview = false);

    private InventoryPicker? _picker;
    private int _windowBag;

    private void PickQuickSlotItem(int index)
    {
        if (CancelSelection() || !CanAcceptMapInput() || _latestSnapshot is not { } snap) return;
        PickItem(snap, T("ui.quickslotbutton.select_item"), i => i == null || i.QuickSlottable,
            i => DispatchHeroIntent(HeroIntent.BindQuickSlot(index, i?.ItemId ?? HeroIntent.WaterskinQuickSlotItemId)));
    }

    private void HoldItem(int id)
    {
        HideItemHint();
        if (_latestSnapshot is not { } snap) return;
        var item = OwnedItem(snap.Hero, id);
        if (item == null && id != HeroIntent.WaterskinQuickSlotItemId) return;
        if (_picker != null)
        {
            ShowItemActions(snap, item, infoOnly: true);
            return;
        }
        if (CancelSelection() || item is { QuickSlottable: false }) return;
        int index = 0;
        foreach (var quick in snap.Hero.QuickSlots)
        {
            if (!_quickSlotButtons[quick.SlotIndex].Visible) continue;
            if (quick.Kind == QuickSlotBindingKind.Empty ||
                quick.Kind == QuickSlotBindingKind.Item && quick.ItemId == id ||
                quick.Kind == QuickSlotBindingKind.Waterskin && item == null)
            {
                index = quick.SlotIndex;
                break;
            }
        }
        DispatchHeroIntent(HeroIntent.BindQuickSlot(index, id));
    }

    private void SwitchBag(Key key)
    {
        if (_latestSnapshot != null) _inventory.RequestPage((int)key - (int)Key.F1);
    }

    private bool HandleInventorySelection(InputEvent input)
    {
        if (input is InputEventKey k)
        {
            GetViewport().SetInputAsHandled();
            if (!k.Pressed || k.Echo) return true;
            var action = DesktopBindings.Resolve(k.Keycode);
            if (action is >= Key.F1 and <= Key.F5) SwitchBag(action);
            else FinishPicker(true);
            return true;
        }
        if (input is not InputEventMouseButton mouse || _inventory.GetGlobalRect().HasPoint(mouse.Position))
            return false;
        GetViewport().SetInputAsHandled();
        if (mouse.Pressed && mouse.ButtonIndex is MouseButton.Left or MouseButton.Right or MouseButton.Middle)
            FinishPicker(true);
        return true;
    }

    private void PickItem(DungeonViewSnapshot snap, string prompt, Func<ItemSnapshot?, bool> allow,
        Action<ItemSnapshot?> choose, Action? cancel = null, bool mainBag = false,
        Func<ItemSnapshot, int>? available = null, string? itemPrefix = null, bool preview = false)
    {
        if (!ReferenceEquals(snap, _latestSnapshot) || _picker != null || !HasActiveViewSession) return;
        InterruptInput();
        HideItemHint();
        if (_inventory.Visible && !HasModalOpen())
        {
            _picker = new(snap, prompt, allow, choose, cancel, null);
            if (mainBag) _bagId = 0;
            RefreshInventory(snap.Hero);
        }
        else
        {
            var layer = MenuLayer.Open(this, "InventoryWindow");
            _picker = new(snap, prompt, allow, choose, cancel, layer, available, itemPrefix, preview);
            if (mainBag) _windowBag = 0;
            ShowBagWindow(_picker, layer);
        }
    }

    private void ChooseItem(DungeonViewSnapshot snap, ItemSnapshot? item)
    {
        if (_picker is not { } state || !ReferenceEquals(state.Snapshot, snap) ||
            !ReferenceEquals(snap, _latestSnapshot) || !state.Allow(item) ||
            item != null && !ReferenceEquals(OwnedItem(snap.Hero, item.ItemId), item)) return;
        if (!state.Preview) FinishPicker(false);
        state.Choose(item);
    }

    private void FinishPicker(bool cancelled)
    {
        if (_picker is not { } state) return;
        _picker = null;
        CancelPress();
        if (state.Window is { } window)
        {
            window.Dismissed = null;
            if (window.Visible) window.Close();
        }
        else if (_latestSnapshot is { } live) RefreshInventory(live.Hero);
        if (cancelled && ReferenceEquals(state.Snapshot, _latestSnapshot)) state.Cancel?.Invoke();
    }

    private void ShowBagWindow(InventoryPicker state, MenuLayer layer)
    {
        var snap = state.Snapshot;
        var panel = UiScenes.Create<InventoryWindowView>("panel/dungeon/inventory_window");
        layer.Mount(panel);
        void Place() => panel.Position = ((layer.Surface.Size - panel.Size - new Vector2(0, 14)) / 2).Round();
        layer.Resized += Place;
        Place();
        bool Current() => ReferenceEquals(state, _picker) && ReferenceEquals(snap, _latestSnapshot) && HasActiveViewSession;
        panel.BagChanged += id =>
        {
            if (!Current()) return;
            CancelPress();
            _windowBag = id;
        };
        BindInventoryView(panel, (slot, id) =>
        {
            if (!Current()) return;
            var item = OwnedItem(snap.Hero, id);
            if (item != null || id == HeroIntent.WaterskinQuickSlotItemId) ChooseItem(snap, item);
        }, (slot, id) =>
        {
            if (Current()) ShowItemActions(snap, slot.DisplayItem, infoOnly: true);
        }, layer);
        layer.HandleKey = key =>
        {
            if (!Current()) return false;
            if (key is >= Key.F1 and <= Key.F5) panel.SelectPage((int)key - (int)Key.F1);
            else if (key is Key.I or Key.F) layer.Close();
            else return false;
            return true;
        };
        layer.Dismissed = () => { if (ReferenceEquals(_picker, state)) FinishPicker(true); };
        panel.Bind(snap.Hero, _windowBag, state.Prompt, state.Allow, state.Available, state.ItemPrefix);
    }

    private ItemSlotView WindowSlot(Control host, string name, ItemSnapshot? item, bool water, Vector2 at, Vector2 size,
        bool equipped = false)
    {
        var slot = ItemScene("res://scenes/ui/component/dungeon/item_slot.tscn").Instantiate<ItemSlotView>();
        slot.Name = name;
        slot.Theme = _inventory.Theme;
        // 导出的场景会缓存常驻格的 17×24 最小尺寸。入树后再缩小，避免快捷格重叠。
        host.AddChild(slot);
        slot.CustomMinimumSize = size;
        slot.Size = size;
        slot.Position = at;
        SetSlot(slot, item, water, equipped);
        return slot;
    }

    private void AimWithoutSource()
    {
        if (!IsAimingMode) return;
        _aimEnemy = null;
        _dungeonCanvas.MarkAimTarget(-1, -1);
    }

    private void OpenQuickBag() => OpenQuickBag(null);

    private void OpenQuickBag(ItemSnapshot? bag)
    {
        if (!CanAcceptMapInput() || _latestSnapshot is not { } snap || CancelSelection()) return;
        var hero = snap.Hero;
        if (bag != null && !ReferenceEquals(bag, OwnedItem(hero, bag.ItemId))) return;
        var carried = hero.Backpack.Where(i => (bag == null || i.ContainerId == bag.ItemId) && i.QuickSlottable &&
            i.Category is not (ItemCategory.Bag or ItemCategory.Artifact)).Cast<ItemSnapshot?>();
        if (!hero.WaterskinLost && (bag == null || bag.ItemId == WaterskinPage(hero))) carried = carried.Prepend(null);
        carried = carried.OrderBy(i => DisplayOrder(i?.Category ?? ItemCategory.Potion));
        var equipment = bag == null ? EquipmentSlots(hero).OfType<ItemSnapshot>().Where(i => i.QuickSlottable)
            .OrderBy(i => DisplayOrder(i.Category)).ToArray() : [];
        var items = equipment.Cast<ItemSnapshot?>().Concat(carried).ToArray();
        if (items.Length == 0) return;
        InterruptInput();
        var source = bag != null ? hero.QuickSlots.FirstOrDefault(q => q.ItemId == bag.ItemId) : null;
        var layer = MenuLayer.Open(this, "QuickBag");
        string title = T("windows.wndquickbag.title");
        int cols = Math.Min(items.Length, 14);
        var titleFont = SpdTypography.DialogFont(8);
        float width = Math.Max(cols * 17 - 1, titleFont.GetStringSize(title, fontSize: 8).X);
        int rows = (items.Length + cols - 1) / cols;
        int slotHeight = Math.Clamp(((int)layer.Surface.Size.Y - 100) / rows - 1, 16, 20);
        int height = 9 + rows * (slotHeight + 1);
        var panel = layer.PanelView("dungeon/quick_bag");
        panel.Size = new(width + 12, height + 12);
        layer.Mount(panel);
        void Place()
        {
            float center = bag != null && _inventory.Visible
                ? _inventory.GetGlobalRect().GetCenter().X / layer.Surface.Scale.X : layer.Surface.Size.X / 2;
            float left = Math.Clamp(center - panel.Size.X / 2, 0, Math.Max(0, layer.Surface.Size.X - panel.Size.X));
            panel.Position = new Vector2(left, layer.Surface.Size.Y - 24 - panel.Size.Y).Round();
        }
        layer.Resized += Place;
        Place();
        Caption(panel, "Title", title, dialog: true).Size = new(width, 10);
        foreach (var (index, item) in items.Index())
        {
            var slot = WindowSlot(panel, "QuickBagSlot" + index, item, item == null,
                new(6 + index % cols * 17, 16 + index / cols * (slotHeight + 1)), new(16, slotHeight), equipped: index < equipment.Length);
            BindQuickBagGesture(slot, _ =>
            {
                if (!ReferenceEquals(_latestSnapshot, snap)) return;
                layer.Close();
                var primary = ItemActions(hero, item).FirstOrDefault(a => a.Primary);
                if (primary == null) ShowItemActions(snap, item);
                else if (primary.Enabled)
                {
                    primary.Execute();
                    if (IsAimingMode && source != null)
                        MarkAimSource(_quickSlotButtons[source.SlotIndex], source.SlotIndex);
                    else AimWithoutSource();
                }
            }, _ => ShowItemActions(snap, item, parentBag: layer), layer);
        }
    }
}
