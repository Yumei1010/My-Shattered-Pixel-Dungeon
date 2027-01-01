// SPD 4.0.3 (0fbf411d), WndClericSpells. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>施法和查看模式共用法术栏。长按始终请求快捷绑定，右键交给页面打开菜单。</summary>
public sealed partial class SpellChoiceView : ItemDialogView
{
    [Signal] public delegate void ToggleRequestedEventHandler();
    [Signal] public delegate void CastRequestedEventHandler(int index);
    [Signal] public delegate void InfoRequestedEventHandler(int index);
    [Signal] public delegate void BindQuickRequestedEventHandler(int index);
    [Signal] public delegate void ContextRequestedEventHandler(int index);

    internal sealed record Entry(string Name, string Icon, string Tooltip, bool Affordable);
    private RichTextLabel _help = null!;

    internal void Bind(ItemSpriteRect tome, bool info, string title, string help, IReadOnlyList<Entry> entries,
        Action<Button, Action, Action> bindHold)
    {
        if (_help != null) throw new InvalidOperationException("Spell selection already bound.");
        if (info) Art(this, "info", 6, 6, 16);
        else InventoryIcon(this, tome, 6, 6);
        FitTitle(GetNode<Label>("ItemTitle"), title);
        var toggle = GetNode<Button>("ToggleSpellInfo");
        BindButton(toggle, () => { if (Active(toggle)) EmitSignal(SignalName.ToggleRequested); });
        if (info) InventoryIcon(toggle, tome, 0, 0);
        else Art(toggle, "info", 0, 0, 16);

        _help = BindBody(GetNode<RichTextLabel>("SpellList"), help);
        _help.MinimumSizeChanged += Fit;
        var row = GetNode<Control>("SpellRow");
        int start = (120 - entries.Count * 24 + 4) / 2;
        foreach (var (index, entry) in entries.Index())
        {
            var button = Btn(row, entry.Name, "", start + index * 24, 0, 20, 20, () => { }, "toast");
            button.TooltipText = entry.Tooltip;
            var image = Art(button, entry.Icon, 2, 2, 16);
            if (!entry.Affordable) image.Modulate = new Color(Colors.White, .3f);
            void Request(StringName signal)
            {
                if (Active(button)) EmitSignal(signal, index);
            }
            bindHold(button, () => Request(info ? SignalName.InfoRequested : SignalName.CastRequested),
                () => Request(SignalName.BindQuickRequested));
            button.GuiInput += input =>
            {
                if (input is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } || !Active(button)) return;
                button.AcceptEvent();
                EmitSignal(SignalName.ContextRequested, index);
            };
        }
        Fit();
    }

    protected override void Fit()
    {
        if (_help != null && IsInsideTree()) Size = new(132, 54 + _help.GetContentHeight());
    }
}
