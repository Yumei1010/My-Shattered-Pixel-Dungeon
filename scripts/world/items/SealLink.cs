using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.world.items;

public enum GlyphGrade { Common, Uncommon, Rare, Curse }
public sealed record ArmorGlyph(string Id, GlyphGrade Grade);
public sealed record SealLink(int ItemId, int Level);

public static class SealRules
{
    public static void Upgrade(ItemInstance armor, IRandomStream rng)
    {
        if (ArmorGlyphRules.LostOnUpgrade(armor, rng)) armor.Glyph = null;
        armor.Level++;
        if (armor.Seal is { Level: 0 } seal) armor.Seal = seal with { Level = 1 };
    }

    internal static ArmorGlyph? Transfer(ItemInstance source, int rank) =>
        rank >= 2 || rank == 1 && source.Glyph?.Grade is GlyphGrade.Common or GlyphGrade.Uncommon
            ? source.Glyph : null;

    public static ItemInstance? Detach(ItemInstance armor, int rank)
    {
        if (armor.Seal is not { } seal) return null;
        var glyph = Transfer(armor, rank);
        if (glyph != null) armor.Glyph = null;
        armor.Seal = null;
        armor.Level -= seal.Level;
        return new ItemInstance
        {
            ItemId = seal.ItemId,
            DefinitionId = ItemDefinitionId.BrokenSeal,
            Level = seal.Level,
            Glyph = glyph,
            CursedKnown = true
        };
    }

    public static bool Affix(HeroBelongingsState bag, ItemInstance source, ItemInstance target, int rank, int choice)
    {
        bool loose = source.DefinitionId == ItemDefinitionId.BrokenSeal;
        if (bag.FindOwnedAnywhere(source.ItemId) != source || bag.FindOwnedAnywhere(target.ItemId) != target
            || source == target || target.Definition.Category != ItemCategory.Armor || target.Seal != null
            || !target.CursedKnown || choice is < -1 or > 1 || !loose && source.Seal == null) return false;
        // 贴附资格先看章上当前的刻印。天赋只决定拆下时刻印是否跟随。
        if (target.Cursed && source.Glyph?.Grade != GlyphGrade.Curse) return false;
        var glyph = loose ? source.Glyph : Transfer(source, rank);
        if (glyph != null && target.Glyph != null && glyph.Id != target.Glyph.Id && choice < 0) return false;
        if (loose)
        {
            if (!bag.TryConsumeOneFromBackpack(source.ItemId, out _)) return false;
        }
        else source = Detach(source, rank)!;
        target.Seal = new SealLink(source.ItemId, source.Level);
        target.Level += source.Level;
        if (glyph != null && (target.Glyph == null || choice == 1)) target.Glyph = glyph;
        return true;
    }
}
