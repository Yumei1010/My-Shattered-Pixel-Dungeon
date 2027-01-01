// SPD 4.0.3 (0fbf411d), WndJournal.NotesTab. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya, Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>按组换行，复用日志外层滚动区。格子下标按显示顺序跨组递增。</summary>
public sealed partial class JournalNotesView : VBoxContainer
{
    [Signal] public delegate void AddRequestedEventHandler();
    [Signal] public delegate void EntryRequestedEventHandler(int index);

    internal sealed record Group(string Name, string Heading, bool Highlight, IReadOnlyList<JournalEntryView.Entry> Entries);
    private bool _bound;

    internal void Bind(string title, string addHint, string description, IReadOnlyList<Group> groups, string? footer)
    {
        if (_bound) throw new InvalidOperationException("Journal notes already bound.");
        _bound = true;
        var header = GetNode<Control>("Header");
        DialogTitle(header, title, 0, 0, 216, 12);
        var add = header.GetNode<Button>("JournalAdd");
        add.TooltipText = addHint;
        Art(add, "plus", 1, 1, 10);
        BindButton(add, () =>
        {
            if (!IsQueuedForDeletion() && IsVisibleInTree() && !add.Disabled && !add.IsQueuedForDeletion())
                EmitSignal(SignalName.AddRequested);
        });
        BindBody(GetNode<RichTextLabel>("Description"), description);

        Control? row = null;
        int x = 0, index = 0;
        foreach (var group in groups)
        {
            // 一组至少三格，标题和最后一枚图标都须落在分隔线之前。
            int columns = Mathf.CeilToInt((MenuWidgets.Font.GetStringSize(group.Heading, fontSize: 7).X + 2) / 18);
            int width = Math.Max(3, Math.Max(columns, group.Entries.Count)) * 18;
            if (row == null || x + width > 210)
            {
                row = Row(this, 31);
                x = 0;
            }
            if (x > 0) Divider(row, x - 1, 0, 1, 26);
            MenuWidgets.Text(row, group.Heading, x, 0, width, 8, 7, group.Highlight ? SpdUiAtlas.TitleGold : Colors.White,
                HorizontalAlignment.Left).Name = group.Name;
            int left = x;
            foreach (var entry in group.Entries)
            {
                var cell = UiScenes.Add<JournalEntryView>(row, "component/journal/journal_entry");
                cell.Position = new(left, 9);
                cell.Bind(index++, entry);
                cell.OpenRequested += OnOpen;
                left += 18;
            }
            x += width;
        }
        if (footer != null) Rich(this, footer);
    }

    private void OnOpen(int index)
    {
        if (!IsQueuedForDeletion() && IsVisibleInTree()) EmitSignal(SignalName.EntryRequested, index);
    }
}
