// SPD 4.0.3 (0fbf411d), WndInfoItem, WndUseItem, WndBag, WndAlchemizeItem. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>操作窗口只持有按钮信息。排序后仍按原始下标请求动作，不持有命令或回调。</summary>
public sealed partial class ItemActionView : ItemInfoView
{
    [Signal] public delegate void ActionRequestedEventHandler(int index);
    [Signal] public delegate void JournalRequestedEventHandler();

    internal sealed record Entry(string Key, string Caption, bool Primary = false, bool Enabled = true,
        ItemSpriteRect? Icon = null);

    internal void Bind(ItemSnapshot? item, string name, string description, IReadOnlyList<Entry> entries)
    {
        BindItem(item, name, description);
        var journal = GetNode<TextureButton>("Body/Header/Journal");
        journal.Show();
        journal.Pressed += () =>
        {
            if (Active(journal)) EmitSignal(SignalName.JournalRequested);
        };

        bool context = Description == null;
        var actions = entries.Index();
        if (context) actions = actions.OrderByDescending(pair => pair.Item.Primary);
        HBoxContainer? row = null;
        foreach (var (index, entry) in actions)
        {
            Button button = null!;
            if (entry.Icon is { } icon)
            {
                var line = MenuWidgets.Row(Actions, 18);
                button = MenuWidgets.Btn(line, entry.Key, "", 0, 0, 120, 18, Request, "red_button");
                button.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
                ConversionCaption(button, icon, entry.Caption);
            }
            else if (!context && entry.Key is "Pack" or "Unpack")
            {
                // 收纳按钮放在笔记旁，避免将底栏挤到第二行。
                var header = journal.GetParent<Control>();
                button = MenuWidgets.Btn(header, "Action" + entry.Key, "", 0, 0, 16, 16, Request, "");
                button.TooltipText = entry.Caption;
                bool pouch = entry.Key == "Pack" && item?.Category is ItemCategory.Seed or ItemCategory.Runestone;
                MenuWidgets.Art(button, pouch ? "seed_pouch" : "backpack", 0, 0, 16);
                header.MoveChild(button, journal.GetIndex());
            }
            else
            {
                if (row == null || row.GetChildCount() >= (context ? 1 : 3))
                    row = UiScenes.Add<HBoxContainer>(Actions, "component/dungeon/item_action_row");
                button = CreateButton(context);
                button.Name = "Action" + entry.Key;
                button.Text = entry.Caption;
                if (entry.Primary)
                    foreach (string color in new[] { "font_color", "font_hover_color", "font_pressed_color" })
                        button.AddThemeColorOverride(color, SpdUiAtlas.TitleGold);
                button.Pressed += Request;
                row.AddChild(button);
            }
            button.Disabled = !entry.Enabled;

            void Request()
            {
                if (Active(button)) EmitSignal(SignalName.ActionRequested, index);
            }
        }
    }

    internal void BindContext(string title, Texture2D icon, IReadOnlyList<Entry> entries)
    {
        BindHeader(title, icon);
        foreach (var (index, entry) in entries.Index())
        {
            var button = CreateButton(context: true);
            button.Name = entry.Key;
            button.Text = entry.Caption;
            button.Disabled = !entry.Enabled;
            button.Pressed += () =>
            {
                if (Active(button)) EmitSignal(SignalName.ActionRequested, index);
            };
            Actions.AddChild(button);
        }
    }

    private bool Active(BaseButton button) => !IsQueuedForDeletion() && !button.Disabled &&
        !button.IsQueuedForDeletion() && button.IsVisibleInTree() && IsAncestorOf(button);

    internal static Button CreateButton(bool context)
    {
        var button = UiScenes.Create<Button>("component/dungeon/item_action");
        int size = context ? 6 : 8;
        if (context) button.CustomMinimumSize = new(0, 12);
        button.AddThemeFontSizeOverride("font_size", size);
        SpdTypography.StyleLabel(button, dialog: true);
        return button;
    }

    internal static void ConversionCaption(Button button, ItemSpriteRect icon, string caption)
    {
        var content = UiScenes.Add<HBoxContainer>(button, "component/dungeon/conversion");
        content.GetNode<TextureRect>("Icon").Texture = SpdUiAtlas.GetItemSprite(icon);
        var label = content.GetNode<Label>("Caption");
        label.Text = caption;
        label.AddThemeFontSizeOverride("font_size", SpdTypography.FitDialogSize(caption, 100));
        SpdTypography.StyleLabel(label, dialog: true);
    }
}
