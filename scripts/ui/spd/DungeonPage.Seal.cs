using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private static string SealDescription(HeroSnapshot hero, ItemSnapshot item)
    {
        if (item.Seal == null && item.DefinitionId != ItemDefinitionId.BrokenSeal) return "";
        string text = "";
        if (item.Seal is { } seal)
        {
            text = hero.EquippedArmor?.ItemId == item.ItemId
                ? T("items.armor.armor.seal_attached").Replace("%d", hero.ShieldLimit.ToString())
                : "已贴附破损纹章，穿戴后生效。";
            if (seal.Level > 0) text += "\n纹章携带 _+1_ 升级。";
        }
        else if (item.Level > 0) text = "纹章携带 _+1_ 升级。";
        if (item.Glyph is { } glyph)
            text += "\n" + T("items.brokenseal.inscribed").Replace("%s", ArmorGlyphRules.Prefix(glyph));
        return text.Length == 0 ? "" : "\n\n" + text.TrimStart();
    }

    private IEnumerable<ItemAction> SealActions(HeroSnapshot hero, ItemSnapshot source)
    {
        if (hero.HeroClassId != "warrior") yield break;
        if (source.DefinitionId == ItemDefinitionId.BrokenSeal)
            yield return new("AffixSeal", T("items.brokenseal.ac_affix"), () => OpenSealPicker(source), true);
        else if (source.Seal != null)
        {
            yield return new("DetachSeal", T("items.armor.armor.ac_detach"),
                () => DispatchHeroIntent(HeroIntent.Detach(source.ItemId)));
            if (SealTargets(hero).Any())
                yield return new("TransferSeal", "转移纹章", () => OpenSealPicker(source));
        }
    }

    private static IEnumerable<ItemSnapshot> SealTargets(HeroSnapshot hero)
    {
        if (hero.EquippedArmor is { Seal: null } worn) yield return worn;
        foreach (var item in hero.Backpack)
            if (item is { Category: ItemCategory.Armor, Seal: null }) yield return item;
    }

    private void OpenSealPicker(ItemSnapshot source)
    {
        if (_latestSnapshot is not { } snapshot) return;
        var hero = snapshot.Hero;
        var picker = MenuLayer.Open(this, "SealPicker");
        var targets = SealTargets(hero).ToArray();
        string prompt = targets.Length == 0 ? "没有可贴附的护甲。" : T("items.brokenseal.prompt");
        picker.Detail(T("items.brokenseal.name"), "items/seal", prompt, footer: rows =>
        {
            foreach (var target in targets)
            {
                string name = (target == hero.EquippedArmor ? "穿戴 · " : "") + target.DisplayNameZh;
                bool blocked = target.Cursed && source.Glyph?.Grade != GlyphGrade.Curse;
                var button = Btn(Row(rows, 19), $"SealTarget{target.ItemId}", name, 0, 0, 116, 18,
                    blocked ? null : () => Choose(target));
                if (blocked) button.TooltipText = T("items.brokenseal.cursed_armor");
            }
        });

        void Choose(ItemSnapshot target)
        {
            if (picker.IsQueuedForDeletion() || !ReferenceEquals(snapshot, _latestSnapshot)) return;
            void Submit(int choice)
            {
                if (picker.IsQueuedForDeletion()) return;
                picker.Close();
                if (ReferenceEquals(snapshot, _latestSnapshot))
                    DispatchHeroIntent(HeroIntent.Affix(source.ItemId, target.ItemId, choice));
            }

            // 直接转移时只比较会随章拆下的刻印。散装纹章已经完成拆卸。
            int rank = hero.Warrior?.Rank(WarriorTalent.RunicTransference) ?? 0;
            bool carries = source.Seal == null || rank >= 2 ||
                rank == 1 && source.Glyph?.Grade is GlyphGrade.Common or GlyphGrade.Uncommon;
            if (!carries || source.Glyph is not { } from || target.Glyph is not { } to || from.Id == to.Id)
            {
                Submit(-1);
                return;
            }

            var detail = MenuLayer.Open(this, "SealGlyphChoice");
            string armor = ArmorGlyphRules.Prefix(to);
            string seal = ArmorGlyphRules.Prefix(from);
            detail.Detail(T("items.brokenseal.choose_title"), "items/seal",
                T("items.brokenseal.choose_desc").Replace("%1$s", armor).Replace("%2$s", seal),
                footer: rows =>
                {
                    void Keep(int choice)
                    {
                        if (detail.IsQueuedForDeletion()) return;
                        detail.Close();
                        Submit(choice);
                    }
                    Btn(Row(rows, 19), "KeepArmorGlyph", armor, 0, 0, 116, 18, () => Keep(0));
                    Btn(Row(rows, 19), "KeepSealGlyph", seal, 0, 0, 116, 18, () => Keep(1));
                });
        }
    }
}
