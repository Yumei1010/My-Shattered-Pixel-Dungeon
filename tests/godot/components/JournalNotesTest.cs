using Godot;
using MyShatteredPixelDungeon.scripts.ui.spd;

namespace MyShatteredPixelDungeon.GodotTests;

public sealed class JournalNotesTest : INativeTest
{
    public string Name => "Journal source, choice grids and grouped records";

    public async Task RunAsync(NativeTestContext context)
    {
        var surface = context.AddNode(new Control { Size = new(480, 300) });
        context.Runner.AddChild(surface);
        var events = new List<string>();
        static void Press(Button button) => button.EmitSignal(BaseButton.SignalName.Pressed);
        var source = UiScenes.Add<NoteSourceView>(surface, "panel/dungeon/note_new");
        source.Bind("Notes", "Choose a source", "Text", "Floor", "Item", "Type");
        source.TextRequested += () => events.Add("text");
        source.FloorRequested += () => events.Add("floor");
        source.InventoryRequested += () => events.Add("item");
        source.TypeRequested += () => events.Add("type");
        foreach (string id in new[] { "Text", "Floor", "Inventory", "Type" })
            Press(source.GetNode<Button>("Options/NewNote" + id));
        source.Hide();
        Press(source.GetNode<Button>("Options/NewNoteType"));
        context.Equal("text,floor,item,type", string.Join(',', events), "four separate source signals");
        events.Clear();

        var icon = MenuWidgets.ArtTexture("stairs");
        var floors = UiScenes.Add<NoteChoicesView>(surface, "panel/dungeon/note_choices");
        floors.Bind("Floor", "Pick a floor", true, Enumerable.Range(1, 12)
            .Select(i => new NoteChoicesView.Choice("Floor" + i, i.ToString())).ToArray());
        var types = UiScenes.Add<NoteChoicesView>(surface, "panel/dungeon/note_choices");
        types.Bind("Type", "Pick a type", false, Enumerable.Range(0, 36)
            .Select(i => new NoteChoicesView.Choice("Type" + i, "Unknown", icon, i == 0)).ToArray());
        floors.ChoiceRequested += i => events.Add("floor" + i);
        types.ChoiceRequested += i => events.Add("type" + i);
        await context.WaitFrames(3);
        var last = types.GetNode<Button>("Choices/Type35");
        context.True(floors.GetNode<Button>("Choices/Floor6").Position == new Vector2(0, 17) &&
            last.Position == new Vector2(100, 100) && last.GetGlobalRect().End.Y <= types.GetGlobalRect().End.Y - 5,
            "five and six column grids retain spacing and fit the window");
        Press(floors.GetNode<Button>("Choices/Floor12"));
        Press(types.GetNode<Button>("Choices/Type0"));
        Press(last);
        types.QueueFree();
        Press(last);
        context.Equal("floor11,type35", string.Join(',', events), "disabled and retiring choices stay silent");
        events.Clear();

        var list = MenuWidgets.ListView(surface, 0, 0, 216, 80);
        var view = UiScenes.Add<JournalNotesView>(MenuWidgets.Rows(list), "panel/journal/journal_notes");
        var groups = Enumerable.Range(0, 12).Select(i => new JournalNotesView.Group("Floor" + i, "F" + i, i == 0,
            [new("Key" + i, "Iron", icon, i + 1)])).ToArray();
        view.Bind("Notes", "Add", "Records", groups, null);
        view.AddRequested += () => events.Add("add");
        view.EntryRequested += i => events.Add("entry" + i);
        await context.WaitFrames(4);
        var key = (JournalEntryView)view.FindChild("Key11", true, false);
        context.True(list.GetVScrollBar().MaxValue > list.GetVScrollBar().Page &&
            key.MouseFilter == Control.MouseFilterEnum.Pass && key.GetNode<Label>("Quantity").Text == "12",
            "multiple floor rows scroll and show quantities");
        Press(view.GetNode<Button>("Header/JournalAdd"));
        Press(key);
        view.QueueFree();
        Press(key);
        context.Equal("add,entry11", string.Join(',', events), "entry index crosses rows and expires with tab");
    }
}
