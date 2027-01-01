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

    private static JournalEntryView.Entry NoteCell(JournalEntry entry, DungeonViewSnapshot snap)
    {
        string name = (entry.Item == null ? "JournalNote" : "JournalItemNote") + entry.Index;
        if (entry.Definition is { } id)
        {
            var type = snap.IdentificationCatalog.FirstOrDefault(t => t.DefinitionId == id);
            return new(name, entry.Title, type == null ? SpdUiAtlas.GetItemSprite(id) : SpdUiAtlas.GetItemSprite(type.SpriteRect));
        }
        return entry.Note is { Depth: > 0 } floor
            ? new(name, entry.Title, ArtTexture("stairs"), floor.Depth)
            : new(name, entry.Title, ArtTexture("scroll_color"));
    }

    private bool CanUseJournal(MenuLayer layer, DungeonViewSnapshot snap, long session) =>
        IsSessionCallbackValid(session) && ReferenceEquals(_latestSnapshot, snap) &&
        !HasPendingIntentRequest && CanUseModal(layer);

    private void JournalNotes(MenuLayer window, Control rows, DungeonViewSnapshot snap)
    {
        long session = ViewSessionToken;
        var view = UiScenes.Add<JournalNotesView>(rows, "panel/journal/journal_notes");
        var groups = new List<JournalNotesView.Group>();
        var actions = new List<Action>();
        var entries = OrderedNotes(snap.Hero);
        if (entries.Length != 0)
        {
            string caption = $"{T(NotesTab + "custom_notes")} ({entries.Length}/{ItemNote.Limit})";
            groups.Add(new("JournalNoteCount", caption, true, entries.Select(entry => NoteCell(entry, snap)).ToArray()));
            foreach (var (position, _) in entries.Index())
                actions.Add(() => ShowJournalRecord(window, snap, position));
        }

        var keys = snap.Hero.JournalKeys;
        for (int depth = _deepest; depth > 0; depth--)
        {
            var cells = new List<JournalEntryView.Entry>();
            void Record(string name, string title, string icon, Action open, int? number = null)
            {
                cells.Add(new(name, title, ArtTexture(icon), number));
                actions.Add(open);
            }
            var feeling = snap.FeelingAt(depth);
            if (feeling != SewerFeeling.Normal)
                Record($"JournalFeeling{depth}", FloorTitle(feeling), FloorIcon(feeling), () => ShowFloorFeeling(feeling));

            var landmarks = snap.RoomLandmarks.IsDefaultOrEmpty ? [] : snap.RoomLandmarks.Where(l => l.Depth == depth).ToArray();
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
                Record($"Journal{kind}{depth}", title, icon,
                    () => MenuLayer.Open(this, "Journal" + kind).Detail(title, icon, T(description)));
            }
            var floorKeys = keys.IsDefaultOrEmpty ? [] : keys.Where(k => k.Depth == depth).ToArray();
            foreach (var key in floorKeys)
            {
                string prefix = "items.keys." + key.Kind.ToString().ToLowerInvariant() + "key.";
                string icon = "items/" + HeroKeyRingState.ToDefinitionId(key.Kind);
                string title = TitleCase(T(prefix + "name")) + (key.Count > 1 ? $" x{key.Count}" : "");
                Record($"Journal{key.Kind}Key{depth}", title, icon,
                    () => MenuLayer.Open(this, "JournalKey").Detail(title, icon, T(prefix + "desc")), key.Count > 1 ? key.Count : null);
            }
            groups.Add(new("JournalFloor" + depth, T(NotesTab + "floor_header").Replace("%d", depth.ToString()),
                depth == snap.Depth, cells));
        }
        string? footer = null;
        if (snap.Hero.Quests?.Subclass is { } subclass)
        {
            var path = QuestProgress.Choices.Single(c => c.Id == subclass);
            var talents = path.Talents.Select(id => T($"actors.hero.talent.{id}.title"));
            footer = path.NameZh + " · " + string.Join(" / ", talents);
        }
        view.Bind(T(NotesTab + "title"), T(NoteKey + "title"), T(NotesTab + "desc"), groups, footer);
        bool Current() => view.IsVisibleInTree() && !view.IsQueuedForDeletion() && CanUseJournal(window, snap, session);
        view.AddRequested += () => { if (Current()) AddJournalNote(window, snap); };
        view.EntryRequested += index =>
        {
            if (Current() && (uint)index < (uint)actions.Count) actions[index]();
        };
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
        }, icon => JournalEntryView.DrawIcon(icon, NoteCell(entry, snap)));
    }

    private void AddJournalNote(MenuLayer journal, DungeonViewSnapshot snap)
    {
        if (!ReferenceEquals(_latestSnapshot, snap) || HasPendingIntentRequest) return;
        if (snap.Hero.NoteCount >= ItemNote.Limit)
        {
            ShowNoteLimit(centered: true);
            return;
        }

        long session = ViewSessionToken;
        var picker = MenuLayer.Open(this, "AddJournalNote");
        var box = InventoryDialog<NoteSourceView>(picker, "note_new", centerOnScreen: true);
        string Message(string key) => T(NoteKey + key);
        box.Bind(Message("title"), Message("desc"), Message("new_text"), Message("new_floor"),
            Message("new_inv"), Message("new_type"));
        bool Current() => CanUseJournal(picker, snap, session);
        void Save(HeroIntent intent, MenuLayer? selector = null)
        {
            if (!CanUseJournal(selector ?? picker, snap, session)) return;
            selector?.Close();
            if (!Current()) return;
            picker.Close();
            if (CanUseJournal(journal, snap, session)) SubmitJournalRecord(journal, snap, intent, snap.Hero.NoteCount);
        }

        box.TextRequested += () =>
        {
            if (Current()) NoteInput(Message("new_text"), Message("new_text_title"), "", false,
                title => Save(HeroIntent.WriteJournalNote(new(0, null, title, ""))));
        };
        box.FloorRequested += () =>
        {
            if (!Current()) return;
            var floors = Enumerable.Range(1, _deepest).Reverse().ToArray();
            Select("NoteFloors", "new_floor", floors.Select(depth =>
                new NoteChoicesView.Choice("NoteFloor" + depth, depth.ToString())).ToArray(), (selector, index) =>
            {
                int depth = floors[index];
                NoteInput(Message("new_floor"), Message("new_floor_title").Replace("%d", depth.ToString()), "", false,
                    title => Save(HeroIntent.WriteJournalNote(new(depth, null, title, "")), selector));
            });
        };
        box.InventoryRequested += () =>
        {
            if (!Current()) return;
            PickItem(snap, Message("new_inv_prompt"), item => snap.Hero.NoteFor(item) == null, item =>
            {
                if (Current()) NoteInput(Message("new_inv"), Message("new_item_title").Replace("%s", ItemTitle(item)), "", false,
                    title => Save(HeroIntent.WriteNote(item?.ItemId ?? HeroIntent.WaterskinQuickSlotItemId, title)));
            }, mainBag: true);
        };
        box.TypeRequested += () =>
        {
            if (!Current()) return;
            var types = snap.IdentificationCatalog
                .OrderBy(t => t.Category switch { ItemCategory.Potion => 0, ItemCategory.Scroll => 1, _ => 2 })
                .ThenBy(t => t.SpriteRect.Y).ThenBy(t => t.SpriteRect.X).ToArray();
            var choices = types.Select((type, i) =>
            {
                string label = AdventureText.Item(type.IsKnown ? type.KnownNameZh : type.UnidentifiedNameZh);
                var hero = snap.Hero;
                bool exists = !hero.ItemNotes.IsDefaultOrEmpty &&
                    hero.ItemNotes.Any(n => n.ItemId == 0 && n.DefinitionId == type.DefinitionId) ||
                    !hero.JournalNotes.IsDefaultOrEmpty && hero.JournalNotes.Any(n => n.DefinitionId == type.DefinitionId);
                return new NoteChoicesView.Choice("NoteType" + i, TitleCase(label), SpdUiAtlas.GetItemSprite(type.SpriteRect), exists);
            }).ToArray();
            Select("NoteTypes", "new_type", choices, (selector, index) =>
                NoteInput(Message("new_type"), Message("new_item_title").Replace("%s", choices[index].Label), "", false,
                    title => Save(HeroIntent.WriteJournalNote(new(0, types[index].DefinitionId, title, "")), selector)));
        };

        void Select(string name, string key, NoteChoicesView.Choice[] choices, Action<MenuLayer, int> select)
        {
            var selector = MenuLayer.Open(this, name);
            var panel = InventoryDialog<NoteChoicesView>(selector, "note_choices", centerOnScreen: true);
            panel.Bind(Message(key), Message(key + "_prompt"), key == "new_floor", choices);
            panel.ChoiceRequested += index =>
            {
                if (CanUseJournal(selector, snap, session) && (uint)index < (uint)choices.Length && !choices[index].Disabled)
                    select(selector, index);
            };
        }
    }
}
