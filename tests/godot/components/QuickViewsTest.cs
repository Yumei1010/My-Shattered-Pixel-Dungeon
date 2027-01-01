using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.ui.spd;
using MyShatteredPixelDungeon.scripts.world.items;

namespace MyShatteredPixelDungeon.GodotTests;

public sealed class QuickViewsTest : INativeTest
{
    public string Name => "Quick slot and bag gestures, isolation, sizing and snapshot changes";

    public async Task RunAsync(NativeTestContext context)
    {
        T Mount<T>(string name) where T : Control
        {
            var view = context.AddNode(UiScenes.Create<T>("panel/dungeon/" + name));
            context.Runner.AddChild(view);
            return view;
        }
        static void Down(ItemSlotView slot) => slot.EmitSignal(BaseButton.SignalName.ButtonDown);
        static void Release(ItemSlotView slot)
        {
            slot.EmitSignal(BaseButton.SignalName.ButtonUp);
            slot.EmitSignal(BaseButton.SignalName.Pressed);
        }
        static void Hold(ItemSlotView slot)
        {
            Down(slot);
            slot._Process(0);
            slot._Process(.51);
            Release(slot);
        }

        var hero = InventoryViewTest.SampleHero();
        var stone = hero.Backpack[0] with { QuickSlottable = true };
        var bag = hero.Backpack[1] with { QuickSlottable = true };
        var seed = hero.Backpack[2] with { QuickSlottable = true };
        hero = hero with { Backpack = [stone, bag, seed], QuickSlots = [
            new(0, QuickSlotBindingKind.Item, stone.ItemId, stone.DefinitionId, "", "", true,
                stone.SpriteRect, false, false, false, default)] };
        var bar = Mount<QuickSlotBarView>("quick_slot_bar");
        var other = Mount<QuickSlotBarView>("quick_slot_bar");
        var events = new List<string>();
        bar.ActivationRequested += i => events.Add($"use {i}");
        bar.BindingRequested += (i, held) => events.Add($"bind {i} {held}");
        other.ActivationRequested += i => events.Add($"other {i}");
        void Render() => bar.Render(hero, (slot, _) => slot.DefinitionId, (_, _) => { });
        Render();
        var first = bar.GetSlot(0);
        var last = bar.GetSlot(5);
        context.Equal("3", first.GetNode<Label>("Badge").Text, "bound item count");
        context.True(!last.GetNode<TextureRect>("Glyph").Visible, "empty shortcut");
        Down(first);
        Render();
        Release(first);
        Down(last);
        bar.Hide();
        bar.Show();
        Release(last);
        Down(first);
        context.Runner.RemoveChild(bar);
        context.Runner.AddChild(bar);
        Release(first);
        Hold(last);
        Down(first);
        Release(first);
        Down(other.GetSlot(0));
        Release(other.GetSlot(0));
        context.Equal("bind 5 True,use 0,other 0", string.Join(',', events), "one request per active shortcut");
        events.Clear();

        var contents = QuickBagView.Collect(hero, null);
        context.Equal(3, contents.Items.Length, "exclude the bag itself");
        context.True(contents.Items[0] == stone && contents.Items[1] == null && contents.Items[2] == seed,
            "quick bag category order with water");
        context.Equal(0, QuickBagView.Collect(hero with { Backpack = [bag] }, bag).Items.Length, "empty container");
        var panel = Mount<QuickBagView>("quick_bag");
        panel.Bind(QuickBagView.Collect(hero, bag));
        panel.ItemSelected += (_, id) => events.Add($"pick {id}");
        panel.ItemHeld += (_, id) => events.Add($"hold {id}");
        panel.Place(new(360, 180), 360);
        var slot = panel.GetNode<ItemSlotView>("QuickBagSlot0");
        context.Equal(360f, panel.Position.X + panel.Size.X, "clamped right edge");
        Hold(slot);
        panel.Place(new(360, 140), 0);
        Down(slot);
        Release(slot);
        context.Equal("hold 44,pick 44", string.Join(',', events), "container filter and one delivery after resize");
        var full = Mount<QuickBagView>("quick_bag");
        full.Bind(QuickBagView.Collect(hero with { Backpack = [.. Enumerable.Range(1, 14)
            .Select(i => stone with { ItemId = i })] }, null));
        full.Place(new(360, 132), 180);
        var water = full.GetNode<ItemSlotView>("QuickBagSlot14");
        await context.WaitFrames(2);
        context.Equal(new Vector2(6, 33), water.Position, "wrap at fourteen");
        context.Equal(new Vector2(16, 16), water.Size, "compact second row");
        full.Place(new(360, 180), 180);
        context.Equal(new Vector2(16, 20), water.Size, "expanded second row");
        context.True(water.ItemId == HeroIntent.WaterskinQuickSlotItemId, "water identity");
    }
}
