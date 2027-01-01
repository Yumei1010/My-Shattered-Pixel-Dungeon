// SPD 4.0.3 (0fbf411d), WndSadGhost, WndEnergizeItem, TrinketCatalyst.WndTrinket. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>对话、奖励和炼金确认共享标题与可滚动正文。底部操作只发出当前窗口的局部信号。</summary>
public sealed partial class RewardView : ItemDialogView
{
    [Signal] public delegate void ChoiceRequestedEventHandler(int index);
    [Signal] public delegate void ConfirmRequestedEventHandler();
    [Signal] public delegate void DismissRequestedEventHandler();

    internal sealed record Header(Texture2D Icon, string Title, string Description);
    internal sealed record Equipment(bool Armor, string Title, ItemSpriteRect Icon, int Strength);
    internal sealed record Option(string Name, string Text, ItemSpriteRect Icon);

    private RichTextLabel _body = null!;
    private Control _actions = null!;

    private void Bind(Header header, int height)
    {
        if (_body != null) throw new InvalidOperationException("Reward view already bound.");
        GetNode<TextureRect>("Icon").Texture = header.Icon;
        FitTitle(GetNode<Label>("RewardTitle"), header.Title);
        _body = BindBody(GetNode<RichTextLabel>("RewardDescription"), header.Description);
        _body.FitContent = false;
        _body.ScrollActive = true;
        _body.MouseFilter = MouseFilterEnum.Stop;
        _actions = GetNode<Control>("Actions");
        _actions.Size = new(120, height);
        _actions.Visible = height > 0;
        Fit();
    }

    internal void BindMessage(Header header) => Bind(header, 0);

    internal void BindEquipment(Header header, IReadOnlyList<Equipment> items)
    {
        Bind(header, 32);
        foreach (var (index, item) in items.Index())
        {
            var button = Choice(index, item.Armor ? "GhostArmor" : "GhostWeapon", item.Armor ? 63 : 26, 0, 32, 32);
            InventoryIcon(button, item.Icon, 8, 8);
            RightItemDigits(button, "StrengthBadge", $"{item.Strength}?", new Color("ff8800"), top: 2, inset: 2);
            button.TooltipText = item.Title;
        }
    }

    internal void BindTrinkets(Header header, IReadOnlyList<Option> options)
    {
        Bind(header, 24);
        foreach (var (index, option) in options.Index())
        {
            var button = Choice(index, option.Name, 5 + index * 29, 0, 24, 24);
            InventoryIcon(button, option.Icon, 4, 4);
            button.TooltipText = option.Text;
        }
    }

    internal void BindEnergy(Header header, IReadOnlyList<Option> options)
    {
        Bind(header, Math.Max(0, 19 * options.Count - 1));
        foreach (var (index, option) in options.Index())
        {
            var button = Choice(index, option.Name, 0, index * 19, 120, 18);
            ItemActionView.ConversionCaption(button, option.Icon, option.Text);
        }
    }

    private Button Choice(int index, string name, int x, int y, int width, int height)
    {
        Button button = null!;
        button = Btn(_actions, name, "", x, y, width, height, () =>
        {
            if (Active(button)) EmitSignal(SignalName.ChoiceRequested, index);
        }, "red_button");
        return button;
    }

    internal void BindPreview(Header header, string confirmKey, string confirm, string cancelKey, string cancel)
    {
        Bind(header, 16);
        ActionButton(confirmKey, confirm, 0, 59, SignalName.ConfirmRequested);
        ActionButton(cancelKey, cancel, 61, 59, SignalName.DismissRequested);
    }

    internal void BindOutput(Header header, string cancel)
    {
        Bind(header, 16);
        ActionButton("DismissOutput", cancel, 0, 120, SignalName.DismissRequested);
    }

    private void ActionButton(string key, string text, int x, int width, StringName signal)
    {
        Button button = null!;
        button = Btn(_actions, key, text, x, 0, width, 16, () =>
        {
            if (Active(button)) EmitSignal(signal);
        }, "red_button");
    }

    protected override void Fit()
    {
        if (_actions == null || !IsInsideTree()) return;
        float height = Math.Min(_body.GetContentHeight(), Math.Max(12, (int)AvailableSize.Y - 44 - _actions.Size.Y));
        _body.Size = new(120, height);
        _actions.Position = new(6, 29 + height);
        Size = new(132, _actions.Position.Y + _actions.Size.Y + 7);
    }
}
