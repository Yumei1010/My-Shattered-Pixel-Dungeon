using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.ui.spd;
using MyShatteredPixelDungeon.scripts.world.items;

namespace MyShatteredPixelDungeon.GodotTests;

public sealed class ItemSlotViewTest : INativeTest
{
    public string Name => "ItemSlotView identity, gestures and reuse";

    public Task RunAsync(NativeTestContext context)
    {
        ItemSlotView Create()
        {
            var slot = context.AddNode(UiScenes.Create<ItemSlotView>("component/dungeon/item_slot"));
            context.Runner.AddChild(slot);
            return slot;
        }

        var left = Create();
        var right = Create();
        var item = new ItemSnapshot(42, "throwing_stone", "", "", ItemCategory.MissileWeapon,
            3, 2, true, false, 11, "", true, false, false);
        var next = item with { ItemId = 43, Level = 0, StrReq = 0 };
        var events = new List<string>();
        left.ItemSelected += id => events.Add($"select {id}");
        left.ItemHeld += id => events.Add($"hold {id}");
        right.ItemSelected += id => events.Add($"other {id}");

        void Down() => left.EmitSignal(BaseButton.SignalName.ButtonDown);
        void Release()
        {
            left.EmitSignal(BaseButton.SignalName.ButtonUp);
            left.EmitSignal(BaseButton.SignalName.Pressed);
        }

        left.Render(item);
        right.Render(next);
        context.Equal("3", left.GetNode<Label>("Badge").Text, "item quantity");
        context.Equal("+2", left.GetNode<Label>("UpgradeBadge").Text, "known level");
        context.Equal(":11", left.GetNode<Label>("StrengthBadge").Text, "strength");
        context.Equal("", right.GetNode<Label>("UpgradeBadge").Text, "independent badges");

        Down();
        left._Process(1); // 按下当帧不计入长按时间。
        Release();
        Down();
        left._Process(0);
        left._Process(.51);
        left._Process(1);
        Release();
        context.Equal("select 42,hold 42", string.Join(',', events), "one delivery per gesture");
        events.Clear();

        Down();
        left.Render(next);
        Release();
        context.Equal("", left.GetNode<Label>("UpgradeBadge").Text, "clear old level");
        context.Equal("", left.GetNode<Label>("StrengthBadge").Text, "clear old strength");
        Down();
        left.EmitSignal(Control.SignalName.MouseExited);
        Release();
        Down();
        left.Hide();
        left.Show();
        Release();
        Down();
        context.Runner.RemoveChild(left);
        context.Runner.AddChild(left);
        Release();
        context.Equal(0, events.Count, "rebind, leave, hide and tree exit cancel the press");

        left.Render(item, excluded: true);
        Down();
        Release();
        left.Render(null);
        context.True(left.Disabled && left.ItemId == null, "empty slot is disabled");
        context.True(left.GetNode<TextureRect>("Glyph").Texture == null, "clear old icon");
        Down();
        Release();
        context.Equal(0, events.Count, "disabled and empty slots are silent");

        left.Render(null, water: true);
        Down();
        Release();
        right.EmitSignal(BaseButton.SignalName.ButtonDown);
        right.EmitSignal(BaseButton.SignalName.ButtonUp);
        right.EmitSignal(BaseButton.SignalName.Pressed);
        context.Equal($"select {HeroIntent.WaterskinQuickSlotItemId},other 43", string.Join(',', events),
            "tree reentry keeps one binding per instance");

        left.UseButtonFrame();
        int native = 0;
        left.Pressed += () => native++;
        Down();
        left._Process(0);
        left._Process(1);
        Release();
        context.Equal((1, 2), (native, events.Count), "native button retains its own input");
        return Task.CompletedTask;
    }
}
