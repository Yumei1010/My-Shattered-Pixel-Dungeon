// SPD 4.0.3 (0fbf411d), CustomNoteButton. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>标题用单行输入，正文保留换行和空白。草稿只在确认时交给页面。</summary>
public sealed partial class NoteEditorView : ItemDialogView
{
    [Signal] public delegate void SaveRequestedEventHandler(string value);
    [Signal] public delegate void CancelRequestedEventHandler();

    private Control _editor = null!;
    private int _top;

    internal void Bind(string title, string prompt, string initial, bool multiline, int titleLimit,
        Func<string, bool> valid, string confirm, string cancel)
    {
        if (_editor != null) throw new InvalidOperationException("Note editor already bound.");
        FitTitle(GetNode<Label>("Title"), title);
        _top = prompt.Length == 0 ? 20 : prompt.Contains('\n') || prompt.Length > 48 ? 40 : 31;
        if (prompt.Length != 0)
        {
            var intro = BindBody(GetNode<RichTextLabel>("Intro"), prompt);
            intro.Show();
            intro.Size = new(218, _top - 19);
        }

        _editor = UiScenes.Create<Control>(multiline ? "component/dungeon/note_body" : "component/dungeon/note_title");
        _editor.AddThemeFontOverride("font", MenuWidgets.Font);
        AddChild(_editor);
        var ok = GetNode<Button>("NoteConfirm");
        string Value() => _editor is LineEdit line ? line.Text.Trim() : ((TextEdit)_editor).Text;
        void Update() => ok.Disabled = !valid(Value());
        void Confirm()
        {
            if (!Active(ok)) return;
            string value = Value();
            if (valid(value)) EmitSignal(SignalName.SaveRequested, value);
        }
        BindButton(ok, Confirm, confirm);
        BindRequest("NoteCancel", cancel, SignalName.CancelRequested);
        if (_editor is LineEdit input)
        {
            input.MaxLength = titleLimit;
            input.Text = initial;
            input.TextSubmitted += _ => Confirm();
            input.TextChanged += _ => Update();
            input.CaretColumn = input.Text.Length;
        }
        else if (_editor is TextEdit area)
        {
            area.Text = initial;
            area.TextSet += Update;
            area.TextChanged += Update;
        }
        Fit();
        Update();
        _editor.GrabFocus();
    }

    protected override void Fit()
    {
        if (_editor == null || !IsInsideTree()) return;
        int height = Math.Max(_editor is TextEdit ? 80 : 18, Mathf.CeilToInt(_editor.GetCombinedMinimumSize().Y));
        _editor.Position = new(6, _top);
        _editor.Size = new(218, height);
        Size = new(230, _top + height + 24);
    }
}
