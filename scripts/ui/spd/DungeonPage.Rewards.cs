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
        RewardPanel(layer, portrait, TitleCase(T(key + "name")), text, 0, out _);
    }

    private void ShowGhostRewards(DungeonViewSnapshot snapshot, QuestOption[] rewards)
    {
        var (name, mob) = GhostTarget(snapshot);
        var layer = MenuLayer.Open(this, "GhostReward");
        var portrait = new ActorArt(mob, MobVariant.None, 0, null).Load().GetFrameTexture("idle", 0);
        var panel = RewardPanel(layer, portrait, T(GhostKey + name + "_title"),
            T(GhostKey + name) + "\n\n" + T(GhostKey + "give_item"), 32, out int y);
        foreach (var reward in rewards)
        {
            if (reward.Reward is not { } item) continue;
            bool armor = item.Category == ItemCategory.Armor;
            var button = Btn(panel, armor ? "GhostArmor" : "GhostWeapon", "", armor ? 69 : 32, y, 32, 32, () =>
            {
                if (!ReferenceEquals(snapshot, _latestSnapshot) || layer.IsQueuedForDeletion()) return;
                var (title, description) = DescribeGhostReward(snapshot.Hero, item);
                PreviewReward(snapshot, layer, title, description, item.SpriteRect, () => DispatchHeroIntent(reward.Intent));
            }, "red_button");
            InventoryIcon(button, item.SpriteRect, 8, 8);
            Text(button, $"{item.StrReq}?", 9, 0, 22, 8, 7, new Color("ff9900"), HorizontalAlignment.Right);
            button.TooltipText = ItemTitle(item);
        }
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

    private Panel RewardPanel(MenuLayer layer, Texture2D icon, string title, string description, int buttonHeight, out int y)
    {
        var panel = InventoryDialog(layer, 132, 120, centerOnScreen: true);
        Art(panel, "backpack", 6, 6, 16).Texture = icon;
        var label = Text(panel, title, 25, 6, 101, 16, 9, SpdUiAtlas.TitleGold, HorizontalAlignment.Left);
        label.Name = "RewardTitle";
        var text = Rich(panel, description);
        text.Name = "RewardDescription";
        text.Position = new(6, 24);
        text.Size = new(120, 10);
        int height = Math.Min(text.GetContentHeight(), (int)layer.Surface.Size.Y - 44 - buttonHeight);
        text.FitContent = false;
        text.Size = new(120, height);
        text.ScrollActive = true;
        text.MouseFilter = MouseFilterEnum.Stop;
        y = 29 + height;
        panel.Size = new(132, y + buttonHeight + 7);
        return panel;
    }

    private void PreviewReward(DungeonViewSnapshot snapshot, MenuLayer parent, string title, string description,
        ItemSpriteRect icon, Action confirm, string confirmKey = "ConfirmReward", string cancelKey = "CancelReward")
    {
        var layer = MenuLayer.Open(this, "RewardPreview");
        var panel = RewardPanel(layer, SpdUiAtlas.GetItemSprite(icon), title, description, 16, out int y);
        Btn(panel, confirmKey, T(GhostKey + "confirm"), 6, y, 59, 16, () =>
        {
            if (layer.IsQueuedForDeletion() || parent.IsQueuedForDeletion() || HasPendingIntentRequest) return;
            layer.Close();
            parent.Close();
            if (ReferenceEquals(snapshot, _latestSnapshot)) confirm();
        }, "red_button");
        Btn(panel, cancelKey, T(GhostKey + "cancel"), 67, y, 59, 16, layer.Close, "red_button");
    }
}
