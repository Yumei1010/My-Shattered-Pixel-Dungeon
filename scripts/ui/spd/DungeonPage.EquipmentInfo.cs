/*
 * Shattered Pixel Dungeon 4.0.3, melee/MeleeWeapon, missiles/MissileWeapon, SpiritBow,
 * Armor, ClassArmor and WndChooseAbility, 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private const string ArmorText = "items.armor.armor.";
    private const string WeaponText = "items.weapon.weapon.";
    private const string MeleeText = "items.weapon.melee.meleeweapon.";
    private const string MissileText = "items.weapon.missiles.missileweapon.";
    private const string ClassArmorText = "items.armor.classarmor.";

    private static string EquipmentKey(string id) =>
        MenuLibrary.CatalogItemKey(id == MirrorSword ? Greatsword : id);

    // 快照中的刻印、附魔已经过滤了尚未发现的诅咒。标题和详情共用这套可见信息。
    private static string? EquipmentModifierKey(ItemSnapshot item) =>
        EquipmentModifierKey(item.Glyph?.Id ?? item.Modifier?.Id, item.Glyph != null);

    private static string? EquipmentModifierKey(string? id, bool glyph)
    {
        if (id == null) return null;
        bool curse = id.StartsWith("curse_", StringComparison.Ordinal);
        string prefix = glyph
            ? curse ? "items.armor.curses." : "items.armor.glyphs."
            : curse ? "items.weapon.curses." : "items.weapon.enchantments.";
        return prefix + id[(curse ? 10 : id.IndexOf('_') + 1)..].Replace("_", "");
    }

    private static string EquipmentName(string id, string? modifierKey)
    {
        var table = Table("items");
        string title = table.GetValueOrDefault(EquipmentKey(id) + ".name", ItemCatalog.Get(id).NameZh);
        return modifierKey == null ? title : table.GetValueOrDefault(modifierKey + ".name", "%s").Replace("%s", title);
    }

    private static string EquipmentTitle(ItemSnapshot item, bool includeLevel)
    {
        string title = EquipmentName(item.DefinitionId, EquipmentModifierKey(item));
        if (includeLevel && item.Identified && item.Level != 0) title += $" {item.Level:+0;-0}";
        return title;
    }

    private static string EquipmentMarkup(HeroSnapshot hero, ItemSnapshot item)
    {
        var stats = item.EquipmentStats!;
        var key = EquipmentKey(item.DefinitionId);
        var text = Table("items").GetValueOrDefault(key + ".desc", item.DescriptionZh);
        bool armor = item.Category == ItemCategory.Armor;
        bool missile = item.Category == ItemCategory.MissileWeapon;
        bool bow = item.Category == ItemCategory.SpiritBow;
        bool worn = (armor ? hero.EquippedArmor : hero.EquippedWeapon)?.ItemId == item.ItemId;
        string space = Language == "eng" ? " " : "";
        string kind = armor ? ArmorText : WeaponText;
        if (item.ClassArmor != null)
        {
            var choice = ClassArmorRules.Choices(hero.HeroClassId).FirstOrDefault(c => c.Ability == hero.ArmorAbility);
            if (choice == null) text += "\n\n_" + T(ClassArmorText + "no_ability") + "_";
            else
            {
                text += "\n\n" + T(AbilityKey(hero, choice) + ".short_desc");
                if (choice.BaseChargeCost is { } cost)
                    text += space + T(ClassArmorText + "charge_use").Replace("%s", cost.ToString());
            }
        }

        string statsKey = armor ? ArmorText + (item.Identified ? "curr_absorb" : "avg_absorb")
            : (missile ? MissileText : MeleeText) + (item.Identified ? "stats_known" : "stats_unknown");
        text += "\n\n" + (bow
            ? HeroEffectText.Format(T("items.weapon.spiritbow.stats"), stats.Minimum, stats.Maximum, item.StrReq)
            : HeroEffectText.Format(T(statsKey), stats.Tier, stats.Minimum, stats.Maximum, item.StrReq));
        int excess = hero.EffectiveStrength - item.StrReq;
        if (excess < 0)
            text += space + T(item.Identified || bow ? kind + "too_heavy" : (armor ? ArmorText : MeleeText) + "probably_too_heavy");
        else if (excess > 0 && !armor && (item.Identified || bow))
            text += space + HeroEffectText.Format(T(WeaponText + "excess_str"), excess);

        string extra = EquipmentSpecialty(item, key);
        if (item.Category == ItemCategory.Weapon && extra.Length > 0) text += "\n\n" + extra;
        string augment = item.Augment switch
        {
            EquipmentAugment.Speed => T(WeaponText + "faster"),
            EquipmentAugment.Damage => T(WeaponText + "stronger"),
            EquipmentAugment.Evasion => T(ArmorText + "evasion"),
            EquipmentAugment.Defense => T(ArmorText + "defense"),
            _ => ""
        };
        if (!missile && augment.Length > 0) text += (bow ? "\n\n" : space) + augment;
        text += EquipmentEffects(hero, item, worn, armor, kind, space);
        if (item.Seal != null)
        {
            int shield = worn ? hero.ShieldLimit : 3 + 2 * stats.Tier + (hero.Warrior?.Rank(WarriorTalent.IronWill) ?? 0);
            text += "\n\n" + HeroEffectText.Format(T(ArmorText + "seal_attached"), shield);
        }
        if (bow || missile)
        {
            text += "\n\n" + (extra.Length > 0 ? extra + space : "") + T(MissileText + "distance");
            if (missile)
            {
                if (augment.Length > 0) text += space + augment;
                string uses = DartRules.IsTipped(item.DefinitionId) ? "items.weapon.missiles.darts.tippeddart."
                    : item.DefinitionId == Dart ? key + "." : MissileText;
                text += "\n\n" + (stats.MaxUses == 0 ? T(uses + "unlimited_uses")
                    : item.Identified ? HeroEffectText.Format(T(uses + "uses_left"), stats.RemainingUses, stats.MaxUses)
                    : HeroEffectText.Format(T(MissileText + "unknown_uses"), stats.MaxUses));
            }
        }
        if (hero.HeroClassId == "duelist" && item.Category == ItemCategory.Weapon && item.DefinitionId != MagesStaff)
        {
            string ability = DuelistAbilityInfo(item, key);
            if (ability.Length > 0) text += "\n\n" + ability;
        }
        return text;
    }

    private static string EquipmentSpecialty(ItemSnapshot item, string key)
    {
        string desc = Table("items").GetValueOrDefault(key + ".stats_desc", "");
        if (desc.Length == 0) return "";
        if (!item.Identified) desc = Table("items").GetValueOrDefault(key + ".typical_stats_desc", desc);
        int level = item.Identified ? item.Level : 0;
        int Bleed(float amount) => (int)MathF.Floor(amount * EquipmentRules.DamageFactor(item.Augment) + .5f);
        return item.DefinitionId switch
        {
            Greatshield or RoundShield => HeroEffectText.Format(desc,
                EquipmentRules.ComputeWeaponDefense(ItemCatalog.Get(item.DefinitionId), level)),
            Crossbow => HeroEffectText.Format(desc, 4 + level, 12 + 3 * level),
            Tomahawk => HeroEffectText.Format(desc, Bleed(3 + level * .5f), Bleed(6 + level)),
            _ => desc
        };
    }

    private static string EquipmentEffects(HeroSnapshot hero, ItemSnapshot item, bool worn, bool armor,
        string kind, string space)
    {
        bool curse = item.Glyph?.Grade == GlyphGrade.Curse || WeaponModifierRules.IsCurse(item.Modifier);
        string noun = T(curse ? "items.item.curse" : armor ? "items.armor.armor$glyph.glyph" : "items.weapon.weapon$enchantment.enchant");
        string subject = T(kind + (armor ? "inscribed" : "enchanted"));
        if (Language == "eng") subject = char.ToUpperInvariant(subject[0]) + subject[1..];
        string effects = "";
        if (worn && !curse && hero.Buffs.Any(b => b.Kind == (armor ? BuffKind.HolyWard : BuffKind.HolyWeapon)))
        {
            string holy = armor ? "actors.hero.spells.holyward.glyph_" : "actors.hero.spells.holyweapon.ench_";
            effects = "\n\n" + subject.Replace("%s", T(holy + "name").Replace("%s", noun)) + space + T(holy + "desc");
        }
        else if (EquipmentModifierKey(item) is { } key && Table("items").TryGetValue(key + ".name", out var name))
        {
            effects = "\n\n" + subject.Replace("%s", name.Replace("%s", noun));
            if (item.Bonuses.Hardened) effects += space + T(kind + (armor ? "glyph_hardened" : "enchant_hardened"));
            effects += space + T(key + ".desc");
            if (item.Modifier is { Id: WeaponModifierRules.Crystal } crystal)
            {
                string status = item.Category == ItemCategory.MissileWeapon ? "thrown" : crystal.Visual switch
                {
                    >= 100 => "perfect", > 50 => "fine", > 10 => "flawed", _ => "cracked"
                };
                string line = T(key + ".desc_" + status);
                effects += space + (status == "cracked" ? "_" + line + "_" : line);
            }
        }
        else if (item.Bonuses.Hardened) effects = "\n\n" + T(kind + (armor ? "hardened_no_glyph" : "hardened_no_enchant"));
        if (item.Cursed) effects += "\n\n" + T(kind + (worn ? "cursed_worn" : "cursed"));
        else if (!item.Identified && item.CursedKnown)
            effects += "\n\n" + T(kind + (curse && item.Equippable ? "weak_cursed" : "not_cursed"));
        return effects;
    }

    // 武技的额外伤害先加至武器的基础区间，再统一应用强化倍率，避免两次取整。
    private static string DuelistAbilityInfo(ItemSnapshot item, string key)
    {
        var table = Table("items");
        string desc = table.GetValueOrDefault(key + ".ability_desc", "");
        if (!item.Identified) desc = table.GetValueOrDefault(key + ".typical_ability_desc", desc);
        int level = item.Identified ? item.Level : 0;
        int Damage(int raw) => EquipmentRules.AugmentedDamage(raw, item.Augment);
        int Gain(float scale) => (int)MathF.Floor(level * scale + .5f);
        string Range(int bonus)
        {
            var def = ItemCatalog.Get(item.DefinitionId);
            return HeroEffectText.Format(desc, Damage(EquipmentRules.ComputeWeaponMin(def, level) + bonus),
                Damage(EquipmentRules.ComputeWeaponMax(def, level) + bonus));
        }
        string Value(int value) => HeroEffectText.Format(desc, value);
        return item.DefinitionId switch
        {
            WornShortsword or Shortsword or Sword or Longsword or Greatsword => Range(2 + item.EquipmentStats!.Tier + level),
            Cudgel or HandAxe or Mace or BattleAxe or WarHammer or Rapier => Range((item.DefinitionId switch
            {
                Cudgel => 3, HandAxe => 4, WarHammer => 6, _ => 5
            }) + Gain(1.5f)),
            Glaive => Range(12 + Gain(2.5f)),
            Greataxe => Range(15 + 2 * level),
            Spear => Range(9 + 2 * level),
            Katana or Pickaxe => Range(8 + 2 * level),
            Whip => Range(0),
            Dagger or Dirk or AssassinsBlade => Value(2 + level),
            Quarterstaff or Scimitar => Value(4 + level),
            Greatshield => Value(3 + level),
            RoundShield => Value(5 + level),
            Crossbow => HeroEffectText.Format(desc, 3 + level, 3 + level),
            RunicBlade => Value(300 + 50 * level),
            Gloves => Value(Damage(3 + level)),
            Sai => Value(Damage(4 + level)),
            Gauntlet => Value(Damage(5 + level)),
            Sickle => Value(Damage(15 + Gain(2.5f))),
            WarScythe => Value(Damage(30 + Gain(4.5f))),
            Flail => Value(Damage(8 + 2 * level)),
            _ => ""
        };
    }

    private static string AbilityKey(HeroSnapshot hero, ArmorAbilityChoice choice) =>
        $"actors.hero.abilities.{hero.HeroClassId}.{choice.Ability.ToString().ToLowerInvariant()}";

    private IEnumerable<ItemAction> ClassArmorActions(HeroSnapshot hero, ItemSnapshot item)
    {
        if (item.DefinitionId == KingsCrown)
        {
            yield return new("Quest", T("items.kingscrown.ac_wear"), () =>
            {
                if (hero.EquippedArmor == null) AppendLocalHint(T("items.kingscrown.naked"));
                else OpenArmorAbilities(hero.EquippedArmor, item);
            }, true, hero.ArmorAbility == null && hero.EquippedArmor?.ClassArmor == null);
        }
        if (item.ClassArmor == null) yield break;
        if (hero.EquippedArmor?.ItemId == item.ItemId && hero.ArmorAbility == null)
            yield return new("ChooseAbility", T(ClassArmorText + "ac_ability"), () => OpenArmorAbilities(item, null), true);
        yield return new("TransferArmor", T(ClassArmorText + "ac_transfer"), () => OpenArmorTransfer(item));
    }

    private void OpenArmorTransfer(ItemSnapshot source)
    {
        if (_latestSnapshot is not { } snapshot) return;
        string prompt = T(ClassArmorText + "transfer_prompt");
        void Select() => PickItem(snapshot, prompt, item => item is { Category: ItemCategory.Armor }
                && item.ItemId != source.ItemId && (item.Seal == null || source.Seal == null),
            item => DispatchHeroIntent(HeroIntent.TransferArmor(source.ItemId, item!.ItemId)), mainBag: true);
        ShowItemOptions(snapshot, "ArmorTransfer", T(ClassArmorText + "transfer_title"),
            ItemCatalog.Get(KingsCrown).SpriteRect, T(ClassArmorText + "transfer_desc"),
            [new("SelectArmor", prompt, Select), new("CancelTransfer", T(ClassArmorText + "transfer_cancel"), () => { })]);
    }

    private void OpenArmorAbilities(ItemSnapshot armor, ItemSnapshot? crown)
    {
        if (_latestSnapshot is not { } snapshot) return;
        var hero = snapshot.Hero;
        var choices = ClassArmorRules.Choices(hero.HeroClassId).Select(ability =>
            new HeroChoice(ability.Ability.ToString(), HeroPreview.ArmorToken(ability.Ability.ToString()), AbilityKey(hero, ability),
                crown == null ? HeroIntent.ChooseArmorAbility(armor.ItemId, ability.Ability)
                    : HeroIntent.WearCrown(crown.ItemId, armor.ItemId, ability.Ability)));
        ShowHeroChoices(snapshot, crown ?? armor, choices,
            crown == null ? null : HeroIntent.WearCrownRandomly(crown.ItemId, armor.ItemId));
    }
}
