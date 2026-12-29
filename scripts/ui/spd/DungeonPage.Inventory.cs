// SPD 4.0.3 (0fbf411d), InventoryPane, QuickSlotButton, WndBag, WndQuickBag. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    // 水袋不占用背包实例号。空格没有绑定，永远不会进入选择回调。
    private sealed record InventoryPicker(DungeonViewSnapshot Snapshot, string Prompt,
        Func<ItemSnapshot?, bool> Allow, Action<ItemSnapshot?> Choose, Action? Cancel, MenuLayer? Window,
        Func<ItemSnapshot, int>? Available = null, string? ItemPrefix = null, bool Preview = false);

    private InventoryPicker? _picker;
    private Label _bagPrompt = null!;
    private int _windowBag;
    private Label _energyCount = null!;
    private TextureRect _energyIcon = null!;

    private void PickQuickSlotItem(int index)
    {
        if (CancelSelection() || !CanAcceptMapInput() || _latestSnapshot is not { } snap) return;
        PickItem(snap, T("ui.quickslotbutton.select_item"), i => i == null || i.QuickSlottable,
            i => DispatchHeroIntent(HeroIntent.BindQuickSlot(index, i?.ItemId ?? HeroIntent.WaterskinQuickSlotItemId)));
    }

    private void HoldItem(Button slot)
    {
        HideItemHint();
        if (slot.Disabled || !_itemIds.TryGetValue(slot, out var id) || _latestSnapshot is not { } snap) return;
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
        if (_latestSnapshot is not { } snap) return;
        int index = (int)key - (int)Key.F1;
        var pages = BagPages(snap.Hero);
        if (index < pages.Length) SelectBag(pages[index]?.ItemId ?? 0);
    }

    // 原版 Generator.Category.order 对容器按图集编号排序，不能取获得顺序。
    private static IEnumerable<ItemSnapshot> OrderedBags(HeroSnapshot hero) =>
        hero.Backpack.Where(i => i.Category == ItemCategory.Bag).OrderBy(i => i.SpriteRect.Y).ThenBy(i => i.SpriteRect.X);

    private static string BagTabIcon(ItemSnapshot? bag) => bag?.DefinitionId switch
    {
        ItemDefinitionId.VelvetPouch => "seed_pouch",
        ItemDefinitionId.ScrollHolder => "scroll_holder",
        ItemDefinitionId.PotionBandolier => "potion_bandolier",
        ItemDefinitionId.MagicalHolster => "wand_holster",
        _ => "backpack"
    };

    private static ItemSnapshot?[] BagPages(HeroSnapshot hero) => [null, .. OrderedBags(hero)];

    // 水袋由露珠计数表示，没有可存放 ContainerId 的物品实例。
    private static int WaterskinPage(HeroSnapshot hero)
    {
        if (hero.WaterskinLost) return -1;
        var belt = hero.Backpack.FirstOrDefault(i => i.DefinitionId == ItemDefinitionId.PotionBandolier);
        return belt != null && hero.Backpack.Count(i => i.ContainerId == belt.ItemId) < belt.Capacity ? belt.ItemId : 0;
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

    private void UpdatePickerHeader()
    {
        bool inline = _picker is { Window: null };
        _bagPrompt.Visible = inline;
        _bagPrompt.Text = inline ? _picker!.Prompt : "";
        _bagPrompt.TooltipText = _bagPrompt.Text;
        _goldLabel.Visible = !inline;
        var coin = _inventory.GetNode<Control>("Coin");
        coin.Visible = !inline;
        int energy = _latestSnapshot?.Hero.AlchemyEnergy ?? 0;
        _energyCount.Visible = _energyIcon.Visible = !inline && energy > 0;
        _energyCount.Text = energy.ToString();
        _energyCount.Position = new(coin.Position.X + 9, 4);
        _energyIcon.Position = new(_energyCount.Position.X + SpdTypography.BitmapWidth(_energyCount) + 1, 5);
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
        var hero = snap.Hero;
        var pages = BagPages(hero);
        var panel = Box(layer.Surface, "window", 0, 0, 156, 169);
        layer.Mount(panel);
        void Place() => panel.Position = ((layer.Surface.Size - panel.Size - new Vector2(0, 14)) / 2).Round();
        layer.Resized += Place;
        Place();
        float Currency(string name, int value, Color color, int right, int top)
        {
            var label = ItemDigits(panel, value.ToString(), 0, top, name, color);
            label.Position = new(right - label.Size.X, top);
            return label.Position.X;
        }
        float left;
        if (hero.AlchemyEnergy == 0)
        {
            left = Currency("BagGold", hero.Gold, SpdUiAtlas.TitleGold, 134, 8);
            Art(panel, "items/gold", 135, 4, 16);
        }
        else
        {
            float gold = Currency("BagGold", hero.Gold, SpdUiAtlas.TitleGold, 141, 5);
            float energy = Currency("BagEnergy", hero.AlchemyEnergy, EnergyBlue, 141, 12);
            left = Math.Min(gold, energy);
            Art(panel, "coin_sml", 143, 5, 7);
            Art(panel, "energy_sml", 142, 12, 8);
        }
        Text(panel, state.Prompt, 6, 5, left - 8, 14, 8, SpdUiAtlas.TitleGold, HorizontalAlignment.Left, SpdTypography.DialogFont(8));
        var grid = new Control { Position = new(6, 20), Size = new(144, 144), MouseFilter = MouseFilterEnum.Ignore };
        panel.AddChild(grid);
        var tabs = new List<Button>();
        void Select(int index)
        {
            if (index < 0 || index >= pages.Length || !ReferenceEquals(state, _picker)) return;
            _windowBag = pages[index]?.ItemId ?? 0;
            CancelPress();
            foreach (var child in grid.GetChildren()) { grid.RemoveChild(child); child.QueueFree(); }
            for (int i = 0; i < tabs.Count; i++) Skin(tabs[i], i == index ? "tab_selected" : "tab_unselected");
            var items = hero.Backpack.Where(i => i.ContainerId == _windowBag && i.Category != ItemCategory.Bag &&
                    (state.Available == null || state.Available(i) > 0))
                .OrderBy(i => DisplayOrder(i.Category)).ToList();
            var equipment = EquipmentSlots(hero);
            int waterIndex = _windowBag == WaterskinPage(hero) && items.Count < 20
                ? (index == 0 ? 0 : 1) + items.TakeWhile(i => DisplayOrder(i.Category) < DisplayOrder(ItemCategory.Potion)).Count()
                : -1;
            if (index != 0) items.Insert(0, pages[index]!);
            for (int i = 0; i < 25; i++)
            {
                bool skin = waterIndex >= 0 && i == 5 + waterIndex;
                var item = i < 5 ? equipment[i] : skin ? null :
                    items.ElementAtOrDefault(i - (waterIndex >= 0 && i > 5 + waterIndex ? 6 : 5));
                var display = item != null && i >= 5 && state.Available != null ? item with { Quantity = state.Available(item) } : item;
                string name = item != null && state.ItemPrefix != null && i >= 5 ? state.ItemPrefix + item.ItemId : "BagSlot" + i;
                var slot = WindowSlot(grid, name, display, skin, new(i % 5 * 29, i / 5 * 29), new(28, 28), equipped: i < 5);
                if (i < 5 && item == null)
                {
                    string holder = i switch { 0 => "weapon_holder", 1 => "armor_holder", 2 => "artifact_holder", 4 => "ring_holder", _ => "something" };
                    slot.GetNode<TextureRect>("Glyph").Texture = GD.Load<Texture2D>($"res://resource/art/items/{holder}.tres");
                }
                if (slot.Disabled || !state.Allow(item))
                {
                    slot.Disabled = true;
                    slot.Modulate = new Color(1, 1, 1, .35f);
                    continue;
                }
                BindHold(slot, () => ChooseItem(snap, item), () => ShowItemActions(snap, display, infoOnly: true), owner: layer);
            }
        }
        int width = 150 / pages.Length;
        foreach (var (index, bag) in pages.Index())
        {
            var tab = Btn(panel, "BagTab" + index, "", 3 + index * width, 166, width, 17,
                () => Select(index), "tab_unselected");
            tabs.Add(tab);
            Art(tab, BagTabIcon(bag), width / 2 - 5, 3, 10);
        }
        layer.HandleKey = key =>
        {
            if (key is >= Key.F1 and <= Key.F5) Select((int)key - (int)Key.F1);
            else if (key is Key.I or Key.F) layer.Close();
            else return false;
            return true;
        };
        layer.Dismissed = () => FinishPicker(true);
        Select(Math.Max(0, Array.FindIndex(pages, i => i?.ItemId == _windowBag)));
    }

    private Button WindowSlot(Control host, string name, ItemSnapshot? item, bool water, Vector2 at, Vector2 size, bool equipped = false)
    {
        var slot = ItemScene("res://scenes/ui/component/dungeon/item_slot.tscn").Instantiate<Button>();
        slot.Name = name;
        slot.Theme = _inventory.Theme;
        SpdTypography.ApplySlotBadges(slot);
        slot.CustomMinimumSize = size;
        slot.Size = size;
        slot.Position = at;
        host.AddChild(slot);
        var hero = _latestSnapshot!.Hero;
        SetSlot(slot, item, water ? "waterskin" : null, water ? HeroIntent.WaterskinQuickSlotItemId : null,
            water ? $"{hero.DewCharges}/{hero.MaxDewCharges}" : "", inPane: false, equipped: equipped);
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
        var panel = Box(layer.Surface, "window", 0, 0, width + 12, height + 12);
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
        Text(panel, title, 6, 4, width, 10, 8, SpdUiAtlas.TitleGold, font: titleFont);
        foreach (var (index, item) in items.Index())
        {
            var slot = WindowSlot(panel, "QuickBagSlot" + index, item, item == null,
                new(6 + index % cols * 17, 16 + index / cols * (slotHeight + 1)), new(16, slotHeight), equipped: index < equipment.Length);
            BindHold(slot, () =>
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
            }, () => ShowItemActions(snap, item, parentBag: layer), owner: layer);
        }
    }
}
