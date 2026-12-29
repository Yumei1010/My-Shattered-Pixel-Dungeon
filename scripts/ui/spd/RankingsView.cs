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
internal static class RankingsView
{
    private const string Stats = "windows.wndranking$statstab.";
    private const string Breakdown = "windows.wndscorebreakdown.";
    private const string Scene = "scenes.rankingsscene.";
    private const HorizontalAlignment Left = HorizontalAlignment.Left;
    private const HorizontalAlignment Right = HorizontalAlignment.Right;

    public static void Populate(TitlePage host, MenuLayer page)
    {
        var profile = SpdSessionNavigation.Progress;
        int count = profile.Rankings.Length;
        if (count == 0)
        {
            var empty = Text(page.Surface, T(Scene + "no_games"), 0, 0, 280, 16, 8, SpdUiAtlas.MutedGrey);
            page.Page(T(Scene + "title"), "rankings", s => empty.Position = ((s - empty.Size) / 2).Round());
            return;
        }

        var buttons = new List<Button>();
        foreach (var entry in profile.Rankings)
        {
            var row = Btn(page.Surface, "Record" + buttons.Count, "", 0, 0, 160, 20, () => Open(host, entry), "");
            buttons.Add(row);
            bool dim = buttons.Count % 2 == 0;
            var color = entry.Won ? new Color(dim ? "b2b25f" : "ffff88") : new Color(dim ? "888888" : "dddddd");
            if (entry.Id == profile.LastGame)
            {
                var rays = new Polygon2D { Name = "Latest", Position = new(11, 10), Color = new(color, .15f) };
                var points = new List<Vector2>();
                for (int i = 0; i < 6; i++)
                {
                    float angle = i * Mathf.Tau / 6;
                    points.Add(Vector2.Right.Rotated(angle) * 24);
                    points.Add(Vector2.Right.Rotated(angle + .36f) * 24);
                    points.Add(Vector2.Right.Rotated(angle + .7f) * 4);
                }
                rays.Polygon = points.ToArray();
                row.AddChild(rays);
                rays.CreateTween().SetLoops().TweenProperty(rays, "rotation", Mathf.Tau, 4).From(0f);
            }
            string icon = entry.CustomSeed != null ? "seed" : entry.Won ? "items/amulet" : "items/tomb";
            // 满榜时第十一条保留记录只显示图标，不标名次。
            int? rank = buttons.Count < PlayerProgress.TableSize ? buttons.Count : null;
            RecordNumber(row, icon, 2, "RankNumber", rank, color);
            Text(row, Cause(entry), 20, 2, 104, 16, 7, color, Left);
            if (!entry.Won) RecordNumber(row, "stairs", 124, "DepthNumber", entry.Depth, color);
            RecordNumber(row, "items/" + HeroPreview.ClassIcon(entry.Hero), 141, "LevelNumber", entry.Level, color);
        }

        var total = Text(page.Surface, $"{T(Scene + "total")} {profile.Wins}/{profile.Games}", 0, 0, 170, 12, 8);
        total.Visible = profile.Games >= PlayerProgress.TableSize;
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

    private static void RecordNumber(Button row, string icon, int x, string name, int? value, Color color)
    {
        // 行高会随记录数变化。数字随图标一起移动，中心始终比图标低一个逻辑像素。
        var image = Art(row, icon, x, 2, 16);
        if (value is int number) Digits(image, name, number.ToString(), 5, HorizontalAlignment.Center, color);
    }

    private static void Digits(Control icon, string name, string text, float y, HorizontalAlignment align, Color? color = null)
    {
        if (text.Length == 0) return;
        var label = new Label
        {
            Name = name, Text = text, HorizontalAlignment = align, MouseFilter = Control.MouseFilterEnum.Ignore
        };
        SpdTypography.ApplyBitmap(label);
        label.AddThemeColorOverride("font_color", color ?? Colors.White);
        Put(icon, label, 0, y, align == Right ? icon.Size.X - 1 : icon.Size.X, 8);
        // 水袋的 10/20 等长角标保留完整字形和末尾描边，仅在超宽时横向缩放。
        float width = label.GetMinimumSize().X + 1;
        if (width > icon.Size.X) label.Scale = new(Math.Min(.8f, icon.Size.X / width), 1);
    }

    private static string Cause(RankingEntry entry)
    {
        if (entry.Won) return Table("misc")["rankings$record.won"];
        if (entry.Cause.Contains("饥饿")) return T("actors.buffs.hunger.rankings_desc");
        if (entry.Cause.Contains("黏咕") || entry.Cause.Contains("粘咕")) return T("actors.mobs.goo.rankings_desc");
        if (entry.Cause.Contains("毒气")) return T("actors.blobs.toxicgas.rankings_desc");
        // 旧局只保存了中文死因。仅翻译能精确识别的怪物和状态。
        var names = Table("actors");
        foreach (var (key, name) in Table("actors", "zhs"))
        {
            if (name.Length == 0 || !key.EndsWith(".name", StringComparison.Ordinal)) continue;
            if (key.StartsWith("actors.mobs.", StringComparison.Ordinal) && entry.Cause.Contains($"被 {name} 击败"))
                return names.GetValueOrDefault(key[..^4] + "rankings_desc",
                    T("actors.mobs.mob.rankings_desc").Replace("%s", names.GetValueOrDefault(key, name)));
            if (key.StartsWith("actors.buffs.", StringComparison.Ordinal) && entry.Cause.Contains($"因{name}而倒下") &&
                names.TryGetValue(key[..^4] + "rankings_desc", out var cause)) return cause;
        }
        return entry.Cause.Length > 0 ? entry.Cause : Table("misc")["rankings$record.something"];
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
        var hero = SpdHeroCatalog.All.First(h => h.Id == entry.Hero);
        Put(body, new TextureRect { Texture = SpdHeroCatalog.GetHudAvatar(hero) }, 0, 0, 16, 16);
        string title = T(Stats + "title").Replace("%1$d", entry.Level.ToString())
            .Replace("%2$s", T("actors.hero.heroclass." + entry.Hero));
        Text(body, title.ToUpperInvariant(), 20, 0, 95, 16, 9, SpdUiAtlas.TitleGold, Left);
        Text(body, entry.Date.ToString("yyyy-MM-dd"), 0, 15, 72, 9, 7, Colors.LightGray, Left);
        Text(body, "v4.0.3", 72, 15, 43, 9, 7, Colors.LightGray, Right);
        Label Stat(int y, string key, string value)
        {
            var color = key == "custom_seed" ? SpdUiAtlas.TitleGold : Colors.White;
            Text(body, T(Stats + key).Trim('_'), 0, y, 62, 9, 7, color, Left);
            var field = Text(body, value, 63, y, 52, 9, 7, color, Left);
            field.Name = "Stat_" + key;
            return field;
        }
        Stat(27, "score", entry.Score.ToString());
        var info = Btn(body, "ScoreButton", "", 100, 24, 15, 15, () => Score(host, entry), "");
        Art(info, "info", 1, 1, 13);
        Stat(36, "str", RunDetails.Strength(details.Strength, details.EffectiveStrength));
        Stat(45, "duration", details.Duration.ToString());
        Stat(54, "depth", entry.Depth.ToString());
        RunDetails.Seed(Stat(63, entry.CustomSeed == null ? "seed" : "custom_seed", ""), entry.Seed, entry.CustomSeed);
        Stat(76, "enemies", RunDetails.Collected(details.Kills, details.PartialTotals));
        Stat(85, "gold", RunDetails.Collected(entry.Gold, details.PartialGold));
        Stat(94, "food", RunDetails.Collected(details.Food, details.PartialTotals));
        Stat(103, "alchemy", RunDetails.Collected(details.Crafted, details.PartialTotals));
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
        var panel = Box(layer.Surface, "window", 0, 0, 127, 152);
        layer.Mount(panel);
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center, Control.LayoutPresetMode.KeepSize);
        var rows = Rows(Put(panel, new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled },
            6, 22, 115, 111));
        var header = Put(panel, new Control(), 6, 6, 115, 16);
        Art(header, "info", 0, 0, 14);
        Text(header, T(Breakdown + "title"), 16, 0, 96, 16, 8, SpdUiAtlas.TitleGold, Left);
        void Line(string key, int value, bool description = true)
        {
            var row = Row(rows, 10);
            Text(row, T(Breakdown + key + (description ? "_title" : "")), 0, 0, 78, 10, 7, null, Left);
            Text(row, value.ToString(), 78, 0, 33, 10, 7, null, Right).Name = "Points_" + key;
            if (!description) return;
            var label = Rich(rows, T(Breakdown + key + "_desc"));
            label.AddThemeFontSizeOverride("normal_font_size", 6);
            label.Modulate = Colors.LightGray;
        }
        Line("progress", entry.Progress);
        Line("treasure", entry.Treasure);
        Line("explore", entry.Exploration);
        Line("bosses", entry.Boss);
        Line("quests", entry.Quest);
        if (entry.Won) Line("win_multiplier", 2, false);
        Text(panel, T(Breakdown + "total"), 6, 135, 78, 11, 8, null, Left);
        Text(panel, entry.Score.ToString(), 84, 135, 33, 11, 8, null, Right).Name = "Points_total";
    }

    private static void Talents(Control host, Control body, RankingEntry entry, WarriorState state)
    {
        int tiers = entry.Level < 6 ? 1 : 2;
        for (int tier = 1; tier <= tiers; tier++)
        {
            int y = (tier - 1) * 45;
            Text(body, HeroPreview.TierTitle(tier), 0, y, 115, 13, 9, SpdUiAtlas.TitleGold);
            Put(body, new ColorRect { Color = Colors.Black }, 0, y + 42, body.Size.X, 1);
            var line = Put(body, new Control(), 2, y + 14, 111, 26);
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
                    Put(button, new ColorRect { Color = SpdUiAtlas.TitleGold, MouseFilter = Control.MouseFilterEnum.Ignore },
                        2 + 8 * pip, 20, 7, 4);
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
            var button = Btn(body, equipped ? "Equipped" + offset : "Quick" + item.Slot, "",
                equipped ? 0 : (item.Slot - 1) * 16, equipped ? offset++ * 20 : 130, equipped ? 115 : 16, equipped ? 20 : 16,
                () => MenuLayer.Open(host, "RankedItem").Detail(name + level, "backpack",
                    names.GetValueOrDefault(key + ".desc", definition.DescriptionZh)), "");
            button.TooltipText = name + level;
            var bg = Put(button, new ColorRect { Color = new Color("505145"), MouseFilter = Control.MouseFilterEnum.Ignore },
                0, 0, equipped ? 19 : 16, equipped ? 19 : 16);
            Put(bg, new TextureRect
            {
                Texture = SpdUiAtlas.GetItemSprite(definition.SpriteRect),
                MouseFilter = Control.MouseFilterEnum.Ignore, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered
            }, equipped ? 2 : 0, equipped ? 2 : 0, 16, 16);
            Digits(bg, "Quantity", quantity, 0, Left);
            Digits(bg, "UpgradeBadge", level, bg.Size.Y - 7, Right,
                item.Level > 0 ? new Color("44ff44") : new Color("ff4444"));
            if (equipped) Text(button, name + level, 22, 0, 93, 20, 8, null, Left);
        }
    }

    private static void Badges(Control host, Control body, PlayerBadges badges)
    {
        var table = Table("misc");
        var rows = Rows(Put(body, new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled },
            0, 0, 115, 147));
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
