using Godot;
using MyShatteredPixelDungeon.scripts.ui.spd;

namespace MyShatteredPixelDungeon.GodotTests;

public sealed class ItemPopupTest : INativeTest
{
    public string Name => "Item detail, actions, context ordering and retired buttons";

    public async Task RunAsync(NativeTestContext context)
    {
        T Create<T>(string name) where T : ItemInfoView =>
            context.AddNode(UiScenes.Create<T>("panel/dungeon/" + name));
        static void Press(BaseButton button) => button.EmitSignal(BaseButton.SignalName.Pressed);
        var stone = InventoryViewTest.SampleHero().Backpack[0] with { Level = 2 };
        var info = Create<ItemInfoView>("item_detail");
        info.BindItem(stone, "Stone", "Stack description");
        context.Runner.AddChild(info);
        context.Equal("Stone x3", info.Title.Text, "stack quantity");
        context.Equal(new Color("44ff44"), info.Title.GetThemeColor("font_color"), "known level");
        context.Equal("Stack description", info.Description!.GetParsedText(), "body");
        context.True(!info.GetNode<TextureButton>("Body/Header/Journal").Visible &&
            info.Actions.GetChildCount() == 0, "inspection cannot use or annotate the item");

        var events = new List<string>();
        ItemActionView.Entry[] actions =
        [
            new("Drop", "Drop", Enabled: false), new("Throw", "Throw", Primary: true),
            new("Pack", "Pack"), new("Third", "Third"), new("Fourth", "Fourth")
        ];
        var detail = Create<ItemActionView>("item_actions");
        detail.Bind(stone, "Stone", "Details", actions);
        detail.ActionRequested += i => events.Add($"detail {i}");
        detail.JournalRequested += () => events.Add("note");
        context.Runner.AddChild(detail);
        var menu = Create<ItemActionView>("item_context");
        menu.Bind(stone, "Stone", "", actions);
        menu.ActionRequested += i => events.Add($"menu {i}");
        context.Runner.AddChild(menu);
        await context.WaitFrames(2);

        context.Equal(2, detail.Actions.GetChildCount(), "wrap actions");
        context.Equal(3, detail.Actions.GetChild(0).GetChildCount(), "three per row");
        context.Equal(5, menu.Actions.GetChildCount(), "one action per row");
        context.True(menu.Description == null && menu.Title.Text == "Stone", "compact heading");
        var primary = menu.Actions.GetChild(0).GetChild<Button>(0);
        context.Equal("ActionThrow", primary.Name.ToString(), "primary first");
        Press(primary);
        Press(detail.Actions.GetChild(0).GetNode<Button>("ActionDrop"));
        Press(detail.GetNode<Button>("Body/Header/ActionPack"));
        Press(detail.GetNode<TextureButton>("Body/Header/Journal"));
        menu.Hide();
        Press(primary);
        var throwButton = detail.Actions.GetChild(0).GetNode<Button>("ActionThrow");
        context.Runner.RemoveChild(detail);
        Press(throwButton);
        context.Runner.AddChild(detail);
        Press(throwButton);
        detail.QueueFree();
        Press(throwButton);
        context.Equal("menu 1,detail 2,note,detail 1", string.Join(',', events), "original indices, active buttons only");

        var conversion = Create<ItemActionView>("item_actions");
        conversion.Bind(stone, "Stone", "Sell", [new("Sell42_1", "Sell one", Icon: stone.SpriteRect)]);
        conversion.ActionRequested += i => events.Add($"sell {i}");
        context.Runner.AddChild(conversion);
        Press(conversion.Actions.GetChild(0).GetNode<Button>("Sell42_1"));
        context.Equal("sell 0", events.Last(), "conversion uses the same request route");
    }
}
