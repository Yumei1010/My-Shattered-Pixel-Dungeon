using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.mechanics;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private void UseOrChoose(ItemSnapshot item)
    {
        if (item.TypeIdentified && ScrollRules.Selects(item.DefinitionId))
            OpenScrollTargetPicker(item);
        else if (item.TypeIdentified && PotionRules.NeedsChoice(item.DefinitionId))
            OpenPotionChoice(item.ItemId, item.DefinitionId, pending: false);
        else
            DispatchHeroIntent(HeroIntent.UseItem(item.ItemId));
    }

    private void OpenPotionChoice(int source, string id, bool pending)
    {
        if (_latestSnapshot?.Hero is not { } hero) return;
        CancelAutoWalk();
        var def = ItemCatalog.Get(id);
        void Aim()
        {
            _aimingItemId = source;
            _aimingAction = pending ? HeroIntentKind.ResolvePotion : HeroIntentKind.UseItem;
            _aimingCollisionFlags = BallisticaFlags.StopSolid;
            _aimBannerLabel.Text = $"{def.NameZh} · 点击目标格选择吐息方向（右键 / Esc 取消）";
            _aimBannerPanel.Visible = true;
            _dungeonCanvas.SetAimingMode(true, _aimingCollisionFlags, isWand: false);
        }
        if (!pending && id == ItemDefinitionId.PotionDragonsBreath)
        {
            Aim();
            return;
        }

        var modal = SpdChromeWindow.Create(def.NameZh, SpdIconType.Info);
        modal.Name = "PotionChoice";
        modal.Body.AddChild(SpdUiAtlas.CreatePixelLabel(def.DescriptionZh, 14, SpdUiAtlas.MutedGrey));
        void Option(string key, string label, Action action, bool enabled = true)
        {
            bool discard = key == "DiscardPotion";
            var button = SpdUiAtlas.CreateStyledButton(label, null,
                discard ? SpdChromeType.RedButton : SpdChromeType.GreyButtonTr,
                enabled ? SpdUiAtlas.BodyWhite : SpdUiAtlas.MutedGrey, fontSize: 16, chromeScale: 2);
            button.CustomMinimumSize = new Vector2(0, 44);
            button.Name = key;
            button.Disabled = !enabled;
            button.Pressed += () =>
            {
                modal.Close();
                action();
            };
            modal.Body.AddChild(button);
        }

        switch (id)
        {
            case ItemDefinitionId.PotionMastery:
                var items = new[] { hero.EquippedWeapon, hero.EquippedArmor }.Concat(hero.Backpack);
                int count = 0;
                foreach (var item in items)
                {
                    if (item == null || item.Bonuses.Mastered || !EquipmentBonuses.SupportsMastery(item.Category)) continue;
                    int target = item.ItemId;
                    Option($"Mastery{target}", $"精通 · {item.DisplayNameZh} （力量需求 {item.StrReq} → {item.StrReq - 2}）",
                        () => DispatchHeroIntent(pending ? HeroIntent.ResolvePotion(source, target) : HeroIntent.UseItem(source, target)));
                    count++;
                }
                if (count == 0) modal.Body.AddChild(SpdUiAtlas.CreatePixelLabel("没有可精通的装备。", 14, SpdUiAtlas.BodyWhite));
                break;
            case ItemDefinitionId.PotionDivineInspiration:
                foreach (int tier in Enumerable.Range(1, 4))
                {
                    bool enabled = hero.Warrior?.CanInspire(tier) == true;
                    Option($"Inspire{tier}", $"第 {tier} 阶 · " + (enabled ? "天赋点 +2" : "已启发"),
                        () => DispatchHeroIntent(pending ? HeroIntent.ResolvePotion(source, tier: tier)
                            : HeroIntent.DrinkForTier(source, tier)), enabled);
                }
                break;
            case ItemDefinitionId.PotionDragonsBreath:
                Option("AimBreath", "选择吐息方向", Aim);
                break;
        }
        if (pending && id != ItemDefinitionId.PotionDivineInspiration)
            Option("DiscardPotion", "放弃已消耗的合剂（耗时 1 回合）",
                () => DispatchHeroIntent(HeroIntent.ResolvePotion(source, discard: true)));
        if (pending && id == ItemDefinitionId.PotionDivineInspiration)
            modal.Body.AddChild(SpdUiAtlas.CreatePixelLabel("已饮用，请选择一个阶层。", 14, SpdUiAtlas.TitleGold));
        AddChild(modal);
    }
}
