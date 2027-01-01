using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.ui.spd;
using MyShatteredPixelDungeon.scripts.world.items;

namespace MyShatteredPixelDungeon.GodotTests;

public sealed class InventoryViewTest : INativeTest
{
    public string Name => "Inventory pane and window isolation, paging and gesture delivery";

    internal static HeroSnapshot SampleHero()
    {
        var stone = new ItemSnapshot(42, "throwing_stone", "", "", ItemCategory.MissileWeapon,
            3, 0, true, false, 0, "", true, false, false);
        var bag = stone with { ItemId = 43, DefinitionId = ItemDefinitionId.VelvetPouch, Category = ItemCategory.Bag };
        var seed = stone with { ItemId = 44, ContainerId = bag.ItemId, Category = ItemCategory.Seed };
        return new HeroSnapshot(default, "warrior", "", 0, false, 10, 10, 1, 0, 10, 10, 12,
            0, "", 0, 0, 0, 20, 0, 0, true, 0, 0, 0, 0, 1, "", 0, 0, 0, null, null,
            [stone, bag, seed], 20, default, 0, 0, [], 0, null, AlchemyEnergy: 2);
    }

    public async Task RunAsync(NativeTestContext context)
    {
        T Mount<T>(string name) where T : InventoryView
        {
            var view = context.AddNode(UiScenes.Create<T>("panel/dungeon/" + name));
            context.Runner.AddChild(view);
            return view;
        }

        var hero = SampleHero();
        var stone = hero.Backpack[0];
        var bag = hero.Backpack[1];
        var seed = hero.Backpack[2];
        var pane = Mount<InventoryPaneView>("inventory_pane");
        var window = Mount<InventoryWindowView>("inventory_window");
        var events = new List<string>();
        pane.ItemSelected += (_, id) => events.Add($"pane {id}");
        pane.BagRequested += id => events.Add($"page {id}");
        window.ItemSelected += (_, id) => events.Add($"window {id}");
        window.ItemHeld += (_, id) => events.Add($"hold {id}");
        window.BagChanged += id => events.Add($"bag {id}");

        static void Down(ItemSlotView slot) => slot.EmitSignal(BaseButton.SignalName.ButtonDown);
        static void Release(ItemSlotView slot)
        {
            slot.EmitSignal(BaseButton.SignalName.ButtonUp);
            slot.EmitSignal(BaseButton.SignalName.Pressed);
        }
        static string Title(ItemSnapshot item) => item.DefinitionId;

        pane.Render(hero, 0, Title);
        context.Equal(5, pane.GetNode("Equipment").GetChildCount(), "gear");
        context.Equal(20, pane.GetNode("Items").GetChildCount(), "pack");
        context.Equal("12", pane.GetNode<Label>("GoldLabel").Text, "gold");
        var main = pane.FindSlot(stone.ItemId)!;
        Down(main);
        pane.Render(hero, 0, Title, "select", item => item == seed);
        Release(main);
        context.True(main.Disabled && !pane.GetNode<Label>("EnergyCount").Visible, "filtered and prompt visible");
        pane.RequestPage(1);
        pane.Render(hero, bag.ItemId, Title);
        pane.Render(hero, bag.ItemId, Title);
        var inside = pane.FindSlot(seed.ItemId)!;
        Down(inside);
        Release(inside);
        context.Equal("page 43,pane 44", string.Join(',', events), "one delivery after refresh");
        context.Equal(0, pane.Render(hero with { Backpack = [stone] }, bag.ItemId, Title), "missing bag fallback");
        events.Clear();

        window.Bind(hero, 0, "select", item => ReferenceEquals(item, stone) || ReferenceEquals(item, seed),
            item => item.Quantity - 1, "Pick");
        var grid = window.GetNode("Grid");
        context.Equal(.35f, grid.GetNode<ItemSlotView>("BagSlot0").Modulate.A, "empty equipment dimmed");
        var first = grid.GetNode<ItemSlotView>("Pick42");
        context.Equal("2", first.GetNode<Label>("Badge").Text, "available quantity");
        context.Equal(3, stone.Quantity, "unchanged source");
        Down(first);
        window.SelectPage(1);
        Release(first);
        context.True(first.Disabled && first.ItemId == bag.ItemId, "reused slot filtered by original item");
        var second = grid.GetNode<ItemSlotView>("Pick44");
        second.EmitSignal(ItemSlotView.SignalName.ItemSelected, stone.ItemId);
        Down(second);
        second._Process(0);
        second._Process(.51);
        Release(second);
        window.SelectPage(0);
        Down(first);
        Release(first);
        context.Equal("bag 0,bag 43,hold 44,bag 0,window 42", string.Join(',', events), "no stale or duplicate selection");
        context.Equal(25, grid.GetChildCount(), "stable grid across pages");
        context.True(pane.FindSlot(stone.ItemId) == main, "window paging does not move pane");
        await context.WaitFrames(2);
        context.Equal(new Vector2(116, 116), grid.GetChild<Control>(24).Position, "5 by 5 grid spacing");
        context.Equal(new Vector2(28, 28), first.Size, "window slot size");

        var other = Mount<InventoryWindowView>("inventory_window");
        other.Bind(hero, bag.ItemId, "other", _ => true);
        other.ItemSelected += (_, id) => events.Add($"other {id}");
        events.Clear();
        Down(first);
        context.Runner.RemoveChild(window);
        context.Runner.AddChild(window);
        Release(first);
        var otherSeed = other.GetNode<ItemSlotView>("Grid/BagSlot6");
        Down(otherSeed);
        Release(otherSeed);
        Down(first);
        Release(first);
        context.Equal("other 44,window 42", string.Join(',', events), "independent windows and re-entry");

        var holster = bag with { ItemId = 45, DefinitionId = ItemDefinitionId.MagicalHolster };
        pane.Render(hero with { Backpack = [holster] }, 0, Title);
        var tab = pane.GetNode<Button>("ExtraBag45");
        pane.Render(hero, 0, Title);
        events.Clear();
        tab.EmitSignal(BaseButton.SignalName.Pressed);
        context.Equal(0, events.Count, "retired tab cannot request a bag");
    }
}
