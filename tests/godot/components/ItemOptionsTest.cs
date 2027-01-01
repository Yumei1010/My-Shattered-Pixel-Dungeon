using Godot;
using MyShatteredPixelDungeon.scripts.ui.spd;

namespace MyShatteredPixelDungeon.GodotTests;

public sealed class ItemOptionsTest : INativeTest
{
    public string Name => "Item options, row requests and HUD hover lifecycle";

    public async Task RunAsync(NativeTestContext context)
    {
        var surface = context.AddNode(new Control { Size = new(360, 160), Position = new(12, 8), Scale = new(2, 2) });
        context.Runner.AddChild(surface);
        var options = UiScenes.Add<ItemOptionsView>(surface, "panel/dungeon/item_options");
        var events = new List<string>();
        options.OptionRequested += (index, held) => events.Add($"choose {index} {held}");
        options.InfoRequested += index => events.Add($"info {index}");
        var icon = InventoryViewTest.SampleHero().Backpack[0].SpriteRect;
        Action? hold = null;
        options.Bind("Select an item", icon, "Description",
            [new("Locked", "Disabled", false, HasInfo: true),
             new("Select", new string('长', 48), Icon: icon, HasInfo: true),
             new("Hold", "Hold", CanHold: true)],
            bindHold: (button, click, longPress) => { button.Pressed += click; hold = longPress; });
        await context.WaitFrames(4);

        var scroll = options.GetNode<ScrollContainer>("Choices");
        var rows = scroll.GetNode<VBoxContainer>("Rows");
        var locked = rows.GetChild<OptionRowView>(1);
        var select = rows.GetChild<OptionRowView>(2);
        var action = select.GetNode<Button>("Select");
        var more = select.GetNode<Button>("SelectInfo");
        context.True(options.Size.X == 156 && action.Size.X == 126 && action.Size.Y > 18, "wrapped row and info width");
        context.True(more.Position.X == action.Size.X && more.Size.Y == action.Size.Y, "separate info hit area");
        context.True(!scroll.GetVScrollBar().Visible && rows.Size.Y > scroll.Size.Y, "overflow remains scrollable");
        scroll.ScrollVertical = 10;
        context.True(scroll.ScrollVertical > 0, "hidden scrollbar can scroll");
        surface.Size = new(180, 320);
        await context.WaitFrames(3);
        context.True(options.Size.X == 132 && action.Size.X == 102 && more.Position.X == 102, "portrait reflow");
        surface.Size = new(360, 160);
        await context.WaitFrames(3);
        context.True(options.Size.X == 156 && rows.GetChildCount() == 4, "restore without rebinding");

        static void Press(Button button) => button.EmitSignal(BaseButton.SignalName.Pressed);
        Press(locked.GetNode<Button>("Locked"));
        Press(locked.GetNode<Button>("LockedInfo"));
        Press(more);
        Press(action);
        hold!();
        options.Hide();
        Press(action);
        Press(more);
        options.Show();
        options.QueueFree();
        Press(action);
        hold();
        context.Equal("info 0,info 1,choose 1 False,choose 2 True", string.Join(',', events), "only active requests");

        var hint = UiScenes.Add<ItemHintView>(surface, "component/dungeon/item_hint");
        var label = hint.GetNode<Label>("Caption");
        var first = new Button { Position = new(340, 0), Size = new(18, 18) };
        var second = new Button { Position = new(16, 90), Size = new(18, 18) };
        surface.AddChild(first);
        surface.AddChild(second);
        hint.Watch(first, "test", wrap: true);
        hint.Watch(first, new string('层', 30), wrap: true);
        first.EmitSignal(Control.SignalName.MouseEntered);
        hint.Advance(.29);
        context.True(!hint.Visible, "delay");
        hint.Advance(.02);
        context.True(hint.Visible && label.Text.Length == 30 && label.CustomMinimumSize.X == 75, "latest depth hint");
        context.True(hint.Position.Y > 0 && hint.GetRect().End.X <= surface.Size.X, "below and clamped");
        hint.Begin(second, () => "Water");
        first.EmitSignal(Control.SignalName.MouseExited);
        hint.Advance(.31);
        context.True(hint.Visible && label.Text == "Water" && label.CustomMinimumSize == Vector2.Zero, "stale exit ignored");
        context.True(hint.Position.X == 16 && hint.GetRect().End.Y == 89, "scaled and offset parent");
        second.Hide();
        hint.Advance(.01);
        context.True(!hint.Visible && !hint.HasTarget, "hidden source");
        first.EmitSignal(Control.SignalName.MouseEntered);
        surface.RemoveChild(first);
        first.Free();
        context.True(!hint.HasTarget, "source exit");
        hint.Watch(second, "Again");
        surface.RemoveChild(hint);
        second.EmitSignal(Control.SignalName.MouseEntered);
        context.True(!hint.HasTarget, "hint exit disconnects listeners");
        hint.Free();
    }
}
