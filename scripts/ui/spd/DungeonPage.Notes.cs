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
    private sealed record NoteReturn(long Session, RequestId Request, int? Source, ItemNote? Reopen);
    private NoteReturn? _noteReturn;

    private static string NotePrefix(ItemNote? note)
    {
        if (note == null) return "";
        // 先解释原文的强调标记，再插入玩家输入，避免下划线或 BBCode 改变说明的格式。
        string prefix = T(note.ItemId > 0 ? "items.item.custom_note" : "items.item.custom_note_type");
        return SpdUiAtlas.FormatSpdMarkupToBbcode(prefix).Replace("%s", note.Title.Replace("[", "[lb]")) + "\n\n";
    }

    private void OpenNote(DungeonViewSnapshot snap, ItemNote? note, ItemSnapshot? item = null,
        MenuLayer? details = null, MenuLayer? bag = null)
    {
        if (!ReferenceEquals(_latestSnapshot, snap) || HasPendingIntentRequest) return;
        int? source = details == null ? null : item?.ItemId ?? HeroIntent.WaterskinQuickSlotItemId;
        if (details != null) details.DismissOnPointerExit = false;
        MenuLayer? view = null;
        void Commit(string? title, string body)
        {
            if (!ReferenceEquals(_latestSnapshot, snap) || HasPendingIntentRequest) return;
            if (view != null)
            {
                view.Dismissed = null;
                view.Close();
            }
            details?.Close();
            bag?.Close();
            DispatchHeroIntent(HeroIntent.WriteNote(note?.ItemId ?? source!.Value, title, body, note));
            if (_inFlightIntentRequestId is { } request)
                _noteReturn = new(ViewSessionToken, request, source, note != null && title != null ?
                    note with { Title = title, Body = body } : null);
        }

        if (note == null)
        {
            if (!snap.Hero.ItemNotes.IsDefault && snap.Hero.ItemNotes.Length >= ItemNote.Limit)
            {
                var full = MenuLayer.Open(this, "ItemNoteFull");
                var box = InventoryDialog(full, 160, 66);
                Text(box, T(NoteKey + "limit_title"), 5, 5, 150, 14, 9, SpdUiAtlas.TitleGold);
                var limit = Rich(box, T(NoteKey + "limit_text"));
                limit.Position = new(6, 21);
                limit.Size = new(148, 22);
                Btn(box, "NoteDismiss", T(EditKey + "confirm"), 6, 44, 148, 16, full.Close, "red_button");
                return;
            }
            NoteInput(T(NoteKey + "new_inv"), T(NoteKey + "new_item_title").Replace("%s", ItemTitle(item)),
                "", false, title => Commit(title, ""));
            return;
        }

        view = MenuLayer.Open(this, "ItemNote");
        if (source == null) view.Dismissed = OpenJournalModal;
        int height = note.Body.Length == 0 ? 72 : 136;
        var panel = InventoryDialog(view, 160, height);
        var heading = Text(panel, note.Title, 6, 5, 148, 22, 8, SpdUiAtlas.TitleGold);
        heading.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        if (note.Body.Length > 0)
        {
            var body = Rich(panel, "");
            body.Name = "NoteBody";
            body.FitContent = false;
            body.ScrollActive = true;
            body.BbcodeEnabled = false;
            body.MouseFilter = MouseFilterEnum.Stop;
            body.Position = new(6, 29);
            body.Size = new(148, 64);
            body.Text = note.Body;
        }
        string edit = T(EditKey + "edit_title");
        string write = T(EditKey + (note.Body.Length == 0 ? "add_text" : "edit_text"));
        Btn(panel, "NoteEdit", edit, 6, height - 39, 73, 16, () =>
            NoteInput(edit, "", note.Title, false, title => Commit(title, note.Body)), "red_button");
        Btn(panel, "NoteWrite", write, 81, height - 39, 73, 16, () =>
            NoteInput(write, "", note.Body, true, text => Commit(note.Title, text)), "red_button");
        Btn(panel, "NoteDelete", T(EditKey + "delete"), 6, height - 22, 148, 16, () =>
        {
            var confirm = MenuLayer.Open(this, "DeleteItemNote");
            var box = InventoryDialog(confirm, 154, 51);
            Text(box, T(EditKey + "delete_warn"), 6, 5, 142, 20, 7);
            Btn(box, "NoteConfirm", T(EditKey + "confirm"), 6, 29, 70, 16, () =>
            {
                confirm.Close();
                Commit(null, "");
            }, "red_button");
            Btn(box, "NoteCancel", T(EditKey + "cancel"), 78, 29, 70, 16, confirm.Close, "red_button");
        }, "red_button");
    }

    private void NoteInput(string title, string prompt, string initial, bool multiline, Action<string> save)
    {
        var layer = MenuLayer.Open(this, "ItemNoteInput");
        int y = prompt.Length == 0 ? 20 : 31, bottom = y + (multiline ? 80 : 18);
        var box = InventoryDialog(layer, 230, bottom + 24);
        Text(box, title, 5, 4, 220, 14, 9, SpdUiAtlas.TitleGold);
        if (prompt.Length != 0)
        {
            var intro = Rich(box, prompt);
            intro.Position = new(6, 19);
            intro.Size = new(218, 11);
        }
        Control edit = multiline
            ? new TextEdit { Text = initial, WrapMode = TextEdit.LineWrappingMode.Boundary }
            : new LineEdit { Text = initial, MaxLength = ItemNote.TitleLimit };
        edit.Name = "NoteInput";
        edit.AddThemeFontOverride("font", MenuWidgets.Font);
        edit.AddThemeFontSizeOverride("font_size", 8);
        var field = new StyleBoxFlat { BgColor = new Color("ededeb") };
        field.SetContentMarginAll(2);
        edit.AddThemeStyleboxOverride("normal", field);
        edit.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        edit.AddThemeColorOverride("font_color", Colors.Black);
        edit.AddThemeColorOverride("caret_color", Colors.Black);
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
        else ((TextEdit)edit).TextChanged += Update;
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
        else if (next.Reopen != null && !snap.Hero.ItemNotes.IsDefaultOrEmpty && snap.Hero.ItemNotes.Contains(next.Reopen))
            OpenNote(snap, next.Reopen);
        else OpenJournalModal();
    }
}
