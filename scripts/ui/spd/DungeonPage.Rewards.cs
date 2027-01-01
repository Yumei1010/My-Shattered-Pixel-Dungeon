// SPD 4.0.3 (0fbf411d), WndSadGhost.RewardWindow. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private const string GhostKey = "windows.wndsadghost.";

    private static (string Key, MobKind Mob) GhostTarget(DungeonViewSnapshot snapshot) =>
        snapshot.Hero.Quests?.Hunt?.Depth switch
        {
            3 => ("gnoll", MobKind.GnollTrickster),
            4 => ("crab", MobKind.GreatCrab),
            _ => ("rat", MobKind.FetidRat)
        };

    // 仅展示此次交谈的结果。首次载入存档、刷新快照或附近没有放置目标的空间时不弹窗。
    private void ShowGhostDialogue(DungeonViewSnapshot before, DungeonViewSnapshot after, int cell)
    {
        if (after.Hero.Quests?.Hunt is not { } hunt) return;
        InterruptInput();
        if (hunt.Processed)
        {
            TryClaimGhostReward(after, cell, alreadySpoke: true);
            return;
        }

        const string key = "actors.mobs.npcs.ghost.";
        var hero = after.Hero;
        var definition = SpdHeroCatalog.All.First(h => h.Id == hero.HeroClassId);
        var name = hero.NameZh == definition.TitleZh ? T("actors.hero.heroclass." + definition.Id) : hero.NameZh;
        var suffix = before.Hero.Quests?.Hunt == null ? "_1" : "_2";
        var text = T(key + GhostTarget(after).Key + suffix).Replace("%s", TitleCase(name));
        var layer = MenuLayer.Open(this, "GhostQuest");
        var portrait = new ActorArt(MobKind.SadGhost, MobVariant.None, 0, null).Load().GetFrameTexture("idle", 0);
        RewardPanel(layer).BindMessage(new(portrait, TitleCase(T(key + "name")), text));
    }

    private void ShowGhostRewards(DungeonViewSnapshot snapshot, QuestOption[] rewards)
    {
        var (name, mob) = GhostTarget(snapshot);
        var layer = MenuLayer.Open(this, "GhostReward");
        var portrait = new ActorArt(mob, MobVariant.None, 0, null).Load().GetFrameTexture("idle", 0);
        var session = ViewSessionToken;
        var choices = rewards.Where(option => option.Reward != null).ToArray();
        var panel = RewardPanel(layer);
        panel.BindEquipment(new(portrait, T(GhostKey + name + "_title"), T(GhostKey + name) + "\n\n" + T(GhostKey + "give_item")),
            choices.Select(option =>
            {
                var item = option.Reward!;
                return new RewardView.Equipment(item.Category == ItemCategory.Armor, ItemTitle(item), item.SpriteRect, item.StrReq);
            }).ToArray());
        panel.ChoiceRequested += index =>
        {
            if (session != ViewSessionToken || !CanUseInventory(layer) || HasPendingIntentRequest ||
                !ReferenceEquals(snapshot, _latestSnapshot) || (uint)index >= (uint)choices.Length) return;
            var reward = choices[index];
            var item = reward.Reward!;
            var (title, description) = DescribeGhostReward(snapshot.Hero, item);
            PreviewReward(snapshot, layer, title, description, item.SpriteRect, () => DispatchHeroIntent(reward.Intent));
        };
    }

    private static (string Title, string Description) DescribeGhostReward(HeroSnapshot hero, ItemSnapshot item)
    {
        bool armor = item.Category == ItemCategory.Armor;
        string category = armor ? "items.armor.armor." : "items.weapon.melee.meleeweapon.";
        string key = armor ? "items.armor." + item.DefinitionId.Replace("armor_", "") + "armor"
            : "items.weapon.melee." + item.DefinitionId.Replace("_", "");
        var entries = Table("items");
        var title = entries.GetValueOrDefault(key + ".name", ItemTitle(item));
        var text = entries.GetValueOrDefault(key + ".desc", item.DescriptionZh);
        if (item.EquipmentStats is { } stats)
            text += "\n\n" + T(category + (armor ? "avg_absorb" : "stats_unknown"))
                .Replace("%1$d", stats.Tier.ToString()).Replace("%2$d", stats.Minimum.ToString())
                .Replace("%3$d", stats.Maximum.ToString()).Replace("%4$d", item.StrReq.ToString());
        if (hero.EffectiveStrength < item.StrReq) text += " " + T(category + "probably_too_heavy");
        if (entries.TryGetValue(key + ".stats_desc", out var extra) && extra.Length > 0 && !extra.Contains('%'))
            text += "\n\n" + extra;
        return (title, text);
    }

    private RewardView RewardPanel(MenuLayer layer)
    {
        var panel = InventoryDialog<RewardView>(layer, "reward", centerOnScreen: true);
        panel.DismissRequested += () => { if (CanUseInventory(layer)) layer.Close(); };
        return panel;
    }

    private void PreviewReward(DungeonViewSnapshot snapshot, MenuLayer parent, string title, string description,
        ItemSpriteRect icon, Action confirm, string confirmKey = "ConfirmReward", string cancelKey = "CancelReward")
    {
        var layer = MenuLayer.Open(this, "RewardPreview");
        var session = ViewSessionToken;
        var panel = RewardPanel(layer);
        panel.BindPreview(new(SpdUiAtlas.GetItemSprite(icon), title, description),
            confirmKey, T(GhostKey + "confirm"), cancelKey, T(GhostKey + "cancel"));
        bool Current() => session == ViewSessionToken && HasActiveViewSession && !HasPendingIntentRequest &&
            ReferenceEquals(snapshot, _latestSnapshot);
        panel.ConfirmRequested += () =>
        {
            if (!CanUseInventory(layer) || !Current() || !IsInstanceValid(parent)) return;
            layer.Close();
            if (!CanUseInventory(parent)) return;
            parent.Close();
            if (Current()) confirm();
        };
    }
}
