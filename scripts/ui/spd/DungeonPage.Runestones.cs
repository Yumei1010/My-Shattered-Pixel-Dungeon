using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    // 选择期间没有随机抽样和扣费，退出窗口无需回滚业务状态。
    private void OpenStonePicker(ItemSnapshot stone, ItemSnapshot? target = null)
    {
        if (_latestSnapshot is not { } snapshot) return;
        CancelAutoWalk();
        var hero = snapshot.Hero;
        if (hero.Buffs.Any(b => b.Kind == BuffKind.MagicImmune))
        {
            AppendLocalHint("驱魔期间无法使用符石。");
            return;
        }
        var modal = SpdChromeWindow.Create(stone.DisplayNameZh, SpdIconType.Info, width: 630);
        modal.Name = target == null ? "StoneChoice" : "StoneOption";
        var hint = SpdUiAtlas.CreatePixelLabel(target?.DisplayNameZh ?? stone.DescriptionZh, 15, SpdUiAtlas.MutedGrey);
        hint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        modal.Body.AddChild(hint);
        void Choice(string key, string text, Action select)
        {
            var button = SpdUiAtlas.CreateStyledButton(text, null, SpdChromeType.GreyButtonTr, fontSize: 16, chromeScale: 2);
            button.Name = key;
            button.CustomMinimumSize = new Vector2(0, 44);
            button.Pressed += () =>
            {
                if (modal.IsQueuedForDeletion()) return;
                modal.Close();
                select();
            };
            modal.Body.AddChild(button);
        }

        if (target == null)
        {
            ItemSnapshot?[] equipped = [hero.EquippedWeapon, hero.EquippedArmor, hero.EquippedRing1, hero.EquippedRing2];
            foreach (var item in equipped.OfType<ItemSnapshot>().Concat(hero.Backpack))
            {
                if (!RunestoneRules.Selectable(stone.DefinitionId, ItemCatalog.Get(item.DefinitionId),
                    item.CanDetectMagic, item.TypeIdentified)) continue;
                string prefix = equipped.Contains(item) ? "[已装备] " : "[背包] ";
                Choice($"StoneTarget{item.ItemId}", prefix + item.DisplayNameZh, () =>
                {
                    if (stone.DefinitionId is StoneOfAugmentation or StoneOfIntuition) OpenStonePicker(stone, item);
                    else DispatchHeroIntent(HeroIntent.UseItem(stone.ItemId, item.ItemId));
                });
            }
            if (modal.Body.GetChildCount() == 1) hint.Text = "没有可选的物品。";
        }
        else if (stone.DefinitionId == StoneOfIntuition)
        {
            var known = snapshot.IdentificationCatalog.Where(i => i.IsKnown).Select(i => i.DefinitionId).ToHashSet();
            foreach (string guess in RunestoneRules.Guesses(ItemCatalog.Get(target.DefinitionId), known.Contains))
                Choice($"Guess_{guess}", $"猜测为{ItemCatalog.Get(guess).NameZh}", () =>
                    DispatchHeroIntent(HeroIntent.GuessType(stone.ItemId, target.ItemId, guess)));
        }
        else
        {
            foreach (var aug in Enum.GetValues<EquipmentAugment>())
            {
                if (target.Augment == aug || !EquipmentRules.ValidAugment(ItemCatalog.Get(target.DefinitionId), aug)) continue;
                string label = aug switch
                {
                    EquipmentAugment.Speed => "提高速度，降低伤害",
                    EquipmentAugment.Damage => "提高伤害，降低速度",
                    EquipmentAugment.Evasion => "提高闪避，降低防御",
                    EquipmentAugment.Defense => "提高防御，降低闪避",
                    _ => "解除强化"
                };
                Choice($"Augment{aug}", label, () =>
                    DispatchHeroIntent(HeroIntent.AugmentEquipment(stone.ItemId, target.ItemId, aug)));
            }
        }
        AddChild(modal);
    }
}
