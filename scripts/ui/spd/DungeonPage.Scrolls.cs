// SPD 4.0.3 (0fbf411d), InventoryScroll, ScrollOfUpgrade. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.mechanics;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private void OpenScrollChoice(int source, string id, PendingScroll? reading = null, bool confirmDiscard = false)
    {
        if (_latestSnapshot is not { } snapshot) return;
        var hero = snapshot.Hero;
        CancelAutoWalk();
        bool spent = reading != null;
        bool resin = reading?.FromResin == true;
        var def = ItemCatalog.Get(id);
        if (reading is { FromBook: true, ChooseExotic: true })
        {
            var book = SpdChromeWindow.Create("无序魔典", SpdIconType.Info, width: 480, maxHeight: 280);
            book.Name = "SpellbookChoice";
            var exotic = ItemCatalog.Get(ScrollRules.Counterpart(id));
            AddSnapshotChoice(book, snapshot, "ReadRegular", def.NameZh,
                () => DispatchHeroIntent(HeroIntent.ReadScroll(source, pending: true, option: 0)));
            AddSnapshotChoice(book, snapshot, "ReadExotic", exotic.NameZh + " · 额外消耗 1 点充能",
                () => DispatchHeroIntent(HeroIntent.ReadScroll(source, pending: true, option: 1)));
            AddChild(book);
            return;
        }
        void Aim()
        {
            _aimingItemId = source;
            _aimingAction = HeroIntentKind.ResolveScroll;
            _aimingCollisionFlags = BallisticaFlags.StopTarget;
            _aimBannerLabel.Text = "魅音秘卷 · 点击可见敌人（右键 / Esc 取消）";
            _aimBannerPanel.Visible = true;
            _dungeonCanvas.SetAimingMode(true, _aimingCollisionFlags, isWand: false);
        }
        if (!spent && id == ItemDefinitionId.ScrollSirensSong)
        {
            Aim();
            return;
        }

        void CancelReading()
        {
            if (spent && ReferenceEquals(_latestSnapshot, snapshot) && IsInsideTree())
                OpenScrollChoice(source, id, reading, confirmDiscard: true);
        }
        if (confirmDiscard && reading != null)
        {
            ConfirmDiscard(snapshot, reading);
            return;
        }
        if ((ScrollRules.Inventory(id) || id == ItemDefinitionId.ScrollEnchantment) &&
            reading is not { Options.IsEmpty: false })
        {
            string key = id switch
            {
                ItemDefinitionId.ScrollUpgrade => "scrollofupgrade",
                ItemDefinitionId.ScrollIdentify => "scrollofidentify",
                ItemDefinitionId.ScrollRemoveCurse => "scrollofremovecurse",
                ItemDefinitionId.ScrollTransmutation => "scrolloftransmutation",
                _ => "exotic.scrollofenchantment"
            };
            string title = MenuWidgets.Table("items").GetValueOrDefault($"items.scrolls.{key}.inv_title", def.NameZh);
            PickItem(snapshot, title, i => i != null && i.ItemId != source && IsScrollTarget(id, i), target =>
            {
                if (id == ItemDefinitionId.ScrollUpgrade) PreviewUpgrade(snapshot, source, target!, reading);
                else DispatchHeroIntent(HeroIntent.ReadScroll(source, target: target!.ItemId, pending: spent));
            }, CancelReading);
            return;
        }

        var modal = SpdChromeWindow.Create(resin ? "奇迹树脂 · 天赋蜕变" : def.NameZh, SpdIconType.Info, width: 650f);
        modal.Name = "ScrollChoice";
        bool selected = false;
        modal.Closed += () => { if (!selected) CancelReading(); };
        var prompt = reading is { Options.IsEmpty: false } ? "请选择一项，候选已固定。" : def.DescriptionZh;
        var hint = SpdUiAtlas.CreatePixelLabel(prompt, 15, SpdUiAtlas.MutedGrey);
        hint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        modal.Body.AddChild(hint);
        void Option(string key, string label, Action action, bool warning = false)
        {
            var button = SpdUiAtlas.CreateStyledButton(label, null,
                warning ? SpdChromeType.RedButton : SpdChromeType.GreyButtonTr, fontSize: 16, chromeScale: 2);
            button.CustomMinimumSize = new Vector2(0, 44);
            button.Name = key;
            button.Pressed += () =>
            {
                if (selected) return;
                selected = true;
                modal.Close();
                if (ReferenceEquals(_latestSnapshot, snapshot)) action();
            };
            modal.Body.AddChild(button);
        }
        if (reading is { Options.IsEmpty: false })
        {
            bool armor = reading.TargetId != 0 && OwnedItem(hero, reading.TargetId)?.Category == ItemCategory.Armor;
            foreach (int index in Enumerable.Range(0, reading.Options.Length))
            {
                string key = reading.Options[index];
                var label = id == ItemDefinitionId.ScrollEnchantment ? ScrollRules.EffectName(armor, key)
                    : key == ((WarriorTalent)(reading.TalentSlot - 1)).ToString()
                        ? ScrollSelection.SlotNames[reading.TalentSlot - 1] : ScrollSelection.Name(key);
                Option($"ScrollOption{index}", label, () =>
                    DispatchHeroIntent(HeroIntent.ReadScroll(source, pending: true, option: index)));
            }
        }
        else if (id == ItemDefinitionId.ScrollSirensSong)
            Option("AimSong", "选择魅惑目标", Aim);
        else if (id == ItemDefinitionId.ScrollMetamorphosis)
        {
            if (hero.HeroClassId == "warrior" && hero.Warrior is { } state)
            {
                foreach (int slot in Enumerable.Range(1, ScrollSelection.SlotNames.Length))
                {
                    var talent = (WarriorTalent)(slot - 1);
                    if (ScrollSelection.Candidates(state, slot).IsEmpty) continue;
                    string name = state.Replacements?.GetValueOrDefault(talent) is { } key
                        ? ScrollSelection.Name(key) : ScrollSelection.SlotNames[slot - 1];
                    Option($"TalentSlot{slot}", $"第 {WarriorState.Tier(talent)} 阶 · {name} +{state.Ranks.GetValueOrDefault(talent)}",
                        () => DispatchHeroIntent(HeroIntent.ReadScroll(source, slot: slot, pending: spent)));
                }
            }
            else hint.Text = "此职业尚无可蜕变的天赋。";
        }
        if (spent)
            Option("ConfirmDiscard", "放弃效果…", CancelReading, warning: true);
        AddChild(modal);
    }

    private static bool IsScrollTarget(string id, ItemSnapshot candidate) => id switch
        {
            ItemDefinitionId.ScrollEnchantment => ScrollRules.CanEnchant(ItemCatalog.Get(candidate.DefinitionId)),
            ItemDefinitionId.ScrollUpgrade => candidate.Upgradable,
            ItemDefinitionId.ScrollIdentify => !candidate.Identified || !candidate.TypeIdentified,
            ItemDefinitionId.ScrollRemoveCurse => candidate.Category is ItemCategory.Weapon or ItemCategory.SpiritBow
                or ItemCategory.MissileWeapon or ItemCategory.Armor or ItemCategory.Wand or ItemCategory.Ring or ItemCategory.Artifact,
            ItemDefinitionId.ScrollTransmutation => ScrollRules.CanTransmute(ItemCatalog.Get(candidate.DefinitionId), candidate.IsWand),
            _ => false
        };
}
