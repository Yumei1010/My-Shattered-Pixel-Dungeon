// SPD 4.0.3 (0fbf411d), WndChooseSubclass and WndChooseAbility. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya, Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private bool HasQuestChoices(int id) => _latestSnapshot is { } snapshot &&
        !snapshot.QuestOptions.IsDefaultOrEmpty && snapshot.QuestOptions.Any(o => o.Intent.ItemId == id);

    private static string QuestCaption(ItemSnapshot item) => item.DefinitionId switch
    {
        TengusMask => MenuWidgets.T("items.tengusmask.ac_wear"),
        EscapeCrystal => MenuWidgets.T("items.quest.escapecrystal.ac_use"),
        Amulet => MenuWidgets.T("items.amulet.ac_end"),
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
        if (item.DefinitionId == TengusMask)
        {
            var choices = snapshot.QuestOptions.Where(o => o.Intent.ItemId == item.ItemId)
                .Select(o => new HeroChoice(o.Key, o.Key, "actors.hero.herosubclass." + o.Key, o.Intent));
            ShowHeroChoices(snapshot, item, choices, HeroIntent.WearMaskRandomly(item.ItemId));
            return;
        }
        var options = snapshot.QuestOptions.Where(o => o.Intent.ItemId == item.ItemId)
            .Select(choice => new ItemOption("Quest" + choice.Key, choice.Caption, () => DispatchHeroIntent(choice.Intent))).ToList();
        bool required = snapshot.Hero.Quests?.Amulet == AmuletStage.Choosing;
        if (!required) options.Add(new("QuestCancel", MenuWidgets.Local("取消", "取消", "Cancel"), () => { }));
        ShowItemOptions(snapshot, "QuestChoice", TitleCase(ItemTitle(item)), item.SpriteRect, "", options,
            requireChoice: required, centerOnScreen: required);
    }

    private sealed record HeroChoice(string Name, string Token, string Key, HeroIntent Intent);
    private (long Session, RequestId Request, bool Subclass)? _randomChoice;

    private bool TryShowRandomChoice(DungeonViewSnapshot snapshot)
    {
        var pending = _randomChoice;
        _randomChoice = null;
        if (pending is not { } choice || snapshot.IsGameOver || choice.Session != ViewSessionToken ||
            choice.Request != _cueRequest) return false;
        var hero = snapshot.Hero;
        string? token = choice.Subclass ? hero.Quests?.Subclass :
            hero.ArmorAbility is { } ability ? HeroPreview.ArmorToken(ability.ToString()) : null;
        if (token == null) return false;
        HeroPreview.ShowAbility(this, hero.HeroClassId, token, choice.Subclass);
        return true;
    }

    private void ShowHeroChoices(DungeonViewSnapshot snapshot, ItemSnapshot source, IEnumerable<HeroChoice> choices,
        HeroIntent? random)
    {
        bool mask = source.DefinitionId == TengusMask;
        string key = mask ? "windows.wndchoosesubclass." : "windows.wndchooseability.";
        var layer = MenuLayer.Open(this, "QuestChoice");
        var session = ViewSessionToken;
        var options = choices.ToArray();
        var randomTitle = random == null ? null : T(key + "random_title");
        var panel = InventoryDialog<QuestChoiceView>(layer, "quest_choice");
        panel.Bind(source.SpriteRect, TitleCase(ItemTitle(source, includeLevel: false)),
            T(key + (random == null ? "message_no_crown" : "message")), randomTitle, T(key + "cancel"),
            options.Select(choice => new QuestChoiceView.Entry("Quest" + choice.Name,
                T(choice.Key + (mask ? "_short_desc" : ".short_desc")))).ToArray());

        bool Current() => session == ViewSessionToken && HasActiveViewSession && !HasPendingIntentRequest &&
            ReferenceEquals(snapshot, _latestSnapshot);
        bool Available(int index) => (uint)index < (uint)options.Length && Current() && CanUseInventory(layer);
        void Confirm(string title, string icon, HeroIntent intent, bool shuffle = false)
        {
            void Accept()
            {
                if (!Current() || !CanUseInventory(layer)) return;
                layer.Close();
                if (!Current()) return;
                DispatchHeroIntent(intent);
                if (shuffle && _inFlightIntentRequestId is { } request)
                    _randomChoice = (session, request, mask);
            }
            ShowItemOptions(snapshot, mask ? "ConfirmSubclass" : "ConfirmArmorAbility", title, null,
                T(key + (shuffle ? "random_sure" : "are_you_sure")),
                [new("ConfirmAbility", T(key + "yes"), Accept),
                 new("DeclineAbility", T(key + "no"), () => { })], titleIcon: icon);
        }

        panel.RandomRequested += () =>
        {
            if (random != null && randomTitle != null && Current() && CanUseInventory(layer))
                Confirm(randomTitle, "shuffle", random, true);
        };
        panel.ChoiceRequested += index =>
        {
            if (!Available(index)) return;
            var choice = options[index];
            Confirm(TitleCase(T(choice.Key + (mask ? "" : ".name"))), "hero_icons/" + choice.Token, choice.Intent);
        };
        panel.InfoRequested += index =>
        {
            if (Available(index)) HeroPreview.ShowAbility(this, snapshot.Hero.HeroClassId, options[index].Token, mask);
        };
        panel.CancelRequested += () => { if (CanUseInventory(layer)) layer.Close(); };
    }
}
