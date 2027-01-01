// SPD 4.0.3 (0fbf411d), RankingsScene, WndRanking and WndScoreBreakdown. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya, Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.persistence;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

// 详情取自该局结束时的记录，不能从当前存档或全局徽章补齐旧局。
public sealed partial class RankingsView : Control
{
    private const string Stats = "windows.wndranking$statstab.";
    private const string Scene = "scenes.rankingsscene.";
    private const HorizontalAlignment Left = HorizontalAlignment.Left;
    private const HorizontalAlignment Right = HorizontalAlignment.Right;

    internal static void Populate(TitlePage host, MenuLayer page)
    {
        var records = UiScenes.Add<RankingsView>(page.Surface, "menu/rankings/records");
        records.Bind(page, entry => Open(host, entry));
    }

    private void Bind(MenuLayer page, Action<RankingEntry> open)
    {
        var profile = SpdSessionNavigation.Progress;
        int count = profile.Rankings.Length;
        var list = this;
        var empty = Caption(list, "Empty", T(Scene + "no_games"));
        empty.AddThemeColorOverride("font_color", SpdUiAtlas.MutedGrey);
        empty.Visible = count == 0;
        var total = Caption(list, "Total", $"{T(Scene + "total")} {profile.Wins}/{profile.Games}");
        total.Visible = count > 0 && profile.Games >= PlayerProgress.TableSize;
        if (count == 0)
        {
            page.Page(T(Scene + "title"), "rankings", s => empty.Position = ((s - empty.Size) / 2).Round());
            return;
        }

        var buttons = new List<Button>();
        foreach (var entry in profile.Rankings)
        {
            var row = UiScenes.Add<RankingRecordView>(list, "component/rankings/record");
            row.Name = "Record" + buttons.Count;
            BindButton(row, () => open(entry));
            buttons.Add(row);
            row.Bind(entry, buttons.Count, entry.Id == profile.LastGame);
        }

        page.Page(T(Scene + "title"), "rankings", size =>
        {
            int step = Math.Clamp((int)(size.Y - 42) / count, 12, 20);
            float y = Mathf.Round((size.Y - count * step) / 2);
            for (int i = 0; i < count; i++)
            {
                buttons[i].Position = new(Mathf.Round(size.X / 2) - 80, y + step * i);
                buttons[i].Size = new(160, step);
                foreach (var c in buttons[i].GetChildren().OfType<Control>())
                    c.Position = new(c.Position.X, Mathf.Floor((step - 16) / 2f));
                if (buttons[i].GetNodeOrNull<Polygon2D>("Latest") is { } glow) glow.Position = new(10, step / 2);
            }
            total.Position = new(Mathf.Round(size.X / 2) - 85, y + count * step + 3);
        });
    }

    internal static void Digits(Control icon, string name, string text, float y, HorizontalAlignment align, Color? color = null)
    {
        if (text.Length == 0) return;
        var label = UiScenes.Create<Label>("component/common/digits");
        label.Name = name;
        label.Text = text;
        label.HorizontalAlignment = align;
        SpdTypography.ApplyBitmap(label);
        label.AddThemeColorOverride("font_color", color ?? Colors.White);
        Put(icon, label, 0, y, align == Right ? icon.Size.X - 1 : icon.Size.X, 8);
        // 水袋的 10/20 等长角标保留完整字形和末尾描边，仅在超宽时横向缩放。
        float width = label.GetMinimumSize().X + 1;
        if (width > icon.Size.X) label.Scale = new(Math.Min(.8f, icon.Size.X / width), 1);
    }

    private static void Open(Control host, RankingEntry entry)
    {
        if (entry.Details is not { } details)
        {
            MenuLayer.Open(host, "NoRankingDetails").Message(T(Scene + "no_info"));
            return;
        }
        MenuLayer.Open(host, "RankingDetails").Tabs(127, 159, ["rankings", "talent", "backpack_lrg", "badges"],
            (body, index) =>
            {
                switch (index)
                {
                    case 0: Statistics(host, body, entry, details); break;
                    case 1: Talents(host, body, entry, details.Warrior); break;
                    case 2: Equipment(host, body, details); break;
                    case 3: Badges(host, body, details.Badges); break;
                }
            });
    }

    private static void Statistics(Control host, Control body, RankingEntry entry, RankingDetails details)
    {
        var sheet = UiScenes.Add<RankingStatsView>(body, "panel/rankings/statistics");
        sheet.ScoreRequested += () => Score(host, entry);
        sheet.Bind(entry, details);
        if (entry.Seed is < 0 or >= DungeonSeed.Count || !SpdSessionNavigation.Progress.Has(PlayerBadges.Victory)) return;
        TextureRect seed = null!;
        var copy = Btn(body, "CopySeed", T(Stats + "copy_seed"), 0, 131, 115, 16, () =>
        {
            var prompt = MenuLayer.Open(host, "ConfirmSeed");
            prompt.Detail(T(Stats + "copy_seed"), "seed", T(Stats + "copy_seed_desc"), footer: rows =>
            {
                Btn(Row(rows, 18), "UseSeed", T(Stats + "copy_seed_copy"), 0, 0, 116, 18, () =>
                {
                    DesktopPreferences.RankingSeed = entry.Seed;
                    DesktopPreferences.Save();
                    seed.Modulate = Colors.LightGreen;
                    prompt.Close();
                }, "red_button");
                Btn(Row(rows, 18), "Cancel", T(Stats + "copy_seed_cancel"), 0, 0, 116, 18, prompt.Close);
            });
        }, "red_button");
        seed = Art(copy, "seed", 5, 1, 14);
        if (DesktopPreferences.RankingSeed == entry.Seed) seed.Modulate = Colors.LightGreen;
    }

    private static void Score(Control host, RankingEntry entry)
    {
        var layer = MenuLayer.Open(host, "ScoreBreakdown");
        var panel = (RankingScoreView)layer.PanelView("rankings/score");
        layer.Mount(panel);
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center, Control.LayoutPresetMode.KeepSize);
        panel.Bind(entry);
    }

    private static void Talents(Control host, Control body, RankingEntry entry, WarriorState state)
    {
        int tiers = entry.Level < 6 ? 1 : 2;
        for (int tier = 1; tier <= tiers; tier++)
        {
            int y = (tier - 1) * 45;
            var block = UiScenes.Add<Control>(body, "component/rankings/tier");
            block.Position = new(0, y);
            FitTitle(block.GetNode<Label>("Title"), HeroPreview.TierTitle(tier));
            var line = block.GetNode<Control>("Talents");
            if (entry.Hero != "warrior")
            {
                HeroPreview.BindHeroTier(host, line, entry.Hero, tier);
                continue;
            }
            var slots = Enum.GetValues<WarriorTalent>().Where(t => WarriorState.Tier(t) == tier).ToArray();
            for (int i = 0; i < slots.Length; i++)
            {
                var talent = slots[i];
                string id = state.Replacements?.GetValueOrDefault(talent)
                    ?? System.Text.Json.JsonNamingPolicy.SnakeCaseLower.ConvertName(talent.ToString());
                string icon = "talents/" + id;
                var button = HeroPreview.AddTalentButton(line, i, slots.Length, tier, id, icon);
                int rank = state.Ranks.GetValueOrDefault(talent);
                for (int pip = 0; pip < rank; pip++)
                    Divider(button, 2 + 8 * pip, 20, 7, 4).Color = SpdUiAtlas.TitleGold;
                string key = "actors.hero.talent." + id;
                button.TooltipText = T(key + ".title") + (rank == 0 ? "" : $" +{rank}");
                button.Pressed += () => MenuLayer.Open(host, "RankedTalent").Detail(button.TooltipText, icon, T(key + ".desc"));
            }
        }
        float top = tiers * 45 - 2;
        Put(body, HeroPreview.TierLock("unlock_tier" + (tiers + 1)), 0, top, body.Size.X, body.Size.Y - top);
    }

    private static void Equipment(Control host, Control body, RankingDetails details)
    {
        int offset = 0;
        foreach (var item in details.Items)
        {
            bool equipped = item.Slot == 0;
            var definition = ItemCatalog.Get(item.Definition);
            string key = DungeonPage.ItemKey(item.Definition);
            var names = Table("items");
            string name = names.GetValueOrDefault(key + ".name", AdventureText.Item(definition.NameZh));
            string level = item.Level == 0 ? "" : item.Level.ToString("+0;-0");
            string quantity = item.Definition == ItemDefinitionId.Waterskin ? item.Quantity + "/20" :
                item.Quantity > 1 ? item.Quantity.ToString() : "";
            var button = UiScenes.Add<Button>(body, "component/rankings/item");
            button.Name = equipped ? "Equipped" + offset : "Quick" + item.Slot;
            button.Position = equipped ? new(0, offset++ * 20) : new((item.Slot - 1) * 16, 130);
            BindButton(button, () => MenuLayer.Open(host, "RankedItem").Detail(name + level, "backpack",
                names.GetValueOrDefault(key + ".desc", definition.DescriptionZh)));
            button.TooltipText = name + level;
            var bg = button.GetNode<ColorRect>("Background");
            var image = bg.GetNode<TextureRect>("Icon");
            image.Texture = SpdUiAtlas.GetItemSprite(definition.SpriteRect);
            if (!equipped)
            {
                button.Size = bg.Size = new(16, 16);
                image.Position = Vector2.Zero;
            }
            Digits(bg, "Quantity", quantity, 0, Left);
            Digits(bg, "UpgradeBadge", level, bg.Size.Y - 7, Right,
                item.Level > 0 ? new Color("44ff44") : new Color("ff4444"));
            if (equipped) Text(button, name + level, 22, 0, 93, 20, 8, null, Left);
        }
    }

    private static void Badges(Control host, Control body, PlayerBadges badges)
    {
        var table = Table("misc");
        var rows = Rows(ListView(body, 0, 0, 115, 147));
        foreach (var (id, flag) in MenuLibrary.BadgeIds)
        {
            if (!badges.HasFlag(flag)) continue;
            string key = "badges$badge." + id;
            string title = table[key + ".title"];
            var button = Btn(Row(rows, 20), id, "", 0, 0, 111, 20,
                () => MenuLibrary.BadgeDetail(host, id, true), "");
            Art(button, "badges/" + id, 0, 0, 19);
            Text(button, title, 22, 0, 89, 20, 7, null, Left);
        }
    }
}
