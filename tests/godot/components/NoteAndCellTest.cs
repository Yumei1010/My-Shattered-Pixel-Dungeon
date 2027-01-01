using Godot;
using MyShatteredPixelDungeon.scripts.ui.spd;
using MyShatteredPixelDungeon.scripts.world.items;

namespace MyShatteredPixelDungeon.GodotTests;

public sealed class NoteAndCellTest : INativeTest
{
    public string Name => "Note drafts, jump confirmation and cell menu requests";

    public async Task RunAsync(NativeTestContext context)
    {
        var surface = context.AddNode(new Control { Size = new(360, 240) });
        context.Runner.AddChild(surface);
        T Open<T>(string path) where T : Control => UiScenes.Add<T>(surface, "panel/dungeon/" + path);
        static void Press(Control view, string path) => view.GetNode<Button>(path).EmitSignal(BaseButton.SignalName.Pressed);
        var events = new List<string>();

        var title = Open<NoteEditorView>("note_edit");
        title.Bind("Title", "Choose a title", "", false, ItemNote.TitleLimit, text => ItemNote.ValidText(text, ""), "OK", "Back");
        title.SaveRequested += text => events.Add(text);
        title.CancelRequested += () => events.Add("cancel");
        var input = title.GetNode<LineEdit>("NoteInput");
        await context.WaitFrames(2);
        context.True(input.GetRect().End.Y + 2 <= title.GetNode<Button>("NoteConfirm").Position.Y,
            "title field leaves room above both buttons");
        context.True(input.HasFocus() && title.GetNode<Button>("NoteConfirm").Disabled, "blank title starts disabled");
        input.EmitSignal(LineEdit.SignalName.TextSubmitted, "");
        input.Text = "  [b]Title  ";
        input.EmitSignal(LineEdit.SignalName.TextChanged, input.Text);
        input.EmitSignal(LineEdit.SignalName.TextSubmitted, input.Text);
        Press(title, "NoteCancel");
        title.Hide();
        input.EmitSignal(LineEdit.SignalName.TextSubmitted, input.Text);
        context.Equal("[b]Title,cancel", string.Join(',', events), "title trims whitespace, ignores hidden submission");

        var body = Open<NoteEditorView>("note_edit");
        body.Bind("Body", "", "  one\ntwo ", true, ItemNote.TitleLimit, ItemNote.ValidBody, "OK", "Back");
        body.SaveRequested += text => events.Add(text);
        Press(body, "NoteConfirm");
        context.Equal("  one\ntwo ", events.Last(), "body preserves whitespace");
        var area = body.GetNode<TextEdit>("NoteInput");
        area.Text = new string('x', ItemNote.BodyLimit + 1);
        await context.WaitFrames(3);
        context.True(body.GetNode<Button>("NoteConfirm").Disabled, "oversized body rejected");
        Press(body, "NoteConfirm");
        context.Equal(3, events.Count, "invalid body cannot save");

        events.Clear();
        var detail = Open<NoteDetailView>("note_detail");
        detail.Bind(new string('长', ItemNote.TitleLimit), "[b]plain[/b]", "Title", "Body", "Delete", null);
        detail.EditTitleRequested += () => events.Add("title");
        detail.EditBodyRequested += () => events.Add("body");
        detail.DeleteRequested += () => events.Add("ask");
        await context.WaitFrames(3);
        var text = detail.GetNode<RichTextLabel>("NoteBody");
        context.True(!text.BbcodeEnabled && text.GetRect().End.Y <= detail.GetNode<Button>("NoteWrite").Position.Y &&
            text.Position.Y >= detail.GetNode<Label>("NoteTitle").GetRect().End.Y, "long title, literal body and footer stay separate");
        Press(detail, "NoteEdit");
        Press(detail, "NoteWrite");
        Press(detail, "NoteDelete");
        var delete = Open<NotePromptView>("note_delete");
        delete.BindDelete("Delete?", "Yes", "No");
        delete.DeleteRequested += () => events.Add("delete");
        delete.DismissRequested += () => events.Add("back");
        Press(delete, "NoteCancel");
        delete.QueueFree();
        Press(delete, "NoteConfirm");
        var limit = Open<NotePromptView>("note_limit");
        limit.BindLimit("Limit", "Full", "OK");
        limit.DismissRequested += () => events.Add("dismiss");
        Press(limit, "NoteDismiss");
        context.Equal("title,body,ask,back,dismiss", string.Join(',', events), "cancel and limit never delete");

        events.Clear();
        var jump = Open<JumpConfirmView>("jump");
        jump.Bind("Chasm", "First line\nSecond line", "Jump", "No");
        jump.JumpRequested += () => events.Add("jump");
        jump.CancelRequested += () => events.Add("no");
        Press(jump, "JumpNo");
        Press(jump, "JumpYes");
        jump.QueueFree();
        Press(jump, "JumpYes");
        context.Equal("no,jump", string.Join(',', events), "retired jump dialog ignored");

        events.Clear();
        var header = new CellMenuView.Header("Cell", MenuWidgets.ArtTexture("info"), 1);
        var menu = Open<CellMenuView>("cell_menu");
        menu.BindChoices(header, "", "Pick up", ["Potion", "Plant"]);
        menu.PrimaryRequested += () => events.Add("primary");
        menu.ExamineRequested += i => events.Add($"menu {i}");
        var choose = Open<CellMenuView>("cell_info");
        choose.BindChoices(header, "Select a subject to examine", null, ["Potion", "Plant"]);
        choose.ExamineRequested += i => events.Add($"list {i}");
        Press(menu, "Body/Actions/CellPrimary");
        Press(menu, "Body/Actions/CellExamine1");
        menu.Hide();
        Press(menu, "Body/Actions/CellExamine0");
        Press(choose, "Body/Actions/CellExamine0");
        context.Equal("primary,menu 1,list 0", string.Join(',', events), "primary does not shift subject indices");
        float wide = choose.CustomMinimumSize.X;
        surface.Size = new(200, 360);
        await context.WaitFrames(3);
        context.True(choose.CustomMinimumSize.X < wide, "portrait choices use the compact width");
        var compact = choose.CustomMinimumSize;
        surface.RemoveChild(choose);
        surface.Size = new(360, 200);
        context.Equal(compact, choose.CustomMinimumSize, "detached choices ignore resizes");
        surface.AddChild(choose);
        context.Equal(wide, choose.CustomMinimumSize.X, "re-entered choices use current width");
    }
}
