// SPD 4.0.3 (0fbf411d), Spell, BeaconOfReturning, ArcaneResin, Alchemize.WndAlchemizeItem. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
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
        else if (item.Category == ItemCategory.Spell)
        {
            yield return new(item.RequiresTargetToUse ? "Convert" : "Cast", MenuWidgets.T("items.spells.spell.ac_cast"),
                () => CastAlchemySpell(hero, item), true);
            if (AlchemyItems.Elemental(definition))
                yield return new("Infuse", MenuWidgets.T("items.spells.summonelemental.ac_imbue"), () => OpenConversion(item));
        }
        else if (definition is ArcaneResin or LiquidMetal)
            yield return new("Convert", MenuWidgets.T(definition == ArcaneResin
                ? "items.arcaneresin.ac_apply" : "items.liquidmetal.ac_apply"), () => OpenConversion(item), true);
    }

    private void CastAlchemySpell(HeroSnapshot hero, ItemSnapshot item)
    {
        if (_latestSnapshot is not { } snap || !ReferenceEquals(snap.Hero, hero)) return;
        if (hero.Buffs.Any(b => b.Kind == BuffKind.MagicImmune))
        {
            AppendLocalHint(MenuWidgets.T("items.spells.spell.no_magic"));
            return;
        }
        int id = item.ItemId;
        if (item.DefinitionId == BeaconOfReturning && hero.Alchemy.Beacon != null)
        {
            const string key = "items.spells.beaconofreturning.";
            ShowItemOptions(snap, "BeaconChoice", MenuWidgets.TitleCase(MenuWidgets.T(key + "name")), item.SpriteRect,
                MenuWidgets.T(key + "wnd_body"),
                [new("Mark", MenuWidgets.T(key + "wnd_set"), () => DispatchHeroIntent(HeroIntent.UseItem(id))),
                 new("Return", MenuWidgets.T(key + "wnd_return"), () => DispatchHeroIntent(HeroIntent.ReturnToBeacon(id)))]);
        }
        else if (item.DefinitionId is PhaseShift or TelekineticGrab or WildEnergy or ReclaimTrap)
            EnterAimingMode(item, HeroIntentKind.UseItem);
        else if (item.RequiresTargetToUse && !AlchemyItems.Elemental(item.DefinitionId))
            OpenConversion(item);
        else DispatchHeroIntent(HeroIntent.UseItem(id));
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
                ArcaneResin => candidate.Category == ItemCategory.Wand && candidate.FullyIdentified,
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
            else if (source.DefinitionId == Alchemize) ShowAlchemize(snap, source, target);
            else if (source.DefinitionId == ArcaneResin && target.Level >= 3)
                AppendLocalHint(MenuWidgets.T("items.arcaneresin.level_too_high"));
            else if (source.DefinitionId == ArcaneResin && target.Level + 1 > source.Quantity)
                AppendLocalHint(MenuWidgets.T("items.arcaneresin.not_enough"));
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

    // 原版的炼化窗口继承物品详情。保留说明、笔记及数量，金币与能量各自列出单件和整堆。
    private void ShowAlchemize(DungeonViewSnapshot snap, ItemSnapshot source, ItemSnapshot item)
    {
        var layer = ShowItemActions(snap, item, infoOnly: true);
        var panel = layer.Surface.GetNode<PanelContainer>("ItemDetail");
        panel.GetNode<TextureButton>("Body/Header/Journal").Show();
        var actions = panel.GetNode<VBoxContainer>("Body/Actions");
        foreach (var offer in AlchemizeOffers(source, item))
        {
            var row = MenuWidgets.Row(actions, 18);
            var button = MenuWidgets.Btn(row, offer.Name, "", 0, 0, 120, 18, () =>
            {
                if (!MenuLayer.IsTop(layer) || layer.IsQueuedForDeletion() || HasPendingIntentRequest) return;
                layer.Close();
                if (ReferenceEquals(snap, _latestSnapshot)) offer.Choose();
            }, "red_button");
            button.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            ConversionCaption(button, offer.Icon!.Value, offer.Text);
        }
    }

    private static void ConversionCaption(Button button, ItemSpriteRect icon, string caption)
    {
        var content = new HBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        button.AddChild(content);
        content.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        content.AddThemeConstantOverride("separation", 2);
        InventoryIcon(content, icon, 0, 0).CustomMinimumSize = new(16, 16);
        int size = SpdTypography.FitDialogSize(caption, 100);
        var label = MenuWidgets.Text(content, caption, 0, 0, 0, 18, size, font: SpdTypography.DialogFont(size));
        label.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
    }

    private IEnumerable<ItemOption> AlchemizeOffers(ItemSnapshot source, ItemSnapshot item)
    {
        int target = item.ItemId;
        var input = new ItemInstance { ItemId = target, DefinitionId = item.DefinitionId, Quantity = item.Quantity,
            Level = item.Level, Identified = item.Identified, CursedKnown = item.CursedKnown, Cursed = item.Cursed,
            Glyph = item.Glyph, Modifier = item.Modifier, Seal = item.Seal, ClassArmor = item.ClassArmor };
        const string key = "items.spells.alchemize$wndalchemizeitem.";
        bool single = item.Quantity == 1 || item.Category == ItemCategory.MissileWeapon && item.Upgradable;
        foreach (bool sell in new[] { true, false })
        {
            if (sell && (item.GhostWeapon != null || item.GhostArmor != null)) continue;
            foreach (int count in single ? new[] { item.Quantity } : new[] { 1, item.Quantity })
            {
                var value = sell ? AlchemySale.Price(input, count) : AlchemyEnergy.Value(input, count);
                if (value <= 0) continue;
                var suffix = single ? "" : count == 1 ? "_1" : "_all";
                var caption = MenuWidgets.T(key + (sell ? "sell" : "energize") + suffix);
                var icon = ItemCatalog.Get(sell ? Gold : EnergyCrystal).SpriteRect;
                yield return new((sell ? "Sell" : "Energy") + $"{target}_{count}",
                    HeroEffectText.Format(caption, value), () =>
                    {
                        void Convert()
                        {
                            DispatchHeroIntent(HeroIntent.AlchemizeItem(source.ItemId, target, count, sell));
                            if (source.Quantity > 1 && _inFlightIntentRequestId is { } request)
                                _upgradeReturn = new(ViewSessionToken, request, target, source.ItemId, source.Quantity - 1);
                        }
                        if (!sell && item.Category == ItemCategory.Trinket && _latestSnapshot is { } snapshot)
                            ShowItemOptions(snapshot, "ConfirmTrinketEnergy", MenuWidgets.TitleCase(ItemTitle(item, includeLevel: false)),
                                item.SpriteRect, MenuWidgets.T(EnergyKey + "trinket_warn"),
                                [new("Energize", MenuWidgets.T(EnergyKey + "trinket_yes"), Convert),
                                 new("Cancel", MenuWidgets.T(EnergyKey + "trinket_no"), () => { })]);
                        else Convert();
                    }, Icon: icon);
            }
        }
    }
}
