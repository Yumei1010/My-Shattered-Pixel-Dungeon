using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.items;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>
/// DungeonPage 弹窗分部：英雄状态、冒险日志（含 36 项单局识别图鉴）、背包与双戒指/快捷槽绑定、卷轴目标选择器与快捷槽绑定器。
/// 纯视图呈现与 CQRS 意图转发，不直接读写业务 Model。
/// </summary>
public partial class DungeonPage
{
    private void OpenHeroStatusModal()
    {
        SpdUiAudio.PlayClick(this);
        var hero = _latestSnapshot?.Hero;
        var title = hero is not null ? $"{hero.NameZh} · 等级 {hero.Level}" : $"{_hero.TitleZh} · 角色信息";
        var modal = SpdChromeWindow.Create(title, SpdIconType.Info, width: 540f, maxHeight: 440f);

        if (hero is not null && _latestSnapshot is { } snap)
        {
            var strBonus = hero.EffectiveStrength - hero.Strength;
            var strText = strBonus == 0
                ? $"{hero.Strength}"
                : $"{hero.EffectiveStrength} ({hero.Strength}{(strBonus > 0 ? "+" : "")}{strBonus})";
            modal.Body.AddChild(SpdUiAtlas.CreatePixelLabel(
                $"生命：{hero.Hp}/{hero.MaxHp}   经验：{hero.Exp}/{hero.MaxExp}   力量：{strText}   金币：{hero.Gold}",
                15,
                SpdUiAtlas.TitleGold));

            var wepWarn = hero.EffectiveStrength < hero.WeaponStrReq ? " [超重!]" : string.Empty;
            var armWarn = hero.EffectiveStrength < hero.ArmorStrReq ? " [超重!]" : string.Empty;
            var hungerDesc = hero.HungerStatus switch
            {
                HungerStatus.Starving => "饿晕（停止自然回血并持续扣血！）",
                HungerStatus.Hungry => "饥饿（请尽快进食口粮）",
                _ => "饱足"
            };
            var ring1Text = hero.EquippedRing1?.DisplayNameZh ?? "空";
            var ring2Text = hero.EquippedRing2?.DisplayNameZh ?? "空";
            var wandCount = hero.Backpack.Count(i => i.IsWand);
            var idKnown = snap.IdentificationCatalog.IsDefaultOrEmpty ? 0 : snap.IdentificationCatalog.Count(e => e.IsKnown);
            var idTotal = snap.IdentificationCatalog.IsDefaultOrEmpty ? 36 : snap.IdentificationCatalog.Length;

            modal.Body.AddChild(SpdUiAtlas.CreatePixelRichText(
                $"_当前武器_：{hero.WeaponNameZh}（伤害 {hero.WeaponMin}–{hero.WeaponMax} · 力量需求 {hero.WeaponStrReq}{wepWarn} · 射程 {hero.WeaponReach}）\n" +
                $"_当前护甲_：{hero.ArmorNameZh}（减伤 {hero.ArmorDrMin}–{hero.ArmorDrMax} · 力量需求 {hero.ArmorStrReq}{armWarn} · 外观阶 {hero.ArmorTier}）\n" +
                $"_双戒指槽_：槽 1 [{ring1Text}]   ·   槽 2 [{ring2Text}]\n" +
                $"_生理状态_：{hungerDesc}（饥饿值 {hero.HungerLevel}/{hero.HungerStarvingThreshold}） · 法杖 ×{wandCount} · 投掷 ×{hero.MissileCount}\n" +
                $"_背包补给_：已用 {hero.Backpack.Length}/{hero.BackpackCapacity} · 水袋 {hero.DewCharges}/{hero.MaxDewCharges} · 已识别图鉴 {idKnown}/{idTotal}\n" +
                $"_探索进度_：下水道第 _{snap.Depth}_ 层 · 回合 _{snap.TurnCount}_ · 楼层种子 {snap.FloorSeed}",
                14));
        }

        modal.Body.AddChild(SpdUiAtlas.CreatePixelRichText(_hero.FullDescMarkup, 13, SpdUiAtlas.MutedGrey));
        AddChild(modal);
    }

    private void OpenJournalModal()
    {
        SpdUiAudio.PlayClick(this);
        var modal = SpdChromeWindow.Create("冒险日志与单局识别图鉴", SpdIconType.Journal, width: 620f, maxHeight: 470f);

        if (_latestSnapshot is { } snap)
        {
            var visitedCount = snap.Visited.Count(v => v);
            var visitedPct = (int)MathF.Round(visitedCount * 100f / Math.Max(1, snap.Visited.Length));
            var catalog = snap.IdentificationCatalog;
            var knownCount = catalog.IsDefaultOrEmpty ? 0 : catalog.Count(e => e.IsKnown);
            var totalCount = catalog.IsDefaultOrEmpty ? 0 : catalog.Length;

            modal.Body.AddChild(SpdUiAtlas.CreatePixelRichText(
                $"_下水道第 {snap.Depth} 层_ · 回合 _{snap.TurnCount}_ · 视野内敌人 _{snap.VisibleMobs.Length}_ 只 · 已探索 _{visitedPct}%_ · 已知陷阱 _{snap.KnownTraps.Length}_ 处\n" +
                $"_单局随机识别进度_：_{knownCount}/{totalCount}_（右键底部快捷槽 1–7 可随时自定义绑定法杖、药剂、卷轴与投掷武器）",
                14));

            if (!catalog.IsDefaultOrEmpty)
            {
                AddIdentificationCatalogSection(modal.Body, "药剂识别表（12 色）", catalog, ItemCategory.Potion);
                AddIdentificationCatalogSection(modal.Body, "卷轴识别表（12 符文）", catalog, ItemCategory.Scroll);
                AddIdentificationCatalogSection(modal.Body, "戒指识别表（12 宝石）", catalog, ItemCategory.Ring);
            }
        }
        else
        {
            modal.Body.AddChild(SpdUiAtlas.CreatePixelLabel("正在同步楼层数据...", 16, SpdUiAtlas.MutedGrey));
        }

        AddChild(modal);
    }

    private static void AddIdentificationCatalogSection(
        VBoxContainer parent,
        string sectionTitle,
        System.Collections.Immutable.ImmutableArray<IdentificationEntrySnapshot> catalog,
        ItemCategory category)
    {
        var entries = catalog.Where(e => e.Category == category).ToList();
        var known = entries.Count(e => e.IsKnown);
        parent.AddChild(SpdUiAtlas.CreatePixelLabel($"{sectionTitle} — 已识别 {known}/{entries.Count}", 14, SpdUiAtlas.TitleGold));

        var grid = new GridContainer { Columns = 3 };
        grid.AddThemeConstantOverride("h_separation", 8);
        grid.AddThemeConstantOverride("v_separation", 4);
        parent.AddChild(grid);

        foreach (var entry in entries)
        {
            var cell = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            cell.AddThemeConstantOverride("separation", 5);
            cell.AddChild(new TextureRect
            {
                Texture = SpdUiAtlas.GetItemSprite(entry.SpriteRect),
                TextureFilter = TextureFilterEnum.Nearest,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                CustomMinimumSize = new Vector2(20f, 20f),
                Modulate = entry.IsKnown ? Colors.White : new Color(0.75f, 0.75f, 0.78f, 0.85f),
                SizeFlagsVertical = SizeFlags.ShrinkCenter
            });

            var text = entry.IsKnown
                ? entry.KnownNameZh
                : $"??? ({entry.UnidentifiedNameZh})";
            var color = entry.IsKnown ? new Color(0.62f, 0.96f, 0.68f, 1f) : SpdUiAtlas.MutedGrey;
            cell.AddChild(SpdUiAtlas.CreatePixelLabel(text, 12, color));
            grid.AddChild(cell);
        }
    }

    private void OpenBackpackModal()
    {
        SpdUiAudio.PlayClick(this);
        var hero = _latestSnapshot?.Hero;
        var title = hero is not null
            ? $"背包与装备（{hero.Backpack.Length}/{hero.BackpackCapacity}）"
            : "背包与装备";
        var modal = SpdChromeWindow.Create(title, SpdIconType.BackpackLarge, width: 650f, maxHeight: 490f);

        if (hero is null)
        {
            modal.Body.AddChild(SpdUiAtlas.CreatePixelLabel("背包尚未同步。", 16, SpdUiAtlas.MutedGrey));
            AddChild(modal);
            return;
        }

        var hungerTag = hero.HungerStatus switch
        {
            HungerStatus.Starving => "饿晕!",
            HungerStatus.Hungry => "饥饿",
            _ => "饱足"
        };
        var strDelta = hero.EffectiveStrength - hero.Strength;
        var strDisplay = strDelta == 0 ? $"{hero.Strength}" : $"{hero.EffectiveStrength}({hero.Strength}{(strDelta > 0 ? "+" : "")}{strDelta})";
        modal.Body.AddChild(SpdUiAtlas.CreatePixelLabel(
            $"力量：{strDisplay}   金币：{hero.Gold}   水袋：{hero.DewCharges}/{hero.MaxDewCharges}   状态：{hungerTag}",
            14,
            hero.HungerStatus == HungerStatus.Starving ? new Color(1.0f, 0.42f, 0.42f, 1f) : SpdUiAtlas.TitleGold));

        // 1. 当前已装备槽位（武器 / 护甲 / 双戒指）
        modal.Body.AddChild(SpdUiAtlas.CreatePixelLabel("已装备（武器 / 护甲 / 双戒指）", 14, SpdUiAtlas.MutedGrey));
        if (hero.EquippedWeapon is { } wep)
        {
            var underStr = hero.EffectiveStrength < wep.StrReq;
            AddItemActionRow(
                modal.Body,
                wep.SpriteRect,
                $"[武器] {wep.DisplayNameZh}",
                underStr ? $"{wep.StatSummaryZh}（力量不足！）" : wep.StatSummaryZh,
                underStr ? new Color(1.0f, 0.45f, 0.42f, 1f) : SpdUiAtlas.TitleGold,
                "卸下",
                !wep.Cursed && hero.Backpack.Length < hero.BackpackCapacity,
                () =>
                {
                    modal.Close();
                    DispatchHeroIntent(HeroIntent.UnequipWeapon());
                });
        }
        else
        {
            modal.Body.AddChild(SpdUiAtlas.CreatePixelLabel("  [武器] 空（徒手）", 13, SpdUiAtlas.DimGrey));
        }

        if (hero.EquippedArmor is { } arm)
        {
            var underStr = hero.EffectiveStrength < arm.StrReq;
            AddItemActionRow(
                modal.Body,
                arm.SpriteRect,
                $"[护甲] {arm.DisplayNameZh}",
                underStr ? $"{arm.StatSummaryZh}（力量不足！）" : arm.StatSummaryZh,
                underStr ? new Color(1.0f, 0.45f, 0.42f, 1f) : SpdUiAtlas.TitleGold,
                "卸下",
                !arm.Cursed && hero.Backpack.Length < hero.BackpackCapacity,
                () =>
                {
                    modal.Close();
                    DispatchHeroIntent(HeroIntent.UnequipArmor());
                });
        }
        else
        {
            modal.Body.AddChild(SpdUiAtlas.CreatePixelLabel("  [护甲] 空（无护甲）", 13, SpdUiAtlas.DimGrey));
        }

        AddEquippedRingRow(modal, hero, hero.EquippedRing1, slotIndex: 0);
        AddEquippedRingRow(modal, hero, hero.EquippedRing2, slotIndex: 1);

        // 2. 水袋独立槽
        AddItemActionRow(
            modal.Body,
            ItemCatalog.Get(ItemDefinitionId.Waterskin).SpriteRect,
            $"水袋（{hero.DewCharges}/{hero.MaxDewCharges}）",
            "消耗露珠按 5% 最大生命比例回复生命",
            SpdUiAtlas.BodyWhite,
            "饮用",
            hero.DewCharges > 0 && hero.Hp < hero.MaxHp,
            () =>
            {
                modal.Close();
                DispatchHeroIntent(HeroIntent.Use(QuickItemKind.Waterskin));
            },
            secondaryText: "设快捷",
            onSecondary: () =>
            {
                modal.Close();
                OpenQuickSlotPickerForItem(HeroIntent.WaterskinQuickSlotItemId, "水袋");
            });

        // 3. 20 格真实背包物品列表
        modal.Body.AddChild(SpdUiAtlas.CreatePixelLabel($"背包物品（{hero.Backpack.Length}/{hero.BackpackCapacity}）", 14, SpdUiAtlas.MutedGrey));
        if (hero.Backpack.Length == 0)
        {
            modal.Body.AddChild(SpdUiAtlas.CreatePixelLabel("  背包目前为空。", 13, SpdUiAtlas.DimGrey));
        }
        else
        {
            foreach (var item in hero.Backpack)
            {
                var captured = item;
                var primaryText = captured.Equippable
                    ? "装备"
                    : (captured.IsWand
                        ? "施放"
                        : (captured.DefaultThrowAction
                            ? "投掷"
                            : (captured.Category == ItemCategory.Food
                                ? "食用"
                                : (captured.Category == ItemCategory.Scroll ? "阅读" : "饮用"))));

                var nameColor = captured.Cursed
                    ? new Color(1.0f, 0.42f, 0.42f, 1f)
                    : (captured.Level > 0 ? new Color(0.56f, 0.96f, 0.62f, 1f) : SpdUiAtlas.BodyWhite);

                var slotTag = captured.BoundQuickSlot >= 0 ? $" [槽{captured.BoundQuickSlot + 1}]" : string.Empty;
                var extraBtnText = captured.Category == ItemCategory.Potion
                    ? (captured.DefaultThrowAction ? "饮用" : "投掷")
                    : null;
                Action? extraAction = captured.Category == ItemCategory.Potion
                    ? () =>
                    {
                        modal.Close();
                        if (captured.DefaultThrowAction)
                            DispatchHeroIntent(HeroIntent.UseItem(captured.ItemId));
                        else
                            EnterThrowAimingMode(captured);
                    }
                    : null;

                var bindText = captured.QuickSlottable ? (captured.BoundQuickSlot >= 0 ? $"改槽{captured.BoundQuickSlot + 1}" : "设快捷") : null;
                Action? bindAction = captured.QuickSlottable
                    ? () =>
                    {
                        modal.Close();
                        OpenQuickSlotPickerForItem(captured.ItemId, captured.DisplayNameZh);
                    }
                    : null;

                AddItemActionRow(
                    modal.Body,
                    captured.SpriteRect,
                    $"{captured.DisplayNameZh}{slotTag}",
                    captured.StatSummaryZh,
                    nameColor,
                    primaryText,
                    enabled: true,
                    onPrimary: () =>
                    {
                        modal.Close();
                        if (captured.Equippable)
                            DispatchHeroIntent(HeroIntent.Equip(captured.ItemId));
                        else if (captured.IsWand)
                            EnterWandAimingMode(captured);
                        else if (captured.DefaultThrowAction)
                            EnterThrowAimingMode(captured);
                        else if (captured.RequiresTargetToUse)
                            OpenScrollTargetPicker(captured);
                        else
                            DispatchHeroIntent(HeroIntent.UseItem(captured.ItemId));
                    },
                    secondaryText: bindText,
                    onSecondary: bindAction,
                    tertiaryText: extraBtnText,
                    onTertiary: extraAction,
                    dropAction: () =>
                    {
                        modal.Close();
                        DispatchHeroIntent(HeroIntent.Drop(captured.ItemId, 1));
                    });
            }
        }

        AddChild(modal);
    }

    private void AddEquippedRingRow(SpdChromeWindow modal, HeroSnapshot hero, ItemSnapshot? ring, int slotIndex)
    {
        if (ring is null)
        {
            modal.Body.AddChild(SpdUiAtlas.CreatePixelLabel($"  [戒指 {slotIndex + 1}] 空", 13, SpdUiAtlas.DimGrey));
            return;
        }

        var color = ring.Cursed ? new Color(1.0f, 0.42f, 0.42f, 1f) : new Color(0.68f, 0.90f, 1.0f, 1f);
        AddItemActionRow(
            modal.Body,
            ring.SpriteRect,
            $"[戒指 {slotIndex + 1}] {ring.DisplayNameZh}",
            ring.StatSummaryZh,
            color,
            "摘下",
            !ring.Cursed && hero.Backpack.Length < hero.BackpackCapacity,
            () =>
            {
                modal.Close();
                DispatchHeroIntent(HeroIntent.UnequipRing(slotIndex));
            });
    }

    private void OpenScrollTargetPicker(ItemSnapshot scroll)
    {
        if (_latestSnapshot?.Hero is not { } hero)
            return;

        var scrollId = scroll.DefinitionId;
        var candidates = CollectScrollTargetCandidates(hero, scroll);
        if (candidates.Count == 0)
        {
            var emptyHint = scrollId switch
            {
                ItemDefinitionId.ScrollUpgrade => "没有可强化的武器、护甲、法杖或戒指。",
                ItemDefinitionId.ScrollIdentify => "当前没有未鉴定的物品。",
                ItemDefinitionId.ScrollRemoveCurse => "当前没有可净化的装备、法杖或戒指。",
                ItemDefinitionId.ScrollTransmutation => "没有可嬗变的武器、法杖、戒指、药剂或卷轴。",
                _ => "没有可用的目标物品。"
            };
            AppendLocalHint(emptyHint);
            return;
        }

        var (windowTitle, promptText, actionLabel) = scrollId switch
        {
            ItemDefinitionId.ScrollUpgrade => ("升级卷轴 · 选择强化目标", "选择一件武器、护甲、法杖或戒指强化 +1（解除诅咒）：", "升级 +1"),
            ItemDefinitionId.ScrollIdentify => ("鉴定卷轴 · 选择待鉴定物品", "选择一件未鉴定物品揭示真实类型、等级与诅咒：", "鉴定"),
            ItemDefinitionId.ScrollRemoveCurse => ("祛邪卷轴 · 选择净化目标", "选择一件装备、法杖或戒指解除诅咒并削弱负面状态：", "祛邪"),
            ItemDefinitionId.ScrollTransmutation => ("嬗变卷轴 · 选择嬗变目标", "选择一件物品转化为同类别随机新物品（保留强化等级）：", "嬗变"),
            _ => ($"{scroll.DisplayNameZh} · 选择目标", "选择目标物品：", "使用")
        };

        var modal = SpdChromeWindow.Create(windowTitle, SpdIconType.Info, width: 580f, maxHeight: 420f);
        modal.Body.AddChild(SpdUiAtlas.CreatePixelLabel(promptText, 14, SpdUiAtlas.MutedGrey));

        foreach (var (prefix, target) in candidates)
        {
            var capturedTarget = target;
            AddItemActionRow(
                modal.Body,
                capturedTarget.SpriteRect,
                $"{prefix}{capturedTarget.DisplayNameZh}",
                capturedTarget.StatSummaryZh,
                SpdUiAtlas.TitleGold,
                actionLabel,
                enabled: true,
                onPrimary: () =>
                {
                    modal.Close();
                    DispatchHeroIntent(HeroIntent.UseItem(scroll.ItemId, capturedTarget.ItemId));
                });
        }

        AddChild(modal);
    }

    private static List<(string Prefix, ItemSnapshot Item)> CollectScrollTargetCandidates(HeroSnapshot hero, ItemSnapshot scroll)
    {
        var result = new List<(string Prefix, ItemSnapshot Item)>();
        bool Matches(ItemSnapshot candidate) => scroll.DefinitionId switch
        {
            ItemDefinitionId.ScrollUpgrade => candidate.Upgradable,
            ItemDefinitionId.ScrollIdentify => !candidate.Identified || !candidate.TypeIdentified,
            ItemDefinitionId.ScrollRemoveCurse => candidate.Upgradable || candidate.Cursed,
            ItemDefinitionId.ScrollTransmutation => candidate.Category is ItemCategory.Weapon or ItemCategory.Wand or ItemCategory.Ring or ItemCategory.Potion or ItemCategory.Scroll or ItemCategory.MissileWeapon,
            _ => false
        };

        if (hero.EquippedWeapon is { } ew && Matches(ew))
            result.Add(("[武器] ", ew));
        if (hero.EquippedArmor is { } ea && Matches(ea))
            result.Add(("[护甲] ", ea));
        if (hero.EquippedRing1 is { } r1 && Matches(r1))
            result.Add(("[戒指1] ", r1));
        if (hero.EquippedRing2 is { } r2 && Matches(r2))
            result.Add(("[戒指2] ", r2));

        foreach (var bp in hero.Backpack)
        {
            if (bp.ItemId == scroll.ItemId)
                continue;
            if (Matches(bp))
                result.Add(("[背包] ", bp));
        }

        return result;
    }

    private void OpenQuickSlotBinderModal(int slotIndex)
    {
        if (_latestSnapshot?.Hero is not { } hero)
            return;

        SpdUiAudio.PlayClick(this);
        CancelAutoWalk();
        var modal = SpdChromeWindow.Create($"快捷槽 {slotIndex + 1} · 绑定物品", SpdIconType.BackpackLarge, width: 580f, maxHeight: 440f);
        modal.Name = "QuickSlotBinderModal";

        var currentSlot = !hero.QuickSlots.IsDefaultOrEmpty && slotIndex < hero.QuickSlots.Length
            ? hero.QuickSlots[slotIndex]
            : null;
        var currentText = currentSlot is { Kind: not QuickSlotBindingKind.Empty }
            ? $"当前绑定：{currentSlot.DisplayNameZh}"
            : "当前状态：空槽位";
        modal.Body.AddChild(SpdUiAtlas.CreatePixelLabel($"{currentText}（绑定快捷槽不消耗游戏回合）", 14, SpdUiAtlas.TitleGold));

        if (currentSlot is { Kind: not QuickSlotBindingKind.Empty })
        {
            var clearBtn = SpdUiAtlas.CreateStyledButton("清空此快捷槽", SpdIconType.Close, SpdChromeType.RedButton, SpdUiAtlas.BodyWhite, fontSize: 15, chromeScale: 2);
            clearBtn.Name = "ClearQuickSlotButton";
            clearBtn.CustomMinimumSize = new Vector2(0f, 36f);
            clearBtn.Pressed += () =>
            {
                SpdUiAudio.PlayClick(this);
                modal.Close();
                DispatchHeroIntent(HeroIntent.ClearQuickSlot(slotIndex));
            };
            modal.Body.AddChild(clearBtn);
        }

        AddItemActionRow(
            modal.Body,
            ItemCatalog.Get(ItemDefinitionId.Waterskin).SpriteRect,
            $"水袋（{hero.DewCharges}/{hero.MaxDewCharges}）",
            "消耗露珠回复生命",
            SpdUiAtlas.BodyWhite,
            "绑定",
            enabled: true,
            onPrimary: () =>
            {
                modal.Close();
                DispatchHeroIntent(HeroIntent.BindQuickSlot(slotIndex, HeroIntent.WaterskinQuickSlotItemId));
            });

        var bindableItems = hero.Backpack.Where(i => i.QuickSlottable).ToList();
        if (bindableItems.Count == 0)
        {
            modal.Body.AddChild(SpdUiAtlas.CreatePixelLabel("背包中没有其他可绑定的消耗品、法杖或投掷武器。", 13, SpdUiAtlas.DimGrey));
        }
        else
        {
            foreach (var item in bindableItems)
            {
                var captured = item;
                var boundTag = captured.BoundQuickSlot >= 0 ? $" [当前槽{captured.BoundQuickSlot + 1}]" : string.Empty;
                AddItemActionRow(
                    modal.Body,
                    captured.SpriteRect,
                    $"{captured.DisplayNameZh}{boundTag}",
                    captured.StatSummaryZh,
                    SpdUiAtlas.BodyWhite,
                    $"绑定槽{slotIndex + 1}",
                    enabled: true,
                    onPrimary: () =>
                    {
                        modal.Close();
                        DispatchHeroIntent(HeroIntent.BindQuickSlot(slotIndex, captured.ItemId));
                    });
            }
        }

        AddChild(modal);
    }

    private void OpenQuickSlotPickerForItem(int itemId, string displayNameZh)
    {
        if (_latestSnapshot?.Hero is not { } hero)
            return;

        SpdUiAudio.PlayClick(this);
        var modal = SpdChromeWindow.Create($"为 {displayNameZh} 选择快捷槽", SpdIconType.BackpackSmall, width: 460f, maxHeight: 400f);
        modal.Body.AddChild(SpdUiAtlas.CreatePixelLabel("选择目标快捷槽（快捷键 1–7，0 回合消耗）：", 14, SpdUiAtlas.MutedGrey));

        for (var i = 0; i < HeroQuickSlotsState.SlotCount; i++)
        {
            var slotIdx = i;
            var current = !hero.QuickSlots.IsDefaultOrEmpty && slotIdx < hero.QuickSlots.Length
                ? hero.QuickSlots[slotIdx]
                : null;
            var occ = current is { Kind: not QuickSlotBindingKind.Empty } ? current.DisplayNameZh : "空";
            var btn = SpdUiAtlas.CreateStyledButton(
                $"快捷槽 {slotIdx + 1}  —  当前：{occ}",
                null,
                SpdChromeType.GreyButtonTr,
                current is { Kind: QuickSlotBindingKind.Empty } ? SpdUiAtlas.TitleGold : SpdUiAtlas.BodyWhite,
                fontSize: 15,
                chromeScale: 2);
            btn.Name = $"PickQuickSlot_{slotIdx + 1}";
            btn.CustomMinimumSize = new Vector2(0f, 38f);
            btn.Pressed += () =>
            {
                SpdUiAudio.PlayClick(this);
                modal.Close();
                DispatchHeroIntent(HeroIntent.BindQuickSlot(slotIdx, itemId));
            };
            modal.Body.AddChild(btn);
        }

        AddChild(modal);
    }

    private void AddItemActionRow(
        VBoxContainer parent,
        ItemSpriteRect spriteRect,
        string titleText,
        string descText,
        Color titleColor,
        string primaryText,
        bool enabled,
        Action onPrimary,
        string? secondaryText = null,
        Action? onSecondary = null,
        string? tertiaryText = null,
        Action? onTertiary = null,
        Action? dropAction = null)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);
        parent.AddChild(row);

        row.AddChild(new TextureRect
        {
            Texture = SpdUiAtlas.GetItemSprite(spriteRect),
            TextureFilter = TextureFilterEnum.Nearest,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(28f, 28f),
            SizeFlagsVertical = SizeFlags.ShrinkCenter
        });

        var info = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        info.AddChild(SpdUiAtlas.CreatePixelLabel(titleText, 14, titleColor));
        info.AddChild(SpdUiAtlas.CreatePixelLabel(descText, 11, SpdUiAtlas.MutedGrey));
        row.AddChild(info);

        var primaryBtn = SpdUiAtlas.CreateStyledButton(primaryText, null, SpdChromeType.GreyButtonTr, fontSize: 13, chromeScale: 2);
        primaryBtn.CustomMinimumSize = new Vector2(68f, 32f);
        primaryBtn.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        primaryBtn.Disabled = !enabled;
        primaryBtn.Pressed += () =>
        {
            SpdUiAudio.PlayClick(this);
            onPrimary();
        };
        row.AddChild(primaryBtn);

        if (!string.IsNullOrEmpty(tertiaryText) && onTertiary is not null)
        {
            var terBtn = SpdUiAtlas.CreateStyledButton(tertiaryText, null, SpdChromeType.GreyButtonTr, SpdUiAtlas.TitleGold, fontSize: 13, chromeScale: 2);
            terBtn.CustomMinimumSize = new Vector2(54f, 32f);
            terBtn.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            terBtn.Pressed += () =>
            {
                SpdUiAudio.PlayClick(this);
                onTertiary();
            };
            row.AddChild(terBtn);
        }

        if (!string.IsNullOrEmpty(secondaryText) && onSecondary is not null)
        {
            var secBtn = SpdUiAtlas.CreateStyledButton(secondaryText, null, SpdChromeType.GreyButtonTr, SpdUiAtlas.MutedGrey, fontSize: 13, chromeScale: 2);
            secBtn.CustomMinimumSize = new Vector2(60f, 32f);
            secBtn.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            secBtn.Pressed += () =>
            {
                SpdUiAudio.PlayClick(this);
                onSecondary();
            };
            row.AddChild(secBtn);
        }

        if (dropAction is not null)
        {
            var dropBtn = SpdUiAtlas.CreateStyledButton("丢", null, SpdChromeType.GreyButtonTr, new Color(0.85f, 0.58f, 0.58f, 1f), fontSize: 13, chromeScale: 2);
            dropBtn.CustomMinimumSize = new Vector2(36f, 32f);
            dropBtn.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            dropBtn.Pressed += () =>
            {
                SpdUiAudio.PlayClick(this);
                dropAction();
            };
            row.AddChild(dropBtn);
        }
    }
}
