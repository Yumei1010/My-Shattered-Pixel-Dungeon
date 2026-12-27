// SPD 4.0.3 (0fbf411d), WndUpgrade, InventoryScroll.WndConfirmCancel. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private sealed record UpgradeReturn(long Session, RequestId Request, int Target, int Scroll);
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
            _cueRequest != next.Request || OwnedItem(snap.Hero, next.Scroll) is not { DefinitionId: ItemDefinitionId.ScrollUpgrade } ||
            OwnedItem(snap.Hero, next.Target) is not { Upgradable: true } target) return false;
        PreviewUpgrade(snap, next.Scroll, target, null);
        return true;
    }

    private void PreviewUpgrade(DungeonViewSnapshot snap, int source, ItemSnapshot target, PendingScroll? reading)
    {
        var layer = MenuLayer.Open(this, "UpgradePreview");
        const string key = "windows.wndupgrade.";
        var def = ItemCatalog.Get(target.DefinitionId);
        var scroll = snap.Hero.Backpack.FirstOrDefault(i => i.DefinitionId == ItemDefinitionId.ScrollUpgrade);
        bool paid = reading != null;
        int left = (paid ? 1 : 0) + (scroll?.Quantity ?? 0);
        bool hasWeight = target.Category is ItemCategory.Weapon or ItemCategory.Armor or ItemCategory.MissileWeapon;
        int iconsY = 33 + (left > 1 ? 7 : 0) + (target.Identified ? 0 : 15);
        int buttonsY = iconsY + (hasWeight ? 42 : 32);
        var panel = InventoryDialog(layer, 132, buttonsY + 23);
        var sprite = ItemCatalog.Get(ItemDefinitionId.ScrollUpgrade).SpriteRect;
        InventoryIcon(panel, sprite, 5, 5);
        Text(panel, T(key + "title"), 23, 5, 103, 16, 9, SpdUiAtlas.TitleGold, HorizontalAlignment.Left);
        string message = T(key + "desc");
        if (left > 1) message += "\n" + T(key + "remaining").Replace("%d", left.ToString());
        if (!target.Identified) message += "\n" + T(key + "unided");
        var body = Rich(panel, message);
        body.Position = new(6, 22);
        body.Size = new(120, iconsY - 22);

        Text(panel, hasWeight ? T(key + (target.Category == ItemCategory.Armor ? "blocking" : "damage"))
            : MenuWidgets.Local("等级", "等級", "Level"), 6, iconsY + 21, 58, 9, 6);
        if (hasWeight) Text(panel, T(key + "weight"), 6, iconsY + 30, 58, 9, 6);
        for (int i = 0; i < 2; i++)
        {
            int level = (target.Identified ? target.Level : 0) + i;
            int x = 66 + i * 30;
            var tile = new ColorRect { Position = new(x + 6, iconsY), Size = new(18, 18), Color = new Color("53564d99") };
            panel.AddChild(tile);
            InventoryIcon(tile, target.SpriteRect, 1, 1);
            var badge = Text(tile, target.Identified ? (level == 0 ? "" : level.ToString("+0;-0")) : (i == 0 ? "?" : "+1?"),
                -1, 10, 18, 8, 7, new Color("44ff44"), HorizontalAlignment.Right);
            badge.Name = i == 0 ? "CurrentLevel" : "NextLevel";
            string stat = target.Category switch
            {
                ItemCategory.Armor => $"{EquipmentRules.ComputeArmorDrMin(def, level, target.Augment)}–{EquipmentRules.ComputeArmorDrMax(def, level, target.Augment)}",
                ItemCategory.Weapon => $"{EquipmentRules.ComputeWeaponMin(def, level)}–{EquipmentRules.ComputeWeaponMax(def, level)}",
                ItemCategory.MissileWeapon => $"{EquipmentRules.ComputeMissileMin(def, level)}–{EquipmentRules.ComputeMissileMax(def, level)}",
                _ => target.Identified ? level.ToString() : "?"
            };
            Text(panel, stat, x, iconsY + 21, 30, 9, 6);
            if (hasWeight) Text(panel, (target.Category == ItemCategory.MissileWeapon
                    ? EquipmentRules.ComputeMissileStrReq(def, level) : EquipmentRules.ComputeStrReq(def, level)).ToString(),
                x, iconsY + 30, 30, 9, 6);
        }

        layer.Dismissed = () =>
        {
            if (ReferenceEquals(_latestSnapshot, snap)) OpenScrollChoice(source, ItemDefinitionId.ScrollUpgrade, reading);
        };
        var offer = Btn(panel, "ConfirmUpgrade", "", 6, buttonsY, 60, 16, () =>
        {
            if (layer.IsQueuedForDeletion() || HasPendingIntentRequest) return;
            layer.Dismissed = null;
            layer.Close();
            if (!ReferenceEquals(_latestSnapshot, snap) || !ReferenceEquals(OwnedItem(snap.Hero, target.ItemId), target)) return;
            DispatchHeroIntent(HeroIntent.ReadScroll(source, target: target.ItemId, pending: paid));
            if (left > 1 && scroll != null && _inFlightIntentRequestId is { } request)
                _upgradeReturn = new(ViewSessionToken, request, target.ItemId, scroll.ItemId);
        }, "red_button");
        offer.TooltipText = ItemTitle(target);
        var back = Btn(panel, "UpgradeBack", "", 67, buttonsY, 60, 16, layer.Close, "red_button");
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
    }
}
