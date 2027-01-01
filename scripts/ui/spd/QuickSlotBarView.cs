// SPD 4.0.3 (0fbf411d), InventoryPane, QuickSlotButton, WndBag, WndQuickBag. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;
using static MyShatteredPixelDungeon.scripts.ui.spd.InventoryLayout;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>快捷栏按槽号发送意图。空槽也可绑定，实际使用时由页面重新读取当前快照。</summary>
public sealed partial class QuickSlotBarView : HBoxContainer
{
    [Signal] public delegate void GestureStartedEventHandler(ItemSlotView slot);
    [Signal] public delegate void GestureEndedEventHandler(ItemSlotView slot);
    [Signal] public delegate void ActivationRequestedEventHandler(int index);
    [Signal] public delegate void BindingRequestedEventHandler(int index, bool held);

    private readonly ItemSlotView[] _slots = new ItemSlotView[HeroQuickSlotsState.SlotCount];
    private readonly EquipmentGlow _glow = new();

    public override void _Ready()
    {
        for (int i = 0; i < _slots.Length; i++) BindSlot(i);
    }

    private void BindSlot(int index)
    {
        var slot = _slots[index] = GetNode<ItemSlotView>($"QuickSlotButton_{index + 1}");
        slot.ConfigureShortcut(index == 0, index == _slots.Length - 1);
        bool Active() => !IsQueuedForDeletion() && slot.CanInteract && slot.GetParent() == this;
        slot.GestureStarted += () =>
        {
            if (Active()) EmitSignal(SignalName.GestureStarted, slot);
            else slot.CancelGesture();
        };
        slot.GestureEnded += () => EmitSignal(SignalName.GestureEnded, slot);
        slot.ShortcutPressed += held =>
        {
            if (!Active()) return;
            if (held) EmitSignal(SignalName.BindingRequested, index, true);
            else EmitSignal(SignalName.ActivationRequested, index);
        };
        slot.GuiInput += input =>
        {
            if (input is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right or MouseButton.Middle } click
                || !Active()) return;
            slot.AcceptEvent();
            slot.CancelGesture();
            if (click.ButtonIndex == MouseButton.Middle) EmitSignal(SignalName.ActivationRequested, index);
            else EmitSignal(SignalName.BindingRequested, index, false);
        };
    }

    internal ItemSlotView GetSlot(int index) => _slots[index];

    internal void SetDimmed(bool dimmed)
    {
        foreach (var slot in _slots) slot.SetDimmed(dimmed);
    }

    internal void Render(HeroSnapshot hero, Func<QuickSlotSnapshot, ItemSnapshot?, string> title, Action<Button, string> setHint)
    {
        var slots = hero.QuickSlots;
        for (int i = 0; i < _slots.Length; i++)
        {
            var button = _slots[i];
            string action = $"quickslot_{i + 1}";
            var slot = slots.IsDefaultOrEmpty || i >= slots.Length || slots[i].Kind == QuickSlotBindingKind.Empty
                ? null : slots[i];
            var item = slot?.Kind == QuickSlotBindingKind.Item ? OwnedItem(hero, slot.ItemId) : null;
            var name = slot == null ? DesktopBindings.Actions.First(b => b.Id == action).Caption : title(slot, item);
            setHint(button, TitleCase(name) + DesktopBindings.Hint(action));
            button.RenderShortcut(slot, item, hero, _glow.For(item, hero));
        }
    }
}
