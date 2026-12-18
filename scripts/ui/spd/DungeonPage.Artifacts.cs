/*
 * Shattered Pixel Dungeon 4.0.3, items/artifacts and sprites/GhostSprite,
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.mechanics;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private ArtifactAction _artifactAim;

    private static bool IsWornArtifact(HeroSnapshot hero, ItemSnapshot item) =>
        hero.EquippedArtifact1?.ItemId == item.ItemId || hero.EquippedArtifact2?.ItemId == item.ItemId;

    private static bool CanRemoveArtifact(HeroSnapshot hero, ItemSnapshot item) =>
        hero.UsedBackpackSlots < hero.BackpackCapacity && CanMoveArtifact(hero, item);

    private static bool CanMoveArtifact(HeroSnapshot hero, ItemSnapshot item) =>
        !item.Cursed || hero.Buffs.Any(b => b.Kind == BuffKind.MagicImmune);

    private static string ArtifactBadge(ItemSnapshot item)
    {
        if (item.Cursed || !item.Identified) return "";
        if (item.Artifact?.Warning == true) return "!";
        if (item.DefinitionId == AlchemistsToolkit && item.Artifact is { Timer: > 0 } state)
            return $"{Math.Max(0, 100 - (int)state.Timer)}%";
        return item.MaxCharges switch
        {
            100 => $"{item.CurCharges}%",
            > 0 when item.DefinitionId != EtherealChains => $"{item.CurCharges}/{item.MaxCharges}",
            _ => item.CurCharges > 0 ? item.CurCharges.ToString() : ""
        };
    }

    private void AddArtifactRow(SpdChromeWindow modal, HeroSnapshot hero, ItemSnapshot? item, string slot)
    {
        if (item == null)
        {
            modal.Body.AddChild(SpdUiAtlas.CreatePixelLabel($"  [{slot}] 空", 13, SpdUiAtlas.DimGrey));
            return;
        }
        void Choose(Action action)
        {
            if (modal.IsQueuedForDeletion()) return;
            modal.Close();
            if (ReferenceEquals(_latestSnapshot?.Hero, hero)) action();
        }
        bool worn = IsWornArtifact(hero, item);
        AddItemActionRow(modal.Body, item.SpriteRect, $"[{slot}] {item.DisplayNameZh}", item.StatSummaryZh,
            item.Cursed ? Colors.Salmon : SpdUiAtlas.TitleGold, worn ? "取下" : "装备",
            !worn || CanRemoveArtifact(hero, item),
            () => Choose(() => DispatchHeroIntent(worn ? HeroIntent.UnequipArtifact(item.ItemId) : HeroIntent.Equip(item.ItemId))),
            secondaryText: item.QuickSlottable ? "设快捷" : null,
            onSecondary: () => Choose(() => OpenQuickSlotPickerForItem(item.ItemId, item.DisplayNameZh)),
            tertiaryText: "详情", onTertiary: () => Choose(() => ShowItemActions(_latestSnapshot!, item)));
    }

    // 快捷槽与右键、详情菜单使用相同的可用性和选择流程。
    private void ActivateArtifactShortcut(HeroSnapshot hero, ItemSnapshot item)
    {
        if (_inFlightIntentRequestId.HasValue || HasModalOpen() || _latestSnapshot is not { } snapshot) return;
        CancelAimingMode();
        var action = ArtifactActions(hero, item).FirstOrDefault(a => a.Primary);
        if (action is { Enabled: true }) action.Execute();
        else ShowItemActions(snapshot, item);
    }

    private IEnumerable<ItemAction> ArtifactActions(HeroSnapshot hero, ItemSnapshot item)
    {
        bool worn = IsWornArtifact(hero, item);
        int id = item.ItemId;
        if (item.DefinitionId == DriedRose)
        {
            if (!hero.GhostQuestCompleted) yield break;
            if (item.Identified && !item.Cursed)
                yield return new("Outfit", "配装", () => OpenArtifactPicker(item, ArtifactAction.Outfit));
            // 召唤要求装备玫瑰，已经在场的幽灵可直接指挥。
            if (item.HasGhost)
            {
                yield return new("Direct", "指引", () => AimArtifact(item, ArtifactAction.Direct, "选择敌人、驻点或自己"), true);
                yield break;
            }
        }
        if (!worn || hero.Buffs.Any(b => b.Kind == BuffKind.MagicImmune)) yield break;

        bool charged = item.CurCharges > 0;
        bool active = item.Artifact?.Active == true;
        bool canGrow = item.Level < ArtifactRules.LevelCap(item.DefinitionId);
        if (item.DefinitionId == HornOfPlenty)
        {
            yield return new("Snack", "小吃一口", () => DispatchHeroIntent(HeroIntent.Artifact(id, ArtifactAction.Snack)), true, charged);
            yield return new("Eat", "食用", () => DispatchHeroIntent(HeroIntent.Artifact(id, ArtifactAction.Eat)), Enabled: charged);
            if (!item.Cursed && canGrow)
                yield return new("Store", "贮存", () => OpenArtifactPicker(item, ArtifactAction.Store));
            yield break;
        }
        if (item.Cursed) yield break;
        switch (item.DefinitionId)
        {
            case AlchemistsToolkit:
                yield return new("Brew", "酿造", () => DispatchHeroIntent(HeroIntent.Artifact(id, ArtifactAction.Brew)),
                    true, item.Artifact is not { Timer: > 0 });
                if (canGrow) yield return new("Energize", "供能", () => OpenArtifactChoice(item));
                break;
            case ChaliceOfBlood when canGrow && !hero.Buffs.Any(b => b.Kind == BuffKind.Invulnerability):
                yield return new("Prick", "血祭", () => OpenArtifactChoice(item), true);
                break;
            case CloakOfShadows:
                yield return new("Stealth", active ? "显形" : "潜行",
                    () => DispatchHeroIntent(HeroIntent.Artifact(id, ArtifactAction.Stealth)), true, active || charged);
                break;
            case DriedRose:
                yield return new("Summon", "召唤", () => DispatchHeroIntent(HeroIntent.Artifact(id, ArtifactAction.Summon)),
                    true, item.CurCharges == item.MaxCharges);
                break;
            case EtherealChains:
                yield return new("Chains", "施放", () => AimArtifact(item, ArtifactAction.Chains, "选择探索过的格子"), true, charged);
                break;
            case HolyTome:
                yield return new("Cast", "施放", () => OpenArtifactChoice(item), true, charged);
                break;
            case MasterThievesArmband:
                yield return new("Steal", "窃取", () => AimArtifact(item, ArtifactAction.Steal, "选择相邻敌人"), true, charged);
                break;
            case SandalsOfNature:
                yield return new("Feed", "喂食", () => OpenArtifactPicker(item, ArtifactAction.Feed));
                if (item.Artifact?.Seed is { } seed)
                    yield return new("Root", "扎根", () => AimArtifact(item, ArtifactAction.Root, "选择三格内的可见位置"),
                        true, item.CurCharges >= ArtifactRules.RootCost(seed));
                break;
            case SkeletonKey:
                yield return new("Insert", "插入", () => AimArtifact(item, ArtifactAction.Insert, "选择门、宝箱或目标格"), true, charged);
                break;
            case TalismanOfForesight:
                yield return new("Scry", "探查", () => AimArtifact(item, ArtifactAction.Scry, "选择探查方向"), true, item.CurCharges >= 5);
                break;
            case TimekeepersHourglass:
                if (active)
                    yield return new("Freeze", "解除冻结", () => DispatchHeroIntent(HeroIntent.Artifact(id, ArtifactAction.Freeze)), true);
                else
                    yield return new("Activate", "激活", () => OpenArtifactChoice(item), true, charged);
                break;
            case UnstableSpellbook:
                yield return new("Read", "阅读", () => DispatchHeroIntent(HeroIntent.Artifact(id, ArtifactAction.Read)),
                    true, charged && !hero.Buffs.Any(b => b.Kind == BuffKind.Blindness));
                if (canGrow) yield return new("Add", "加入", () => OpenArtifactPicker(item, ArtifactAction.Add));
                break;
        }
    }

    private void AimArtifact(ItemSnapshot item, ArtifactAction action, string prompt)
    {
        CancelAutoWalk();
        _artifactAim = action;
        _aimingItemId = item.ItemId;
        _aimingAction = HeroIntentKind.UseArtifact;
        _aimingCollisionFlags = action == ArtifactAction.GuidingLight ? BallisticaFlags.MagicBolt : BallisticaFlags.StopTarget;
        _aimBannerLabel.Text = $"{item.DisplayNameZh} · {prompt}（右键 / Esc 取消）";
        _aimBannerPanel.Visible = true;
        _dungeonCanvas.SetAimingMode(true, _aimingCollisionFlags, allowUnexplored: action == ArtifactAction.Scry);
    }

    private static void ArtifactHint(SpdChromeWindow modal, string text)
    {
        var label = SpdUiAtlas.CreatePixelLabel(text, 16, SpdUiAtlas.BodyWhite);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        modal.Body.AddChild(label);
    }

    private void OpenArtifactChoice(ItemSnapshot item)
    {
        if (_latestSnapshot is not { } snapshot) return;
        CancelAutoWalk();
        var hero = snapshot.Hero;
        var modal = SpdChromeWindow.Create(item.DisplayNameZh, SpdIconType.Info, width: 510, maxHeight: 390);
        modal.Name = "ArtifactChoice";
        void Offer(ArtifactAction action, string caption, int option = 0, bool enabled = true) =>
            AddSnapshotChoice(modal, snapshot, $"Choose{action}{option}", caption,
                () => DispatchHeroIntent(HeroIntent.Artifact(item.ItemId, action, option: option)), enabled);

        switch (item.DefinitionId)
        {
            case ChaliceOfBlood:
                var (min, max) = ArtifactRules.PrickRange(item.Level);
                ArtifactHint(modal, $"血祭将造成 {min}–{max} 点伤害。当前生命 {hero.Hp}/{hero.MaxHp}。血祭可能致命。");
                Offer(ArtifactAction.Prick, "确认血祭", 1);
                break;
            case AlchemistsToolkit:
                int levels = Math.Min(ArtifactRules.LevelCap(item.DefinitionId) - item.Level, hero.AlchemyEnergy / 6);
                ArtifactHint(modal, $"持有 {hero.AlchemyEnergy} 点炼金能量。每消耗 6 点能量，工具箱升一级。");
                if (levels > 0) Offer(ArtifactAction.Energize, "消耗 6 点能量 · 升 1 级", 1);
                if (levels > 1) Offer(ArtifactAction.Energize, $"消耗 {levels * 6} 点能量 · 升 {levels} 级", levels);
                break;
            case TimekeepersHourglass:
                ArtifactHint(modal, "停滞自身时周围仍会行动。冻结周围时可再次使用沙漏解除冻结。");
                Offer(ArtifactAction.Stasis, "停滞自身");
                Offer(ArtifactAction.Freeze, "冻结周围时间");
                break;
            case HolyTome:
                ArtifactHint(modal, $"选择神圣法术。剩余充能 {item.CurCharges}/{item.MaxCharges}。");
                AddSnapshotChoice(modal, snapshot, "ChooseGuidingLight", "神导之光 · 1 点充能 · 瞄准敌人",
                    () => AimArtifact(item, ArtifactAction.GuidingLight, "选择目标"));
                Offer(ArtifactAction.HolyWard, "神圣护甲 · 1 点充能");
                Offer(ArtifactAction.HolyWeapon, "神圣武器 · 2 点充能", enabled: item.CurCharges >= 2);
                break;
        }
        AddSnapshotChoice(modal, snapshot, "CancelArtifact", "取消", null);
        AddChild(modal);
    }

    private void OpenArtifactPicker(ItemSnapshot item, ArtifactAction action)
    {
        if (_latestSnapshot is not { } snapshot || item.Artifact is not { } state) return;
        CancelAutoWalk();
        var modal = SpdChromeWindow.Create(item.DisplayNameZh, SpdIconType.Info, width: 540);
        modal.Name = "ArtifactPicker";
        string[] pages = state.Pages?.Split(',', StringSplitOptions.RemoveEmptyEntries).Take(2).ToArray() ?? [];
        bool Matches(ItemSnapshot candidate) => action switch
        {
            ArtifactAction.Store => ArtifactRules.CanStore(candidate.DefinitionId),
            ArtifactAction.Feed => ArtifactRules.CanFeed(state, item.Level, candidate.DefinitionId),
            ArtifactAction.Add => candidate.TypeIdentified && pages.Contains(candidate.DefinitionId),
            ArtifactAction.Outfit => candidate.CanOutfitGhost &&
                (candidate.Category == ItemCategory.Weapon ? item.GhostWeapon == null : item.GhostArmor == null),
            _ => false
        };
        ArtifactHint(modal, action switch
        {
            ArtifactAction.Store => "选择要存入的食物。会消耗一份。",
            ArtifactAction.Feed => "选择要喂食的种子。会消耗一粒。",
            ArtifactAction.Add => "选择一张已鉴定卷轴加入魔典。可用卷轴为" + string.Join("、", pages.Select(p => ItemCatalog.Get(p).NameZh)) + "。",
            ArtifactAction.Outfit => $"幽灵力量 {GhostEquipmentRules.Strength(item.Level)}。选择已确认无诅咒的武器或护甲。",
            _ => throw new InvalidOperationException("Unsupported artifact item selection.")
        });
        if (action == ArtifactAction.Outfit)
        {
            if (item.GhostWeapon != null)
                AddSnapshotChoice(modal, snapshot, "ReclaimWeapon", $"取回 {item.GhostWeapon}",
                    () => DispatchHeroIntent(HeroIntent.Artifact(item.ItemId, action)));
            if (item.GhostArmor != null)
                AddSnapshotChoice(modal, snapshot, "ReclaimArmor", $"取回 {item.GhostArmor}",
                    () => DispatchHeroIntent(HeroIntent.Artifact(item.ItemId, action, option: 1)));
        }
        var gear = EquipmentSlots(snapshot.Hero);
        IEnumerable<ItemSnapshot> candidates = snapshot.Hero.Backpack;
        if (action == ArtifactAction.Outfit) candidates = gear.OfType<ItemSnapshot>().Concat(candidates);
        foreach (var target in candidates.Where(Matches))
        {
            string prefix = gear.Contains(target) ? "[已装备] " : "";
            AddSnapshotChoice(modal, snapshot, $"ArtifactTarget{target.ItemId}", prefix + target.DisplayNameZh,
                () => DispatchHeroIntent(HeroIntent.Artifact(item.ItemId, action, target.ItemId)));
        }
        if (modal.Body.GetChildCount() == 1) ArtifactHint(modal, "没有符合条件的物品。");
        AddSnapshotChoice(modal, snapshot, "CancelArtifact", "取消", null);
        AddChild(modal);
    }

    private void OpenToolkit(DungeonViewSnapshot snapshot)
    {
        CancelAutoWalk();
        CancelAimingMode();
        var hero = snapshot.Hero;
        var toolkit = OwnedItem(hero, hero.ToolkitId);
        if (toolkit == null) throw new InvalidOperationException("Toolkit snapshot is missing its source.");
        var modal = SpdChromeWindow.Create(toolkit.DisplayNameZh, SpdIconType.Info, width: 460, maxHeight: 250);
        modal.Name = "ToolkitEnergy";
        ArtifactHint(modal, $"工具箱储能 {toolkit.CurCharges} 点\n炼金能量 {hero.AlchemyEnergy} 点");
        modal.Closed += () =>
        {
            if (!modal.IsQueuedForDeletion() && ReferenceEquals(_latestSnapshot, snapshot))
                DispatchHeroIntent(HeroIntent.Artifact(toolkit.ItemId, ArtifactAction.CloseBrew));
        };
        AddSnapshotChoice(modal, snapshot, "CloseToolkit", "收起", null);
        AddChild(modal);
    }
}
