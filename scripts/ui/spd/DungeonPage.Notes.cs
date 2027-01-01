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
        var box = InventoryDialog<NotePromptView>(full, "note_limit", centered);
        box.BindLimit(T(NoteKey + "limit_title"), T(NoteKey + "limit_text"), T(EditKey + "confirm"));
        box.DismissRequested += () => { if (CanUseModal(full)) full.Close(); };
    }

    private MenuLayer NoteEditor(string headingTitle, string content, Action<string?, string> commit,
        Action<Control>? drawIcon = null)
    {
        var view = MenuLayer.Open(this, "ItemNote");
        bool centered = drawIcon != null;
        var session = ViewSessionToken;
        var snap = _latestSnapshot;
        bool Current() => IsSessionCallbackValid(session) && ReferenceEquals(snap, _latestSnapshot) &&
            !HasPendingIntentRequest && CanUseModal(view);
        var panel = InventoryDialog<NoteDetailView>(view, "note_detail", centered);
        string edit = T(EditKey + "edit_title");
        string write = T(EditKey + (content.Length == 0 ? "add_text" : "edit_text"));
        panel.Bind(headingTitle, content, edit, write, T(EditKey + "delete"), drawIcon);
        panel.EditTitleRequested += () =>
        {
            if (Current()) NoteInput(edit, "", headingTitle, false, title =>
            {
                if (Current()) commit(title, content);
            }, centered);
        };
        panel.EditBodyRequested += () =>
        {
            if (Current()) NoteInput(write, "", content, true, text =>
            {
                if (Current()) commit(headingTitle, text);
            }, centered);
        };
        panel.DeleteRequested += () =>
        {
            if (!Current()) return;
            var confirm = MenuLayer.Open(this, "DeleteItemNote");
            var box = InventoryDialog<NotePromptView>(confirm, "note_delete", centered);
            box.BindDelete(T(EditKey + "delete_warn"), T(EditKey + "confirm"), T(EditKey + "cancel"));
            box.DismissRequested += () => { if (CanUseModal(confirm)) confirm.Close(); };
            box.DeleteRequested += () =>
            {
                if (!CanUseModal(confirm)) return;
                confirm.Close();
                if (Current()) commit(null, "");
            };
        };
        return view;
    }

    private void NoteInput(string title, string prompt, string initial, bool multiline, Action<string> save,
        bool centered = true)
    {
        var layer = MenuLayer.Open(this, "ItemNoteInput");
        var session = ViewSessionToken;
        var snap = _latestSnapshot;
        bool Current() => IsSessionCallbackValid(session) && ReferenceEquals(snap, _latestSnapshot) && !HasPendingIntentRequest;
        bool Valid(string value) => multiline ? ItemNote.ValidBody(value) : ItemNote.ValidText(value, "");
        var box = InventoryDialog<NoteEditorView>(layer, "note_edit", centered);
        box.Bind(title, prompt, initial, multiline, ItemNote.TitleLimit, Valid, T(EditKey + "confirm"), T(EditKey + "cancel"));
        box.CancelRequested += () => { if (CanUseModal(layer)) layer.Close(); };
        box.SaveRequested += value =>
        {
            if (!CanUseModal(layer) || !Current() || !Valid(value)) return;
            layer.Close();
            if (Current()) save(value);
        };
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
