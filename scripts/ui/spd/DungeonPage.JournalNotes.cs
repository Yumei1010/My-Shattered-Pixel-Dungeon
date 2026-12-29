// SPD 4.0.3 (0fbf411d), WndJournal.NotesTab, CustomNoteButton, Notes.CustomRecord. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya, Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private const string NotesTab = "windows.wndjournal$notestab.";
    private readonly record struct JournalEntry(int Index, ItemNote? Item, JournalNote? Note)
    {
        public string Title => Item?.Title ?? Note!.Title;
        public string Body => Item?.Body ?? Note!.Body;
        public string? Definition => Item?.DefinitionId ?? Note?.DefinitionId;
    }

    private static JournalEntry[] OrderedNotes(HeroSnapshot hero)
    {
        var entries = new JournalEntry[hero.NoteCount];
        int j = 0, i = 0;
        for (int p = 0; p < entries.Length; p++)
        {
            if (j < hero.JournalNotes.AsSpan().Length && hero.JournalNotes[j].ItemsBefore == i)
            {
                entries[p] = new(j, null, hero.JournalNotes[j]);
                j++;
            }
            else
            {
                entries[p] = new(i, hero.ItemNotes[i], null);
                i++;
            }
        }
        return entries;
    }

    private static void JournalIcon(Control button, Texture2D texture)
    {
        Put(button, new TextureRect
        {
            Texture = texture, MouseFilter = MouseFilterEnum.Ignore,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered
        }, 1, 1, 16, 16);
    }

    private static void JournalNumber(Control cell, int value)
    {
        var digits = ItemDigits(cell, value.ToString(), 0, 0);
        digits.Position = new(cell.Size.X - digits.Size.X, 0);
    }

    private static void NoteGlyph(Control b, JournalEntry entry, DungeonViewSnapshot snap)
    {
        if (entry.Definition is { } id)
        {
            var type = snap.IdentificationCatalog.FirstOrDefault(t => t.DefinitionId == id);
            JournalIcon(b, type == null ? SpdUiAtlas.GetItemSprite(id) : SpdUiAtlas.GetItemSprite(type.SpriteRect));
        }
        else if (entry.Note is { Depth: > 0 } floor)
        {
            Art(b, "stairs", 1, 1, 16);
            JournalNumber(b, floor.Depth);
        }
        else Art(b, "scroll_color", 1, 1, 16);
    }

    private static Button JournalCell(Control row, string id, int x, string title, Action open)
    {
        var button = Btn(row, id, "", x, 9, 17, 17, open, "");
        Put(button, new ColorRect { Color = new Color("53564d99"), MouseFilter = MouseFilterEnum.Ignore }, 0, 0, 17, 17);
        button.TooltipText = title;
        return button;
    }

    private static Button FloorRecord(Control row, string id, int x, string icon, string title, Action open)
    {
        var button = JournalCell(row, id, x, title, open);
        Art(button, icon, 1, 1, 16);
        return button;
    }

    private void JournalNotes(MenuLayer window, Control rows, DungeonViewSnapshot snap)
    {
        var top = Row(rows, 9);
        DialogTitle(top, T(NotesTab + "title"), 0, 0, 216, 12);
        var add = Btn(top, "JournalAdd", "", 199, 0, 12, 12, () => AddJournalNote(window, snap), "red_button");
        Art(add, "plus", 1, 1, 10);
        add.TooltipText = T(NoteKey + "title");
        var desc = Rich(rows, T(NotesTab + "desc"));
        desc.HorizontalAlignment = HorizontalAlignment.Center;
        var entries = OrderedNotes(snap.Hero);
        int x = 0;
        var row = Row(rows, 31);
        if (entries.Length != 0)
        {
            string caption = $"{T(NotesTab + "custom_notes")} ({entries.Length}/{ItemNote.Limit})";
            int columns = Mathf.CeilToInt((MenuWidgets.Font.GetStringSize(caption, fontSize: 7).X + 2) / 18);
            int width = Math.Max(3, Math.Max(columns, entries.Length)) * 18;
            Text(row, caption, 0, 0, width, 8, 7, SpdUiAtlas.TitleGold, HorizontalAlignment.Left).Name = "JournalNoteCount";
            for (int i = 0; i < entries.Length; i++)
            {
                int position = i;
                var entry = entries[i];
                string name = entry.Item == null ? "JournalNote" : "JournalItemNote";
                var b = JournalCell(row, name + entry.Index, x, entry.Title, () => ShowJournalRecord(window, snap, position));
                NoteGlyph(b, entry, snap);
                x += 18;
            }
            x = width;
        }

        var keys = snap.Hero.JournalKeys;
        for (int depth = _deepest; depth > 0; depth--)
        {
            var floorKeys = keys.IsDefaultOrEmpty ? [] : keys.Where(k => k.Depth == depth).ToArray();
            var feeling = snap.FeelingAt(depth);
            var landmarks = snap.RoomLandmarks.IsDefaultOrEmpty ? [] : snap.RoomLandmarks.Where(l => l.Depth == depth).ToArray();
            int width = Math.Max(54, (floorKeys.Length + landmarks.Length + (feeling == SewerFeeling.Normal ? 0 : 1)) * 18);
            if (x + width > 210)
            {
                row = Row(rows, 31);
                x = 0;
            }
            if (x > 0)
                Put(row, new ColorRect { Color = new Color("222222"), MouseFilter = MouseFilterEnum.Ignore }, x - 1, 0, 1, 26);
            Text(row, T(NotesTab + "floor_header").Replace("%d", depth.ToString()), x, 0, width, 8, 7,
                depth == snap.Depth ? SpdUiAtlas.TitleGold : Colors.White, HorizontalAlignment.Left).Name = "JournalFloor" + depth;
            int left = x;
            if (feeling != SewerFeeling.Normal)
            {
                FloorRecord(row, $"JournalFeeling{depth}", left, FloorIcon(feeling), FloorTitle(feeling),
                    () => ShowFloorFeeling(feeling));
                left += 18;
            }
            foreach (var (_, kind) in landmarks)
            {
                var (key, icon, description) = kind switch
                {
                    RoomLandmark.Alchemy => ("alchemy", "alchemy", "levels.level.alchemy_desc"),
                    RoomLandmark.Garden => ("garden", "grass", "actors.blobs.foliage.desc"),
                    RoomLandmark.DistantWell => ("distant_well", "distant_well", "levels.rooms.special.weakfloorroom$hiddenwell.desc"),
                    RoomLandmark.HealthWell => ("well_of_health", "well_health", "actors.blobs.waterofhealth.desc"),
                    RoomLandmark.AwarenessWell => ("well_of_awareness", "well_awareness", "actors.blobs.waterofawareness.desc"),
                    RoomLandmark.Statue => ("statue", "actors/statue_tier_0", "actors.mobs.statue.desc"),
                    RoomLandmark.SacrificialFire => ("sacrificial_fire", "sacrifice_altar", "actors.blobs.sacrificialfire.desc"),
                    _ => throw new ArgumentOutOfRangeException(nameof(kind))
                };
                string title = TitleCase(T("journal.notes$landmark." + key));
                FloorRecord(row, $"Journal{kind}{depth}", left, icon, title,
                    () => MenuLayer.Open(this, "Journal" + kind).Detail(title, icon, T(description)));
                left += 18;
            }
            foreach (var key in floorKeys)
            {
                string prefix = "items.keys." + key.Kind.ToString().ToLowerInvariant() + "key.";
                string icon = "items/" + HeroKeyRingState.ToDefinitionId(key.Kind);
                string title = TitleCase(T(prefix + "name")) + (key.Count > 1 ? $" x{key.Count}" : "");
                var b = FloorRecord(row, $"Journal{key.Kind}Key{depth}", left, icon, title,
                    () => MenuLayer.Open(this, "JournalKey").Detail(title, icon, T(prefix + "desc")));
                if (key.Count > 1) JournalNumber(b, key.Count);
                left += 18;
            }
            x += width;
        }
        if (snap.Hero.Quests?.Subclass is { } subclass)
        {
            var path = QuestProgress.Choices.Single(c => c.Id == subclass);
            var talents = path.Talents.Select(id => T($"actors.hero.talent.{id}.title"));
            Rich(rows, path.NameZh + " · " + string.Join(" / ", talents));
        }
    }

    private void SubmitJournalRecord(MenuLayer window, DungeonViewSnapshot snap, HeroIntent intent, int position)
    {
        if (!ReferenceEquals(_latestSnapshot, snap) || HasPendingIntentRequest || _activeRunId != snap.RunId) return;
        window.Close();
        DispatchHeroIntent(intent);
        if (_inFlightIntentRequestId is { } request)
            _noteReturn = new(ViewSessionToken, request, null, null, position);
    }

    private void ShowJournalRecord(MenuLayer window, DungeonViewSnapshot snap, int position)
    {
        if (!ReferenceEquals(_latestSnapshot, snap) || HasPendingIntentRequest) return;
        var entry = OrderedNotes(snap.Hero)[position];
        MenuLayer? view = null;
        view = NoteEditor(entry.Title, entry.Body, (title, body) =>
        {
            view!.Close();
            var intent = entry.Item is { } item ? HeroIntent.WriteNote(item.ItemId, title, body, item)
                : HeroIntent.WriteJournalNote(title == null ? null : entry.Note! with { Title = title, Body = body },
                    entry.Index, entry.Note);
            SubmitJournalRecord(window, snap, intent, title == null ? -1 : position);
        }, icon => NoteGlyph(icon, entry, snap));
    }

    private void AddJournalNote(MenuLayer journal, DungeonViewSnapshot snap)
    {
        if (!ReferenceEquals(_latestSnapshot, snap) || HasPendingIntentRequest) return;
        if (snap.Hero.NoteCount >= ItemNote.Limit)
        {
            ShowNoteLimit(centered: true);
            return;
        }

        var picker = MenuLayer.Open(this, "AddJournalNote");
        int height = Language == "eng" ? 146 : 138;
        var box = InventoryDialog(picker, 162, height, true);
        NoteHeading(box, "scroll_color", T(NoteKey + "title"));
        var description = Rich(box, T(NoteKey + "desc"));
        description.Position = new(6, 20);
        description.Size = new(150, height - 106);
        void Save(HeroIntent intent, MenuLayer? selector = null)
        {
            selector?.Close();
            picker.Close();
            SubmitJournalRecord(journal, snap, intent, snap.Hero.NoteCount);
        }
        void Option(string id, string key, int i, Action select) =>
            Btn(box, "NewNote" + id, T(NoteKey + "new_" + key), 6, height - 84 + i * 20, 150, 18, select, "red_button");

        Option("Text", "text", 0, () =>
            NoteInput(T(NoteKey + "new_text"), T(NoteKey + "new_text_title"), "", false,
                title => Save(HeroIntent.WriteJournalNote(new(0, null, title, "")))));
        Option("Floor", "floor", 1, () => SelectNoteFloor((selector, depth) =>
            NoteInput(T(NoteKey + "new_floor"), T(NoteKey + "new_floor_title").Replace("%d", depth.ToString()), "", false,
                title => Save(HeroIntent.WriteJournalNote(new(depth, null, title, "")), selector))));
        Option("Inventory", "inv", 2, () =>
            PickItem(snap, T(NoteKey + "new_inv_prompt"), item => snap.Hero.NoteFor(item) == null, item =>
                NoteInput(T(NoteKey + "new_inv"), T(NoteKey + "new_item_title").Replace("%s", ItemTitle(item)), "", false,
                    title => Save(HeroIntent.WriteNote(item?.ItemId ?? HeroIntent.WaterskinQuickSlotItemId, title))),
                mainBag: true));
        Option("Type", "type", 3, () => SelectNoteType(snap, (selector, type, label) =>
            NoteInput(T(NoteKey + "new_type"), T(NoteKey + "new_item_title").Replace("%s", TitleCase(label)), "", false,
                title => Save(HeroIntent.WriteJournalNote(new(0, type.DefinitionId, title, "")), selector))));
    }

    private Panel NoteChoices(MenuLayer selector, string key, int rowsHeight, out int top)
    {
        top = Language == "eng" ? 39 : 31;
        var panel = InventoryDialog(selector, 132, top + rowsHeight + 5, true);
        NoteHeading(panel, key == "new_floor" ? "stairs" : "scroll_color", T(NoteKey + key));
        var prompt = Rich(panel, T(NoteKey + key + "_prompt"));
        prompt.Position = new(6, 19);
        prompt.Size = new(120, top - 19);
        return panel;
    }

    private void SelectNoteFloor(Action<MenuLayer, int> select)
    {
        var selector = MenuLayer.Open(this, "NoteFloors");
        var panel = NoteChoices(selector, "new_floor", 17 * ((_deepest + 4) / 5), out int top);
        for (int i = 0; i < _deepest; i++)
        {
            int depth = _deepest - i;
            Btn(panel, "NoteFloor" + depth, depth.ToString(), 6 + i % 5 * 24, top + i / 5 * 17,
                23, 16, () => select(selector, depth), "red_button");
        }
    }

    private void SelectNoteType(DungeonViewSnapshot snap, Action<MenuLayer, IdentificationEntrySnapshot, string> select)
    {
        var selector = MenuLayer.Open(this, "NoteTypes");
        var types = snap.IdentificationCatalog
            .OrderBy(t => t.Category switch { ItemCategory.Potion => 0, ItemCategory.Scroll => 1, _ => 2 })
            .ThenBy(t => t.SpriteRect.Y).ThenBy(t => t.SpriteRect.X).ToArray();
        var panel = NoteChoices(selector, "new_type", 20 * ((types.Length + 5) / 6), out int top);
        for (int i = 0; i < types.Length; i++)
        {
            var type = types[i];
            string label = AdventureText.Item(type.IsKnown ? type.KnownNameZh : type.UnidentifiedNameZh);
            var hero = snap.Hero;
            bool exists = !hero.ItemNotes.IsDefaultOrEmpty &&
                hero.ItemNotes.Any(n => n.ItemId == 0 && n.DefinitionId == type.DefinitionId) ||
                !hero.JournalNotes.IsDefaultOrEmpty && hero.JournalNotes.Any(n => n.DefinitionId == type.DefinitionId);
            var b = Btn(panel, "NoteType" + i, "", 6 + i % 6 * 20, top + i / 6 * 20, 19, 19,
                exists ? null : () => select(selector, type, label), "red_button");
            b.TooltipText = TitleCase(label);
            JournalIcon(b, SpdUiAtlas.GetItemSprite(type.SpriteRect));
        }
    }
}
