// SPD 4.0.3 (0fbf411d), ItemJournalButton, CustomNoteButton, Notes.CustomRecord. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
namespace MyShatteredPixelDungeon.scripts.world.items;

// 装备等按实例，耗材按定义。丢弃物品后仍可从本局日志编辑或删除。
public sealed record ItemNote(int ItemId, string DefinitionId, string Title, string Body)
{
    public const int Limit = 5, TitleLimit = 50, BodyLimit = 500;

    private static bool Specific(ItemCategory category) => category is ItemCategory.Weapon or ItemCategory.Armor
        or ItemCategory.MissileWeapon or ItemCategory.SpiritBow or ItemCategory.Ring or ItemCategory.Artifact
        or ItemCategory.Trinket or ItemCategory.Wand;

    public static ItemNote Create(int itemId, ItemDefinition def, string title, string body) =>
        new(Specific(def.Category) ? itemId : 0, def.Id, title, body);

    public bool Matches(int id, string definition) =>
        ItemId > 0 ? ItemId == id : DefinitionId == definition;

    public static bool ValidText(string? title, string? body) =>
        !string.IsNullOrWhiteSpace(title) && title.Length <= TitleLimit && !title.Any(char.IsControl)
        && ValidBody(body);

    public static bool ValidBody(string? body) =>
        body is { Length: <= BodyLimit } && !body.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t'));

    public static bool Valid(IReadOnlyList<ItemNote> notes, int nextItemId)
    {
        if (notes.Count > Limit) return false;
        for (int i = 0; i < notes.Count; i++)
        {
            var note = notes[i];
            if (note == null || !ValidText(note.Title, note.Body) ||
                !ItemCatalog.TryGet(note.DefinitionId, out var def) ||
                (Specific(def.Category) ? note.ItemId <= 0 || note.ItemId >= nextItemId : note.ItemId != 0)) return false;
            for (int j = 0; j < i; j++)
                if (notes[j].Matches(note.ItemId, note.DefinitionId)) return false;
        }
        return true;
    }
}
