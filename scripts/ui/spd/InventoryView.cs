// SPD 4.0.3 (0fbf411d), InventoryPane, QuickSlotButton, WndBag, WndQuickBag. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>两种背包共用的格子信号。只转发当前绑定，交互权限由页面判定。</summary>
public abstract partial class InventoryView : Panel
{
    [Signal] public delegate void GestureStartedEventHandler(ItemSlotView slot);
    [Signal] public delegate void GestureEndedEventHandler(ItemSlotView slot);
    [Signal] public delegate void ItemSelectedEventHandler(ItemSlotView slot, int itemId);
    [Signal] public delegate void ItemHeldEventHandler(ItemSlotView slot, int itemId);

    private readonly EquipmentGlow _glow = new();

    protected void BindSlot(ItemSlotView slot)
    {
        bool Active() => !IsQueuedForDeletion() && slot.CanInteract && IsAncestorOf(slot);
        slot.GestureStarted += () =>
        {
            if (Active()) EmitSignal(SignalName.GestureStarted, slot);
            else slot.CancelGesture();
        };
        slot.GestureEnded += () => EmitSignal(SignalName.GestureEnded, slot);
        slot.ItemSelected += id =>
        {
            if (slot.ItemId == id && Active()) EmitSignal(SignalName.ItemSelected, slot, id);
        };
        slot.ItemHeld += id =>
        {
            if (slot.ItemId == id && Active()) EmitSignal(SignalName.ItemHeld, slot, id);
        };
    }

    protected void RenderSlot(ItemSlotView slot, HeroSnapshot hero, ItemSnapshot? item,
        Func<ItemSnapshot?, bool>? allow, string? placeholder = null, bool water = false, bool equipped = false,
        Func<ItemSnapshot, int>? available = null, bool dimEmpty = false)
    {
        bool excluded = item == null && !water ? dimEmpty : water && hero.WaterskinLost || allow?.Invoke(item) == false;
        bool canHold = allow != null || water || item is { QuickSlottable: true };
        var display = item != null && available != null ? item with { Quantity = available(item) } : item;
        slot.Render(display, hero, _glow.For(display, hero), placeholder, water, equipped, excluded, canHold);
    }
}
