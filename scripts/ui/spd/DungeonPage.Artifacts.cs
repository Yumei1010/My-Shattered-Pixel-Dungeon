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
                yield return new("Cast", "施放", () => OpenArtifactChoice(item), true);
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

    private static string SpellName(ArtifactAction spell) =>
        MenuWidgets.T($"actors.hero.spells.{spell.ToString().ToLowerInvariant()}.name");

    private void CastTomeSpell(ItemSnapshot item, ArtifactAction spell)
    {
        if (item.CurCharges < ArtifactState.SpellCost(spell))
        {
            AppendLocalHint(MenuWidgets.T("items.artifacts.holytome.no_spell"));
            return;
        }
        if (spell == ArtifactAction.GuidingLight) AimArtifact(item, spell, MenuWidgets.Local("选择目标", "選擇目標", "Select a target"));
        else DispatchHeroIntent(HeroIntent.Artifact(item.ItemId, spell));
    }

    private static ItemSnapshot? QuickTome(HeroSnapshot hero)
    {
        var tome = hero.EquippedArtifact1?.DefinitionId == HolyTome ? hero.EquippedArtifact1 : hero.EquippedArtifact2;
        return tome is { DefinitionId: HolyTome, Artifact: { } state } && ArtifactState.IsTomeSpell(state.QuickSpell)
            ? tome : null;
    }

    private bool TryQuickAction()
    {
        if (!CanUseTag() || _latestSnapshot is not { } snap || QuickTome(snap.Hero) is not { } tome ||
            tome.Cursed || snap.Hero.Buffs.Any(b => b.Kind == BuffKind.MagicImmune)) return false;
        var spell = tome.Artifact!.QuickSpell;
        CastTomeSpell(tome, spell);
        return true;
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
                ArtifactHint(modal, MenuWidgets.Local("长按法术绑定或取消快捷施放", "長按法術綁定或取消快捷施放",
                    "Hold a spell to bind or unbind it") + $" (X) · {item.CurCharges}/{item.MaxCharges}");
                void Spell(ArtifactAction spell, string name)
                {
                    int cost = ArtifactState.SpellCost(spell);
                    var caption = $"{SpellName(spell)} · {cost} " + MenuWidgets.Local("点充能", "點充能", cost == 1 ? "charge" : "charges");
                    if (item.Artifact?.QuickSpell == spell) caption = "[X] " + caption;
                    AddSnapshotChoice(modal, snapshot, name, caption, () => CastTomeSpell(item, spell),
                        hold: () => DispatchHeroIntent(HeroIntent.Artifact(item.ItemId,
                            ArtifactAction.BindQuickSpell, option: (int)spell)));
                }
                Spell(ArtifactAction.GuidingLight, "ChooseGuidingLight");
                Spell(ArtifactAction.HolyWard, "ChooseHolyWard0");
                Spell(ArtifactAction.HolyWeapon, "ChooseHolyWeapon0");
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

    private void OpenToolkit(DungeonViewSnapshot snapshot, ItemSnapshot[]? materials = null)
    {
        if (OwnedItem(snapshot.Hero, snapshot.Hero.ToolkitId)?.DefinitionId != AlchemistsToolkit)
            throw new InvalidOperationException("Toolkit snapshot is missing its source.");
        OpenAlchemy(snapshot, -1, materials ?? []);
    }
}
