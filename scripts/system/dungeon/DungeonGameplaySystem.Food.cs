/*
 * Shattered Pixel Dungeon 4.0.3, items/food, items/Generator and items/potions/Potion, 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.simulation.combat;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    private (bool, float, bool, string?, string?) ExecuteEat(RunId runId, DungeonModel dungeon,
        FloorRuntimeState floor, HeroState hero, IRandomStream rng,
        ItemInstance food, List<DungeonFeedbackEvent> feedback)
    {
        var id = food.DefinitionId;
        if (id == Blandfruit)
            return (false, 0f, false, RunReasonCodes.InvalidTarget, "无味果需要与种子一起烹饪后才能食用。");
        if (!hero.Belongings.TryConsumeOneFromBackpack(food.ItemId, out _))
            return (false, 0f, false, RunReasonCodes.InvalidTarget, "背包中找不到这份食物。");

        hero.JustMovedThroughDoor = false;
        hero.Milestones = hero.Milestones.Eat();
        dungeon.AppendLog(runId, $"你吃下了 _{food.Definition.NameZh}_。", new(AdventureAction.Eat, food.Definition.NameZh));
        float energy = FoodRules.Energy(id);
        if (hero.Belongings.Artifact(ItemDefinitionId.HornOfPlenty) is { Cursed: true }) energy *= .67f;
        BuffRules.AffectHunger(hero.Hunger, energy, hero.MaxHp);
        var buffs = hero.Buffs;
        var beforeHp = hero.Hp;
        switch (id)
        {
            case Berry:
                hero.Hunger.BerrySeedPending = !hero.Hunger.BerrySeedPending;
                if (!hero.Hunger.BerrySeedPending)
                    PlaceLooseItem(floor, Byproduct(SeedRules.RollDefault(rng)), hero.Cell);
                break;
            case SupplyRation:
                Heal(5);
                var cloak = hero.Belongings.Artifact(CloakOfShadows)
                    ?? hero.Belongings.FindFirstInBackpackByDefinition(CloakOfShadows);
                if (cloak != null)
                {
                    cloak.CurCharges = Math.Min(cloak.MaxCharges, cloak.CurCharges + 1);
                    if (cloak.CurCharges == cloak.MaxCharges) cloak.PartialCharge = 0;
                }
                break;
            case MeatPie:
                BuffRules.ApplyDurationBuff(buffs, BuffKind.WellFed, HeroHungerState.StarvingThreshold);
                break;
            case MysteryMeat:
                ApplyRawMeat(hero, rng);
                break;
            case PhantomMeat:
            case FrozenCarpaccio:
                // 幻影鱼肉同时给予四项效果，不抽随机数。
                int roll = id == PhantomMeat ? -1 : rng.NextInt(5);
                if (roll is -1 or 0) BuffRules.AffectDuration(buffs, BuffKind.Invisibility, BuffRules.InvisibilityDuration);
                if (roll is -1 or 1) BuffRules.ApplyDurationBuff(buffs, BuffKind.Barkskin, hero.MaxHp / 4);
                if (roll is -1 or 2) BuffRules.CureByHealingPotion(buffs);
                if (roll is -1 or 3) Heal(hero.MaxHp / 4);
                break;
            case LunarFish:
                var leftover = Byproduct(FishLeftover);
                if (!hero.Belongings.TryCollect(leftover)) PlaceLooseItem(floor, leftover, hero.Cell);
                break;
            case RainbowPotion:
                var target = floor.Mobs.Values.Where(m => IsEnemy(m) && !m.IsBoss && m.Kind != MobKind.RatKing
                    && floor.Size.ChebyshevDistance(hero.Cell, m.Cell) == 1).MinBy(m => m.ActorId.Value);
                if (target != null)
                {
                    var charm = BuffRules.AffectDuration(target.Buffs, BuffKind.Charm, 5);
                    if (charm != null) charm.FlatPerTick = hero.ActorId.Value;
                }
                break;
            case VanillaCake:
            case ShatteredCake:
                EarnExperience(runId, dungeon, hero, Math.Max(2, CombatRules.MaxExpForLevel(hero.Level) / 10), feedback);
                break;
            case PumpkinPie:
                Heal(Math.Max(3, hero.MaxHp / 20));
                break;
            case CandyCane:
                foreach (var item in hero.Belongings.EnumerateAllOwned())
                    if (item.CastWandId != null)
                        WandAndRingRules.AddWandCharge(item, 0.5f);
                break;
            case SparklingPotion:
                int shield = Math.Max(5, hero.MaxHp / 10);
                if (shield >= hero.Warrior.Barrier)
                    hero.Warrior = hero.Warrior with { Barrier = shield, ExternalBarrier = true, Decay = 0 };
                break;
        }

        // Food.satisfy 先于天赋，熟果的匿名药效在天赋后生效。
        float cost = WarriorRules.Eat(hero, FoodRules.IsSnack(id));
        if (hero.Hp > beforeHp)
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.HeroHealed, hero.Cell, hero.Cell,
                hero.Hp - beforeHp, $"+{hero.Hp - beforeHp} HP"));
        if (SeedRules.PotionInFruit(id) is { } potion)
            ApplyPotion(runId, dungeon, floor, hero, rng, potion, feedback, fruitId: id);

        dungeon.TouchMutation(runId);
        return (true, cost, false, null, null);

        ItemInstance Byproduct(string result) =>
            ItemInstance.Create(dungeon.AllocateItemId(runId), result, 1, 0, true, false);
        void Heal(int amount) => hero.Hp = Math.Min(hero.MaxHp, hero.Hp + amount);
    }

    private static void ApplyRawMeat(HeroState hero, IRandomStream rng)
    {
        switch (rng.NextInt(5))
        {
            case 0:
                ArmorGlyphEffects.TryIgnite(hero, rng, BuffRules.BurningDuration);
                break;
            case 1:
                if (!BuffRules.HasBuff(hero.Buffs, BuffKind.Levitation))
                    BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Roots, 10);
                break;
            case 2:
                BuffRules.ApplyPoison(hero.Buffs, 4 + hero.Level / 2);
                break;
            case 3:
                BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Slow, 10);
                break;
        }
    }
}
