using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.plants;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    // 复用模板的托管引用，避免反复打开物品窗时重新载入正在回收的资源。每次仍单独实例化节点。
    private static readonly Dictionary<string, PackedScene> ItemScenes = new();

    private static PackedScene ItemScene(string path)
    {
        if (!ItemScenes.TryGetValue(path, out var scene))
            ItemScenes[path] = scene = GD.Load<PackedScene>(path);
        return scene;
    }

    private Button? _hoverSlot;
    private double _hoverTime;
    private sealed record ItemAction(string Key, string Caption, Action Execute, bool Primary = false, bool Enabled = true);

    // HUD、物品菜单和目标选择按同一顺序解析中间的共享槽。
    private static ItemSnapshot?[] EquipmentSlots(HeroSnapshot hero) =>
        [hero.EquippedWeapon, hero.EquippedArmor, hero.EquippedArtifact1,
            hero.EquippedArtifact2 ?? hero.EquippedRing2, hero.EquippedRing1];

    private static ItemSnapshot? OwnedItem(HeroSnapshot hero, int id) =>
        EquipmentSlots(hero).FirstOrDefault(item => item?.ItemId == id)
        ?? hero.Backpack.FirstOrDefault(item => item.ItemId == id);

    private void BindSlot(Button slot)
    {
        slot.MouseEntered += () =>
        {
            HideItemHint();
            if (_itemIds.ContainsKey(slot)) _hoverSlot = slot;
        };
        slot.MouseExited += () => { if (_hoverSlot == slot) HideItemHint(); };
        BindHold(slot, () => OpenItem(slot, MouseButton.Left), () => HoldItem(slot), () =>
            _picker != null || _itemIds.TryGetValue(slot, out int id) && _latestSnapshot is { } snap &&
            (id == HeroIntent.WaterskinQuickSlotItemId || OwnedItem(snap.Hero, id) is { QuickSlottable: true }));
        slot.GuiInput += input =>
        {
            if (input is not InputEventMouseButton { ButtonIndex: MouseButton.Right or MouseButton.Middle, Pressed: true } mouse) return;
            slot.AcceptEvent();
            OpenItem(slot, mouse.ButtonIndex, slot.GetGlobalTransform() * mouse.Position);
        };
    }

    private readonly Dictionary<Button, string> _hudHints = new();

    private void SetHudHint(Button button, string text)
    {
        if (!_hudHints.ContainsKey(button))
        {
            button.MouseEntered += () => { HideItemHint(); _hoverSlot = button; };
            button.MouseExited += () => { if (_hoverSlot == button) HideItemHint(); };
            button.TooltipText = "";
        }
        _hudHints[button] = text;
    }

    private void HideItemHint()
    {
        _hoverSlot = null;
        _hoverTime = 0;
        if (IsInstanceValid(_itemHint))
            _itemHint!.Hide();
    }

    private void UpdateItemHint(double delta)
    {
        if (_hoverSlot is not { } slot || _latestSnapshot is not { } snapshot) return;
        bool item = _itemIds.TryGetValue(slot, out int id);
        if (!slot.IsVisibleInTree() || HasModalOpen() || !item && string.IsNullOrEmpty(_hudHints.GetValueOrDefault(slot)))
        {
            HideItemHint();
            return;
        }
        _hoverTime += delta;
        if (_hoverTime < .3) return;
        var hint = _hud.GetNode<Control>("ItemHint");
        string text = item ? ItemTitle(OwnedItem(snapshot.Hero, id), includeLevel: false) : _hudHints[slot];
        var caption = hint.GetNode<Label>("Caption");
        if (hint.Visible && caption.Text == text) return;
        caption.AddThemeFontOverride("font", MenuWidgets.Font);
        bool depth = slot == _depthButton;
        caption.AutowrapMode = depth ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off;
        if (depth)
        {
            // 先确定换行宽度，再让 PanelContainer 按新行数计算高度。
            caption.CustomMinimumSize = caption.Size = new Vector2(75, 0);
            caption.AddThemeConstantOverride("line_spacing", -2);
        }
        else
        {
            caption.CustomMinimumSize = Vector2.Zero;
            caption.RemoveThemeConstantOverride("line_spacing");
        }
        caption.Text = text;
        hint.Show();
        hint.ResetSize();
        var above = slot.GlobalPosition / _hud.Scale - new Vector2(0, hint.Size.Y + 1);
        if (above.Y < 0) above.Y = slot.GetGlobalRect().End.Y / _hud.Scale.Y + (depth ? -1 : 1);
        hint.Position = above.Clamp(Vector2.Zero, (_hud.Size - hint.Size).Max(Vector2.Zero)).Round();
    }

    internal static string ItemKey(string? definition) => definition switch
    {
        null or ItemDefinitionId.Waterskin => "items.waterskin",
        ItemDefinitionId.RosePetal => "items.artifacts.driedrose$petal",
        ItemDefinitionId.BlessedAnkh => "items.ankh",
        ItemDefinitionId.DoubleBomb => "items.bombs.bomb$doublebomb",
        ItemDefinitionId.BlandfruitChunks => "items.food.blandfruit$chunks",
        ItemDefinitionId.FishLeftover => "items.food.pasty$fishleftover",
        ItemDefinitionId.MagesStaff => "items.weapon.melee.magesstaff",
        string id when id.StartsWith("wand_", StringComparison.Ordinal) =>
            "items.wands.wandof" + id[(id.StartsWith("wand_of_", StringComparison.Ordinal) ? 8 : 5)..].Replace("_", ""),
        ItemDefinitionId.ThrowingStone => "items.weapon.missiles.throwingstone",
        ItemDefinitionId.ThrowingSpear => "items.weapon.missiles.throwingspear",
        ItemDefinitionId.WornShortsword => "items.weapon.melee.wornshortsword",
        ItemDefinitionId.ArmorCloth => "items.armor.clotharmor",
        ItemDefinitionId.BrokenSeal => "items.brokenseal",
        ItemDefinitionId.Ration => "items.food.food",
        ItemDefinitionId.Stylus => "items.stylus",
        ItemDefinitionId.Torch => "items.torch",
        ItemDefinitionId.Honeypot => "items.honeypot",
        ItemDefinitionId.ShatteredPot => "items.honeypot$shatteredpot",
        ItemDefinitionId.MysteryMeat => "items.food.mysterymeat",
        ItemDefinitionId.ChargrilledMeat => "items.food.chargrilledmeat",
        ItemDefinitionId.StewedMeat => "items.food.stewedmeat",
        _ => ""
    };

    private static string ItemName(string definition, string fallback) =>
        MenuWidgets.Table("items").GetValueOrDefault(ItemKey(definition) + ".name", fallback);

    // 图鉴按真实种类索引。未鉴定的外观不能用这个键查名或说明。
    private static string KnownItemKey(string id, ItemCategory category) =>
        category == ItemCategory.Spell && AlchemyItems.Elemental(id) ? "items.spells.summonelemental"
            : MenuLibrary.CatalogItemKey(id);

    private static string? HolidayFoodKey(string id) => id switch
    {
        ItemDefinitionId.LunarFish => "fish",
        ItemDefinitionId.ChocolateAmulet => "amulet",
        ItemDefinitionId.EasterEgg => "egg",
        ItemDefinitionId.RainbowPotion => "rainbow",
        ItemDefinitionId.ShatteredCake => "shattered",
        ItemDefinitionId.PumpkinPie => "pie",
        ItemDefinitionId.VanillaCake => "vanilla",
        ItemDefinitionId.CandyCane => "cane",
        ItemDefinitionId.SparklingPotion => "sparkling",
        _ => null
    };

    private static string ItemTitle(ItemSnapshot? item, bool includeLevel = true)
    {
        if (item is { EquipmentStats: not null, WandInfo: null }) return EquipmentTitle(item, includeLevel);
        if (item?.Category == ItemCategory.Artifact) return ArtifactTitle(item, includeLevel);
        if (item?.Category == ItemCategory.Food)
        {
            if (HolidayFoodKey(item.DefinitionId) is { } food) return MenuWidgets.T($"items.food.pasty.{food}_name");
            if (item.DefinitionId.StartsWith("blandfruit__", StringComparison.Ordinal))
                return MenuWidgets.T("items.food.blandfruit." + item.DefinitionId["blandfruit__".Length..]);
        }
        if (item != null && PlantCatalog.TryFromSeedDefinitionId(item.DefinitionId, out var plant))
            return MenuWidgets.T($"plants.{PlantCatalog.ToKindId(plant)}$seed.name");
        string key = item switch
        {
            null => ItemKey(null),
            { TypeIdentified: false } => "",
            _ => KnownItemKey(item.DefinitionId, item.Category)
        };
        if (!MenuWidgets.Table("items").TryGetValue(key + ".name", out string? title))
        {
            var name = AdventureText.Item(item?.DisplayNameZh.Split(" ×")[0] ?? "水袋");
            if (!includeLevel && item is { Identified: true, Level: not 0 })
            {
                string suffix = $" {item.Level:+0;-0}";
                if (name.EndsWith(suffix, StringComparison.Ordinal)) name = name[..^suffix.Length];
            }
            return name;
        }
        if (item is { DefinitionId: ItemDefinitionId.MagesStaff, WandInfo: { } imbued })
        {
            title = MenuWidgets.T(ItemKey(imbued.DefinitionId) + ".staff_name");
            if (item.Modifier is { } modifier)
                title = WeaponModifierRules.Prefix(modifier) + title;
        }
        if (includeLevel && item is { Identified: true, Level: not 0 }) title += $" {item.Level:+0;-0}";
        return title;
    }

    // WndInfoItem 的已知等级改变详情标题颜色。悬停提示和右键菜单只用名称。
    private static void TintItemTitle(Label title, int level)
    {
        if (level != 0) title.AddThemeColorOverride("font_color", new Color(level > 0 ? "44ff44" : "ff4444"));
    }

    // SPD 4.0.3 (0fbf411d), Wand.statsDesc、MagesStaff.info。词条参数与施法共用同一套数值规则。
    private static string WandStats(string id, int level, int cost, int maxHp)
    {
        var template = MenuWidgets.T(ItemKey(id) + ".stats_desc");
        switch (id)
        {
            case ItemDefinitionId.WandCorruption: return template;
            case ItemDefinitionId.WandCorrosion:
                return HeroEffectText.Format(template, WandAndRingRules.CorrosiveCloud(level).Strength);
            case ItemDefinitionId.WandWarding: return HeroEffectText.Format(template, 2 + level);
            case ItemDefinitionId.WandRegrowth: return HeroEffectText.Format(template, cost);
        }
        var (min, max) = WandAndRingRules.ComputeWandDamageRange(id, level, cost);
        if (id == ItemDefinitionId.WandFireblast)
            return HeroEffectText.Format(template, cost, min, max);
        if (id == ItemDefinitionId.WandTransfusion)
        {
            int hp = (int)MathF.Floor(maxHp * .05f + .5f);
            return HeroEffectText.Format(template, hp, hp + 3 * level, 5 + level, min, max);
        }
        return HeroEffectText.Format(template, min, max);
    }

    // 图鉴使用一根新法杖，角色的生命上限与专精仍取自当前对局。
    internal static string CatalogWandMarkup(DungeonPage? page, ItemDefinition def)
    {
        var hero = page?._latestSnapshot?.Hero;
        int cost = WandAndRingRules.ComputeWandChargesPerCast(def.Id, def.InitialCharges);
        return WandStats(def.Id, 0, cost, hero?.MaxHp ?? 20) + BattlemageNote(hero, ItemKey(def.Id));
    }

    private static string BattlemageNote(HeroSnapshot? hero, string key) =>
        hero?.Quests?.Subclass == "battlemage" ? "\n\n" + MenuWidgets.T(key + ".bmage_desc") : "";

    private static string WandMarkup(HeroSnapshot hero, ItemSnapshot item, WandInfoSnapshot wand)
    {
        const string staff = "items.weapon.melee.magesstaff.";
        const string common = "items.wands.wand.";
        var key = ItemKey(wand.DefinitionId);
        string text = WandStats(wand.DefinitionId, wand.Power, wand.ChargesPerCast, hero.MaxHp);
        if (wand.RegrowthRemaining is { } remaining)
            text += " " + HeroEffectText.Format(MenuWidgets.T(key + ".degradation"), remaining);
        if (item.DefinitionId == ItemDefinitionId.MagesStaff)
        {
            if (item.Cursed || WeaponModifierRules.IsCurse(item.Modifier)) text = MenuWidgets.T(staff + "cursed_wand");
            text = MenuWidgets.T(staff + "has_wand").Replace("%s", MenuWidgets.T(key + ".name")) + " " + text;
        }
        else
        {
            if (wand.ResinBonus > 0)
                text += "\n\n" + HeroEffectText.Format(MenuWidgets.T(common + (wand.ResinBonus == 1 ? "resin_one" : "resin_many")), wand.ResinBonus);
            if (item.Cursed) text += "\n\n" + MenuWidgets.T(common + "cursed");
            else if (!item.FullyIdentified && item.CursedKnown) text += "\n\n" + MenuWidgets.T(common + "not_cursed");
        }
        return text + BattlemageNote(hero, key);
    }

    // WndInfoItem 调用物品的 info()。背包、地面和炼金窗口共用玩家已知的数据。
    private static string ItemMarkup(DungeonViewSnapshot snapshot, ItemSnapshot? item, bool burning = false)
    {
        var hero = snapshot.Hero;
        if (item == null || item.Category == ItemCategory.Waterskin)
        {
            const string water = "items.waterskin.";
            string info = MenuWidgets.T(water + "desc") + "\n\n" +
                MenuWidgets.T(water + (hero.DewCharges == 0 ? "desc_water" : "desc_heal"));
            if (hero.DewCharges == hero.MaxDewCharges) info += "\n\n" + MenuWidgets.T(water + "desc_full");
            return info;
        }
        if (item.Category is ItemCategory.Ring or ItemCategory.Artifact or ItemCategory.Trinket)
            return AccessoryMarkup(hero, item);
        if (item.EquipmentStats != null)
        {
            string stats = EquipmentMarkup(hero, item);
            return item.WandInfo is { } imbued ? stats + "\n\n" + WandMarkup(hero, item, imbued) : stats;
        }
        string id = item.DefinitionId;
        if (PlantCatalog.TryFromSeedDefinitionId(id, out var plant))
            return MenuWidgets.T("plants.plant$seed.info").Replace("%s",
                MenuWidgets.T($"plants.{PlantCatalog.ToKindId(plant)}.desc"));
        if (!item.TypeIdentified) return UnknownDescription(item.Category, item.DescriptionZh);
        if (HolidayFoodKey(id) is { } food) return MenuWidgets.T($"items.food.pasty.{food}_desc");
        if (id.StartsWith("blandfruit__", StringComparison.Ordinal))
            return MenuWidgets.T("items.food.blandfruit.desc_cooked") + "\n\n" +
                MenuWidgets.T("items.food.blandfruit." + (FoodRules.DefaultThrow(id) ? "desc_throw" : "desc_eat"));

        string key = KnownItemKey(id, item.Category);
        string description = MenuWidgets.Table("items").GetValueOrDefault(key + ".desc", item.DescriptionZh);
        if (item.WandInfo is { } wand) return description + "\n\n" + WandMarkup(hero, item, wand);
        if (item.Category == ItemCategory.Bomb)
        {
            int depth = snapshot.Depth;
            return HeroEffectText.Format(description, 4 + depth, 12 + 3 * depth) + "\n\n" +
                MenuWidgets.T("items.bombs.bomb." + (burning ? "desc_burning" : "desc_fuse"));
        }
        if (AlchemyItems.Elemental(id))
        {
            string element = id switch
            {
                ItemDefinitionId.SummonElementalFire => "fire",
                ItemDefinitionId.SummonElementalFrost => "frost",
                ItemDefinitionId.SummonElementalShock => "shock",
                ItemDefinitionId.SummonElementalChaos => "chaos",
                _ => "newborn"
            };
            return description + "\n\n" + MenuWidgets.T(key + ".desc_" + element);
        }
        return id switch
        {
            ItemDefinitionId.StoneOfIntuition => description + "\n\n" +
                MenuWidgets.T(key + (item.IntuitionUsed ? ".break_warn" : ".break_info")),
            ItemDefinitionId.BlessedAnkh => MenuWidgets.T(key + ".desc_blessed"),
            ItemDefinitionId.BrokenSeal => description + SealDescription(hero, item),
            ItemDefinitionId.ElixirMight => HeroEffectText.Format(description, (int)MathF.Floor(4.5f + hero.MaxHp / 20f)),
            ItemDefinitionId.BeaconOfReturning when hero.Alchemy.Beacon is { } mark =>
                description + "\n\n" + HeroEffectText.Format(MenuWidgets.T(key + ".desc_set"), mark.Depth),
            ItemDefinitionId.Amulet => description + "\n\n" +
                MenuWidgets.T(key + (hero.Quests?.Amulet == AmuletStage.Ascending ? ".desc_ascent" : ".desc_origins")),
            _ => description
        };
    }

    private IEnumerable<ItemAction> ItemActions(HeroSnapshot hero, ItemSnapshot? item)
    {
        if (item == null)
        {
            if (hero.WaterskinLost) yield break;
            yield return new("Drop", MenuWidgets.T("items.item.ac_drop"), () => DispatchHeroIntent(HeroIntent.Drop(HeroIntent.WaterskinQuickSlotItemId)));
            yield return new("Throw", MenuWidgets.T("items.item.ac_throw"), () => EnterAimingMode(null, HeroIntentKind.ThrowItem));
            if (hero.DewCharges > 0)
                yield return new("Drink", MenuWidgets.T("items.waterskin.ac_drink"), () => DispatchHeroIntent(HeroIntent.Use(QuickItemKind.Waterskin)), true);
            yield break;
        }

        int id = item.ItemId;
        if (item.DefinitionId == ItemDefinitionId.EscapeCrystal && HasQuestChoices(id))
            yield return new("Quest", QuestCaption(item), () => OpenQuestChoice(item), true);
        if (item.DefinitionId is ItemDefinitionId.CorpseDust or ItemDefinitionId.EscapeCrystal ||
            item.DefinitionId == ItemDefinitionId.Amulet && hero.Quests?.Amulet == AmuletStage.Ascending) yield break;
        HeroIntent? remove = hero.EquippedWeapon?.ItemId == id ? HeroIntent.UnequipWeapon()
            : hero.EquippedArmor?.ItemId == id ? HeroIntent.UnequipArmor()
            : hero.EquippedRing1?.ItemId == id ? HeroIntent.UnequipRing(0)
            : hero.EquippedRing2?.ItemId == id ? HeroIntent.UnequipRing(1)
            : IsWornArtifact(hero, item) ? HeroIntent.UnequipArtifact(id) : null;
        bool movable = remove == null || !item.Cursed || item.Category == ItemCategory.Artifact && CanMoveArtifact(hero, item);
        if (item.DefinitionId != ItemDefinitionId.Pickaxe || _latestSnapshot?.FloorId is not { Branch: 1, Depth: >= 11 and <= 14 })
        {
            yield return new("Drop", MenuWidgets.T("items.item.ac_drop"), () => DispatchHeroIntent(HeroIntent.Drop(id, item.Quantity)), Enabled: movable);
            yield return new("Throw", MenuWidgets.T("items.item.ac_throw"), () => EnterThrowAimingMode(item), item.DefaultThrowAction && item.Category != ItemCategory.Bomb, movable);
        }
        if (remove is { } intent)
            yield return new("Unequip", MenuWidgets.T("items.equipableitem.ac_unequip"), () => DispatchHeroIntent(intent), Enabled: item.Category == ItemCategory.Artifact
                ? CanRemoveArtifact(hero, item) : movable && hero.UsedBackpackSlots < hero.BackpackCapacity);
        else if (item.Equippable)
            yield return new("Equip", MenuWidgets.T("items.equipableitem.ac_equip"), () => DispatchHeroIntent(HeroIntent.Equip(id)));
        else if (item.CanShoot)
            yield return new("Shoot", MenuWidgets.T("items.weapon.spiritbow.ac_shoot"), () => EnterBowAimingMode(item), true);
        else if (item.DefinitionId != ItemDefinitionId.MagesStaff && item.IsWand && (!item.CurChargeKnown || item.CurCharges > 0))
            yield return new("Zap", MenuWidgets.T("items.wands.wand.ac_zap"), () => EnterWandAimingMode(item), true);
        else if (item.Category == ItemCategory.Bomb && item.DefinitionId != ItemDefinitionId.DoubleBomb)
            yield return new("LightThrow", MenuWidgets.T("items.bombs.bomb.ac_lightthrow"), () => EnterAimingMode(item, HeroIntentKind.LightThrow), true);
        else if (item.DefinitionId == ItemDefinitionId.ShardOfOblivion)
            yield return new("Identify", MenuWidgets.T("items.trinkets.shardofoblivion.ac_identify"), () => OpenShardPicker(item));
        else if (item.DefinitionId == ItemDefinitionId.Stylus)
            yield return new("Inscribe", MenuWidgets.T("items.stylus.ac_inscribe"), () => OpenStylus(item), true);
        else if (item.DefinitionId == ItemDefinitionId.Ankh && !hero.WaterskinLost && hero.DewCharges == hero.MaxDewCharges)
            yield return new("Bless", MenuWidgets.T("items.ankh.ac_bless"), () => DispatchHeroIntent(HeroIntent.UseItem(id)));
        else if (item.DefinitionId is ItemDefinitionId.Torch or ItemDefinitionId.Honeypot)
            yield return new("Use", MenuWidgets.T(item.DefinitionId == ItemDefinitionId.Torch
                    ? "items.torch.ac_light" : "items.honeypot.ac_shatter"),
                () => DispatchHeroIntent(HeroIntent.UseItem(id)), item.DefinitionId == ItemDefinitionId.Torch);
        else if (RunestoneRules.Inventory(item.DefinitionId))
            yield return new("Use", MenuWidgets.T("items.stones.inventorystone.ac_use"), () => OpenStonePicker(item), true);
        else if (item.Category == ItemCategory.Seed)
            yield return new("Plant", MenuWidgets.T("plants.plant$seed.ac_plant"), () => DispatchHeroIntent(HeroIntent.UseItem(id)));
        else if (item.Category is ItemCategory.Food or ItemCategory.Potion or ItemCategory.Scroll)
        {
            string caption = MenuWidgets.T(item.Category switch
            {
                ItemCategory.Food => "items.food.food.ac_eat",
                ItemCategory.Potion => "items.potions.potion.ac_drink",
                _ => "items.scrolls.scroll.ac_read"
            });
            yield return new("Use", caption, () =>
            {
                if (item.RequiresTargetToUse) OpenScrollTargetPicker(item);
                else UseOrChoose(item);
            }, item.DefinitionId != ItemDefinitionId.Blandfruit && !item.DefaultThrowAction && !PotionHasChoice(item));
        }
        if (item.DefinitionId == ItemDefinitionId.MagesStaff)
        {
            yield return new("Imbue", MenuWidgets.T("items.weapon.melee.magesstaff.ac_imbue"), () => OpenStaffPicker(item));
            if (item.IsWand && item.CurCharges > 0)
                yield return new("Zap", MenuWidgets.T("items.wands.wand.ac_zap"), () => EnterWandAimingMode(item), true);
        }
        if (hero.HeroClassId == "duelist" && hero.EquippedWeapon?.ItemId == id && item.DefinitionId == ItemDefinitionId.Rapier)
            yield return new("Lunge", MenuWidgets.T("items.weapon.melee.rapier.ability_name"), () => BeginLunge(hero, item), true);
        if (item.Category == ItemCategory.Artifact)
            foreach (var action in ArtifactActions(hero, item)) yield return action;
        if (item.DefinitionId != ItemDefinitionId.KingsCrown && HasQuestChoices(id))
            yield return new("Quest", QuestCaption(item), () => OpenQuestChoice(item), item.DefinitionId != ItemDefinitionId.Amulet);
        if (item.Category == ItemCategory.Remains || item.DefinitionId == ItemDefinitionId.VaultBeacon)
            yield return new("Use", MenuWidgets.T(item.Category == ItemCategory.Remains ?
                "items.remains.remainsitem.ac_use" : "items.spells.spell.ac_cast"), () => DispatchHeroIntent(HeroIntent.UseItem(id)), true);
        foreach (var action in ClassArmorActions(hero, item)) yield return action;
        foreach (var action in ConversionActions(hero, item)) yield return action;
        foreach (var action in SealActions(hero, item)) yield return action;
        if (hero.Backpack.Contains(item))
        {
            if (item.ContainerId != 0)
                yield return new("Unpack", "移回背包", () => DispatchHeroIntent(HeroIntent.Transfer(id, 0)));
            foreach (var bag in hero.Backpack.Where(i => i.Category == ItemCategory.Bag && i.ItemId != item.ContainerId &&
                         HeroBelongingsState.Fits(i.DefinitionId, item.Category)))
                yield return new("Pack", "收纳", () => DispatchHeroIntent(HeroIntent.Transfer(id, bag.ItemId)));
        }
    }

    private void AddSnapshotChoice(SpdChromeWindow modal, DungeonViewSnapshot snapshot, string key, string text, Action? select, bool enabled = true, Action? hold = null)
    {
        var button = SpdUiAtlas.CreateStyledButton(text, null, SpdChromeType.GreyButtonTr, fontSize: 16, chromeScale: 2);
        button.Name = key;
        button.Disabled = !enabled;
        button.CustomMinimumSize = new Vector2(0, 44);
        if (hold != null)
        {
            var timer = new Godot.Timer { WaitTime = HoldSeconds, OneShot = true };
            button.AddChild(timer);
            button.ButtonDown += () => timer.Start();
            button.ButtonUp += timer.Stop;
            button.MouseExited += timer.Stop;
            var window = GetWindow();
            window.FocusExited += timer.Stop;
            button.TreeExiting += () => window.FocusExited -= timer.Stop;
            timer.Timeout += () =>
            {
                if (modal.IsQueuedForDeletion() || !modal.IsVisibleInTree() || !button.ButtonPressed ||
                    !ReferenceEquals(_latestSnapshot, snapshot)) return;
                MenuDisplay.HeldFeedback();
                modal.Close();
                hold();
            };
        }
        button.Pressed += () =>
        {
            if (modal.IsQueuedForDeletion()) return;
            modal.Close();
            if (ReferenceEquals(_latestSnapshot, snapshot)) select?.Invoke();
        };
        modal.Body.AddChild(button);
    }

    private void OpenWardDismissal(DungeonViewSnapshot snapshot, MobSnapshot ward)
    {
        const string key = "items.wands.wandofwarding$ward.dismiss_";
        var modal = SpdChromeWindow.Create(MenuWidgets.T(key + "title"), SpdIconType.Info, width: 440, maxHeight: 360);
        modal.Name = "WardDismissal";
        modal.Body.AddChild(SpdUiAtlas.CreatePixelRichText(MenuWidgets.T(key + "body"), 16));
        AddSnapshotChoice(modal, snapshot, "ConfirmDismissWard", MenuWidgets.T(key + "confirm"), () =>
            DispatchHeroIntent(HeroIntent.DismissWard(ward.ActorId, ward.Cell)));
        AddSnapshotChoice(modal, snapshot, "CancelDismissWard", MenuWidgets.T(key + "cancel"), null);
        AddChild(modal);
    }

    private void OpenStaffPicker(ItemSnapshot staff)
    {
        if (_latestSnapshot is not { } snapshot) return;
        const string key = "items.weapon.melee.magesstaff.";
        PreferPickerBag(snapshot.Hero, ItemDefinitionId.MagicalHolster);
        PickItem(snapshot, MenuWidgets.T(key + "prompt"), item => item?.Category == ItemCategory.Wand, wand =>
        {
            if (wand?.WandInfo is not { } source) return;
            var message = MenuWidgets.T(key + "imbue_desc");
            int staffLevel = staff.WandInfo?.BaseLevel ?? staff.Level;
            bool known = wand.FullyIdentified;
            long level = known ? WandAndRingRules.ImbuedLevel(staffLevel, source.BaseLevel) : staffLevel;
            message += "\n\n" + MenuWidgets.T(key + (known ? "imbue_level" : "imbue_unknown"))
                .Replace("%d", level.ToString());
            if (wand.Cursed || !wand.CursedKnown) message += "\n\n" + MenuWidgets.T(key + "imbue_cursed");
            if (staff.IsWand) message += "\n\n" + MenuWidgets.T(key + "imbue_lost");
            ShowItemOptions(snapshot, "StaffConfirm", MenuWidgets.T(ItemKey(source.DefinitionId) + ".name"), wand.SpriteRect, message,
                [new("ConfirmImbue", MenuWidgets.T(key + "yes"), () => DispatchHeroIntent(HeroIntent.Imbue(staff.ItemId, wand.ItemId))),
                 new("CancelImbue", MenuWidgets.T(key + "no"), () => { })]);
        });
    }

    // SPD 4.0.3 (0fbf411d), InventoryPane.InventoryPaneSlot. GPL-3.0-or-later.
    // Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
    private void OpenItem(Button slot, MouseButton button, Vector2? pointer = null)
    {
        HideItemHint();
        if (!CanAcceptMapInput() || slot.Disabled || !slot.IsVisibleInTree() ||
            _latestSnapshot is not { IsGameOver: false } snapshot || !_itemIds.TryGetValue(slot, out int id)) return;
        var hero = snapshot.Hero;
        var item = OwnedItem(hero, id);
        if (item == null && id != HeroIntent.WaterskinQuickSlotItemId) return;
        if (_picker != null)
        {
            if (button != MouseButton.Right) ChooseItem(snapshot, item);
            return;
        }
        if (_aimSlot == null && _aimEnemy != null && _sourceMarker != null)
        {
            if (button == MouseButton.Right) return;
            if (_aimingItemId == id && _sourceMarker.GetParent() == slot)
            {
                ConfirmAim();
                return;
            }
            if (button == MouseButton.Middle) return;
            CancelAimingMode();
        }
        else if (CancelSelection()) return;
        if (button == MouseButton.Middle && item?.Category == ItemCategory.Bag)
        {
            OpenQuickBag(item);
            return;
        }
        if (button == MouseButton.Middle &&
            ItemActions(hero, item).FirstOrDefault(action => action.Primary) is { } primary)
        {
            if (primary.Enabled)
            {
                primary.Execute();
                if (IsAimingMode) MarkAimSource(slot);
            }
            return;
        }
        ShowItemActions(snapshot, item, button == MouseButton.Right ? pointer : null);
    }

    private MenuLayer ShowItemActions(DungeonViewSnapshot snapshot, ItemSnapshot? item, Vector2? pointer = null,
        bool infoOnly = false, MenuLayer? parentBag = null)
    {
        var hero = snapshot.Hero;
        CancelAutoWalk();
        bool quick = pointer.HasValue;
        var layer = MenuLayer.Open(this, "ItemPopupLayer");
        layer.KeepEnemyInView = true;
        layer.DismissOnPointerExit = quick;
        string layout = quick ? "item_context" : "item_detail";
        var panel = ItemScene($"res://scenes/ui/panel/dungeon/{layout}.tscn").Instantiate<PanelContainer>();
        var icon = panel.GetNode<TextureRect>("Body/Header/Icon");
        icon.StretchMode = TextureRect.StretchModeEnum.KeepCentered;
        icon.Texture = item == null ? SpdUiAtlas.GetItemWaterskin() : SpdUiAtlas.GetItemSprite(item.SpriteRect);
        ItemIconEmitter.Bind(icon, item);
        var title = panel.GetNode<Label>("Body/Header/Title");
        title.Text = MenuWidgets.TitleCase(ItemTitle(item, includeLevel: !quick)) + (!quick && item is { Quantity: > 1 } ? $" x{item.Quantity}" : "");
        if (!quick && item is { Identified: true }) TintItemTitle(title, item.Level);
        var journal = panel.GetNode<TextureButton>("Body/Header/Journal");
        journal.Visible = !infoOnly;
        journal.Pressed += () => OpenNote(snapshot, hero.NoteFor(item), item, layer, parentBag);
        var description = panel.GetNodeOrNull<RichTextLabel>("Body/Description");
        if (description != null)
        {
            StyleItemDescription(description);
            description.Text = NotePrefix(hero.NoteFor(item)) + SpdUiAtlas.FormatSpdMarkupToBbcode(ItemMarkup(snapshot, item));
        }

        var actions = infoOnly ? Enumerable.Empty<ItemAction>() : ItemActions(hero, item);
        void RunAction(ItemAction action)
        {
            if (layer.IsQueuedForDeletion()) return;
            layer.Close();
            if (!ReferenceEquals(_latestSnapshot, snapshot)) return;
            parentBag?.Close();
            action.Execute();
            if (parentBag != null) AimWithoutSource();
            else if (IsAimingMode && item != null)
                MarkAimSource(_itemIds.FirstOrDefault(pair => pair.Value == item.ItemId).Key);
        }

        if (quick) actions = actions.OrderByDescending(a => a.Primary);
        // 收纳入口与日志并排，避免额外动作将底栏挤到第二行。
        else if (actions.FirstOrDefault(a => a.Key is "Pack" or "Unpack") is { } transfer)
        {
            var header = journal.GetParent<Control>();
            var move = MenuWidgets.Btn(header, "Action" + transfer.Key, "", 0, 0, 16, 16, () => RunAction(transfer), "");
            move.TooltipText = transfer.Caption;
            MenuWidgets.Art(move, transfer.Key == "Pack" && item?.Category is ItemCategory.Seed or ItemCategory.Runestone ? "seed_pouch" : "backpack", 0, 0, 16);
            header.MoveChild(move, journal.GetIndex());
            actions = actions.Where(a => a.Key != transfer.Key);
        }
        var rowTemplate = ItemScene("res://scenes/ui/component/dungeon/item_action_row.tscn");
        var buttonTemplate = ItemScene("res://scenes/ui/component/dungeon/item_action.tscn");
        foreach (var group in actions.Chunk(quick ? 1 : 3))
        {
            var row = rowTemplate.Instantiate<HBoxContainer>();
            panel.GetNode<VBoxContainer>("Body/Actions").AddChild(row);
            foreach (var action in group)
            {
                var button = buttonTemplate.Instantiate<Button>();
                button.Name = "Action" + action.Key;
                button.Text = action.Caption;
                button.Disabled = !action.Enabled;
                if (quick)
                {
                    button.CustomMinimumSize = new(0, 12);
                    button.AddThemeFontSizeOverride("font_size", 6);
                    button.AddThemeConstantOverride("outline_size", SpdTypography.Outline(6));
                }
                if (action.Primary)
                    foreach (string color in new[] { "font_color", "font_hover_color", "font_pressed_color" })
                        button.AddThemeColorOverride(color, SpdUiAtlas.TitleGold);
                button.Pressed += () => RunAction(action);
                row.AddChild(button);
            }
        }

        panel.MinimumSizeChanged += panel.ResetSize;
        layer.Mount(panel);
        float preferredWidth = description == null ? 0 : ItemDescriptionWidth(description);
        void Place()
        {
            if (description != null) FitDescription(layer.Surface.Size, panel, description, preferredWidth);
            var origin = pointer is { } mouse ? mouse / layer.Surface.Scale - Vector2.One * 3
                : _bench != null || parentBag != null || !_inventory.IsVisibleInTree() ? (layer.Surface.Size - panel.Size) / 2
                : layer.Surface.GetGlobalTransform().AffineInverse() * _inventory.GetGlobalRect().GetCenter() - panel.Size / 2;
            var margin = quick ? Vector2.Zero : Vector2.One * 3;
            panel.Position = origin.Clamp(margin, (layer.Surface.Size - panel.Size - margin).Max(margin)).Round();
        }
        panel.Resized += Place;
        layer.Resized += Place;
        Place();
        return layer;
    }

    private static void StyleItemDescription(RichTextLabel description)
    {
        description.AddThemeFontSizeOverride("normal_font_size", 6);
        if (MenuWidgets.Language is "zhs" or "zht")
        {
            description.HorizontalAlignment = HorizontalAlignment.Fill;
            description.AddThemeConstantOverride("line_separation", -2);
            description.JustificationFlags = TextServer.JustificationFlag.WordBound | TextServer.JustificationFlag.SkipLastLine;
        }
    }

    // WndInfoItem 的短说明用 120 逻辑像素，只有长文才逐档加宽。测量时去掉 BBCode 标记。
    private static float ItemDescriptionWidth(RichTextLabel description)
    {
        var font = description.GetThemeFont("normal_font");
        int size = description.GetThemeFontSize("normal_font_size");
        string text = description.GetParsedText();
        int width = 120;
        // 字体测量不含 RichTextLabel 的紧凑行距，长说明会因此过早加宽。
        int spacing = Math.Min(0, description.GetThemeConstant("line_separation"));
        float lineHeight = font.GetHeight(size);
        while (width < 220)
        {
            float height = font.GetMultilineStringSize(text, HorizontalAlignment.Left, width, size).Y;
            int gaps = Math.Max(0, Mathf.RoundToInt(height / lineHeight) - 1);
            if (height + gaps * spacing <= 100) break;
            width += 20;
        }
        return width;
    }

    // 物品、怪物和地形共用详情模板。仅说明区滚动，标题及动作行留在屏内。
    private static void FitDescription(Vector2 space, PanelContainer panel, RichTextLabel description, float? itemWidth = null)
    {
        var body = panel.GetNode<VBoxContainer>("Body");
        var frame = panel.GetThemeStylebox("panel").GetMinimumSize();
        float width = itemWidth is { } preferred
            ? Math.Min(space.X > space.Y ? preferred : 120, Math.Max(1, Mathf.Floor(space.X * .36f) - frame.X))
            : Math.Clamp(Mathf.Floor(space.X * .34f), 120, 176);
        panel.CustomMinimumSize = new(width + frame.X, 0);
        float reserved = frame.Y + body.GetNode<Control>("Header").GetCombinedMinimumSize().Y
            + body.GetNode<Control>("Actions").GetCombinedMinimumSize().Y
            + 2 * body.GetThemeConstant("separation");
        description.CustomMaximumSize = new(width, Math.Max(1, MenuWidgets.DetailHeight(space) - reserved));
    }
}
