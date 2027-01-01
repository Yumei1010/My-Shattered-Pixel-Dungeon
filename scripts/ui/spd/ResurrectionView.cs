// SPD 4.0.3 (0fbf411d), WndResurrect. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya, Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class ResurrectionView : Panel
{
    [Signal] public delegate void SlotRequestedEventHandler(int index);
    [Signal] public delegate void ConfirmRequestedEventHandler();
    private readonly ItemSlotView[] _slots = new ItemSlotView[2];
    private readonly Label[] _empty = new Label[2];
    private static string ReviveText(string name) => T("windows.wndresurrect." + name);

    internal void Refresh(int index, bool empty, Action<ItemSlotView> render)
    {
        render(_slots[index]);
        _slots[index].Disabled = false;
        _empty[index].Visible = empty;
    }

    internal void Bind(Func<int, ItemSlotView> create)
    {
        var panel = this;
        var surface = GetParentControl();
        var icon = panel.GetNode<TextureRect>("Icon");
        icon.Texture = SpdUiAtlas.GetItemSprite(ItemCatalog.Get(ItemDefinitionId.Ankh).SpriteRect);
        FitTitle(panel.GetNode<Label>("Title"), ReviveText("title"));
        var scroll = panel.GetNode<ScrollContainer>("Scroll");
        var body = BindBody(scroll.GetNode<RichTextLabel>("Body"), ReviveText("message"));
        var slots = _slots;
        var empty = _empty;
        for (int i = 0; i < slots.Length; i++)
        {
            int index = i;
            var slot = slots[i] = create(i);
            slot.Flat = false;
            Skin(slot, "red_button");
            slot.UseButtonFrame();
            empty[i] = Text(slot, "?", 0, 0, 36, 36, 16);
            slot.Pressed += () => EmitSignal(SignalName.SlotRequested, index);
        }

        var confirm = Btn(panel, "ConfirmResurrection", ReviveText("confirm"), 6, 120, 120, 20,
            () => EmitSignal(SignalName.ConfirmRequested), "red_button");
        void Layout()
        {
            float h = Mathf.Clamp(body.GetContentHeight(), 18, Math.Max(18, surface.Size.Y - 110));
            scroll.Size = new(120, h);
            for (int i = 0; i < slots.Length; i++) slots[i].Position = new(25 + 46 * i, 34 + h);
            confirm.Position = new(6, 80 + h);
            panel.Size = new(132, 106 + h);
            panel.Position = ((surface.Size - panel.Size) / 2).Round();
        }
        surface.Resized += Layout;
        TreeExiting += () => surface.Resized -= Layout;
        body.MinimumSizeChanged += Layout;
        Layout();
    }
}
