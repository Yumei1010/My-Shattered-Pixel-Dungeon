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

        var modal = SpdChromeWindow.Create(resin ? "奇迹树脂 · 天赋蜕变" : def.NameZh, SpdIconType.Info, width: 650f);
        modal.Name = confirmDiscard ? "ScrollDiscardConfirm" : "ScrollChoice";
        bool selected = false;
        if (spent && !confirmDiscard)
            modal.Closed += () =>
            {
                if (!selected && IsInsideTree() && _latestSnapshot?.Hero.PendingScroll == reading)
                    OpenScrollChoice(source, id, reading, confirmDiscard: true);
            };
        var prompt = reading is { Options.IsEmpty: false } ? "请选择一项，候选已固定。" : def.DescriptionZh;
        if (confirmDiscard) prompt = resin ? "放弃本次免费蜕变？不会额外消耗回合。" : (reading?.FromBook == true ? "魔典已经消耗充能。" : "卷轴已经消耗。")
            + "放弃效果会耗时 1 回合，是否继续选择？";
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
        if (confirmDiscard)
        {
            Option("KeepChoosing", "继续选择", () => OpenScrollChoice(source, id, reading));
            Option("DiscardScroll", resin ? "放弃免费蜕变" : "放弃效果（耗时 1 回合）",
                () => DispatchHeroIntent(HeroIntent.ReadScroll(source, pending: true, discard: true)), warning: true);
        }
        else if (reading is { Options.IsEmpty: false })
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
        else
        {
            var candidates = CollectScrollTargetCandidates(hero, source, id);
            if (candidates.Count == 0) hint.Text = "没有可选的目标。";
            foreach (var (prefix, item) in candidates)
                Option($"ScrollTarget{item.ItemId}", prefix + item.DisplayNameZh, () =>
                    DispatchHeroIntent(HeroIntent.ReadScroll(source, target: item.ItemId, pending: spent)));
        }
        if (spent && !confirmDiscard)
            Option("ConfirmDiscard", "放弃效果…", () => OpenScrollChoice(source, id, reading, confirmDiscard: true), warning: true);
        AddChild(modal);
    }
}
