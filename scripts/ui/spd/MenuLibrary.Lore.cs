// SPD 4.0.3 (0fbf411d), Bestiary, Document, WndJournal.CatalogTab. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya, Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

internal static partial class MenuLibrary
{
    // 仅显示战士一区可结算的基础种类。图鉴解锁不能反过来揭示本层迷雾中的敌人。
    private static readonly (string Group, MobKind[] Kinds)[] SewerEnemies =
    [
        ("regional", [MobKind.Rat, MobKind.Snake, MobKind.Gnoll, MobKind.Crab, MobKind.Slime, MobKind.Swarm, MobKind.Thief]),
        ("bosses", [MobKind.Goo]),
        ("universal", [MobKind.Piranha, MobKind.Wraith, MobKind.Mimic, MobKind.Statue]),
        ("rare", [MobKind.GoldenMimic]),
        ("quest", [MobKind.FetidRat, MobKind.GnollTrickster, MobKind.GreatCrab])
    ];

    private static void Bestiary(Control host, Control rows)
    {
        ulong mask = SpdSessionNavigation.Progress.SlainKinds;
        bool Known(MobKind kind) => (mask & (1UL << (int)kind)) != 0;
        CatalogHeading(rows, "bestiary", SewerEnemies.Sum(g => g.Kinds.Count(Known)), SewerEnemies.Sum(g => g.Kinds.Length));
        foreach (var (group, kinds) in SewerEnemies)
        {
            CatalogGroup(rows, T($"journal.bestiary.{group}.title"), kinds.Count(Known), kinds.Length);
            var line = Row(rows, 17);
            int column = 0;
            foreach (var kind in kinds)
            {
                string id = kind.ToString().ToLowerInvariant();
                string art = kind switch
                {
                    MobKind.FetidRat => "fetid_rat", MobKind.GreatCrab => "great_crab",
                    MobKind.GnollTrickster => "gnoll_trickster", MobKind.GoldenMimic => "mimic_golden",
                    MobKind.Statue => "statue_tier_0", _ => id
                };
                var texture = GD.Load<SpriteFrames>($"res://resource/animation/actors/{art}.tres").GetFrameTexture("idle", 0);
                string key = "actors.mobs." + id;
                bool seen = Known(kind);
                CatalogCell(line, column++, id, texture, seen, () => CatalogDetail(host, T(key + ".name"),
                    texture, seen, seen ? T(key + ".desc") : T(CatalogText + "not_seen_enemy")));
            }
        }
    }

    private static readonly string[] LoreIcons = ["icons/stairs", "items/sewer_page", "items/prison_page", "items/caves_page", "items/city_page", "items/halls_page"];

    private static void Lore(Control host, Control rows, ulong pages, Action<int> read)
    {
        // 区域故事和随机散页有不同编号。只对已取得的 23–52 位发读页命令。
        string[] books = ["intros", "sewers_guard", "prison_warden", "caves_explorer", "city_warlock", "halls_king"];
        string[] intros = ["dungeon", "sewers", "prison", "caves", "city", "halls"];
        int regions = SpdSessionNavigation.Progress.EnteredSewers ? 2 : 1;
        int Count(int book) => book == 0 ? regions :
            System.Numerics.BitOperations.PopCount((pages >> (23 + (book - 1) * 6)) & 63);
        CatalogHeading(rows, "lore", Enumerable.Range(0, 6).Sum(Count), 36);
        Control heading = null!, line = null!;
        for (int book = 0; book < 6; book++)
        {
            int column = book % 2;
            if (column == 0)
            {
                heading = Row(rows, 8.5f);
                line = Row(rows, 17);
                Put(heading, new ColorRect { Color = new Color("222222"), MouseFilter = Control.MouseFilterEnum.Ignore },
                    107, 0, 1, 26);
            }
            string prefix = "journal.document." + books[book];
            int count = Count(book);
            string title = count > 0 ? T(prefix + ".title") : "???";
            CatalogCaption(heading, title, count, 6, left: column * 108, width: 106);
            var texture = GD.Load<Texture2D>("res://resource/art/" + LoreIcons[book] + ".tres");
            for (int n = 0; n < 6; n++)
            {
                int index = book == 0 ? n - 6 : 23 + (book - 1) * 6 + n;
                bool owned = index < 0 ? n < regions : (pages & (1UL << index)) != 0;
                string key = index < 0 ? prefix + "." + intros[n] : "";
                var cell = CatalogCell(line, column * 6 + n, "lore_" + (book * 6 + n), texture, owned, () =>
                {
                    if (!owned) CatalogDetail(host, "", texture, false, T(CatalogText + "not_seen_lore"));
                    else if (index < 0) MenuLayer.Open(host, "Story").Detail(T(key + ".title"), "stairs", T(key + ".body"), true);
                    else ShowStory(host, index, read);
                }, lore: true);
                if (owned)
                    SpdTypography.ApplyBitmap(Text(cell, (n + 1).ToString(), 9, 0, 8, 8, 8, align: HorizontalAlignment.Right));
            }
        }
    }
}
