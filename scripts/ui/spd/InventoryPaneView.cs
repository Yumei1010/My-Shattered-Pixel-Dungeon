// SPD 4.0.3 (0fbf411d), InventoryPane, QuickSlotButton, WndBag, WndQuickBag. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.ui.spd.InventoryLayout;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>常驻背包。页面记住选中的袋子，本场景只显示当前快照并发出操作请求。</summary>
public sealed partial class InventoryPaneView : InventoryView
{
    [Signal] public delegate void BagRequestedEventHandler(int bagId);
    [Signal] public delegate void SlotEnteredEventHandler(ItemSlotView slot);
    [Signal] public delegate void SlotExitedEventHandler(ItemSlotView slot);
    [Signal] public delegate void ContextRequestedEventHandler(ItemSlotView slot, int itemId, MouseButton button, Vector2 pointer);

    private readonly List<ItemSlotView> _gear = [], _items = [];
    private readonly Dictionary<int, Button> _extraTabs = [];
    private readonly List<CanvasItem> _slotForeground = [];
    private Label _goldLabel = null!, _bagPrompt = null!, _energyCount = null!;
    private TextureRect _energyIcon = null!;
    private ItemSnapshot?[] _pages = [];

    public override void _Ready()
    {
        _goldLabel = GetNode<Label>("GoldLabel");
        _bagPrompt = GetNode<Label>("SelectionPrompt");
        _energyCount = GetNode<Label>("EnergyCount");
        _energyIcon = GetNode<TextureRect>("EnergyIcon");
        SpdTypography.ApplyBitmap(_goldLabel);
        SpdTypography.ApplyBitmap(_energyCount);
        RefreshTypography();
        GetNode<Button>("MainBag").Pressed += () => RequestPage(0);
        GetNode<Button>("SeedPouch").Pressed += () =>
            RequestPage(Array.FindIndex(_pages, b => b?.DefinitionId == ItemDefinitionId.VelvetPouch));

        void CreateSlot(string parent, List<ItemSlotView> slots)
        {
            var slot = UiScenes.Create<ItemSlotView>("component/dungeon/item_slot");
            slot.Name = parent + slots.Count;
            BindPaneSlot(slot);
            GetNode(parent).AddChild(slot);
            slots.Add(slot);
        }
        for (int i = 0; i < EquipmentPlaceholders.Length; i++) CreateSlot("Equipment", _gear);
        for (int i = 0; i < HeroBelongingsState.BackpackCapacity; i++) CreateSlot("Items", _items);
        var overflow = GetNode<ItemSlotView>("Overflow");
        BindPaneSlot(overflow);
        _items.Add(overflow);
        _slotForeground.AddRange([_goldLabel, GetNode<TextureRect>("Coin"), _energyCount, _energyIcon,
            GetNode<TextureRect>("MainBag/Glyph"), GetNode<TextureRect>("SeedPouch/Glyph")]);
    }

    internal void RefreshTypography() => SpdTypography.StyleLabel(_bagPrompt);

    internal void RequestPage(int index)
    {
        if (index >= 0 && index < _pages.Length && IsInsideTree() && !IsQueuedForDeletion())
            EmitSignal(SignalName.BagRequested, _pages[index]?.ItemId ?? 0);
    }

    internal ItemSlotView? FindSlot(int id) => _gear.Concat(_items).FirstOrDefault(slot => slot.ItemId == id);

    private void BindPaneSlot(ItemSlotView slot)
    {
        BindSlot(slot);
        slot.MouseEntered += () => EmitSignal(SignalName.SlotEntered, slot);
        slot.MouseExited += () => EmitSignal(SignalName.SlotExited, slot);
        slot.GuiInput += input =>
        {
            if (input is not InputEventMouseButton { ButtonIndex: MouseButton.Right or MouseButton.Middle, Pressed: true } mouse) return;
            slot.AcceptEvent();
            if (!slot.Disabled && slot.ItemId is int id)
                EmitSignal(SignalName.ContextRequested, slot, id, (int)mouse.ButtonIndex, slot.GetGlobalTransform() * mouse.Position);
        };
    }

    internal void SetDimmed(bool dimmed)
    {
        var faded = new Color(1, 1, 1, .3f);
        foreach (var slot in _gear) slot.SetDimmed(dimmed);
        foreach (var slot in _items) slot.SetDimmed(dimmed);
        foreach (var item in _slotForeground)
            item.SelfModulate = dimmed && item.Modulate.A > .3f ? faded : Colors.White;
    }

    private void UpdateHeader(HeroSnapshot hero, string? prompt)
    {
        _goldLabel.Text = hero.Gold.ToString();
        var coin = GetNode<Control>("Coin");
        coin.Position = _goldLabel.Position + new Vector2(SpdTypography.BitmapWidth(_goldLabel) + 1, 0);
        _bagPrompt.Visible = prompt != null;
        _bagPrompt.Text = _bagPrompt.TooltipText = prompt ?? "";
        _goldLabel.Visible = coin.Visible = prompt == null;
        _energyCount.Visible = _energyIcon.Visible = prompt == null && hero.AlchemyEnergy > 0;
        _energyCount.Text = hero.AlchemyEnergy.ToString();
        _energyCount.Position = new(coin.Position.X + 9, 4);
        _energyIcon.Position = new(_energyCount.Position.X + SpdTypography.BitmapWidth(_energyCount) + 1, 5);
    }

    internal int Render(HeroSnapshot hero, int preferredBag, Func<ItemSnapshot, string> title,
        string? prompt = null, Func<ItemSnapshot?, bool>? allow = null)
    {
        UpdateHeader(hero, prompt);
        _pages = BagPages(hero);
        var active = _pages.FirstOrDefault(b => b?.ItemId == preferredBag);
        int bagId = active?.ItemId ?? 0;
        UpdateTabs(hero, active, title);
        void SetSlot(ItemSlotView slot, ItemSnapshot? item, string? holder = null, bool water = false, bool equipped = false)
            => RenderSlot(slot, hero, item, allow, holder, water, equipped);

        var equipped = EquipmentSlots(hero);
        for (int i = 0; i < _gear.Count; i++)
            SetSlot(_gear[i], equipped[i], EquipmentPlaceholders[i], equipped: true);

        var contents = hero.Backpack.Where(i => i.ContainerId == bagId && i.Category != ItemCategory.Bag).ToList();
        // 子袋首格表示容器本身。主包满时沿用顶栏水袋入口，避免遮挡第二十件物品。
        bool full = active == null && contents.Count == hero.BackpackCapacity;
        bool waterHere = bagId == WaterskinPage(hero);
        int first = active == null ? 0 : 1;
        int waterSlot = full ? _items.Count - 1 : waterHere ? first : -1;
        int offset = first + (waterHere && !full ? 1 : 0);
        _items[^1].Visible = full && !hero.WaterskinLost;
        var order = new List<(Button Slot, int Priority)>();
        for (int i = 0; i < _items.Count; i++)
        {
            var slot = _items[i];
            int priority = int.MaxValue;
            if (active != null && i == 0)
            {
                SetSlot(slot, active);
                slot.TooltipText = title(active);
                priority = -1;
            }
            else if (i == waterSlot)
            {
                SetSlot(slot, null, water: true);
                priority = DisplayOrder(ItemCategory.Potion);
            }
            else if (i < _items.Count - 1 && i - offset < contents.Count)
            {
                var item = contents[i - offset];
                SetSlot(slot, item);
                priority = DisplayOrder(item.Category);
            }
            else SetSlot(slot, null);
            if (i < _items.Count - 1) order.Add((slot, priority));
        }

        // 仅调整网格子节点顺序，同类物品保持快照顺序，回调仍按实例号绑定。
        var grid = GetNode("Items");
        foreach (var (index, entry) in order.OrderBy(pair => pair.Priority).Index())
            if (entry.Slot.GetIndex() != index) grid.MoveChild(entry.Slot, index);
        return bagId;
    }

    private void UpdateTabs(HeroSnapshot hero, ItemSnapshot? active, Func<ItemSnapshot, string> title)
    {
        var bags = _pages.OfType<ItemSnapshot>();
        GetNode<Button>("MainBag").Modulate = active != null ? Colors.Gray : Colors.White;
        var pouch = GetNode<Button>("SeedPouch");
        pouch.Visible = bags.Any(i => i.DefinitionId == ItemDefinitionId.VelvetPouch);
        pouch.Modulate = active?.DefinitionId == ItemDefinitionId.VelvetPouch ? Colors.White : Colors.Gray;
        foreach (var (id, tab) in _extraTabs.ToArray())
        {
            if (bags.Any(b => b.ItemId == id)) continue;
            _extraTabs.Remove(id);
            _slotForeground.Remove(tab.GetNode<TextureRect>("Glyph"));
            RemoveChild(tab);
            tab.QueueFree();
        }
        bool compact = _pages.Length == 5 && active == null && hero.UsedBackpackSlots == hero.BackpackCapacity;
        int tabWidth = compact ? 13 : 17;
        pouch.Size = new(tabWidth, 14);
        int x = pouch.Visible ? 112 + tabWidth : 112;
        foreach (var bag in bags.Where(i => i.DefinitionId != ItemDefinitionId.VelvetPouch))
        {
            int id = bag.ItemId;
            if (!_extraTabs.TryGetValue(id, out var tab))
            {
                tab = (Button)pouch.Duplicate(0);
                tab.Name = "ExtraBag" + id;
                _extraTabs.Add(id, tab);
                tab.Pressed += () => RequestPage(Array.FindIndex(_pages, b => b?.ItemId == id));
                AddChild(tab);
                _slotForeground.Add(tab.GetNode<TextureRect>("Glyph"));
            }
            tab.Position = new Vector2(x, 14);
            tab.Size = new(tabWidth, 14);
            x += tabWidth;
            tab.GetNode<TextureRect>("Glyph").Texture = MenuWidgets.ArtTexture(BagTabIcon(bag));
            tab.Modulate = active == bag ? Colors.White : Colors.Gray;
            tab.TooltipText = title(bag);
            tab.Show();
        }
    }
}
