// SPD 4.0.3 (0fbf411d), InventoryScroll, ScrollOfUpgrade. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.mechanics;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private void OpenScrollChoice(int source, string id, PendingScroll? reading = null, bool confirmDiscard = false)
    {
        if (_latestSnapshot is not { } snapshot) return;
        var hero = snapshot.Hero;
        CancelAutoWalk();
        bool spent = reading != null;
        bool resin = reading?.FromResin == true;
        var def = ItemCatalog.Get(id);
        if (reading is { FromBook: true, ChooseExotic: true })
        {
            const string key = "items.artifacts.unstablespellbook.";
            var exotic = ItemCatalog.Get(ScrollRules.Counterpart(id));
            var book = ItemCatalog.Get(ItemDefinitionId.UnstableSpellbook);
            static string ScrollTitle(ItemDefinition scroll) =>
                MenuWidgets.Table("items").GetValueOrDefault(MenuLibrary.CatalogItemKey(scroll.Id) + ".name", scroll.NameZh);
            ShowItemOptions(snapshot, "SpellbookChoice", MenuWidgets.T(key + "prompt"), book.SpriteRect, MenuWidgets.T(key + "read_empowered"),
                [new("ReadRegular", ScrollTitle(def), () => DispatchHeroIntent(HeroIntent.ReadScroll(source, pending: true, option: 0))),
                 new("ReadExotic", ScrollTitle(exotic), () => DispatchHeroIntent(HeroIntent.ReadScroll(source, pending: true, option: 1)))],
                requireChoice: true);
            return;
        }
        void Aim()
        {
            _aimingItemId = source;
            _aimingAction = HeroIntentKind.ResolveScroll;
            _aimingCollisionFlags = BallisticaFlags.StopTarget;
            _throwPrompt.GetNode<Label>("Prompt").Text = MenuWidgets.T("items.scrolls.exotic.scrollofsirenssong.prompt");
            _throwPrompt.Show();
            LayoutMapOverlay();
            _dungeonCanvas.SetAimingMode(true, _aimingCollisionFlags, isWand: false);
        }
        if (!spent && id == ItemDefinitionId.ScrollSirensSong)
        {
            Aim();
            return;
        }

        void CancelReading()
        {
            if (spent && ReferenceEquals(_latestSnapshot, snapshot) && IsInsideTree())
                OpenScrollChoice(source, id, reading, confirmDiscard: true);
        }
        if (confirmDiscard && reading != null)
        {
            ConfirmDiscard(snapshot, reading);
            return;
        }
        if ((ScrollRules.Inventory(id) || id == ItemDefinitionId.ScrollEnchantment) &&
            reading is not { Options.IsEmpty: false })
        {
            string key = id switch
            {
                ItemDefinitionId.ScrollUpgrade => "scrollofupgrade",
                ItemDefinitionId.ScrollIdentify => "scrollofidentify",
                ItemDefinitionId.ScrollRemoveCurse => "scrollofremovecurse",
                ItemDefinitionId.ScrollTransmutation => "scrolloftransmutation",
                _ => "exotic.scrollofenchantment"
            };
            string title = MenuWidgets.Table("items").GetValueOrDefault($"items.scrolls.{key}.inv_title", def.NameZh);
            PickItem(snapshot, title, i => i != null && i.ItemId != source && IsScrollTarget(id, i), target =>
            {
                if (id == ItemDefinitionId.ScrollUpgrade) PreviewUpgrade(snapshot, source, target!, reading);
                else DispatchHeroIntent(HeroIntent.ReadScroll(source, target: target!.ItemId, pending: spent));
            }, CancelReading, mainBag: id is ItemDefinitionId.ScrollUpgrade or ItemDefinitionId.ScrollRemoveCurse
                or ItemDefinitionId.ScrollEnchantment);
            return;
        }

        var options = new List<ItemOption>();
        void Option(string key, string label, Action action) => options.Add(new(key, label, action));
        const string morph = "items.scrolls.exotic.scrollofmetamorphosis.";
        string prompt = def.DescriptionZh;
        if (reading is { Options.IsEmpty: false })
        {
            bool armor = reading.TargetId != 0 && OwnedItem(hero, reading.TargetId)?.Category == ItemCategory.Armor;
            prompt = id == ItemDefinitionId.ScrollEnchantment
                ? MenuWidgets.T("items.scrolls.exotic.scrollofenchantment." + (armor ? "armor" : "weapon"))
                : MenuWidgets.T(morph + "replace_desc");
            foreach (int index in Enumerable.Range(0, reading.Options.Length))
            {
                string key = reading.Options[index];
                var label = id == ItemDefinitionId.ScrollEnchantment ? ScrollRules.EffectName(armor, key)
                    : key == ((WarriorTalent)(reading.TalentSlot - 1)).ToString()
                        ? ScrollSelection.SlotNames[reading.TalentSlot - 1] : ScrollSelection.Name(key);
                string? info = null;
                if (id == ItemDefinitionId.ScrollEnchantment)
                {
                    var prefix = armor ? "items.armor.glyphs." : "items.weapon.enchantments.";
                    var effect = key[(key.IndexOf('_') + 1)..].Replace("_", "");
                    var table = MenuWidgets.Table("items");
                    string noun = MenuWidgets.T(armor ? "items.armor.armor$glyph.glyph" : "items.weapon.weapon$enchantment.enchant");
                    label = table.GetValueOrDefault(prefix + effect + ".name", label).Replace("%s", noun);
                    info = table.GetValueOrDefault(prefix + effect + ".desc");
                }
                options.Add(new($"ScrollOption{index}", label, () =>
                    DispatchHeroIntent(HeroIntent.ReadScroll(source, pending: true, option: index)), Info: info));
            }
        }
        else if (id == ItemDefinitionId.ScrollSirensSong)
            Option("AimSong", "选择魅惑目标", Aim);
        else if (id == ItemDefinitionId.ScrollMetamorphosis)
        {
            prompt = MenuWidgets.T(morph + "choose_desc");
            if (hero.HeroClassId == "warrior" && hero.Warrior is { } state)
            {
                foreach (int slot in Enumerable.Range(1, ScrollSelection.SlotNames.Length))
                {
                    var talent = (WarriorTalent)(slot - 1);
                    if (ScrollSelection.Candidates(state, slot).IsEmpty) continue;
                    string name = state.Replacements?.GetValueOrDefault(talent) is { } key
                        ? ScrollSelection.Name(key) : ScrollSelection.SlotNames[slot - 1];
                    Option($"TalentSlot{slot}", $"第 {WarriorState.Tier(talent)} 阶 · {name} +{state.Ranks.GetValueOrDefault(talent)}",
                        () => DispatchHeroIntent(HeroIntent.ReadScroll(source, slot: slot, pending: spent)));
                }
            }
            else prompt = "此职业尚无可蜕变的天赋。";
        }
        if (spent)
            Option("ConfirmDiscard", MenuWidgets.T("items.scrolls.exotic.scrollofenchantment.cancel"), CancelReading);
        string heading = resin ? "奇迹树脂 · 天赋蜕变" : MenuWidgets.TitleCase(
            MenuWidgets.Table("items").GetValueOrDefault(MenuLibrary.CatalogItemKey(id) + ".name", def.NameZh));
        ShowItemOptions(snapshot, "ScrollChoice", heading,
            OwnedItem(hero, source)?.SpriteRect ?? def.SpriteRect, prompt, options, CancelReading,
            requireChoice: id == ItemDefinitionId.ScrollEnchantment && spent);
    }

    private static bool IsScrollTarget(string id, ItemSnapshot candidate) => id switch
    {
        ItemDefinitionId.ScrollEnchantment => ScrollRules.CanEnchant(ItemCatalog.Get(candidate.DefinitionId)),
        ItemDefinitionId.ScrollUpgrade => candidate.Upgradable,
        ItemDefinitionId.ScrollIdentify => ScrollRules.CanIdentify(candidate.Category,
            candidate.TypeIdentified, candidate.Identified, candidate.CursedKnown, candidate.CurChargeKnown),
        ItemDefinitionId.ScrollRemoveCurse => (candidate.Equippable || candidate.Category is
                ItemCategory.Wand or ItemCategory.SpiritBow or ItemCategory.MissileWeapon) &&
            (candidate.Cursed || !candidate.CursedKnown && (!candidate.FullyIdentified || !candidate.TypeIdentified)
                || WeaponModifierRules.IsCurse(candidate.Modifier) || candidate.Glyph?.Grade == GlyphGrade.Curse),
        ItemDefinitionId.ScrollTransmutation => ScrollRules.CanTransmute(ItemCatalog.Get(candidate.DefinitionId), candidate.IsWand),
        _ => false
    };
}
