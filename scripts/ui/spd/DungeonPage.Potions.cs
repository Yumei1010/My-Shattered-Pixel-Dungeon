// SPD 4.0.3 (0fbf411d), Potion and ExoticPotion. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.mechanics;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private PendingPotion? _aimedBreath;

    // 既可饮用又可投掷时，从快捷栏打开物品操作。未知药水不得提前泄露效果。
    private static bool PotionHasChoice(ItemSnapshot item) =>
        item.DefinitionId is ItemDefinitionId.ElixirHoneyedHealing or ItemDefinitionId.UnstableBrew
            or ItemDefinitionId.Stormfruit or ItemDefinitionId.Dreamfruit ||
        item is { Category: ItemCategory.Potion, TypeIdentified: true, DefaultThrowAction: false } &&
        PotionRules.CanThrow(ItemCatalog.Get(item.DefinitionId));

    private void ConfirmPotionUse(ItemSnapshot item, bool drink, Action proceed)
    {
        if (_latestSnapshot is not { } snapshot || !ReferenceEquals(OwnedItem(snapshot.Hero, item.ItemId), item)) return;
        const string key = "items.potions.potion.";
        ShowItemOptions(snapshot, "PotionConfirm", T(key + (drink ? "harmful" : "beneficial")), item.SpriteRect,
            T(key + (drink ? "sure_drink" : "sure_throw")),
            [new("ConfirmPotion", T(key + "yes"), proceed), new("CancelPotion", T(key + "no"), () => { })]);
    }

    private void CheckPotionThrow(ItemSnapshot item, Action aim)
    {
        if ((item is { Category: ItemCategory.Potion, TypeIdentified: true } && !PotionRules.CanThrow(ItemCatalog.Get(item.DefinitionId)))
            || (item.Category == ItemCategory.Elixir && !PotionHasChoice(item)))
            ConfirmPotionUse(item, false, aim);
        else aim();
    }

    private void UseOrChoose(ItemSnapshot item)
    {
        if (item.DefinitionId == ItemDefinitionId.Blandfruit)
            AppendLocalHint(T("items.food.blandfruit.raw"));
        else if (item.TypeIdentified && ScrollRules.Selects(item.DefinitionId))
            OpenScrollTargetPicker(item);
        else if (item.TypeIdentified && PotionRules.NeedsChoice(item.DefinitionId))
            OpenPotionChoice(item.ItemId, item.DefinitionId, pending: false);
        else if (item is { Category: ItemCategory.Potion, TypeIdentified: true, DefaultThrowAction: true })
            ConfirmPotionUse(item, true, () => DispatchHeroIntent(HeroIntent.UseItem(item.ItemId)));
        else
            DispatchHeroIntent(HeroIntent.UseItem(item.ItemId));
    }

    private void OpenPotionChoice(int source, string id, bool pending)
    {
        if (_latestSnapshot is not { } snapshot) return;
        CancelAutoWalk();
        var hero = snapshot.Hero;
        const string key = "items.potions.exotic.";
        var prefix = key + (id switch
        {
            ItemDefinitionId.PotionMastery => "potionofmastery.",
            ItemDefinitionId.PotionDivineInspiration => "potionofdivineinspiration.",
            _ => "potionofdragonsbreath."
        });
        var title = TitleCase(T(prefix + "name"));
        // 最后一瓶未鉴定合剂已从背包移除，按同局对应基础药水的颜色选择合剂瓶。
        var baseSprite = snapshot.IdentificationCatalog.FirstOrDefault(e => e.DefinitionId == PotionRules.KnowledgeKey(id))?.SpriteRect;
        var icon = OwnedItem(hero, source)?.SpriteRect ??
            (baseSprite is { } bottle ? bottle with { Y = bottle.Y + 16 } : ItemCatalog.Get(id).SpriteRect);

        void ConfirmDiscardPotion(Action resume)
        {
            if (!pending) return;
            const string warning = key + "exoticpotion.";
            ShowItemOptions(snapshot, "PotionDiscardConfirm", title, icon, T(warning + "warning"),
                [new("DiscardPotion", T(warning + "yes"), () => DispatchHeroIntent(HeroIntent.ResolvePotion(source, discard: true))),
                 new("KeepPotion", T(warning + "no"), resume)], requireChoice: true);
        }

        void Mastery()
        {
            PickItem(snapshot, T(prefix + "prompt"),
                item => item != null && !item.Bonuses.Mastered && EquipmentBonuses.SupportsMastery(item.Category),
                target => DispatchHeroIntent(pending ? HeroIntent.ResolvePotion(source, target!.ItemId)
                    : HeroIntent.UseItem(source, target!.ItemId)), () => ConfirmDiscardPotion(Mastery), mainBag: true);
        }

        void Aim()
        {
            _aimedBreath = hero.PendingPotion;
            _aimingItemId = source;
            _aimingAction = pending ? HeroIntentKind.ResolvePotion : HeroIntentKind.UseItem;
            _aimingCollisionFlags = BallisticaFlags.StopSolid;
            _throwPrompt.GetNode<Label>("Prompt").Text = T(prefix + "prompt");
            _throwPrompt.Show();
            LayoutMapOverlay();
            _dungeonCanvas.SetAimingMode(true, _aimingCollisionFlags, directional: true);
        }

        switch (id)
        {
            case ItemDefinitionId.PotionMastery:
                Mastery();
                break;
            case ItemDefinitionId.PotionDivineInspiration:
                var tiers = Enumerable.Range(1, 4).Select(tier => new ItemOption($"Inspire{tier}", HeroPreview.TierTitle(tier),
                    () => DispatchHeroIntent(pending ? HeroIntent.ResolvePotion(source, tier: tier)
                        : HeroIntent.DrinkForTier(source, tier)), hero.Warrior?.CanInspire(tier) == true)).ToArray();
                if (!tiers.Any(tier => tier.Enabled))
                    AppendLocalHint(T(prefix + "no_more_points"));
                else ShowItemOptions(snapshot, "PotionChoice", title, icon, T(prefix + "select_tier"), tiers, requireChoice: pending);
                break;
            case ItemDefinitionId.PotionDragonsBreath:
                // 已扣费瞄准被取消后，下一帧仍会请求处理同一个 PendingPotion。
                if (pending && ReferenceEquals(_aimedBreath, hero.PendingPotion)) ConfirmDiscardPotion(Aim);
                else Aim();
                break;
        }
    }
}
