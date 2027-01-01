// SPD 4.0.3 (0fbf411d), DriedRose.WndGhostHero, ItemButton. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>两个装备位分别转发选物、取回和长按预览。装备归属由页面按打开时的快照校验。</summary>
public sealed partial class GhostOutfitView : ItemDialogView
{
    [Signal] public delegate void SelectRequestedEventHandler(bool weapon);
    [Signal] public delegate void ReclaimRequestedEventHandler(bool weapon);
    [Signal] public delegate void InspectRequestedEventHandler(bool weapon);

    private RichTextLabel _body = null!;

    internal void Bind(ItemSpriteRect icon, string title, string description, ItemSnapshot? weapon, ItemSnapshot? armor,
        Action<Button, Action, Action> bindHold)
    {
        if (_body != null) throw new InvalidOperationException("Ghost outfit already bound.");
        InventoryIcon(this, icon, 6, 6);
        DialogTitle(this, title, 25, 6, 97, 16, HorizontalAlignment.Left);
        _body = BindBody(GetNode<RichTextLabel>("Description"), description);
        _body.FitContent = false;
        _body.ScrollActive = true;
        _body.MouseFilter = MouseFilterEnum.Stop;
        // 启用滚动后用原始正文宽度重新排版，再量取高度。
        _body.Size = new(116, 10);
        BindSlot(true, weapon, bindHold);
        BindSlot(false, armor, bindHold);
        Fit();
    }

    private void BindSlot(bool weapon, ItemSnapshot? equipped, Action<Button, Action, Action> bindHold)
    {
        string slot = weapon ? "Weapon" : "Armor";
        var button = GetNode<Button>("Select" + slot);
        void Request(StringName signal)
        {
            if (Active(button)) EmitSignal(signal, weapon);
        }
        if (equipped == null)
        {
            var glyph = Art(button, "backpack", 8, 8, 16);
            glyph.StretchMode = TextureRect.StretchModeEnum.KeepCentered;
            glyph.Texture = GD.Load<Texture2D>(weapon ? "res://resource/art/items/weapon_holder.tres" : "res://resource/art/items/armor_holder.tres");
            BindButton(button, () => Request(SignalName.SelectRequested));
            return;
        }

        button.Name = "Reclaim" + slot;
        InventoryIcon(button, equipped.SpriteRect, 8, 8);
        string strength = equipped.Identified ? $":{equipped.StrReq}" : $"{equipped.StrReq}?";
        RightItemDigits(button, "StrengthBadge", strength, equipped.Identified ? Colors.White : new Color("ff8800"),
            top: 2, inset: 2);
        if (equipped.Identified && equipped.Level != 0)
            RightItemDigits(button, "UpgradeBadge", equipped.Level.ToString("+0;-0"),
                new Color(equipped.Level > 0 ? "44ff44" : "ff4444"), top: button.Size.Y - 9, inset: 2);
        BindButton(button, () => { });
        bindHold(button, () => Request(SignalName.ReclaimRequested), () => Request(SignalName.InspectRequested));
    }

    protected override void Fit()
    {
        if (_body == null || !IsInsideTree()) return;
        float height = Math.Min(_body.GetContentHeight(), Math.Max(12, DetailHeight(AvailableSize) - 66));
        _body.Size = new(116, height);
        Size = new(128, height + 66);
    }
}
