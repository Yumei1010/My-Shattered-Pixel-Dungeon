using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private bool HasQuestChoices(int id) => _latestSnapshot is { } snapshot &&
        !snapshot.QuestOptions.IsDefaultOrEmpty && snapshot.QuestOptions.Any(o => o.Intent.ItemId == id);

    private static string QuestCaption(ItemSnapshot item) => item.DefinitionId switch
    {
        TengusMask or KingsCrown => "戴上",
        EscapeCrystal => "离开",
        Amulet => "抉择",
        Pickaxe => "任务",
        _ => "交付"
    };

    private bool TryClaimGhostReward(DungeonViewSnapshot snapshot, int cell)
    {
        if (snapshot.QuestOptions.IsDefaultOrEmpty) return false;
        var rewards = snapshot.QuestOptions.Where(o => o.Intent.Kind == HeroIntentKind.ClaimGhostReward &&
            o.Intent.TargetCell == cell).ToArray();
        if (rewards.Length == 0) return false;
        var modal = SpdChromeWindow.Create("悲伤幽灵 · 选择一件装备", SpdIconType.Info, width: 460);
        modal.Name = "GhostReward";
        foreach (var reward in rewards)
            AddSnapshotChoice(modal, snapshot, reward.Key, reward.Caption, () => DispatchHeroIntent(reward.Intent));
        AddSnapshotChoice(modal, snapshot, "CancelReward", "取消", null);
        AddChild(modal);
        return true;
    }

    private void OpenQuestChoice(ItemSnapshot item)
    {
        if (_latestSnapshot is not { } snapshot || !HasQuestChoices(item.ItemId)) return;
        CancelAutoWalk();
        CancelAimingMode();
        var modal = SpdChromeWindow.Create(item.DisplayNameZh, SpdIconType.Info, width: 520, maxHeight: 400);
        modal.Name = "QuestChoice";
        foreach (var choice in snapshot.QuestOptions.Where(o => o.Intent.ItemId == item.ItemId))
            AddSnapshotChoice(modal, snapshot, "Quest" + choice.Key, choice.Caption, () => DispatchHeroIntent(choice.Intent));
        if (snapshot.Hero.Quests?.Amulet != AmuletStage.Choosing)
            AddSnapshotChoice(modal, snapshot, "QuestCancel", "取消", null);
        AddChild(modal);
    }

    private void AddJournalPages(SpdChromeWindow modal, DungeonViewSnapshot snapshot)
    {
        if (snapshot.Hero.Quests is not { } quests) return;
        if (quests.Subclass != null)
        {
            var path = QuestProgress.Choices.Single(c => c.Id == quests.Subclass);
            var talents = path.Talents.Select(id => MenuWidgets.T($"actors.hero.talent.{id}.title"));
            modal.Body.AddChild(SpdUiAtlas.CreatePixelLabel($"{path.NameZh} · {string.Join("、", talents)}", 15, SpdUiAtlas.TitleGold));
        }
        if (quests.Pages == 0) return;
        foreach (var (key, title) in JournalPages.Unlocked(quests.Pages))
        {
            var caption = MenuWidgets.T(key + ".title");
            AddSnapshotChoice(modal, snapshot, "Page" + key.Replace(".", "_"), title + " · " + caption, () =>
            {
                var page = SpdChromeWindow.Create(caption, SpdIconType.Journal, width: 620, maxHeight: 470);
                page.Body.AddChild(SpdUiAtlas.CreatePixelRichText(MenuWidgets.T(key + ".body"), 15));
                AddSnapshotChoice(page, snapshot, "BackToJournal", "返回日志", OpenJournalModal);
                AddChild(page);
            });
        }
    }
}
