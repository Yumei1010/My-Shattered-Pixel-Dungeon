// SPD 4.0.3 (0fbf411d), Notes.CustomRecord, CustomNoteButton. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya, Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using MyShatteredPixelDungeon.scripts.world.items;

namespace MyShatteredPixelDungeon.scripts.model.dungeon;

// 纯文字没有目标。楼层与外观只能选一种，背包物品实例仍沿用 ItemNote。
// ItemsBefore 保存写入时排在前面的物品笔记数，旧档的物品数组和实例匹配规则保持不变。
public sealed record JournalNote(int Depth, string? DefinitionId, string Title, string Body, int ItemsBefore = 0)
{
    public ItemNote? ForItem() => DefinitionId == null ? null : new(0, DefinitionId, Title, Body);

    public static bool Valid(IReadOnlyList<JournalNote> notes, IReadOnlyList<ItemNote> items, int deepest)
    {
        if (notes.Count + items.Count > ItemNote.Limit) return false;
        for (int i = 0; i < notes.Count; i++)
        {
            var note = notes[i];
            if (note == null || !ItemNote.ValidText(note.Title, note.Body) ||
                note.Depth < 0 || note.Depth > deepest || note.ItemsBefore < 0 || note.ItemsBefore > items.Count ||
                i > 0 && note.ItemsBefore < notes[i - 1].ItemsBefore) return false;
            if (note.DefinitionId is not { } id) continue;
            if (note.Depth != 0 || !(ItemCatalog.AllPotionIds.Contains(id) || ItemCatalog.AllScrollIds.Contains(id) ||
                ItemCatalog.AllRingIds.Contains(id)) || items.Any(n => n.DefinitionId == id && n.ItemId == 0)) return false;
            for (int j = 0; j < i; j++)
                if (notes[j].DefinitionId == id) return false;
        }
        return true;
    }
}
