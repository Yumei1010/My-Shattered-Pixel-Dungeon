// SPD 4.0.3 (0fbf411d), WndChooseSubclass and WndChooseAbility. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya, Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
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
        var panel = InventoryDialog(layer, 142, 100);
        InventoryIcon(panel, source.SpriteRect, 6, 6);
        Text(panel, TitleCase(ItemTitle(source, includeLevel: false)), 25, 6, 94, 16, 9,
            SpdUiAtlas.TitleGold, HorizontalAlignment.Left);

        void Confirm(string title, string icon, HeroIntent intent, bool shuffle = false)
        {
            void Accept()
            {
                layer.Close();
                DispatchHeroIntent(intent);
                if (shuffle && _inFlightIntentRequestId is { } request)
                    _randomChoice = (ViewSessionToken, request, mask);
            }
            ShowItemOptions(snapshot, mask ? "ConfirmSubclass" : "ConfirmArmorAbility", title, null,
                T(key + (shuffle ? "random_sure" : "are_you_sure")),
                [new("ConfirmAbility", T(key + "yes"), Accept),
                 new("DeclineAbility", T(key + "no"), () => { })], titleIcon: icon);
        }

        if (random != null)
        {
            string title = T(key + "random_title");
            var shuffle = Btn(panel, "QuestRandom", "", 120, 6, 16, 16, () => Confirm(title, "shuffle", random, true), "");
            shuffle.TooltipText = title;
            Art(shuffle, "shuffle", 1, 1, 14);
        }
        var scroll = Put(panel, new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.ShowNever
        }, 6, 24, 130, 50);
        var rows = Rows(scroll);
        rows.AddThemeConstantOverride("separation", 2);
        Rich(rows, T(key + (random == null ? "message_no_crown" : "message")));
        foreach (var choice in choices)
        {
            string title = TitleCase(T(choice.Key + (mask ? "" : ".name")));
            var row = Row(rows, 20);
            var button = Btn(row, "Quest" + choice.Name, "", 0, 0, 110, 20,
                () => Confirm(title, "hero_icons/" + choice.Token, choice.Intent), "red_button");
            var caption = Rich(button, T(choice.Key + (mask ? "_short_desc" : ".short_desc")));
            caption.Position = new(3, 2);
            caption.Size = new(104, 16);
            var more = Btn(row, "Quest" + choice.Name + "Info", "", 110, 0, 20, 20,
                () => HeroPreview.ShowAbility(this, snapshot.Hero.HeroClassId, choice.Token, mask), "");
            var icon = Art(more, "info", 3, 3, 14);
            void FitRow()
            {
                float h = Math.Max(20, caption.GetContentHeight() + 4);
                row.CustomMinimumSize = new(0, h);
                button.Size = new(110, h);
                more.Size = new(20, h);
                icon.Position = new(3, Mathf.Floor((h - 14) / 2));
            }
            caption.MinimumSizeChanged += FitRow;
            FitRow();
        }
        var cancel = Btn(panel, "QuestCancel", T(key + "cancel"), 6, 76, 130, 18, layer.Close, "red_button");
        void Fit()
        {
            float height = Math.Min(rows.GetCombinedMinimumSize().Y, Math.Max(36, layer.Surface.Size.Y - 62));
            scroll.Size = new(130, height);
            cancel.Position = new(6, 26 + height);
            panel.Size = new(142, 50 + height);
        }
        rows.MinimumSizeChanged += Fit;
        layer.Resized += Fit;
        Fit();
    }
}
