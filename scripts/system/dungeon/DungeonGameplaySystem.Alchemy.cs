/*
 * Shattered Pixel Dungeon 4.0.3, items/Recipe, items/spells, items/potions and scenes/AlchemyScene.
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    private static (bool, float, bool, string?, string?) ExecuteAlchemy(RunId runId, DungeonModel dungeon,
        HeroState hero, FloorRuntimeState floor, HeroIntent intent, IRandomStream rng)
    {
        var state = hero.Alchemy;
        var bag = hero.Belongings;
        var reject = (false, 0f, false, RunReasonCodes.InvalidTarget, "材料、能量或炼金选择已失效。");
        if (intent.AlchemySequence != state.Sequence) return reject;
        var next = state with { Sequence = state.Sequence + 1 };
        var first = bag.FindInBackpack(intent.ItemId);
        if (state.Choice is { } choice)
        {
            if (intent.Kind != HeroIntentKind.ChooseTrinket || intent.SlotIndex is < 0 or >= 4 ||
                first?.ItemId != choice.Catalyst || first.DefinitionId != TrinketCatalyst) return reject;
            bag.ConsumeForConversion(first, 1);
            hero.Milestones = hero.Milestones.Craft();
            DeliverProduct(runId, dungeon, hero, choice.Options[intent.SlotIndex], 1);
            hero.Alchemy = next with { Choice = null };
            return (true, 0, false, null, null);
        }
        if (intent.Kind == HeroIntentKind.CancelAlchemy)
        {
            hero.ToolkitId = 0;
            hero.Alchemy = next;
            return (true, 0, false, null, null);
        }

        var kit = hero.ToolkitId == 0 ? null : bag.Artifact(AlchemistsToolkit);
        if (first == null || (hero.ToolkitId != 0
                ? kit?.ItemId != hero.ToolkitId || kit.Cursed || kit.Artifact?.Timer != 0 || hero.MagicImmune || intent.TargetCell != -1
                : !floor.Size.IsInteriorCell(intent.TargetCell) || floor.Terrain[intent.TargetCell] != TerrainType.Alchemy ||
                  floor.Size.ChebyshevDistance(hero.Cell, intent.TargetCell) != 1)) return reject;
        if (intent.Kind == HeroIntentKind.EnergizeItem)
        {
            if (!EnergizeItem(hero, first, intent.Quantity, intent.ReservedIngredients)) return reject;
            hero.Alchemy = next;
            return (true, 0, false, null, null);
        }
        if (intent.Kind != HeroIntentKind.Brew || intent.TargetItemId == 0 && intent.ThirdItemId != 0) return reject;
        int[] ids = intent.TargetItemId == 0 ? [intent.ItemId] : intent.ThirdItemId == 0 ?
            [intent.ItemId, intent.TargetItemId] : [intent.ItemId, intent.TargetItemId, intent.ThirdItemId];
        var offer = AlchemyRecipes.Find(bag, ids).SingleOrDefault(r => r.Recipe == intent.Recipe);
        if (offer == null) return reject;
        if (offer.Recipe == "upgrade_trinket")
        {
            if (!hero.TryUpgradeTrinket(first, first.Level)) return reject;
            hero.Milestones = hero.Milestones.Craft();
            hero.Alchemy = next;
            return (true, 0, false, null, null);
        }
        offer = AlchemyRecipes.Resolve(offer, first);
        // 通过所有拒绝条件后才扣费、抽样和分配实例号。
        if (offer.Quantity <= 0 || !hero.TryPayAlchemy(offer.Energy)) return reject;
        if (offer.Recipe == "trinket_catalyst")
            next = next with { Choice = TrinketChoice.Draw(first.ItemId, rng) };
        else
        {
            string product;
            if (offer.Recipe == "seed_to_potion")
            {
                var seeds = ids.Select(id => bag.FindInBackpack(id)!.DefinitionId).ToArray();
                int distinct = seeds.Distinct().Count();
                product = distinct > 1 && rng.NextInt(distinct == 2 ? 4 : 2) == 0
                    ? RollConsumable(rng, false) : SeedRules.PotionFor(seeds[rng.NextInt(3)])!;
                if (distinct == 1) bag.MarkTypeIdentified(product);
                while (product == PotionHealing && rng.NextInt(10) < state.HealingCooked)
                    product = RollConsumable(rng, false);
                if (product == PotionHealing) next = next with { HealingCooked = state.HealingCooked + 1 };
            }
            else product = offer.Product!;
            if (offer.Recipe == "scroll_to_stone") bag.MarkTypeIdentified(first.DefinitionId);
            foreach (var g in ids.GroupBy(id => id))
                bag.ConsumeForConversion(bag.FindInBackpack(g.Key)!, g.Count() * offer.Units);
            if (offer.Recipe == "liquid_metal" && first.MissileSetId != 0)
                bag.InvalidateOlderMissiles(first.MissileSetId, int.MaxValue);
            hero.Milestones = hero.Milestones.Craft();
            DeliverProduct(runId, dungeon, hero, product, offer.Quantity);
        }
        hero.Alchemy = next;
        return (true, 0, false, null, null);
    }

    private static void DeliverProduct(RunId runId, DungeonModel dungeon, HeroState hero, string id, int count)
    {
        var bag = hero.Belongings;
        bool known = !ItemCatalog.Get(id).UsesAppearanceTable || bag.IsTypeIdentified(id);
        var result = ItemInstance.Create(dungeon.AllocateItemId(runId), id, count, 0, known, false);
        if (!bag.TryCollect(result)) PlaceLooseItem(dungeon.CurrentFloor, result, hero.Cell);
        dungeon.AppendLog(runId, $"获得 _{result.FormatDisplayNameZh(bag.Identification)}_。");
    }

    private static bool EnergizeItem(HeroState hero, ItemInstance item, int count, int reserved = 0)
    {
        // 工作台只保留引用。原版已从背包取出的那部分不参与“全部转化”。
        if (reserved is < 0 or > 3 || reserved >= item.Quantity ||
            reserved > 0 && !AlchemyRecipes.Usable(item)) return false;
        int energy = AlchemyEnergy.Value(item.Definition, item.Quantity - reserved, count);
        if (energy <= 0 || hero.AlchemyEnergy > int.MaxValue - energy) return false;
        if (item.Definition.UsesAppearanceTable)
            hero.Belongings.MarkTypeIdentified(item.DefinitionId);
        hero.Belongings.ConsumeForConversion(item, count);
        hero.AlchemyEnergy += energy;
        return true;
    }

    // Generator.randomUsingDefaults 合并两副牌的权重，力量与升级不参与。
    private static readonly int[] ConsumableWeights = [0, 6, 4, 3, 3, 3, 2, 2, 2, 2, 2, 1];
    private static string RollConsumable(IRandomStream rng, bool scroll)
    {
        float roll = rng.NextFloat(30);
        for (int i = 1; i < ConsumableWeights.Length; i++)
            if ((roll -= ConsumableWeights[i]) < 0)
                return (scroll ? ItemCatalog.AllScrollIds : ItemCatalog.AllPotionIds)[i];
        throw new InvalidOperationException("Invalid consumable draw.");
    }
}
