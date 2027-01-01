// SPD 4.0.3 (0fbf411d), ItemJournalButton, CustomNoteButton, Item.info. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private const string NoteKey = "ui.customnotebutton.";
    private const string EditKey = "ui.customnotebutton$customnotewindow.";
    private sealed record NoteReturn(long Session, RequestId Request, int? Source, ItemNote? Reopen, int JournalPosition = -1);
    private NoteReturn? _noteReturn;

    private static string NotePrefix(ItemNote? note)
    {
        if (note == null) return "";
        // 先解释原文的强调标记，再插入玩家输入，避免下划线或 BBCode 改变说明的格式。
        string prefix = T(note.ItemId > 0 ? "items.item.custom_note" : "items.item.custom_note_type");
        return SpdUiAtlas.FormatSpdMarkupToBbcode(prefix).Replace("%s", note.Title.Replace("[", "[lb]")) + "\n\n";
    }

    private void OpenNote(DungeonViewSnapshot snap, ItemNote? note, ItemSnapshot? item,
        MenuLayer details, MenuLayer? bag = null)
    {
        if (!ReferenceEquals(_latestSnapshot, snap) || HasPendingIntentRequest) return;
        int source = item?.ItemId ?? HeroIntent.WaterskinQuickSlotItemId;
        details.DismissOnPointerExit = false;
        MenuLayer? view = null;
        void Commit(string? title, string body)
        {
            if (!ReferenceEquals(_latestSnapshot, snap) || HasPendingIntentRequest) return;
            view?.Close();
            details.Close();
            bag?.Close();
            DispatchHeroIntent(HeroIntent.WriteNote(note?.ItemId ?? source, title, body, note));
            if (_inFlightIntentRequestId is { } request)
                _noteReturn = new(ViewSessionToken, request, source, note != null && title != null ?
                    note with { Title = title, Body = body } : null);
        }

        if (note == null)
        {
            if (snap.Hero.NoteCount >= ItemNote.Limit)
            {
                ShowNoteLimit();
                return;
            }
            NoteInput(T(NoteKey + "new_inv"), T(NoteKey + "new_item_title").Replace("%s", ItemTitle(item)),
                "", false, title => Commit(title, ""), centered: false);
            return;
        }

        view = NoteEditor(note.Title, note.Body, Commit);
    }

    private static void NoteHeading(Control panel, string icon, string title)
    {
        panel.GetNode<TextureRect>("Icon").Texture = ArtTexture(icon);
        FitTitle(panel.GetNode<Label>("Title"), title);
    }

    private void ShowNoteLimit(bool centered = false)
    {
        var full = MenuLayer.Open(this, "ItemNoteFull");
        int height = Language == "eng" ? 80 : 66;
        var box = InventoryDialog(full, "note_limit", 160, height, centered);
        NoteHeading(box, "info", T(NoteKey + "limit_title"));
        var limit = BindBody(box.GetNode<RichTextLabel>("Description"), T(NoteKey + "limit_text"));
        limit.Position = new(6, 21);
        limit.Size = new(148, height - 44);
        Btn(box, "NoteDismiss", T(EditKey + "confirm"), 6, height - 22, 148, 16, full.Close, "red_button");
    }

    private MenuLayer NoteEditor(string headingTitle, string content, Action<string?, string> commit,
        Action<Control>? drawIcon = null)
    {
        var view = MenuLayer.Open(this, "ItemNote");
        bool centered = drawIcon != null;
        int height = content.Length == 0 ? 72 : 136;
        var panel = InventoryDialog(view, "note_detail", 160, height, centered);
        drawIcon?.Invoke(panel.GetNode<Control>("Icon"));
        int left = centered ? 27 : 6;
        var heading = Caption(panel, "NoteTitle", headingTitle, dialog: true);
        heading.Position = new(left, 5);
        heading.Size = new(154 - left, 22);
        heading.HorizontalAlignment = centered ? HorizontalAlignment.Left : HorizontalAlignment.Center;
        heading.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        heading.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
        // 自定义标题最多 50 字，额外的行高同时下移正文和编辑按钮。
        int extra = Math.Max(0, Mathf.CeilToInt(heading.GetMinimumSize().Y) - 22);
        height += extra;
        panel.Size = new(160, height);
        heading.Size = new(154 - left, 22 + extra);
        if (content.Length > 0)
        {
            var body = panel.GetNode<RichTextLabel>("NoteBody");
            StyleBody(body);
            body.Show();
            body.Position = new(6, 29 + extra);
            body.Size = new(148, 64);
            body.Text = content;
        }
        string edit = T(EditKey + "edit_title");
        string write = T(EditKey + (content.Length == 0 ? "add_text" : "edit_text"));
        Btn(panel, "NoteEdit", edit, 6, height - 39, 73, 16, () =>
            NoteInput(edit, "", headingTitle, false, title => commit(title, content), centered), "red_button");
        Btn(panel, "NoteWrite", write, 81, height - 39, 73, 16, () =>
            NoteInput(write, "", content, true, text => commit(headingTitle, text), centered), "red_button");
        Btn(panel, "NoteDelete", T(EditKey + "delete"), 6, height - 22, 148, 16, () =>
        {
            var confirm = MenuLayer.Open(this, "DeleteItemNote");
            var box = InventoryDialog(confirm, "note_delete", 154, 51, centered);
            Caption(box, "Prompt", T(EditKey + "delete_warn"));
            BindButton(box.GetNode<Button>("NoteConfirm"), () =>
            {
                confirm.Close();
                commit(null, "");
            }, T(EditKey + "confirm"));
            BindButton(box.GetNode<Button>("NoteCancel"), confirm.Close, T(EditKey + "cancel"));
        }, "red_button");
        return view;
    }

    private void NoteInput(string title, string prompt, string initial, bool multiline, Action<string> save,
        bool centered = true)
    {
        var layer = MenuLayer.Open(this, "ItemNoteInput");
        int y = prompt.Length == 0 ? 20 : prompt.Contains('\n') || prompt.Length > 48 ? 40 : 31;
        int bottom = y + (multiline ? 80 : 18);
        var box = InventoryDialog(layer, "note_edit", 230, bottom + 24, centered);
        FitTitle(box.GetNode<Label>("Title"), title);
        if (prompt.Length != 0)
        {
            var intro = BindBody(box.GetNode<RichTextLabel>("Intro"), prompt);
            intro.Show();
            intro.Position = new(6, 19);
            intro.Size = new(218, y - 19);
        }
        Control edit = UiScenes.Create<Control>(multiline ? "component/dungeon/note_body" : "component/dungeon/note_title");
        if (edit is LineEdit titleEdit)
        {
            titleEdit.MaxLength = ItemNote.TitleLimit;
            titleEdit.Text = initial;
        }
        else ((TextEdit)edit).Text = initial;
        edit.AddThemeFontOverride("font", MenuWidgets.Font);
        edit.Position = new(6, y);
        edit.Size = new(218, bottom - y);
        box.AddChild(edit);
        string Value() => edit is LineEdit line ? line.Text.Trim() : ((TextEdit)edit).Text;
        bool Valid() => multiline ? ItemNote.ValidBody(Value()) : ItemNote.ValidText(Value(), "");
        void Confirm()
        {
            if (layer.IsQueuedForDeletion() || !Valid()) return;
            string value = Value();
            layer.Close();
            save(value);
        }
        var ok = Btn(box, "NoteConfirm", T(EditKey + "confirm"), 6, bottom + 2, 108, 16, Confirm, "red_button");
        Btn(box, "NoteCancel", T(EditKey + "cancel"), 116, bottom + 2, 108, 16, layer.Close, "red_button");
        void Update() => ok.Disabled = !Valid();
        if (edit is LineEdit input)
        {
            input.TextSubmitted += _ => Confirm();
            input.TextChanged += _ => Update();
            input.CaretColumn = input.Text.Length;
        }
        else if (edit is TextEdit area)
        {
            area.TextSet += Update;
            area.TextChanged += Update;
        }
        Update();
        edit.GrabFocus();
    }

    private void ResumeNote(DungeonViewSnapshot snap)
    {
        var next = _noteReturn;
        _noteReturn = null;
        if (next == null || next.Session != ViewSessionToken || next.Request != _cueRequest || snap.IsGameOver) return;
        if (next.Source is { } id)
        {
            var item = OwnedItem(snap.Hero, id);
            if (item == null && id != HeroIntent.WaterskinQuickSlotItemId) return;
            var details = ShowItemActions(snap, item);
            if (next.Reopen != null && snap.Hero.NoteFor(item) == next.Reopen) OpenNote(snap, next.Reopen, item, details);
        }
        else OpenJournalModal(next.JournalPosition);
    }
}
