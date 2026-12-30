/*
 * Shattered Pixel Dungeon 4.0.3, items/Recipe, items/spells, items/potions and scenes/AlchemyScene.
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;
using MyShatteredPixelDungeon.scripts.world.mechanics;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    private (bool, float, bool, string?, string?) UseAlchemyProduct(RunId runId, DungeonModel dungeon, HeroState hero,
        FloorRuntimeState floor, ActorModel actors, SimulationModel simulation, IRandomStream rng, ItemInstance item,
        HeroIntent intent, List<DungeonFeedbackEvent> feedback)
    {
        var bag = hero.Belongings;
        var reject = (false, 0f, false, RunReasonCodes.InvalidTarget, "无法在此目标上使用炼金产物。");
        var target = bag.FindOwnedAnywhere(intent.TargetItemId);
        var id = item.DefinitionId;
        if (item.Definition.Category == ItemCategory.Spell && hero.MagicImmune || item == target ||
            intent.TargetItemId != 0 && target == null) return reject;
        string? recycled = null;
        int cost = 1;
        float time = 1;
        if (item.Definition.Category == ItemCategory.Elixir)
        {
            if (target != null || intent.TargetCell != -1) return reject;
            feedback.Add(new(DungeonFeedbackKind.PotionDrunk, hero.Cell, hero.Cell, Label: id));
            DrinkElixir(runId, dungeon, hero, floor, rng, id, feedback);
        }
        else if (id == UnstableBrew)
        {
            if (target != null || intent.TargetCell != -1) return reject;
            // 紊乱魔药只抽取一次。表现层复用本次结算结果，保持背包鉴定状态不变。
            var effect = RollUnstablePotion(rng, false);
            feedback.Add(new(DungeonFeedbackKind.PotionDrunk, hero.Cell, hero.Cell, Label: effect));
            ApplyPotion(runId, dungeon, floor, hero, rng, effect, feedback);
        }
        else if (id == UnstableSpell)
        {
            if (target != null || intent.TargetCell != -1 || !CanRead(hero) ||
                bag.Artifact(UnstableSpellbook) is { Cursed: true }) return reject;
            bool combat = floor.Mobs.Values.Any(m => m.IsAlive && !m.IsHeroAlly && floor.Visibility.IsVisible(m.Cell));
            string scroll;
            do scroll = RollUnstable(rng, true);
            while (combat ? scroll is ScrollIdentify or ScrollRemoveCurse or ScrollMagicMapping or ScrollTransmutation
                : scroll is ScrollMirrorImage or ScrollRetribution or ScrollRage or ScrollTerror);
            bag.ConsumeForConversion(item, 1);
            hero.PendingScroll = new(item.ItemId, scroll, 0, 0, [], FromSpell: true);
            if (ScrollRules.Selects(scroll)) return (true, 0, false, null, null);
            return ExecuteReadScroll(runId, dungeon, floor, hero, actors, simulation, rng, scroll,
                HeroIntent.ReadScroll(item.ItemId, pending: true), feedback);
        }
        else if (AlchemyItems.Elemental(id))
        {
            if (intent.TargetCell != -1) return reject;
            if (target != null)
            {
                if (!bag.IsTypeIdentified(target.DefinitionId) || bag.FindInBackpack(target.ItemId) == null) return reject;
                string? infusion = target.DefinitionId switch
                {
                    PotionLiquidFlame => SummonElementalFire, PotionFrost => SummonElementalFrost,
                    ScrollRecharging => SummonElementalShock, ScrollTransmutation => SummonElementalChaos, _ => null
                };
                if (infusion == null || infusion == id) return reject;
                bag.ConsumeForConversion(target, 1);
                item.DefinitionId = infusion;
                bag.QuickSlots.OnItemDefinitionChanged(item.ItemId, infusion);
                return (true, 0, false, null, null);
            }
            var cells = CubeCells(floor.Size, hero.Cell).Where(c => FreeSummonCell(floor, hero, c)).ToArray();
            if (cells.Length == 0) return reject;
            int spawn = cells[rng.NextInt(cells.Length)];
            var ally = floor.Mobs.Values.FirstOrDefault(m => m.IsAlive && m.ElementalSpell != null);
            if (ally != null)
            {
                ally.Cell = spawn;
                ally.AiState = MobAiState.Hunting;
                return (true, 1, false, null, null);
            }
            ally = Summon(runId, dungeon, floor, actors, simulation, spawn, MobKind.NewbornFireElemental, null);
            int scale = Math.Max(2, 1 + floor.Depth / 5);
            ally.Hp = ally.MaxHp = 15 * scale;
            ally.DefenseSkill = ally.DamageMin = 5 * scale;
            ally.AttackSkill = ally.DamageMax = 5 + 5 * scale;
            ally.ExpReward = 0;
            ally.ElementalSpell = id;
            ally.NameZh = item.Definition.NameZh;
            ally.AiState = MobAiState.Hunting;
        }
        else if (id == BeaconOfReturning)
        {
            if (target != null || intent.TargetCell != -1 || intent.SlotIndex != 0) return reject;
            hero.Alchemy = hero.Alchemy with { Beacon = new(floor.Depth, floor.FloorId.Branch, hero.Cell) };
            dungeon.AppendLog(runId, "信标设置在了你现在的位置。", new(AdventureAction.BeaconSet));
            return (true, 1, false, null, null);
        }
        else if (id is PhaseShift or TelekineticGrab or ReclaimTrap or WildEnergy)
        {
            if (target != null || !floor.Size.ContainsCell(intent.TargetCell) || intent.TargetCell == hero.Cell) return reject;
            var ray = TraceProjectile(floor, BuildOccupiedMobMask(floor), hero.Cell,
                intent.TargetCell, BallisticaFlags.Projectile);
            int cell = ray.CollisionPos;
            if (!floor.Size.IsInteriorCell(cell)) return reject;
            if (id == PhaseShift)
            {
                var mob = FindAliveMobAt(floor, cell);
                if (mob == null || mob.IsPassiveNpc || mob.StationarySummon) return reject;
                var cells = LandingCells(floor).Where(c => c != hero.Cell && c != cell).ToArray();
                if (cells.Length == 0) return reject;
                mob.Cell = cells[rng.NextInt(cells.Length)];
                mob.AiState = MobAiState.Wandering;
                if (!mob.IsBoss) BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Paralysis, BuffRules.ParalysisDuration);
            }
            else if (id == TelekineticGrab)
            {
                if (FindAliveMobAt(floor, cell) is { StuckMissiles.Count: > 0 } pinned)
                {
                    foreach (var missile in pinned.StuckMissiles.ToArray())
                    {
                        pinned.StuckMissiles.Remove(missile);
                        if (!bag.IsObsoleteMissile(missile) && !bag.TryCollect(missile, out _, n => DropReturnedDarts(runId, dungeon, floor, hero, n)))
                            PlaceLooseItem(floor, missile, cell);
                    }
                }
                else
                {
                    if (!floor.Items.Any(i => i.Cell == cell && !i.Hidden)) return reject;
                    TryPickupAtCell(runId, dungeon, floor, hero, cell, feedback, visibleOnly: true);
                }
            }
            else if (id == ReclaimTrap)
            {
                if (hero.Alchemy.Trap is not { } stored)
                {
                    if (!floor.Traps.TryGetValue(cell, out var trap) || !trap.Active || !trap.Visible) return reject;
                    trap.Active = false;
                    floor.SetTerrain(cell, TerrainType.InactiveTrap);
                    hero.Alchemy = hero.Alchemy with { Trap = trap.Kind };
                    DispelStealth(hero);
                    return (true, 1, false, null, null);
                }
                hero.Alchemy = hero.Alchemy with { Trap = null };
                ActivateTrapEffect(runId, dungeon, floor, hero, actors, cell, stored, rng, feedback);
            }
            else
            {
                ResolveCursedWandZap(runId, dungeon, floor, hero, actors, simulation, item, CurseOrigin.WeaponProc, ray, rng, feedback);
                foreach (var device in bag.EnumerateAllOwned().Where(i => i.CastWandId != null))
                    WandAndRingRules.AddWandCharge(device, 1);
                foreach (var artifact in bag.EquippedArtifacts) ArtifactRules.ChargeMagic(artifact, 4);
                BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Recharging, 8);
                BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.ArtifactRecharge, 8);
            }
        }
        else
        {
            if (target == null || intent.TargetCell != -1) return reject;
            switch (id)
            {
                case Alchemize when target.DefinitionId != Alchemize && bag.FindInBackpack(target.ItemId) != null:
                    if (intent.SlotIndex == 1)
                    {
                        int price = AlchemySale.Price(target, intent.Quantity);
                        if (price == 0 || hero.Gold > int.MaxValue - price) return reject;
                        bag.ConsumeForConversion(target, intent.Quantity);
                        hero.CollectGold(price);
                    }
                    else if (intent.SlotIndex != 0 || !EnergizeItem(hero, target, intent.Quantity)) return reject;
                    time = 0;
                    break;
                case Recycle when bag.FindInBackpack(target.ItemId) != null:
                    recycled = RecycleTo(target, rng);
                    if (recycled == null) return reject;
                    bag.ConsumeForConversion(target, 1);
                    break;
                case MagicalInfusion when target.CanUpgrade:
                    if (target.Definition.Category == ItemCategory.MissileWeapon) bag.UpgradeMissile(target);
                    else target.UpgradeLevel();
                    if (target.Seal is { Level: 0 } seal) target.Seal = seal with { Level = 1 };
                    if (target.CastWandId != null) RechargeUpgrade(target);
                    if (target.DefinitionId == RingMight) hero.UpdateMaxHpForRingsAndLevel(false);
                    break;
                case CurseInfusion:
                    if (target.Definition.Category is ItemCategory.Wand or ItemCategory.Ring)
                    {
                        target.Cursed = true;
                        if (target.Definition.Category == ItemCategory.Wand)
                        {
                            target.Bonuses = target.Bonuses with { CurseInfused = true };
                            target.RefreshWandCapacity();
                        }
                        if (target.DefinitionId == RingMight) hero.UpdateMaxHpForRingsAndLevel(false);
                    }
                    else if (!EquipmentBonuses.TryInfuse(target, rng)) return reject;
                    break;
                case ArcaneResin when target.Definition.Category == ItemCategory.Wand && target.Identified && target.EquipmentLevel < 3:
                    cost = target.EquipmentLevel + 1;
                    if (cost > item.Quantity) return reject;
                    target.ResinBonus++;
                    target.Level++;
                    RechargeUpgrade(target);
                    break;
                case LiquidMetal when target.Definition is { Category: ItemCategory.MissileWeapon, Upgradable: true }:
                    float full = 5 * (target.Definition.Tier + 1) * MathF.Pow(1.35f, target.EquipmentLevel);
                    float repair = 100 / full;
                    float wear = EquipmentRules.MissileWear(target.Definition, target.EquipmentLevel, bag,
                        target.ContainerId != 0, target.Augment, target.Modifier);
                    if (!float.IsFinite(full)) return reject;
                    float needed = MathF.Ceiling(full * (.999f - target.Durability / 100));
                    if (needed <= 0 || wear > 0 && MathF.Ceiling(target.Durability / wear) >= MathF.Ceiling(100 / wear))
                    {
                        if (target.Quantity >= ItemInstance.MissileSetSize || item.Quantity * repair < wear)
                            return reject;
                        // 散落的同组实例仍可拾取，不能凭修复额外造出第四件。
                        if (target.MissileSetId != 0 && HasSeparatedMissiles(dungeon, hero, target)) return reject;
                        target.Quantity++;
                        target.Durability = 0;
                        needed = MathF.Ceiling(full);
                    }
                    cost = (int)Math.Min(item.Quantity, needed);
                    target.Durability = cost >= needed ? 100 : Math.Min(100, target.Durability + cost * repair);
                    // LiquidMetal.onSelect 只播放操作动画，修复本身不推进回合。
                    time = 0;
                    break;
                default: return reject;
            }
        }
        bag.ConsumeForConversion(item, cost);
        // 最后一枚回收结晶腾出的格子也能接收产物。
        if (recycled != null) DeliverProduct(runId, dungeon, hero, recycled, 1);
        if (item.Definition.Category == ItemCategory.Spell && id != Alchemize) DispelStealth(hero);
        return (true, time, false, null, null);
    }

    private static bool HasSeparatedMissiles(DungeonModel dungeon, HeroState hero, ItemInstance target)
    {
        bool Same(ItemInstance item) => item != target && item.MissileSetId == target.MissileSetId && item.Level == target.Level;
        return hero.Belongings.Backpack.Any(Same) || dungeon.CaptureFloors().Any(floor =>
            floor.Items.Concat(floor.FallingItems).Any(i => i.MissileSetId == target.MissileSetId && i.Level == target.Level)
            || floor.ReturningBoomerangs.Select(b => b.Item).Concat(floor.Heaps.Values.SelectMany(h => h.Items))
                .Concat(floor.Mobs.Values.SelectMany(m => m.StuckMissiles.Concat(m.LootItems))).Any(Same));
    }

    private static void RechargeUpgrade(ItemInstance wand)
    {
        if (wand.ImbuedWandId == null)
            wand.RefreshWandCapacity();
        WandAndRingRules.AddWandCharge(wand, 1);
    }

    private static string? RecycleTo(ItemInstance target, IRandomStream rng)
    {
        var id = target.DefinitionId;
        string result;
        do
        {
            switch (target.Definition.Category)
            {
                case ItemCategory.Potion:
                    result = RollConsumable(rng, false);
                    if (PotionRules.KnowledgeKey(id) != id) result = PotionRules.Counterpart(result);
                    break;
                case ItemCategory.Scroll:
                    result = RollConsumable(rng, true);
                    if (ScrollRules.Exotic(id)) result = ScrollRules.Counterpart(result);
                    break;
                case ItemCategory.Seed: result = SeedRules.RollDefault(rng); break;
                case ItemCategory.Runestone: return RunestoneRules.Different(id, rng);
                case ItemCategory.MissileWeapon when DartRules.IsTipped(id): return DartRules.RollDifferentTip(id, rng);
                default: return null;
            }
        } while (result == id);
        return result;
    }
}
