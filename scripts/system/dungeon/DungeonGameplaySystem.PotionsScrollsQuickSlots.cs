using MyShatteredPixelDungeon.scripts.cqrs.persistence;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.simulation.combat;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

/// <summary>
/// M3-04 完整 12 药剂（饮用/投掷碎裂）、12 卷轴、双戒指被动鉴定与快捷槽绑定（无 Godot 依赖）。
/// </summary>
public sealed partial class DungeonGameplaySystem
{
    private (bool Accepted, float TimeCost, bool FloorChanged, string? RejectReason, string? RejectMessage) ExecuteBindQuickSlot(
        RunId runId,
        DungeonModel dungeon,
        HeroState hero,
        int slotIndex,
        int itemId,
        List<DungeonFeedbackEvent> feedback)
    {
        if (slotIndex < 0 || slotIndex >= HeroQuickSlotsState.SlotCount)
            return (false, 0f, false, RunReasonCodes.InvalidTarget, $"快捷槽编号 {slotIndex + 1} 超出有效范围（1–{HeroQuickSlotsState.SlotCount}）。");

        if (itemId == HeroIntent.WaterskinQuickSlotItemId)
        {
            if (!hero.HasWaterskin)
                return (false, 0f, false, RunReasonCodes.InvalidTarget, "水袋在遗失的背包中。");
            hero.Belongings.QuickSlots.BindWaterskin(slotIndex);
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.QuickSlotChanged, hero.Cell, hero.Cell, slotIndex, "水袋"));
            dungeon.TouchMutation(runId);
            return (true, 0f, false, null, null);
        }

        var item = hero.Belongings.FindOwnedAnywhere(itemId);
        if (item is null)
            return (false, 0f, false, RunReasonCodes.InvalidTarget, "未找到可绑定的物品。");
        if (!HeroQuickSlotsState.IsBindable(item, hero.HeroClassId))
            return (false, 0f, false, RunReasonCodes.InvalidTarget, $"{item.FormatDisplayNameZh(hero.Belongings.Identification)} 无法绑定到快捷槽。");

        hero.Belongings.QuickSlots.BindItem(slotIndex, item);
        var label = item.FormatDisplayNameZh(hero.Belongings.Identification);
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.QuickSlotChanged, hero.Cell, hero.Cell, slotIndex, label));
        dungeon.TouchMutation(runId);
        return (true, 0f, false, null, null);
    }

    private (bool Accepted, float TimeCost, bool FloorChanged, string? RejectReason, string? RejectMessage) ExecuteClearQuickSlot(
        RunId runId,
        DungeonModel dungeon,
        HeroState hero,
        int slotIndex,
        List<DungeonFeedbackEvent> feedback)
    {
        if (slotIndex < 0 || slotIndex >= HeroQuickSlotsState.SlotCount)
            return (false, 0f, false, RunReasonCodes.InvalidTarget, $"快捷槽编号 {slotIndex + 1} 超出有效范围。");

        hero.Belongings.QuickSlots.ClearSlot(slotIndex);
        dungeon.AppendLog(runId, $"已清空快捷槽 _{slotIndex + 1}_。");
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.QuickSlotChanged, hero.Cell, hero.Cell, slotIndex, string.Empty));
        dungeon.TouchMutation(runId);
        return (true, 0f, false, null, null);
    }

    private (bool Accepted, float TimeCost, bool FloorChanged, string? RejectReason, string? RejectMessage) ExecuteUnequipRing(
        RunId runId,
        DungeonModel dungeon,
        HeroState hero,
        int ringSlotIndex,
        List<DungeonFeedbackEvent> feedback)
    {
        if (!hero.Belongings.TryUnequipRing(ringSlotIndex, out var unequipped, out var errorZh) || unequipped is null)
            return (false, 0f, false, RunReasonCodes.InvalidTarget, errorZh);

        hero.JustMovedThroughDoor = false;
        if (string.Equals(unequipped.DefinitionId, ItemDefinitionId.RingMight, StringComparison.Ordinal))
            hero.UpdateMaxHpForRingsAndLevel(boostHp: false);

        var name = unequipped.FormatDisplayNameZh(hero.Belongings.Identification);
        dungeon.AppendLog(runId, $"你摘下了 _{name}_。");
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.EquipmentChanged, hero.Cell, hero.Cell, 0, name));
        dungeon.TouchMutation(runId);
        return (true, EquipmentRules.EquipTime, false, null, null);
    }

    private static void AdvanceRingPassiveIdentification(
        RunId runId,
        DungeonModel dungeon,
        HeroState hero,
        int expGained,
        int maxExpBefore,
        List<DungeonFeedbackEvent> feedback)
    {
        if (expGained <= 0)
            return;
        var levelPercent = expGained / (float)Math.Max(1, maxExpBefore);

        void ProgressRing(ItemInstance? ring)
        {
            if (ring is null || ring.Identified)
                return;
            ring.UsesLeftToId -= levelPercent * (1 + hero.Warrior.TransformedRank("thiefs_intuition"));
            if (ring.UsesLeftToId <= 0f)
            {
                ring.UsesLeftToId = 0f;
                if (hero.Belongings.Rank(ItemDefinitionId.ShardOfOblivion) > 0)
                {
                    ring.IdentificationReady = true;
                    return;
                }
                ring.Identified = true;
                ring.CursedKnown = true;
                hero.Belongings.MarkTypeIdentified(ring.DefinitionId);
                dungeon.AppendLog(runId, "你对你的戒指已经足够熟悉并且可以因此将其完全鉴定。", new(AdventureAction.RingIdentified));
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.RingIdentified, hero.Cell, hero.Cell, ring.Level));
            }
        }

        ProgressRing(hero.EquippedRing1);
        ProgressRing(hero.EquippedRing2);
    }

    // --- 完整 12 种药剂：饮用与投掷碎裂 ---

    private (bool Accepted, float TimeCost, bool FloorChanged, string? RejectReason, string? RejectMessage) ExecuteDrinkPotion(
        RunId runId,
        DungeonModel dungeon,
        FloorRuntimeState floor,
        HeroState hero,
        IRandomStream rng,
        ItemInstance potion,
        List<DungeonFeedbackEvent> feedback)
    {
        var defId = potion.DefinitionId;
        var wasKnown = hero.Belongings.IsTypeIdentified(defId);
        hero.Belongings.TryConsumeOneFromBackpack(potion.ItemId, out _);
        hero.Belongings.MarkTypeIdentified(defId);
        hero.JustMovedThroughDoor = false;

        if (!wasKnown)
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.ItemIdentified, hero.Cell, hero.Cell, 0, potion.Definition.NameZh));

        if (defId != ItemDefinitionId.PotionExperience)
            dungeon.AppendLog(runId, $"你饮下了 _{potion.Definition.NameZh}_。", new(AdventureAction.HistoryOnly));
        feedback.Add(new(DungeonFeedbackKind.PotionDrunk, hero.Cell, hero.Cell, Label: defId));
        ApplyPotion(runId, dungeon, floor, hero, rng, defId, feedback);
        dungeon.TouchMutation(runId);
        ApplyPotionTalent(hero, defId, rng);
        return (true, EquipmentRules.PotionDrinkTime, false, null, null);
    }

    private static void ApplyPotionTalent(HeroState hero, string id, IRandomStream rng)
    {
        // Potion.drink 和 onThrow 在基础药剂的 talentChance 为 1 时仍抽一次。
        rng.NextFloat();
        WarriorRules.Potion(hero, id is ItemDefinitionId.PotionStrength or ItemDefinitionId.PotionExperience
            or ItemDefinitionId.PotionMastery or ItemDefinitionId.PotionDivineInspiration ? 2 : 1);
    }

    private void ApplyPotion(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        IRandomStream rng, string defId, List<DungeonFeedbackEvent> feedback, string? fruitId = null)
    {
        switch (defId)
        {
            case ItemDefinitionId.PotionShielding:
                int shield = (int)(0.6f * hero.MaxHp + 10);
                if (shield >= hero.Warrior.Barrier)
                    hero.Warrior = hero.Warrior with { Barrier = shield, ExternalBarrier = true, Decay = 0 };
                feedback.Add(new(DungeonFeedbackKind.BuffApplied, hero.Cell, hero.Cell, shield)
                    { EffectBuff = BuffKind.Barrier });
                break;
            case ItemDefinitionId.PotionStamina:
                BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Stamina, 100);
                break;
            case ItemDefinitionId.PotionMagicalSight:
                BuffRules.RemoveBuff(hero.Buffs, BuffKind.Blindness);
                BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.MagicalSight, 50);
                break;
            case ItemDefinitionId.PotionEarthenArmor:
                BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.EarthenArmor, 50 * (2 + hero.Level / 3));
                break;
            case ItemDefinitionId.PotionCleansing:
                CleanseAt(hero, floor, hero.Cell);
                break;
            case ItemDefinitionId.PotionHealing:
            {
                var cured = BuffRules.CureByHealingPotion(hero.Buffs);
                var healTotal = BuffRules.ComputePotionHealingTotal(hero.MaxHp);
                BuffRules.ApplyHealing(hero.Buffs, healTotal, vialRank: hero.Belongings.Rank(ItemDefinitionId.VialOfBlood));
                var cureNote = cured > 0 ? "清除了异常状态，" : string.Empty;
                dungeon.AppendLog(runId, $"{cureNote}生命开始迅速恢复（总计约 _{healTotal}_ 点）！", new(AdventureAction.PotionEffect, defId));
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, hero.Cell, hero.Cell, healTotal, "持续治疗"));
                break;
            }
            case ItemDefinitionId.PotionStrength:
                hero.Strength++;
                dungeon.AppendLog(runId, $"基础力量永久提升至 _{hero.Strength}_！", new(AdventureAction.PotionEffect, defId, hero.Strength));
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.StrengthIncreased, hero.Cell, hero.Cell, hero.Strength, "力量 +1!"));
                break;

            case ItemDefinitionId.PotionMindVision:
                BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.MindVision, BuffRules.MindVisionDuration);
                dungeon.AppendLog(runId, "你的意识穿透迷雾感应到了本层所有敌人！", new(AdventureAction.PotionEffect, defId, floor.Mobs.Count));
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, hero.Cell, hero.Cell, (int)BuffRules.MindVisionDuration, "灵视!"));
                break;

            case ItemDefinitionId.PotionHaste:
                BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Haste, BuffRules.HasteDuration);
                dungeon.AppendLog(runId, "脚步轻快如风（移动速度 3 倍）！", new(AdventureAction.PotionEffect, defId));
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, hero.Cell, hero.Cell, (int)BuffRules.HasteDuration, "极速!"));
                break;

            case ItemDefinitionId.PotionInvisibility:
                BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Invisibility, BuffRules.InvisibilityDuration);
                dungeon.AppendLog(runId, "身形彻底融入阴影之中！", new(AdventureAction.PotionEffect, defId));
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, hero.Cell, hero.Cell, (int)BuffRules.InvisibilityDuration, "隐形!"));
                break;

            case ItemDefinitionId.PotionLevitation:
                BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Levitation, BuffRules.LevitationDuration);
                dungeon.AppendLog(runId, "双脚缓缓离地，可安然飞越地面陷阱！", new(AdventureAction.PotionEffect, defId));
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, hero.Cell, hero.Cell, (int)BuffRules.LevitationDuration)
                    { EffectBuff = BuffKind.Levitation });
                break;

            case ItemDefinitionId.PotionPurity:
            {
                BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.BlobImmunity, BuffRules.BlobImmunityDuration);
                dungeon.AppendLog(runId, "20 回合内免疫有害气体。", new(AdventureAction.PotionEffect, defId));
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, hero.Cell, hero.Cell,
                    (int)BuffRules.BlobImmunityDuration, "净化免疫"));
                break;
            }
            case ItemDefinitionId.PotionExperience:
            {
                var needed = CombatRules.MaxExpForLevel(hero.Level);
                feedback.Add(new(DungeonFeedbackKind.ExperienceGained, hero.Cell, hero.Cell, needed));
                EarnExperience(runId, dungeon, hero, needed, feedback);
                break;
            }
            case ItemDefinitionId.PotionLiquidFlame:
            case ItemDefinitionId.PotionFrost:
            case ItemDefinitionId.PotionToxicGas:
            case ItemDefinitionId.PotionParalyticGas:
            case ItemDefinitionId.PotionSnapFreeze:
            case ItemDefinitionId.PotionCorrosiveGas:
            case ItemDefinitionId.PotionShroudingFog:
            case ItemDefinitionId.PotionStormClouds:
                dungeon.AppendLog(runId, $"_{ItemCatalog.Get(fruitId ?? defId).NameZh}_ 在你身边释放了！", new(AdventureAction.HistoryOnly));
                ShatterPotionAtCell(runId, dungeon, floor, hero, defId, hero.Cell, rng, feedback, alreadyLoggedIntro: true, fruitId: fruitId);
                break;
        }
    }

    private void ShatterPotionAtCell(
        RunId runId,
        DungeonModel dungeon,
        FloorRuntimeState floor,
        HeroState hero,
        string potionDefId,
        int hitCell,
        IRandomStream rng,
        List<DungeonFeedbackEvent> feedback,
        bool alreadyLoggedIntro = false, string? fruitId = null)
    {
        var chain = new Queue<(string Id, int Cell)>();
        ShatterOne(runId, dungeon, floor, hero, potionDefId, hitCell, rng, feedback, chain, alreadyLoggedIntro, fruitId);
        ResolveBrokenPotions(runId, dungeon, floor, hero, rng, feedback, chain);
    }

    private void ResolveBrokenPotions(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        IRandomStream rng, List<DungeonFeedbackEvent> feedback, Queue<(string Id, int Cell)> chain)
    {
        while (chain.TryDequeue(out var next))
            ShatterOne(runId, dungeon, floor, hero, next.Id, next.Cell, rng, feedback, chain);
    }

    private void ShatterOne(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        string potionDefId, int hitCell, IRandomStream rng, List<DungeonFeedbackEvent> feedback,
        Queue<(string Id, int Cell)> chain, bool alreadyLoggedIntro = false, string? fruitId = null)
    {
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.PotionShattered, hero.Cell, hitCell, 0, fruitId ?? potionDefId));

        var splashed = hitCell == hero.Cell ? hero.Buffs
            : FindAliveMobAt(floor, hitCell) is { IsHeroAlly: true } ally ? ally.Buffs : null;
        splashed?.RemoveAll(b => b.Kind is BuffKind.Burning or BuffKind.Ooze);

        var def = ItemCatalog.Get(potionDefId);
        if (fruitId == null && floor.Visibility.IsVisible(hitCell)
            && PotionRules.CanThrow(def)
            && (potionDefId != ItemDefinitionId.PotionCleansing || hero.Cell == hitCell || FindAliveMobAt(floor, hitCell) != null)
            && hero.Belongings.MarkTypeIdentified(potionDefId))
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.ItemIdentified, hero.Cell, hitCell, 0, def.NameZh));

        var center = floor.Size.CellToPoint(hitCell);

        switch (potionDefId)
        {
            case ItemDefinitionId.PotionCleansing:
                CleanseAt(hero, floor, hitCell);
                break;
            case ItemDefinitionId.PotionCorrosiveGas:
                SeedCloud(floor, floor.CorrosiveGas, hitCell, 25);
                floor.CorrosiveGasStrength = Math.Max(floor.CorrosiveGasStrength, floor.PotionCorrosionStrength);
                break;
            case ItemDefinitionId.PotionShroudingFog:
                SeedCloud(floor, floor.SmokeScreen, hitCell, 180);
                break;
            case ItemDefinitionId.PotionStormClouds:
                SeedCloud(floor, floor.StormCloud, hitCell, 120);
                break;
            case ItemDefinitionId.PotionLiquidFlame:
                for (var dy = -1; dy <= 1; dy++)
                for (var dx = -1; dx <= 1; dx++)
                {
                    if (!floor.Size.ContainsPoint(center.X + dx, center.Y + dy)) continue;
                    var n = floor.Size.PointToCell(center.X + dx, center.Y + dy);
                    if (!floor.Size.IsInteriorCell(n)) continue;
                    // 固体靠相邻火格蔓延。先改地形会让药剂穿过路障并提前打开视野。
                    if ((TerrainRules.GetBaseFlags(floor.Terrain[n]) & TerrainFlags.Solid) == 0)
                        SeedGas(floor.LiquidFire, n, 2);
                }
                if (!alreadyLoggedIntro && floor.Visibility.IsVisible(hitCell))
                    dungeon.AppendLog(runId, $"_{ItemCatalog.Get(fruitId ?? potionDefId).NameZh}_ 碎裂并燃起熊熊烈火！");
                break;

            case ItemDefinitionId.PotionSnapFreeze:
            case ItemDefinitionId.PotionFrost:
                for (var dy = -1; dy <= 1; dy++)
                for (var dx = -1; dx <= 1; dx++)
                {
                    if (!floor.Size.ContainsPoint(center.X + dx, center.Y + dy)) continue;
                    var n = floor.Size.PointToCell(center.X + dx, center.Y + dy);
                    if ((TerrainRules.GetBaseFlags(floor.Terrain[n]) & TerrainFlags.Solid) != 0) continue;

                    if (!floor.Size.IsInteriorCell(n)) continue;
                    if (potionDefId == ItemDefinitionId.PotionSnapFreeze)
                    {
                        FreezeAt(runId, dungeon, floor, hero, hitCell, n, rng, feedback, root: true);
                        FreezeGroundItems(runId, dungeon, floor, n, chain);
                    }
                    else
                    {
                        SeedGas(floor.Freezing, n, 10);
                        if (!floor.LiquidFire.ContainsKey(n))
                            FreezeGroundItems(runId, dungeon, floor, n, chain);
                    }
                }
                if (!alreadyLoggedIntro && floor.Visibility.IsVisible(hitCell))
                    dungeon.AppendLog(runId, $"_{ItemCatalog.Get(fruitId ?? potionDefId).NameZh}_ 炸开刺骨寒雾，将周围目标冻结！");
                break;

            case ItemDefinitionId.PotionToxicGas:
            case ItemDefinitionId.PotionParalyticGas:
            case ItemDefinitionId.PotionLevitation:
                var gas = potionDefId switch
                {
                    ItemDefinitionId.PotionToxicGas => floor.ToxicGas,
                    ItemDefinitionId.PotionParalyticGas => floor.ParalyticGas,
                    _ => floor.ConfusionGas
                };
                SeedGas(gas, hitCell, 1000);
                if (!alreadyLoggedIntro && floor.Visibility.IsVisible(hitCell))
                    dungeon.AppendLog(runId, $"_{ItemCatalog.Get(fruitId ?? potionDefId).NameZh}_ 碎裂，气体开始扩散。");
                break;

            case ItemDefinitionId.PotionPurity:
                DisperseGas(floor, hitCell);
                if (floor.Visibility.IsVisible(hitCell))
                    dungeon.AppendLog(runId, "周围的空气变得清新了。");
                break;

            default:
                dungeon.AppendLog(runId, "药瓶碎裂开，溅出了无害的液体。");
                break;
        }
    }

    // --- 完整 12 种卷轴 ---

    private (bool Accepted, float TimeCost, bool FloorChanged, string? RejectReason, string? RejectMessage) ExecuteReadScroll(
        RunId runId,
        DungeonModel dungeon,
        FloorRuntimeState floor,
        HeroState hero,
        ActorModel actors,
        SimulationModel simulation,
        IRandomStream rng,
        string defId,
        HeroIntent intent,
        List<DungeonFeedbackEvent> feedback)
    {
        if (hero.Belongings.Artifact(ItemDefinitionId.UnstableSpellbook) is { Cursed: true } &&
            defId is not (ItemDefinitionId.ScrollRemoveCurse or ItemDefinitionId.ScrollAntiMagic))
            return (false, 0, false, RunReasonCodes.InvalidTarget, "受诅咒的魔典阻止了阅读。");
        if (!CanRead(hero))
            return (false, 0f, false, RunReasonCodes.InvalidTarget, "失明或驱魔期间无法阅读卷轴。");

        int targetItemId = intent.TargetItemId;
        var idTable = hero.Belongings.Identification;
        if (ScrollRules.Selects(defId))
        {
            if (!ScrollRules.Inventory(defId) || intent.DiscardScroll || NoScrollTarget(intent))
                return ChooseScroll(runId, dungeon, floor, hero, rng, defId, intent, feedback);
            if (targetItemId <= 0 || targetItemId == intent.ItemId || intent.TargetCell != -1
                || intent.ScrollOption != -1 || intent.ScrollSlot != 0)
                return (false, 0, false, RunReasonCodes.InvalidTarget, "请选择有效物品。");
        }
        else if (!NoScrollTarget(intent))
            return (false, 0, false, RunReasonCodes.InvalidTarget, "这张卷轴无需选择目标。");

        void Consume() => FinishReading(hero, intent.ItemId, defId, feedback);
        if (ScrollRules.Exotic(defId))
        {
            Consume();
            ApplyExoticScroll(runId, dungeon, floor, hero, actors, simulation, rng, defId, feedback);
            dungeon.TouchMutation(runId);
            return (true, EquipmentRules.ScrollReadTime, false, null, null);
        }
        switch (defId)
        {
            case ItemDefinitionId.ScrollUpgrade:
            {
                var target = hero.Belongings.FindOwnedAnywhere(targetItemId);
                if (target is null || !target.CanUpgrade)
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, "请选择一件可强化的物品。");

                Consume();
                hero.Milestones = hero.Milestones.Award(PlayerBadges.Mage);
                // ScrollOfUpgrade 只强化，不揭示未知等级、戒指类型或隐藏诅咒。
                bool wasCursed = target.Cursed && target.CursedKnown;
                var category = target.Definition.Category;
                if (category is ItemCategory.Wand or ItemCategory.Ring)
                {
                    target.UpgradeLevel();
                    if (target.Cursed && rng.NextInt(3) == 0)
                    {
                        target.Cursed = false;
                        target.Bonuses = target.Bonuses with { CurseInfused = false };
                    }
                    if (category == ItemCategory.Wand) RechargeUpgrade(target);
                    else if (target.DefinitionId == ItemDefinitionId.RingMight &&
                        (target == hero.EquippedRing1 || target == hero.EquippedRing2))
                        hero.UpdateMaxHpForRingsAndLevel(boostHp: false);
                    if (wasCursed && !target.Cursed)
                        dungeon.AppendLog(runId, "升级卷轴净化了物品上的诅咒！", new(AdventureAction.UpgradeRemovedCurse));
                }
                else if (category is ItemCategory.Armor or ItemCategory.Weapon or ItemCategory.MissileWeapon)
                {
                    bool armor = category == ItemCategory.Armor;
                    bool curse = target.Glyph?.Grade == GlyphGrade.Curse || WeaponModifierRules.IsCurse(target.Modifier);
                    bool modified = target.Modifier != null || target.Glyph != null;
                    bool hardened = target.Bonuses.Hardened;
                    hero.Belongings.UpgradeEquipment(target, rng);
                    bool lost = modified && target.Modifier == null && target.Glyph == null;
                    if (lost && curse && target.CursedKnown)
                        dungeon.AppendLog(runId, "升级卷轴净化了物品上的诅咒！", new(AdventureAction.UpgradeRemovedCurse));
                    else if (wasCursed && !target.Cursed)
                        dungeon.AppendLog(runId, "升级卷轴减弱了物品上的诅咒。", new(AdventureAction.UpgradeWeakenedCurse));
                    if (hardened && !target.Bonuses.Hardened)
                        dungeon.AppendLog(runId, armor ? "这件护甲上的硬化效果已被损耗！" : "你武器上的硬化效果被损耗掉了！",
                            new(AdventureAction.UpgradeLostHardening, armor ? "armor" : "weapon"));
                    else if (lost && !curse)
                        dungeon.AppendLog(runId, armor ? "不同属性的魔法相冲突，消除了护甲上的刻印！" : "不同属性的魔法相冲突，消除了武器上的附魔！",
                            new(AdventureAction.UpgradeLostModifier, armor ? "armor" : "weapon"));
                }
                else target.UpgradeLevel();
                int shownLevel = target.Identified ? target.EquipmentLevel : 1;
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.ItemUpgraded, hero.Cell, hero.Cell, shownLevel, $"+{shownLevel}!"));
                break;
            }

            case ItemDefinitionId.ScrollIdentify:
            {
                var target = hero.Belongings.FindOwnedAnywhere(targetItemId);
                if (target is null)
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, "请选择一件需要鉴定的物品。");
                if (!IsIdentifyCandidate(target, idTable))
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, $"{target.FormatDisplayNameZh(idTable, heroLevel: hero.Level)} 已经鉴定过了。");

                Consume();
                target.Identified = true;
                target.CursedKnown = true;
                target.UsesLeftToId = target.AvailableUsesToId = 0f;
                if (target.Definition.Category == ItemCategory.Wand)
                    target.CurChargeKnown = true;
                if (target.Definition.UsesAppearanceTable)
                    hero.Belongings.MarkTypeIdentified(target.DefinitionId);

                string name = target.FormatDisplayNameZh(idTable, heroLevel: hero.Level);
                dungeon.AppendLog(runId, $"你的物品已被鉴定为：{name}。", new(AdventureAction.ScrollIdentifiedItem, name));
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.ItemIdentified, hero.Cell, hero.Cell, target.EffectiveLevel(hero.Level), "已鉴定"));
                break;
            }

            case ItemDefinitionId.ScrollRemoveCurse:
            {
                var target = hero.Belongings.FindOwnedAnywhere(targetItemId);
                if (target is null || target.Definition.Category is not (ItemCategory.Weapon or ItemCategory.SpiritBow or ItemCategory.MissileWeapon or ItemCategory.Armor or ItemCategory.Wand or ItemCategory.Ring or ItemCategory.Artifact))
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, "请选择一件可祛邪的武器、护甲、法杖、戒指或神器。");

                Consume();
                var hadCurse = EquipmentRules.Cleanse(target);
                if (hadCurse) hero.Milestones = hero.Milestones.Award(PlayerBadges.Cleric);
                target.CursedKnown = true;
                if (hadCurse && string.Equals(target.DefinitionId, ItemDefinitionId.RingMight, StringComparison.Ordinal)
                    && (target == hero.EquippedRing1 || target == hero.EquippedRing2))
                    hero.UpdateMaxHpForRingsAndLevel(boostHp: false);

                dungeon.AppendLog(runId, hadCurse
                    ? $"_祛邪卷轴_ 净化了 _{target.FormatDisplayNameZh(idTable, heroLevel: hero.Level)}_ 上的邪恶诅咒！"
                    : $"_祛邪卷轴_ 查验了 _{target.FormatDisplayNameZh(idTable, heroLevel: hero.Level)}_，确认其并未受诅咒。");
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffCleared, hero.Cell, hero.Cell, 0, hadCurse ? "诅咒解除!" : "未受诅咒"));
                break;
            }

            case ItemDefinitionId.ScrollTransmutation:
            {
                var target = hero.Belongings.FindOwnedAnywhere(targetItemId);
                if (target is null || !ScrollRules.CanTransmute(target.Definition, target.ImbuedWandId != null))
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, "请选择可以嬗变的物品。");

                Consume();
                var oldName = target.FormatDisplayNameZh(idTable, heroLevel: hero.Level);
                if (target.Artifact != null)
                {
                    var bag = hero.Belongings;
                    var allocated = bag.ArtifactIds.Keys.ToHashSet(StringComparer.Ordinal);
                    foreach (var level in dungeon.CaptureFloors())
                        foreach (var artifact in level.EnumerateArtifacts()) allocated.Add(artifact.Id);
                    var result = ArtifactRules.Transmute(target, dungeon.AllocateItemId(runId), allocated, rng);
                    if (!bag.ReplaceArtifact(target, result)) PlaceLooseItem(floor, result, hero.Cell);
                    if (target.GhostWeapon != null) PlaceLooseItem(floor, target.GhostWeapon, hero.Cell);
                    if (target.GhostArmor != null) PlaceLooseItem(floor, target.GhostArmor, hero.Cell);
                    dungeon.AppendLog(runId, $"_嬗变卷轴_ 将 _{oldName}_ 转化成了 _{result.FormatDisplayNameZh(idTable, heroLevel: hero.Level)}_！");
                    feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.ItemUpgraded, hero.Cell, hero.Cell, 0, "嬗变!"));
                    break;
                }
                if (DartRules.IsTipped(target.DefinitionId) || target.Definition.Category is
                    ItemCategory.Potion or ItemCategory.Scroll or ItemCategory.Seed or ItemCategory.Runestone)
                {
                    var bag = hero.Belongings;
                    string resultId = target.Definition.Category switch
                    {
                        ItemCategory.Potion => PotionRules.Counterpart(target.DefinitionId),
                        ItemCategory.Scroll => ScrollRules.Counterpart(target.DefinitionId),
                        ItemCategory.Runestone => RunestoneRules.Different(target.DefinitionId, rng),
                        ItemCategory.Seed => DifferentSeed(target.DefinitionId, rng),
                        _ => DartRules.RollDifferentTip(target.DefinitionId, rng)
                    };
                    int slot = target.Quantity == 1 ? bag.QuickSlots.FindSlotForItem(target.ItemId) : -1;
                    var result = ItemInstance.Create(dungeon.AllocateItemId(runId),
                        resultId, 1, 0, !ItemCatalog.Get(resultId).UsesAppearanceTable || bag.IsTypeIdentified(resultId), false);
                    bag.ConsumeForConversion(target, 1);
                    if (!bag.TryCollect(result, out var collected, n => DropReturnedDarts(runId, dungeon, floor, hero, n)))
                        PlaceLooseItem(floor, result, hero.Cell);
                    else if (slot >= 0 && collected != null)
                        bag.QuickSlots.BindItem(slot, collected);
                    dungeon.AppendLog(runId, $"_嬗变卷轴_ 将 _{oldName}_ 转化成了 _{result.FormatDisplayNameZh(idTable, heroLevel: hero.Level)}_！");
                    feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.ItemUpgraded, hero.Cell, hero.Cell, 0, "嬗变!"));
                    break;
                }
                var wasRingMightEquipped = string.Equals(target.DefinitionId, ItemDefinitionId.RingMight, StringComparison.Ordinal)
                                           && (target == hero.EquippedRing1 || target == hero.EquippedRing2);
                var newDefId = target.DefinitionId;
                if (target.ImbuedWandId is { } currentWand)
                {
                    var next = RollTransmutedDefinitionId(ItemCatalog.Get(currentWand), rng);
                    target.SetImbuement(next, target.CurCharges + ItemCatalog.Get(next).InitialCharges);
                }
                else newDefId = RollTransmutedDefinitionId(target.Definition, rng);
                if (target.Definition.Category == ItemCategory.MissileWeapon && target.CanUpgrade && target.DefinitionId != newDefId)
                    hero.Belongings.TransmuteMissile(target, dungeon.AllocateItemId(runId));
                target.DefinitionId = newDefId;
                if (target.Definition.Category == ItemCategory.Wand)
                {
                    target.RefreshWandCapacity();
                    target.CurCharges = Math.Min(target.MaxCharges, target.CurCharges);
                    target.Regrowth = null;
                    target.PartialCharge = 0;
                    target.UsesLeftToId = target.Identified ? 0 : WandAndRingRules.WandUsesToIdentify;
                    target.AvailableUsesToId = target.UsesLeftToId / 2;
                }
                hero.Belongings.QuickSlots.OnItemDefinitionChanged(target.ItemId, newDefId);
                if (target.Definition.Category == ItemCategory.Ring)
                {
                    var worn = target == hero.EquippedRing1 || target == hero.EquippedRing2;
                    var intuition = hero.Warrior.TransformedRank("thiefs_intuition");
                    if (intuition == 2 || worn && intuition > 0) hero.Belongings.MarkTypeIdentified(newDefId);
                    target.Identified = worn && intuition == 2 || target.Identified && idTable.IsTypeIdentified(newDefId);
                    target.UsesLeftToId = target.Identified ? 0 : WandAndRingRules.RingLevelsToIdentify;
                }
                if (wasRingMightEquipped || string.Equals(newDefId, ItemDefinitionId.RingMight, StringComparison.Ordinal))
                    hero.UpdateMaxHpForRingsAndLevel(boostHp: false);

                dungeon.AppendLog(runId, $"_嬗变卷轴_ 将 _{oldName}_ 转化成了 _{target.FormatDisplayNameZh(idTable, heroLevel: hero.Level)}_！");
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.ItemUpgraded, hero.Cell, hero.Cell, 0, "嬗变!"));
                break;
            }

            case ItemDefinitionId.ScrollRecharging:
                Consume();
                BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Recharging, BuffRules.RechargingDuration);
                dungeon.AppendLog(runId, "你诵读了 _充能卷轴_，澎湃魔力在 30 回合内为所有法杖加速充能！");
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, hero.Cell, hero.Cell, (int)BuffRules.RechargingDuration, "充能涌流!"));
                break;

            case ItemDefinitionId.ScrollMagicMapping:
            {
                Consume();
                var secrets = 0;
                for (var i = 0; i < floor.Terrain.Length; i++)
                {
                    floor.Visibility.MarkMapped(i);
                    if (RevealSecret(floor, i)) secrets++;
                }
                dungeon.AppendLog(runId, secrets > 0
                    ? $"你诵读了 _探地卷轴_，整层地形尽收眼底，并揭示了 _{secrets}_ 处隐藏暗门/陷阱！"
                    : "你诵读了 _探地卷轴_，整层地牢的构造清晰地映入脑海！");
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.SecretFound, hero.Cell, hero.Cell, secrets, "全图测绘!"));
                break;
            }

            case ItemDefinitionId.ScrollTeleportation:
                Consume();
                TryTeleportHeroOnCurrentFloor(runId, dungeon, floor, hero, rng, feedback);
                break;

            case ItemDefinitionId.ScrollLullaby:
            {
                Consume();
                BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Drowsy, 5);
                foreach (var mob in floor.Mobs.Values)
                {
                    if (!mob.IsAlive || !floor.Visibility.IsVisible(mob.Cell) || mob.IsBoss || mob.Kind == MobKind.RatKing)
                        continue;
                    BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Drowsy, 5);
                }
                dungeon.AppendLog(runId, "_催眠卷轴_ 奏响轻柔的旋律，令你和周围的生物逐渐困倦。");
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, hero.Cell, hero.Cell, 5, "困倦"));
                break;
            }

            case ItemDefinitionId.ScrollRage:
            {
                Consume();
                var alerted = 0;
                foreach (var mob in floor.Mobs.Values)
                {
                    if (!mob.IsAlive || mob.IsHeroAlly || mob.Kind == MobKind.RatKing) continue;
                    if (mob.IsPassiveNpc) continue;
                    mob.ShowBeckon();
                    mob.AiState = MobAiState.Hunting;
                    mob.TargetCell = hero.Cell;
                    if (mob.IsBoss) EnsureBossFloorLocked(runId, dungeon, floor, mob, feedback);
                    if (floor.Visibility.IsVisible(mob.Cell) && !mob.IsBoss && !mob.IsHeroAlly)
                        BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Amok, 5);
                    alerted++;
                }
                dungeon.AppendLog(runId, $"_盛怒卷轴_ 发出震耳欲聋的咆哮，惊动了本层 _{alerted}_ 只怪物！");
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.TrapTriggered, hero.Cell, hero.Cell, alerted, "盛怒咆哮!"));
                break;
            }

            case ItemDefinitionId.ScrollRetribution:
            {
                Consume();
                BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Weakness, 20);
                var hpRatio = (hero.MaxHp - hero.Hp) / (float)Math.Max(1, hero.MaxHp);
                var power = MathF.Min(4f, 4.45f * hpRatio);
                var targets = floor.Mobs.Values.Where(m => m.IsAlive && floor.Visibility.IsVisible(m.Cell)).OrderBy(m => m.ActorId.Value).ToList();
                foreach (var mob in targets)
                {
                    var dmg = (int)MathF.Floor(mob.MaxHp / 10f + mob.Hp * power * 0.225f + 0.5f);
                    ApplyWandDamageToMob(runId, dungeon, floor, hero, mob, actors, simulation, dmg, "复仇卷轴", rng, feedback);
                    if (mob.IsAlive)
                        BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Blindness, BuffRules.BlindnessDuration);
                }
                BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Blindness, BuffRules.BlindnessDuration);
                dungeon.AppendLog(runId, $"_复仇卷轴_ 迸发刺目圣光，重创视野内 _{targets.Count}_ 名敌人并令四周致盲！");
                break;
            }

            case ItemDefinitionId.ScrollTerror:
            {
                Consume();
                var feared = 0;
                foreach (var mob in floor.Mobs.Values)
                {
                    if (!mob.IsAlive || mob.IsHeroAlly || !floor.Visibility.IsVisible(mob.Cell) || mob.IsBoss || mob.Kind == MobKind.RatKing
                        || BuffRules.HasBuff(mob.Buffs, BuffKind.Dread))
                        continue;
                    BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Terror, BuffRules.TerrorDuration);
                    feared++;
                    feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, hero.Cell, mob.Cell, (int)BuffRules.TerrorDuration, "恐惧!"));
                }
                dungeon.AppendLog(runId, feared > 0
                    ? $"_恐惧卷轴_ 散发慑人黑光，_{feared}_ 只敌人惊慌失措地四散逃窜！"
                    : "你诵读了 _恐惧卷轴_，但视野内没有可恐吓的普通敌人。");
                break;
            }

            case ItemDefinitionId.ScrollMirrorImage:
            {
                Consume();
                SpawnImages(runId, dungeon, floor, hero, actors, simulation, rng, feedback, 2);
                break;
            }

            default:
                return (false, 0f, false, RunReasonCodes.InvalidTarget, "该卷轴暂时无法阅读。");
        }

        dungeon.TouchMutation(runId);
        return (true, EquipmentRules.ScrollReadTime, false, null, null);
    }

    private void TryTeleportHeroOnCurrentFloor(
        RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero, IRandomStream rng, List<DungeonFeedbackEvent> feedback,
        bool displacement = false)
    {
        bool connectedOnly = displacement && (floor.IsLocked || floor.IsBossFloor);
        var flags = TerrainRules.BuildFlagMap(floor.Terrain);
        var passable = TerrainRules.BuildPassableMask(flags);
        var distance = connectedOnly ? _pathfinder.BuildDistanceMap(floor.Size, hero.Cell, passable) : default;
        var unseen = new List<int>();
        var seen = new List<int>();

        for (var i = 0; i < floor.Size.Length; i++)
        {
            if (connectedOnly && distance[i] == int.MaxValue) continue;
            if (i == hero.Cell || !passable[i] || FindAliveMobAt(floor, i) is not null)
                continue;
            if (floor.Terrain[i] is TerrainType.SecretDoor or TerrainType.SecretTrap)
                continue;
            if (displacement ? !connectedOnly || !floor.Visibility.IsVisible(i) : !floor.Visibility.IsVisited(i))
                unseen.Add(i);
            else
                seen.Add(i);
        }

        var pool = unseen.Count > 0 ? unseen : seen;
        if (pool.Count == 0)
        {
            dungeon.AppendLog(runId, "空间被封锁，未能找到传送落脚点。");
            return;
        }

        var prev = hero.Cell;
        var dest = pool[rng.NextInt(pool.Count)];
        hero.Cell = dest;
        hero.JustMovedThroughDoor = false;
        dungeon.AppendLog(runId, "空间骤然扭曲，你被瞬间 _传送_ 到了本层另一处区域！");
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.HeroTeleported, prev, dest, 0, "传送!"));
    }

    private static void WakeAndLockIfBoss(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero, MobState mob, List<DungeonFeedbackEvent> feedback)
    {
        if (mob.Kind == MobKind.RatKing)
            return;
        if (mob.IsHiddenMimic)
            RevealHiddenMimic(runId, dungeon, floor, hero, mob, feedback);
        if (mob.Kind == MobKind.Statue && mob.IsPassiveNpc)
        {
            mob.IsPassiveNpc = false;
            mob.AiState = MobAiState.Hunting;
            mob.TargetCell = hero.Cell;
        }
        if (mob.AiState == MobAiState.Sleeping)
        {
            mob.AlertOnNextAct = true;
            mob.AiState = MobAiState.Hunting;
            mob.TargetCell = hero.Cell;
        }
        if (mob.IsBoss)
            EnsureBossFloorLocked(runId, dungeon, floor, mob, feedback);
    }

    private static bool IsIdentifyCandidate(ItemInstance item, RunIdentificationTable idTable) =>
        ScrollRules.CanIdentify(item.Definition.Category,
            !item.Definition.UsesAppearanceTable || idTable.IsTypeIdentified(item.DefinitionId),
            item.Identified, item.CursedKnown, item.CurChargeKnown);

    private static string DifferentSeed(string current, IRandomStream rng)
    {
        string id;
        do id = SeedRules.RollDefault(rng); while (id == current);
        return id;
    }

    private static string RollTransmutedDefinitionId(ItemDefinition def, IRandomStream rng)
    {
        if (def.Category == ItemCategory.Trinket)
        {
            var trinkets = ItemCatalog.All.Where(d => d.Category == ItemCategory.Trinket).ToArray();
            string next;
            do next = trinkets[(int)rng.NextFloat(trinkets.Length)].Id; while (next == def.Id);
            return next;
        }
        IReadOnlyList<string> pool = def.Category switch
        {
            ItemCategory.Wand => ItemCatalog.TransmutableWandIds,
            ItemCategory.Ring => ItemCatalog.AllRingIds,
            ItemCategory.MissileWeapon => ItemCatalog.All.Where(d => d.Category == ItemCategory.MissileWeapon && d.Upgradable && d.Tier == def.Tier).Select(d => d.Id).ToList(),
            ItemCategory.Weapon => ItemCatalog.All.Where(d => d.Category == ItemCategory.Weapon && d.Tier == def.Tier && !d.IsUniqueWeapon).Select(d => d.Id).ToList(),
            _ => [def.Id]
        };

        var candidates = pool.Where(id => !string.Equals(id, def.Id, StringComparison.Ordinal)).ToList();
        return candidates.Count == 0 ? def.Id : candidates[rng.NextInt(candidates.Count)];
    }
}
