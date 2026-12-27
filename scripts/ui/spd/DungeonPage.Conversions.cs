using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private IEnumerable<ItemAction> ConversionActions(HeroSnapshot hero, ItemSnapshot item)
    {
        int id = item.ItemId;
        var definition = item.DefinitionId;
        if (item.CanTip || item.CanClean)
            yield return new("Darts", MenuWidgets.T(item.CanTip ? "items.weapon.missiles.darts.dart.ac_tip" : "items.weapon.missiles.darts.tippeddart.ac_clean"), () => OpenConversion(item));
        else if (item.Category == ItemCategory.Elixir || definition == UnstableBrew)
            yield return new("Drink", MenuWidgets.T("items.potions.potion.ac_drink"), () => DispatchHeroIntent(HeroIntent.UseItem(id)), !PotionHasChoice(item));
        else if (definition == BeaconOfReturning)
        {
            yield return new("Mark", "设置返回点", () => DispatchHeroIntent(HeroIntent.UseItem(id)), true);
            if (hero.Alchemy.Beacon != null)
                yield return new("Return", "返回", () => DispatchHeroIntent(HeroIntent.ReturnToBeacon(id)));
        }
        else if (AlchemyItems.Elemental(definition))
        {
            yield return new("Summon", "召唤", () => DispatchHeroIntent(HeroIntent.UseItem(id)), true);
            yield return new("Infuse", "注入", () => OpenConversion(item));
        }
        else if (definition is PhaseShift or TelekineticGrab or WildEnergy or ReclaimTrap)
            yield return new("Cast", "施放", () => EnterAimingMode(item, HeroIntentKind.UseItem), true);
        else if (definition == UnstableSpell)
            yield return new("Cast", "施放", () => DispatchHeroIntent(HeroIntent.UseItem(id)), true);
        else if (item.RequiresTargetToUse && item.Category is ItemCategory.Spell or ItemCategory.AlchemyMaterial)
            yield return new("Convert", definition switch
            {
                ArcaneResin => "强化", LiquidMetal => "修补", Recycle => "回收", Alchemize => "转化", _ => "注入"
            }, () => OpenConversion(item), true);
    }

    // 选择器与背包共用页签。缺少优先容器时回到主背包，仍允许手动切换。
    private void PreferPickerBag(HeroSnapshot hero, string definition)
    {
        int id = hero.Backpack.FirstOrDefault(i => i.DefinitionId == definition)?.ItemId ?? 0;
        if (_inventory.Visible && !HasModalOpen()) _bagId = id;
        else _windowBag = id;
    }

    private void OpenConversion(ItemSnapshot source)
    {
        if (_latestSnapshot is not { } snap || !snap.Hero.Backpack.Contains(source)) return;
        var hero = snap.Hero;
        if (source.CanClean)
        {
            DartOptions(snap, source, null);
            return;
        }
        bool Allow(ItemSnapshot? candidate)
        {
            if (candidate == null || candidate.ItemId == source.ItemId || candidate.Category == ItemCategory.Bag) return false;
            if (source.CanTip) return DartRules.TipForSeed(candidate.DefinitionId) != null;
            return source.DefinitionId switch
            {
                Alchemize => hero.Backpack.Contains(candidate) && AlchemizeOffers(source, candidate).Any(),
                MagicalInfusion => candidate.Upgradable,
                CurseInfusion => candidate.Category is ItemCategory.Wand or ItemCategory.Ring or ItemCategory.SpiritBow ||
                    EquipmentBonuses.SupportsMastery(candidate.Category) && candidate.Upgradable,
                ArcaneResin => candidate.Category == ItemCategory.Wand && candidate.Identified &&
                    candidate.Level < 3 && candidate.Level + 1 <= source.Quantity,
                LiquidMetal => candidate.Category == ItemCategory.MissileWeapon && candidate.Upgradable,
                Recycle => hero.Backpack.Contains(candidate) && (candidate.Category is ItemCategory.Potion or ItemCategory.Scroll
                    or ItemCategory.Seed or ItemCategory.Runestone || candidate.CanClean),
                _ when AlchemyItems.Elemental(source.DefinitionId) && candidate.TypeIdentified => candidate.DefinitionId switch
                {
                    PotionLiquidFlame => source.DefinitionId != SummonElementalFire,
                    PotionFrost => source.DefinitionId != SummonElementalFrost,
                    ScrollRecharging => source.DefinitionId != SummonElementalShock,
                    ScrollTransmutation => source.DefinitionId != SummonElementalChaos,
                    _ => false
                },
                _ => false
            };
        }
        string prompt = source.DefinitionId switch
        {
            Alchemize => "spells.alchemize.prompt",
            MagicalInfusion => "spells.magicalinfusion.inv_title",
            CurseInfusion => "spells.curseinfusion.inv_title",
            ArcaneResin => "arcaneresin.prompt",
            LiquidMetal => "liquidmetal.prompt",
            Recycle => "spells.recycle.inv_title",
            _ when source.CanTip => "weapon.missiles.darts.dart.prompt",
            _ => "spells.summonelemental.imbue_prompt"
        };
        if (source.CanTip) PreferPickerBag(hero, VelvetPouch);
        else if (source.DefinitionId is ArcaneResin or LiquidMetal) PreferPickerBag(hero, MagicalHolster);
        PickItem(snap, MenuWidgets.T("items." + prompt), Allow, target =>
        {
            if (target == null) return;
            if (source.CanTip) DartOptions(snap, source, target);
            else if (source.DefinitionId == MagicalInfusion) PreviewUpgrade(snap, source.ItemId, target, null);
            else if (source.DefinitionId == Alchemize)
                ShowItemOptions(snap, "ConversionPicker", ItemTitle(target), target.SpriteRect,
                    MenuWidgets.T("items.spells.alchemize.prompt"), AlchemizeOffers(source, target));
            else DispatchHeroIntent(HeroIntent.UseItem(source.ItemId, target.ItemId));
        });
    }

    private void DartOptions(DungeonViewSnapshot snap, ItemSnapshot source, ItemSnapshot? seed)
    {
        var choices = new List<ItemOption>();
        int id = source.ItemId;
        string title, description, cancel;
        if (seed == null)
        {
            const string key = "items.weapon.missiles.darts.tippeddart.";
            title = MenuWidgets.T(key + "clean_title");
            description = MenuWidgets.T(key + "clean_desc");
            cancel = MenuWidgets.T(key + "cancel");
            if (source.Quantity > 1)
                choices.Add(new("CleanAll", MenuWidgets.T(key + "clean_all"), () => DispatchHeroIntent(HeroIntent.CleanDarts(id, true))));
            choices.Add(new("CleanOne", MenuWidgets.T(key + "clean_one"), () => DispatchHeroIntent(HeroIntent.CleanDarts(id))));
        }
        else
        {
            const string key = "items.weapon.missiles.darts.dart.";
            int target = seed.ItemId;
            var tip = ItemCatalog.Get(DartRules.TipForSeed(seed.DefinitionId)!);
            title = ItemTitle(seed);
            var effect = MenuLibrary.CatalogItemKey(tip.Id);
            var table = MenuWidgets.Table("items");
            description = MenuWidgets.T(key + "tip_desc").Replace("%s", table.GetValueOrDefault(effect + ".name", tip.NameZh))
                + "\n\n" + table.GetValueOrDefault(effect + ".desc", tip.DescriptionZh);
            cancel = MenuWidgets.T(key + "tip_cancel");
            int total = (int)Math.Min(source.Quantity, 2L * seed.Quantity);
            if (total > 2)
                choices.Add(new($"TipAll{target}", HeroEffectText.Format(MenuWidgets.T(key + "tip_all"), total, total / 2 + total % 2),
                    () => DispatchHeroIntent(HeroIntent.TipDarts(id, target, true))));
            choices.Add(new($"Tip{target}", MenuWidgets.T(key + (total == 1 ? "tip_one" : "tip_two")),
                () => DispatchHeroIntent(HeroIntent.TipDarts(id, target))));
        }
        choices.Add(new("CancelConversion", cancel, () => { }));
        ShowItemOptions(snap, "ConversionPicker", title, seed?.SpriteRect ?? source.SpriteRect, description, choices);
    }

    private IEnumerable<ItemOption> AlchemizeOffers(ItemSnapshot source, ItemSnapshot item)
    {
        int target = item.ItemId;
        var input = new ItemInstance { ItemId = target, DefinitionId = item.DefinitionId, Quantity = item.Quantity,
            Level = item.Level, Identified = item.Identified, CursedKnown = item.Cursed, Cursed = item.Cursed,
            Glyph = item.Glyph, Modifier = item.Modifier, Seal = item.Seal, ClassArmor = item.ClassArmor };
        foreach (int count in new[] { 1, item.Quantity }.Distinct())
        {
            string suffix = item.Quantity == 1 ? "" : count == 1 ? "_1" : "_all";
            int price = AlchemySale.Price(input, count);
            if (price > 0 && item.GhostWeapon == null && item.GhostArmor == null)
                yield return new($"Sell{target}_{count}",
                    HeroEffectText.Format(MenuWidgets.T("windows.wndtradeitem.sell" + suffix), price),
                    () => DispatchHeroIntent(HeroIntent.AlchemizeItem(source.ItemId, target, count, sell: true)));
            int energy = AlchemyEnergy.Value(input, count);
            if (energy > 0)
                yield return new($"Energy{target}_{count}",
                    HeroEffectText.Format(MenuWidgets.T("windows.wndenergizeitem.energize" + suffix), energy),
                    () => DispatchHeroIntent(HeroIntent.AlchemizeItem(source.ItemId, target, count)));
        }
    }
}
