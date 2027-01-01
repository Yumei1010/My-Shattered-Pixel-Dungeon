// SPD 4.0.3 (0fbf411d), CustomNoteButton. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>物品与日志共用笔记详情。标题换行时正文和底部操作一起下移。</summary>
public sealed partial class NoteDetailView : ItemDialogView
{
    [Signal] public delegate void EditTitleRequestedEventHandler();
    [Signal] public delegate void EditBodyRequestedEventHandler();
    [Signal] public delegate void DeleteRequestedEventHandler();

    private Label _heading = null!;
    private RichTextLabel _body = null!;

    internal void Bind(string title, string content, string edit, string write, string delete, Action<Control>? drawIcon)
    {
        if (_heading != null) throw new InvalidOperationException("Note detail already bound.");
        drawIcon?.Invoke(GetNode<Control>("Icon"));
        int left = drawIcon == null ? 6 : 27;
        _heading = Caption(this, "NoteTitle", title, dialog: true);
        _heading.Position = new(left, 5);
        _heading.Size = new(154 - left, 22);
        _heading.HorizontalAlignment = drawIcon == null ? HorizontalAlignment.Center : HorizontalAlignment.Left;
        _heading.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _heading.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
        _body = GetNode<RichTextLabel>("NoteBody");
        if (content.Length > 0)
        {
            StyleBody(_body);
            _body.Show();
            _body.Text = content;
        }
        BindRequest("NoteEdit", edit, SignalName.EditTitleRequested);
        BindRequest("NoteWrite", write, SignalName.EditBodyRequested);
        BindRequest("NoteDelete", delete, SignalName.DeleteRequested);
        _heading.MinimumSizeChanged += Fit;
        Fit();
    }

    protected override void Fit()
    {
        if (_body == null || !IsInsideTree()) return;
        int height = Math.Max(22, Mathf.CeilToInt(_heading.GetMinimumSize().Y));
        _heading.Size = new(_heading.Size.X, height);
        _body.Position = new(6, 7 + height);
        Size = new(160, height + 50 + (_body.Visible ? 64 : 0));
    }
}
