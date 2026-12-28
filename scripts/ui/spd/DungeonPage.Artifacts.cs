/*
 * Shattered Pixel Dungeon 4.0.3, items/artifacts and sprites/GhostSprite,
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;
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
        var action = ArtifactActions(hero, item).FirstOrDefault(a => a.Primary || a.Key == "Prick");
        if (action is { Enabled: true }) action.Execute();
        else ShowItemActions(snapshot, item);
    }

    private IEnumerable<ItemAction> ArtifactActions(HeroSnapshot hero, ItemSnapshot item)
    {
        bool worn = IsWornArtifact(hero, item);
        bool magic = !hero.Buffs.Any(b => b.Kind == BuffKind.MagicImmune);
        string prefix = MenuLibrary.CatalogItemKey(item.DefinitionId) + ".";
        string Text(string key) => MenuWidgets.T(prefix + key);
        int id = item.ItemId;
        if (item.DefinitionId == DriedRose)
        {
            if (!hero.GhostQuestCompleted) yield break;
            if (item.HasGhost)
                yield return new("Direct", Text("ac_direct"), () => AimArtifact(item, ArtifactAction.Direct,
                    MenuWidgets.T("items.artifacts.driedrose$ghosthero.direct_prompt")), true);
            else if (worn && magic && !item.Cursed && item.CurCharges == item.MaxCharges)
                yield return new("Summon", Text("ac_summon"), () => DispatchHeroIntent(HeroIntent.Artifact(id, ArtifactAction.Summon)), true);
            if (item.Identified && !item.Cursed)
                yield return new("Outfit", Text("ac_outfit"), () => OpenArtifactPicker(item, ArtifactAction.Outfit));
            yield break;
        }
        if (!worn || !magic) yield break;

        bool charged = item.CurCharges > 0;
        bool active = item.Artifact?.Active == true;
        bool canGrow = item.Level < ArtifactRules.LevelCap(item.DefinitionId);
        if (item.DefinitionId == HornOfPlenty)
        {
            if (charged)
            {
                yield return new("Snack", Text("ac_snack"), () => DispatchHeroIntent(HeroIntent.Artifact(id, ArtifactAction.Snack)), true);
                yield return new("Eat", Text("ac_eat"), () => DispatchHeroIntent(HeroIntent.Artifact(id, ArtifactAction.Eat)));
            }
            if (!item.Cursed && canGrow)
                yield return new("Store", Text("ac_store"), () => OpenArtifactPicker(item, ArtifactAction.Store));
            yield break;
        }
        if (item.Cursed) yield break;
        switch (item.DefinitionId)
        {
            case AlchemistsToolkit:
                yield return new("Brew", Text("ac_brew"), () =>
                {
                    if (item.Artifact is { Timer: > 0 }) AppendLocalHint(Text("not_ready"));
                    else DispatchHeroIntent(HeroIntent.Artifact(id, ArtifactAction.Brew));
                }, true);
                if (canGrow) yield return new("Energize", Text("ac_energize"), () => OpenArtifactChoice(item));
                break;
            case ChaliceOfBlood when canGrow && !hero.Buffs.Any(b => b.Kind == BuffKind.Invulnerability):
                yield return new("Prick", Text("ac_prick"), () => OpenArtifactChoice(item));
                break;
            case CloakOfShadows when active || charged:
                yield return new("Stealth", Text("ac_stealth"), () => DispatchHeroIntent(HeroIntent.Artifact(id, ArtifactAction.Stealth)), true);
                break;
            case EtherealChains when charged:
                yield return new("Chains", Text("ac_cast"), () => AimArtifact(item, ArtifactAction.Chains, Text("prompt")), true);
                break;
            case HolyTome:
                yield return new("Cast", Text("ac_cast"), () => OpenArtifactChoice(item), true);
                break;
            case MasterThievesArmband when charged:
                yield return new("Steal", Text("ac_steal"), () => AimArtifact(item, ArtifactAction.Steal, Text("prompt")), true);
                break;
            case SandalsOfNature:
                yield return new("Feed", Text("ac_feed"), () => OpenArtifactPicker(item, ArtifactAction.Feed));
                if (item.Artifact?.Seed is { } seed && item.CurCharges >= ArtifactRules.RootCost(seed))
                    yield return new("Root", Text("ac_root"), () => AimArtifact(item, ArtifactAction.Root, Text("prompt_target")), true);
                break;
            case SkeletonKey:
                yield return new("Insert", Text("ac_insert"), () => AimArtifact(item, ArtifactAction.Insert, Text("prompt")), true);
                break;
            case TalismanOfForesight:
                yield return new("Scry", Text("ac_scry"), () =>
                {
                    if (item.CurCharges < 5) AppendLocalHint(Text("low_charge"));
                    else AimArtifact(item, ArtifactAction.Scry, Text("prompt"));
                }, true);
                break;
            case TimekeepersHourglass when active || charged:
                yield return new("Activate", Text("ac_activate"), () =>
                {
                    if (active) DispatchHeroIntent(HeroIntent.Artifact(id, ArtifactAction.Freeze));
                    else OpenArtifactChoice(item);
                }, true);
                break;
            case UnstableSpellbook:
                if (charged)
                    yield return new("Read", Text("ac_read"), () =>
                    {
                        if (hero.Buffs.Any(b => b.Kind == BuffKind.Blindness)) AppendLocalHint(Text("blinded"));
                        else DispatchHeroIntent(HeroIntent.Artifact(id, ArtifactAction.Read));
                    }, true);
                if (canGrow) yield return new("Add", Text("ac_add"), () => OpenArtifactPicker(item, ArtifactAction.Add));
                break;
        }
    }

    private void AimArtifact(ItemSnapshot item, ArtifactAction action, string prompt)
    {
        CancelAutoWalk();
        _artifactAim = action;
        _aimingItemId = item.ItemId;
        _aimingAction = HeroIntentKind.UseArtifact;
        _aimingCollisionFlags = BallisticaFlags.StopTarget;
        _aimBannerLabel.Text = prompt;
        _aimBannerPanel.Visible = true;
        _dungeonCanvas.SetAimingMode(true, _aimingCollisionFlags,
            directional: action == ArtifactAction.Scry);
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
        if (spell != ArtifactAction.GuidingLight)
        {
            DispatchHeroIntent(HeroIntent.Artifact(item.ItemId, spell));
            return;
        }

        // 神导之光从法术窗开启选格，但黄框和二次确认属于圣典所在的快捷格。
        CancelAutoWalk();
        EndExamine();
        CancelAimingMode();
        _artifactAim = spell;
        _aimingItemId = item.ItemId;
        _aimingAction = HeroIntentKind.UseArtifact;
        _aimingCollisionFlags = BallisticaFlags.MagicBolt;
        _dungeonCanvas.SetAimingMode(true, _aimingCollisionFlags, directional: true);
        if (item.BoundQuickSlot >= 0)
        {
            ShowAimTarget(item);
            MarkAimSource(_quickSlotButtons[item.BoundQuickSlot], item.BoundQuickSlot);
        }
        else
        {
            RefreshAimPrompt();
            _throwPrompt.Show();
            LayoutMapOverlay();
        }
    }

    private static ItemSnapshot? QuickTome(HeroSnapshot hero)
    {
        var tome = hero.EquippedArtifact1?.DefinitionId == HolyTome ? hero.EquippedArtifact1 : hero.EquippedArtifact2;
        return tome is { DefinitionId: HolyTome, Artifact: { } state } && ArtifactState.IsTomeSpell(state.QuickSpell)
            ? tome : null;
    }

    private bool TryQuickAction()
    {
        if (!CanUseTag(_actionTag) || _latestSnapshot is not { } snap || QuickTome(snap.Hero) is not { } tome ||
            tome.Cursed || snap.Hero.Buffs.Any(b => b.Kind == BuffKind.MagicImmune)) return false;
        if (IsAimingMode) ConfirmAim();
        else CastTomeSpell(tome, tome.Artifact!.QuickSpell);
        return true;
    }

    private void OpenArtifactChoice(ItemSnapshot item)
    {
        if (_latestSnapshot is not { } snapshot) return;
        CancelAutoWalk();
        var hero = snapshot.Hero;
        var options = new List<ItemOption>();
        string message;
        string? cancel = null;
        void Offer(ArtifactAction action, string caption, int option = 0) =>
            options.Add(new($"Choose{action}{option}", caption,
                () => DispatchHeroIntent(HeroIntent.Artifact(item.ItemId, action, option: option)),
                Icon: action == ArtifactAction.Energize ? new ItemSpriteRect(48, 16, 16, 16) : null));

        switch (item.DefinitionId)
        {
            case ChaliceOfBlood:
                var (min, max) = ArtifactRules.PrickRange(item.Level);
                // 原版以当前生命与护盾计算致死概率，说明中不预扣防御和伤害减免。
                float lethal = Math.Clamp((max + 1 - hero.Hp - hero.Vitals.Shield) / (float)(max + 1 - min), 0, 1);
                float chance = lethal < .5f ? 2 * lethal * lethal : 1 - 2 * (1 - lethal) * (1 - lethal);
                message = HeroEffectText.Format(MenuWidgets.T("items.artifacts.chaliceofblood.prick_warn"),
                    min.ToString(), max.ToString(), AccessoryNumber(100 * chance));
                Offer(ArtifactAction.Prick, MenuWidgets.T("items.artifacts.chaliceofblood.yes"), 1);
                cancel = MenuWidgets.T("items.artifacts.chaliceofblood.no");
                break;
            case AlchemistsToolkit:
                const string kit = "items.artifacts.alchemiststoolkit.";
                int levels = Math.Min(ArtifactRules.LevelCap(item.DefinitionId) - item.Level, hero.AlchemyEnergy / 6);
                if (levels < 1)
                {
                    AppendLocalHint(MenuWidgets.T(kit + "need_energy"));
                    return;
                }
                message = MenuWidgets.T(kit + "energize_desc");
                Offer(ArtifactAction.Energize, MenuWidgets.T(kit + "energize_1"), 1);
                if (levels > 1) Offer(ArtifactAction.Energize,
                    HeroEffectText.Format(MenuWidgets.T(kit + "energize_all"), levels * 6, levels), levels);
                break;
            case TimekeepersHourglass:
                const string glass = "items.artifacts.timekeepershourglass.";
                message = MenuWidgets.T(glass + "prompt");
                Offer(ArtifactAction.Stasis, MenuWidgets.T(glass + "stasis"));
                Offer(ArtifactAction.Freeze, MenuWidgets.T(glass + "freeze"));
                break;
            case HolyTome:
                OpenTome(snapshot, item);
                return;
            default:
                return;
        }
        if (cancel != null) options.Add(new("CancelArtifact", cancel, () => { }));
        ShowItemOptions(snapshot, "ArtifactChoice", MenuWidgets.TitleCase(ArtifactTitle(item, false)), item.SpriteRect, message, options);
    }

    // WndClericSpells。施法与信息模式共用一组图标，长按只改变快捷施法绑定。
    private void OpenTome(DungeonViewSnapshot snapshot, ItemSnapshot item, bool info = false)
    {
        const string key = "windows.wndclericspells.";
        var layer = MenuLayer.Open(this, "ArtifactChoice");
        var panel = InventoryDialog(layer, 132, 66);
        if (info) Art(panel, "info", 6, 6, 16);
        else InventoryIcon(panel, item.SpriteRect, 6, 6);
        Text(panel, TitleCase(T(key + (info ? "info_title" : "cast_title"))), 25, 6, 82, 16, 9,
            SpdUiAtlas.TitleGold, HorizontalAlignment.Left).Name = "ItemTitle";
        bool Current() => ReferenceEquals(_latestSnapshot, snapshot) && HasActiveViewSession &&
            !HasPendingIntentRequest && layer.IsVisibleInTree() && MenuLayer.IsTop(layer);
        var toggle = Btn(panel, "ToggleSpellInfo", "", 110, 6, 16, 16, () =>
        {
            if (!Current()) return;
            layer.Close();
            OpenTome(snapshot, item, !info);
        }, "");
        if (info) InventoryIcon(toggle, item.SpriteRect, 0, 0);
        else Art(toggle, "info", 0, 0, 16);
        string help = info ? "info_desc" : OS.HasFeature("android") || OS.HasFeature("ios") ? "cast_desc_mobile" : "cast_desc_desktop";
        var message = Rich(panel, T(key + help));
        message.Position = new(6, 25);
        message.Size = new(120, 1);
        var row = Put(panel, new Control(), 6, 40, 120, 20);
        void Layout()
        {
            float y = 28 + message.GetContentHeight();
            row.Position = new(6, y);
            panel.Size = new(132, y + 26);
        }
        message.MinimumSizeChanged += Layout;
        Layout();

        Spell(ArtifactAction.GuidingLight, "ChooseGuidingLight", "guiding_light", 26);
        Spell(ArtifactAction.HolyWeapon, "ChooseHolyWeapon0", "holy_weapon", 50);
        Spell(ArtifactAction.HolyWard, "ChooseHolyWard0", "holy_ward", 74);
        void Spell(ArtifactAction spell, string name, string icon, int x)
        {
            var button = Btn(row, name, "", x, 0, 20, 20, () => { }, "toast");
            var image = Art(button, "hero_icons/" + icon, 2, 2, 16);
            int cost = ArtifactState.SpellCost(spell);
            string spellKey = $"actors.hero.spells.{spell.ToString().ToLowerInvariant()}.";
            string charge = HeroEffectText.Format(T("actors.hero.spells.clericspell.charge_cost"), cost);
            button.TooltipText = TitleCase(SpellName(spell)) + "\n" + T(spellKey + "short_desc") + " " + charge;
            if (item.CurCharges < cost) image.Modulate = new Color(Colors.White, .3f);
            void Choose(bool bind)
            {
                if (!Current()) return;
                layer.Close();
                if (bind) DispatchHeroIntent(HeroIntent.Artifact(item.ItemId, ArtifactAction.BindQuickSpell, option: (int)spell));
                else CastTomeSpell(item, spell);
            }
            void Describe()
            {
                if (!Current()) return;
                string desc = T(spellKey + "desc") + "\n\n" + charge;
                MenuLayer.Open(this, "SpellInfo").Detail(TitleCase(SpellName(spell)), "hero_icons/" + icon, desc);
            }
            BindHold(button, () => { if (info) Describe(); else Choose(false); }, () => Choose(true), owner: layer);
            button.GuiInput += input =>
            {
                if (input is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } || !Current()) return;
                button.AcceptEvent();
                var menu = MenuLayer.Open(this, "SpellMenu");
                menu.DismissOnPointerExit = true;
                var context = InspectPanel(true, TitleCase(SpellName(spell)), image.Texture, null);
                void Option(string id, Action action)
                {
                    var option = ItemScene("res://scenes/ui/component/dungeon/item_action.tscn").Instantiate<Button>();
                    option.Name = "Spell_" + id;
                    option.Text = T(key + id);
                    option.CustomMinimumSize = new(0, 12);
                    option.AddThemeFontSizeOverride("font_size", 6);
                    option.AddThemeConstantOverride("outline_size", SpdTypography.Outline(6));
                    option.Pressed += () => { menu.Close(); action(); };
                    context.GetNode<VBoxContainer>("Body/Actions").AddChild(option);
                }
                Option("cast", () => Choose(false));
                Option("info", Describe);
                Option("quick_cast", () => Choose(true));
                MountInspectPanel(menu, context, GetLocalMousePosition());
            };
        }
    }

    private void OpenArtifactPicker(ItemSnapshot item, ArtifactAction action)
    {
        if (_latestSnapshot is not { } snapshot || item.Artifact is not { } state) return;
        if (action == ArtifactAction.Outfit)
        {
            OpenGhostOutfit(snapshot, item);
            return;
        }

        string[] pages = state.Pages?.Split(',', StringSplitOptions.RemoveEmptyEntries).Take(2).ToArray() ?? [];
        bool Matches(ItemSnapshot? candidate) => candidate != null && snapshot.Hero.Backpack.Contains(candidate) &&
            action switch
            {
                ArtifactAction.Store => ArtifactRules.CanStore(candidate.DefinitionId),
                ArtifactAction.Feed => ArtifactRules.CanFeed(state, item.Level, candidate.DefinitionId),
                ArtifactAction.Add => candidate.TypeIdentified && pages.Contains(candidate.DefinitionId),
                _ => false
            };
        string title = action switch
        {
            ArtifactAction.Store => "hornofplenty",
            ArtifactAction.Feed => "sandalsofnature",
            ArtifactAction.Add => "unstablespellbook",
            _ => throw new InvalidOperationException("Unsupported artifact selection.")
        };
        if (action == ArtifactAction.Feed) PreferPickerBag(snapshot.Hero, VelvetPouch);
        if (action == ArtifactAction.Add) PreferPickerBag(snapshot.Hero, ScrollHolder);
        PickItem(snapshot, MenuWidgets.T($"items.artifacts.{title}.prompt"), Matches,
            target => DispatchHeroIntent(HeroIntent.Artifact(item.ItemId, action, target!.ItemId)),
            mainBag: action == ArtifactAction.Store);
    }

    private void OpenGhostOutfit(DungeonViewSnapshot snapshot, ItemSnapshot rose)
    {
        const string key = "items.artifacts.driedrose$wndghosthero.";
        ItemOption Slot(bool weapon)
        {
            string slot = weapon ? "Weapon" : "Armor";
            var equipped = weapon ? rose.GhostWeapon : rose.GhostArmor;
            if (equipped != null)
                return new("Reclaim" + slot, MenuWidgets.Local("取回 ", "取回 ", "Retrieve ") + AdventureText.Item(equipped),
                    () => DispatchHeroIntent(HeroIntent.Artifact(rose.ItemId, ArtifactAction.Outfit, option: weapon ? 0 : 1)));

            var prompt = MenuWidgets.T(key + (weapon ? "weapon_prompt" : "armor_prompt"));
            var category = weapon ? ItemCategory.Weapon : ItemCategory.Armor;
            return new("Select" + slot, prompt, () => PickItem(snapshot, prompt,
                target => target is { CanOutfitGhost: true } && target.Category == category,
                target => DispatchHeroIntent(HeroIntent.Artifact(rose.ItemId, ArtifactAction.Outfit, target!.ItemId)),
                () => OpenGhostOutfit(snapshot, rose), mainBag: true));
        }
        ShowItemOptions(snapshot, "ArtifactPicker", MenuWidgets.T(key + "title"), rose.SpriteRect,
            HeroEffectText.Format(MenuWidgets.T(key + "desc"), GhostEquipmentRules.Strength(rose.Level)),
            [Slot(true), Slot(false), new("CancelArtifact", MenuWidgets.Local("取消", "取消", "Cancel"), () => { })]);
    }

    private void OpenToolkit(DungeonViewSnapshot snapshot)
    {
        if (OwnedItem(snapshot.Hero, snapshot.Hero.ToolkitId)?.DefinitionId != AlchemistsToolkit)
            throw new InvalidOperationException("Toolkit snapshot is missing its source.");
        OpenAlchemy(snapshot, -1);
    }
}
