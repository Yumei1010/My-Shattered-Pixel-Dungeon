// SPD 4.0.3 (0fbf411d), WndUpgrade, items/wands/*.upgradeStat, InventoryScroll.WndConfirmCancel. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private sealed record UpgradeReturn(long Session, RequestId Request, int Target, int Source, int? RemainingCrystals = null);
    private UpgradeReturn? _upgradeReturn;

    private Panel InventoryDialog(MenuLayer layer, int width, int height, bool centerOnScreen = false)
    {
        var panel = Box(layer.Surface, "window", 0, 0, width, height);
        layer.Mount(panel);
        void Place()
        {
            var surface = layer.Surface;
            var center = !centerOnScreen && _inventory.IsVisibleInTree()
                ? surface.GetGlobalTransform().AffineInverse() * _inventory.GetGlobalRect().GetCenter() : surface.Size / 2;
            var margin = Vector2.One * 3;
            panel.Position = (center - panel.Size / 2).Clamp(margin, (surface.Size - panel.Size - margin).Max(margin)).Round();
        }
        panel.Resized += Place;
        layer.Resized += Place;
        Place();
        return panel;
    }

    private static TextureRect InventoryIcon(Control panel, ItemSpriteRect rect, float x, float y)
    {
        var icon = Art(panel, "backpack", x, y, 16);
        icon.StretchMode = TextureRect.StretchModeEnum.KeepCentered;
        icon.Texture = SpdUiAtlas.GetItemSprite(rect);
        return icon;
    }

    private void ConfirmDiscard(DungeonViewSnapshot snap, PendingScroll reading)
    {
        var def = ItemCatalog.Get(reading.DefinitionId);
        const string key = "items.scrolls.inventoryscroll.";
        bool enchant = reading.DefinitionId == ItemDefinitionId.ScrollEnchantment && !reading.Options.IsEmpty;
        const string enchantKey = "items.scrolls.exotic.scrollofenchantment.cancel_warn";
        var warning = reading.FromResin ? "放弃本次免费蜕变？不会额外消耗回合。"
            : reading.FromBook ? "魔典已经消耗充能。放弃效果将消耗阅读时间。"
            : reading.FromSpell ? "法术已经消耗。放弃效果将消耗阅读时间。"
            : enchant ? T(enchantKey)
            : T(key + "warning");
        ShowItemOptions(snap, "ScrollDiscardConfirm", def.NameZh,
            OwnedItem(snap.Hero, reading.ItemId)?.SpriteRect ?? def.SpriteRect, warning,
            [new("DiscardScroll", reading.FromResin ? MenuWidgets.Local("放弃免费蜕变", "放棄免費蛻變", "Skip free metamorphosis") : T(enchant ? enchantKey + "_yes" : key + "yes"), () => DispatchHeroIntent(HeroIntent.ReadScroll(reading.ItemId, pending: true, discard: true))),
             new("KeepChoosing", T(enchant ? enchantKey + "_no" : key + "no"), () => OpenScrollChoice(reading.ItemId, reading.DefinitionId, reading))],
            requireChoice: true);
    }

    private bool TryResumeUpgrade(DungeonViewSnapshot snap)
    {
        var next = _upgradeReturn;
        _upgradeReturn = null;
        if (next == null || snap.IsGameOver || snap.Hero.PendingScroll != null || next.Session != ViewSessionToken ||
            _cueRequest != next.Request || OwnedItem(snap.Hero, next.Source) is not { } source) return false;
        // 炼金菱晶只在本次转化实际扣除一枚后回到选物。原目标可能已整堆消失。
        if (next.RemainingCrystals is { } left)
        {
            if (source.DefinitionId != Alchemize || source.Quantity != left) return false;
            OpenConversion(source);
            return true;
        }
        if (source.DefinitionId is not (ScrollUpgrade or MagicalInfusion) ||
            OwnedItem(snap.Hero, next.Target) is not { Upgradable: true } target) return false;
        PreviewUpgrade(snap, next.Source, target, null);
        return true;
    }

    private static string UpgradeRange(int min, int max) => Language == "eng" ? $"{min}-{max}" : $"{min}~{max}";

    // 升级对比只按装备等级计算，不计当前魔力强化、已消耗充能或再生次数。
    private static string[] WandUpgradeStats(HeroSnapshot hero, string id, int level)
    {
        string Damage(int charges = 1)
        {
            var (min, max) = WandAndRingRules.ComputeWandDamageRange(id, level, charges);
            return UpgradeRange(min, max);
        }
        static string DecimalValue(float value) => value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        return id switch
        {
            WandBlastWave => [Damage(), (3 + level).ToString()],
            WandCorrosion => [(level + 2).ToString(), DecimalValue(1 + .2f * level) + "x"],
            WandCorruption => [DecimalValue(3 + level / 3f), (6 + 3 * level).ToString()],
            WandDisintegration => [Damage(), WandAndRingRules.ComputeDisintegrationRange(level).ToString()],
            WandFireblast => [Damage(), Damage(2), Damage(3)],
            WandFrost => [Damage(), (2 + level).ToString()],
            WandLivingEarth => [Damage(), (16 + 8 * level).ToString(), UpgradeRange(level, 3 + 3 * level)],
            WandPrismaticLight => [Damage(), $"{MathF.Round(100 * (1 - 3f / (5 + level)))}%", (10 + 5 * level).ToString()],
            WandRegrowth => [DecimalValue(3 + (2 + level) / 3f),
                level >= 10 ? "∞" : RegrowthUsage.Limit(hero.Level, level).ToString()],
            WandTransfusion => [((int)MathF.Floor(hero.MaxHp * .05f + .5f) + 3 * level).ToString(),
                (5 + level).ToString(), Damage()],
            WandWarding => [Damage(), (level + 2).ToString()],
            _ => [Damage()]
        };
    }

    private void PreviewUpgrade(DungeonViewSnapshot snap, int source, ItemSnapshot target, PendingScroll? reading)
    {
        var layer = MenuLayer.Open(this, "UpgradePreview");
        const string key = "windows.wndupgrade.";
        var def = ItemCatalog.Get(target.DefinitionId);
        bool paid = reading != null;
        var infusion = !paid && OwnedItem(snap.Hero, source) is { DefinitionId: MagicalInfusion } spell ? spell : null;
        var supply = infusion ?? snap.Hero.Backpack.FirstOrDefault(i => i.DefinitionId == ScrollUpgrade);
        int left = (paid ? 1 : 0) + (supply?.Quantity ?? 0);
        var wand = target.WandInfo;
        bool staff = target.DefinitionId == MagesStaff;
        bool resin = target.Category == ItemCategory.Wand && wand is { ResinBonus: > 0 };
        int current = target.FullyIdentified ? target.Level : 0;
        int next = current + (resin ? 0 : 1);
        if (wand != null && target.Bonuses.CurseInfused && wand.BaseLevel % 6 == 5) next++;
        var panel = InventoryDialog(layer, 132, 96);
        var sprite = infusion?.SpriteRect ?? ItemCatalog.Get(ScrollUpgrade).SpriteRect;
        InventoryIcon(panel, sprite, 5, 5);
        Text(panel, T(key + "title"), 23, 5, 103, 16, 9, SpdUiAtlas.TitleGold, HorizontalAlignment.Left);
        string message = T(key + "desc");
        if (left > 1) message += "\n" + HeroEffectText.Format(T(key + "remaining"), left);
        var viewport = Put(panel, new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.ShowNever
        }, 6, 22, 120, 48);
        var rows = Rows(viewport);
        Rich(rows, message);
        var icons = Row(rows, 20);
        var tileColor = InventoryBackground(target, equipped: false);
        for (int i = 0; i < 2; i++)
        {
            int level = i == 0 ? current : next;
            var tile = new ColorRect { Position = new(66 + i * 30, 1), Size = new(18, 18), Color = tileColor,
                MouseFilter = Control.MouseFilterEnum.Ignore };
            icons.AddChild(tile);
            InventoryIcon(tile, target.SpriteRect, 1, 1);
            var color = !target.FullyIdentified && i == 0 ? Colors.White :
                new Color(target.Bonuses.CurseInfused ? "8800ff" : "44ff44");
            var badge = Text(tile, target.FullyIdentified ? (level == 0 ? "" : level.ToString("+0;-0")) : (i == 0 ? "?" : "+1?"),
                -1, 10, 18, 8, 7, color, HorizontalAlignment.Right);
            badge.Name = i == 0 ? "CurrentLevel" : "NextLevel";
        }

        void Stat(string label, string before, string after)
        {
            var row = Row(rows, 8);
            var title = Text(row, label, 0, 0, 60, 8, 6);
            title.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            title.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
            float height = Math.Max(8, title.GetMinimumSize().Y);
            row.CustomMinimumSize = new(0, height);
            Text(row, before, 60, 0, 30, height, 6);
            Text(row, after, 90, 0, 30, height, 6);
        }

        if (target.Category is ItemCategory.Weapon or ItemCategory.Armor or ItemCategory.MissileWeapon)
        {
            string Damage(int level) => target.Category switch
            {
                ItemCategory.Armor => UpgradeRange(EquipmentRules.ComputeArmorDrMin(def, level, target.Augment),
                    EquipmentRules.ComputeArmorDrMax(def, level, target.Augment)),
                ItemCategory.Weapon => UpgradeRange(EquipmentRules.AugmentedDamage(EquipmentRules.ComputeWeaponMin(def, level), target.Augment),
                    EquipmentRules.AugmentedDamage(EquipmentRules.ComputeWeaponMax(def, level), target.Augment)),
                _ => UpgradeRange(EquipmentRules.ComputeMissileMin(def, level), EquipmentRules.ComputeMissileMax(def, level))
            };
            string Weight(int level) => ((target.Category == ItemCategory.MissileWeapon
                ? EquipmentRules.ComputeMissileStrReq(def, level) : EquipmentRules.ComputeStrReq(def, level))
                - (target.Bonuses.Mastered ? 2 : 0)).ToString();
            Stat(T(key + (target.Category == ItemCategory.Armor ? "blocking" : "damage")), Damage(current), Damage(next));
            Stat(T(key + "weight"), Weight(current), Weight(next));
        }
        else if (target.Category == ItemCategory.Ring)
        {
            // 即使知道等级，未知戒指的升级预览也不能泄露其种类。
            if (target.TypeIdentified)
            {
                var before = RingUpgradeStats(snap.Hero, target, current);
                var after = RingUpgradeStats(snap.Hero, target, next);
                string prefix = MenuLibrary.CatalogItemKey(target.DefinitionId) + ".upgrade_stat_name_";
                for (int index = 0; index < before.Length; index++)
                    Stat(T(prefix + (index + 1)), before[index], after[index]);
            }
        }
        else if (wand == null)
            Stat(MenuWidgets.Local("等级", "等級", "Level"), target.FullyIdentified ? current.ToString() : "?",
                target.FullyIdentified ? next.ToString() : "?");

        if (wand != null)
        {
            var before = WandUpgradeStats(snap.Hero, wand.DefinitionId, current);
            var after = WandUpgradeStats(snap.Hero, wand.DefinitionId, next);
            string prefix = ItemKey(wand.DefinitionId) + ".upgrade_stat_name_";
            var items = Table("items");
            for (int index = 0; index < before.Length; index++)
                Stat(items.GetValueOrDefault(prefix + (index + 1), items["items.wands.damagewand.upgrade_stat_name_1"]),
                    before[index], after[index]);
            // WndUpgrade 单独按当前等级和当前等级 +1 预览容量，魔杖额外获得一点。
            var wandDef = ItemCatalog.Get(wand.DefinitionId);
            string Capacity(int level) => (staff ? WandAndRingRules.StaffCapacity(wandDef, level)
                : WandAndRingRules.ComputeWandMaxCharges(wandDef, level)).ToString();
            Stat(T(key + "charges"), Capacity(current), Capacity(current + 1));
        }

        void Notice(string text, bool positive = false) =>
            Rich(rows, text).AddThemeColorOverride("default_color", new Color(positive ? "00ff00" : "ff8800"));
        if (target is { Category: ItemCategory.Ring, TypeIdentified: false }) Notice(T(key + "unknown_ring"));
        else if (!target.FullyIdentified) Notice(T(key + "unided"));
        if (target is { Category: ItemCategory.Ring, Cursed: true, CursedKnown: true } && infusion == null)
            Notice(T(key + "cursed"), true);
        if (wand != null && infusion == null)
        {
            bool curse = staff && WeaponModifierRules.IsCurse(target.Modifier);
            if (staff && target.Modifier != null && !curse)
            {
                int excess = current - (target.Bonuses.Hardened ? 6 : 4);
                if (excess >= 0) Notice(HeroEffectText.Format(T(key + (target.Bonuses.Hardened ? "harden" : "enchant")),
                    Math.Min(100, 10 << Math.Min(4, excess))));
            }
            if ((target.Cursed || curse) && target.CursedKnown)
            {
                Notice(T(key + (target.Cursed && curse ? "cursed_weaken" : "cursed")), true);
                if (target.Bonuses.CurseInfused) Notice(T(key + "curse_infusion"));
            }
        }
        if (resin) Notice(T(key + "resin"));

        layer.Dismissed = () =>
        {
            if (!ReferenceEquals(_latestSnapshot, snap)) return;
            if (infusion != null) OpenConversion(infusion);
            else OpenScrollChoice(source, ScrollUpgrade, reading);
        };
        var offer = Btn(panel, "ConfirmUpgrade", "", 6, 0, 60, 16, () =>
        {
            if (layer.IsQueuedForDeletion() || HasPendingIntentRequest) return;
            layer.Dismissed = null;
            layer.Close();
            if (!ReferenceEquals(_latestSnapshot, snap) || !ReferenceEquals(OwnedItem(snap.Hero, target.ItemId), target)) return;
            DispatchHeroIntent(infusion != null ? HeroIntent.UseItem(source, target.ItemId)
                : HeroIntent.ReadScroll(source, target: target.ItemId, pending: paid));
            if (left > 1 && supply != null && _inFlightIntentRequestId is { } request)
                _upgradeReturn = new(ViewSessionToken, request, target.ItemId, supply.ItemId);
        }, "red_button");
        offer.TooltipText = ItemTitle(target);
        var back = Btn(panel, "UpgradeBack", "", 67, 0, 60, 16, layer.Close, "red_button");
        void Caption(Button button, string text, bool upgrade)
        {
            int size = 9;
            while (size > 6 && MenuWidgets.Font.GetStringSize(text, fontSize: size).X > 40) size--;
            float x = Mathf.Floor(Math.Max(1, (button.Size.X - 18 - MenuWidgets.Font.GetStringSize(text, fontSize: size).X) / 2));
            var icon = upgrade ? InventoryIcon(button, sprite, x, 0) : Art(button, "exit", x, 0, 16);
            icon.StretchMode = TextureRect.StretchModeEnum.KeepCentered;
            Text(button, text, x + 18, 0, button.Size.X - x - 18, 16, size, align: HorizontalAlignment.Left);
        }
        Caption(offer, T(key + "upgrade"), true);
        Caption(back, T(key + "back"), false);
        void Fit()
        {
            float height = Math.Min(rows.GetCombinedMinimumSize().Y, Math.Max(24, DetailHeight(layer.Surface.Size) - 48));
            viewport.Size = new(120, height);
            offer.Position = new(6, height + 25);
            back.Position = new(67, height + 25);
            panel.Size = new(132, height + 48);
        }
        rows.MinimumSizeChanged += Fit;
        layer.Resized += Fit;
        Fit();
    }
}
