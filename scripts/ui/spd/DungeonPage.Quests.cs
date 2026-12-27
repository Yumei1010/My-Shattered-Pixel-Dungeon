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

    private bool TryClaimGhostReward(DungeonViewSnapshot snapshot, int cell, bool alreadySpoke = false)
    {
        if (snapshot.QuestOptions.IsDefaultOrEmpty) return false;
        var rewards = snapshot.QuestOptions.Where(o => o.Intent.Kind == HeroIntentKind.ClaimGhostReward &&
            o.Intent.TargetCell == cell).ToArray();
        if (rewards.Length == 0) return false;
        if (!alreadySpoke) TraceCue(snapshot, "reward", SpdUiAudio.PlaySfx(this, "ghost.mp3") ? "ghost.mp3" : "-");
        ShowGhostRewards(snapshot, rewards);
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
}
