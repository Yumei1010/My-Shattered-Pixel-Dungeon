using Godot;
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
            yield return new("Darts", item.CanTip ? "涂药" : "清洗", () => OpenConversion(item));
        else if (item.Category == ItemCategory.Elixir || definition == UnstableBrew)
            yield return new("Drink", "饮用", () => DispatchHeroIntent(HeroIntent.UseItem(id)), true);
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

    private void OpenConversion(ItemSnapshot source)
    {
        if (_latestSnapshot is not { } snap || !snap.Hero.Backpack.Contains(source)) return;
        var hero = snap.Hero;
        var modal = SpdChromeWindow.Create(source.DisplayNameZh, SpdIconType.Info, width: 520);
        modal.Name = "ConversionPicker";
        int id = source.ItemId;
        void Offer(string key, string text, HeroIntent intent, bool enabled = true) =>
            AddSnapshotChoice(modal, snap, key, text, () => DispatchHeroIntent(intent), enabled);

        if (source.CanClean)
        {
            Offer("CleanOne", "清洗一枚", HeroIntent.CleanDarts(id));
            if (source.Quantity > 1) Offer("CleanAll", "全部清洗", HeroIntent.CleanDarts(id, true));
        }
        foreach (var candidate in hero.Backpack.Concat(EquipmentSlots(hero).OfType<ItemSnapshot>()))
        {
            int target = candidate.ItemId;
            if (id == target || candidate.Category == ItemCategory.Bag) continue;
            string name = candidate.DisplayNameZh;
            if (source.CanTip && DartRules.TipForSeed(candidate.DefinitionId) is { } tip)
            {
                string label = $"{name} → {ItemCatalog.Get(tip).NameZh}";
                Offer($"Tip{target}", $"{label} ×{Math.Min(source.Quantity, 2)}", HeroIntent.TipDarts(id, target));
                if (source.Quantity > 2 && candidate.Quantity > 1)
                    Offer($"TipAll{target}", $"{label} ×{Math.Min(source.Quantity, 2L * candidate.Quantity)}", HeroIntent.TipDarts(id, target, true));
                continue;
            }
            if (source.DefinitionId == Alchemize && hero.Backpack.Contains(candidate))
            {
                var input = new ItemInstance { ItemId = target, DefinitionId = candidate.DefinitionId, Quantity = candidate.Quantity,
                    Level = candidate.Level, Identified = candidate.Identified, CursedKnown = candidate.Cursed, Cursed = candidate.Cursed,
                    Glyph = candidate.Glyph, Modifier = candidate.Modifier, Seal = candidate.Seal, ClassArmor = candidate.ClassArmor };
                foreach (int count in new[] { 1, candidate.Quantity }.Distinct())
                {
                    if (AlchemyEnergy.Value(input, count) > 0)
                        Offer($"Energy{target}_{count}", $"{name} · 转能 {count} 件", HeroIntent.AlchemizeItem(id, target, count));
                    if (AlchemySale.Price(input, count) > 0 && candidate.GhostWeapon == null && candidate.GhostArmor == null)
                        Offer($"Sell{target}_{count}", $"{name} · 出售 {count} 件", HeroIntent.AlchemizeItem(id, target, count, sell: true));
                }
                continue;
            }
            bool available = source.DefinitionId switch
            {
                MagicalInfusion => candidate.Upgradable,
                CurseInfusion => candidate.Category is ItemCategory.Wand or ItemCategory.Ring or ItemCategory.SpiritBow ||
                    EquipmentBonuses.SupportsMastery(candidate.Category) && candidate.Upgradable,
                ArcaneResin => candidate.Category == ItemCategory.Wand && candidate.Identified && candidate.Level < 3,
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
            if (!available) continue;
            int cost = source.DefinitionId == ArcaneResin ? candidate.Level + 1 : 1;
            Offer($"Convert{target}", cost > 1 ? $"{name} · 需要 {cost} 份树脂" : name,
                HeroIntent.UseItem(id, target), cost <= source.Quantity);
        }
        if (modal.Body.GetChildCount() == 0) ArtifactHint(modal, "没有可用的目标。");
        AddSnapshotChoice(modal, snap, "CancelConversion", "取消", null);
        AddChild(modal);
    }
}
