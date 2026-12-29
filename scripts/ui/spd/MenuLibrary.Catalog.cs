// SPD 4.0.3 (0fbf411d), Catalog, WndJournal.CatalogTab. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya, Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

internal static partial class MenuLibrary
{
    private const string CatalogText = "windows.wndjournal$catalogtab.";
    private sealed record Section(string Name, string[] Entries);

    // 从物品定义分组。卷轴和药剂的本局外观不能用作永久图鉴的索引。
    private static string[] Of(ItemCategory category, Func<string, bool>? include = null) =>
        ItemCatalog.All.Where(item => item.Category == category && !item.Id.Contains("__") &&
            (include == null || include(item.Id))).Select(item => item.Id).ToArray();

    private static readonly Section[] Equipment =
    [
        new("melee_weapons", ItemCatalog.All.Where(d => d.Category == ItemCategory.Weapon && d.Id != "mirror_sword")
            .OrderBy(d => d.Tier).Select(d => d.Id).ToArray()),
        new("armor", Of(ItemCategory.Armor)),
        new("enchantments", WeaponModifierRules.Entries.Select(mod => mod.Id).ToArray()),
        new("glyphs", ArmorGlyphRules.Entries.Select(glyph => glyph.Id).ToArray()),
        new("thrown_weapons", ["throwing_stone", "throwing_knife", "throwing_spike", "dart", "fishing_spear",
            "throwing_club", "shuriken", "throwing_spear", "kunai", "bolas", "javelin", "tomahawk",
            "heavy_boomerang", "trident", "throwing_hammer", "force_cube"]),
        new("wands", ["wand_magic_missile", "wand_lightning", "wand_disintegration", "wand_fireblast", "wand_of_corrosion",
            "wand_blast_wave", "wand_of_living_earth", "wand_frost", "wand_prismatic_light", "wand_of_warding",
            "wand_of_transfusion", "wand_of_corruption", "wand_of_regrowth"]),
        new("rings", Of(ItemCategory.Ring)),
        new("artifacts", Of(ItemCategory.Artifact)),
        new("trinkets", Of(ItemCategory.Trinket)),
        new("misc_equipment", ["broken_seal", "spirit_bow", "waterskin", "velvet_pouch",
            "potion_bandolier", "scroll_holder", "magical_holster", "amulet"])
    ];

    private static readonly Section[] Consumables =
    [
        new("potions", ItemCatalog.AllPotionIds.ToArray()),
        new("scrolls", ItemCatalog.AllScrollIds.ToArray()),
        new("seeds", Of(ItemCategory.Seed)),
        new("stones", ["stone_of_enchantment", "stone_of_intuition", "stone_of_detect_magic", "stone_of_flock",
            "stone_of_shock", "stone_of_blink", "stone_of_deep_sleep", "stone_of_clairvoyance", "stone_of_aggression",
            "stone_of_blast", "stone_of_fear", "stone_of_augmentation"]),
        new("food", ["ration", "pasty", "mystery_meat", "chargrilled_meat", "stewed_meat", "frozen_carpaccio",
            "small_ration", "berry", "supply_ration", "blandfruit", "phantom_meat", "meat_pie"]),
        new("exotic_potions", Of(ItemCategory.Potion, id => !ItemCatalog.AllPotionIds.Contains(id))),
        new("exotic_scrolls", Of(ItemCategory.Scroll, id => !ItemCatalog.AllScrollIds.Contains(id))),
        new("bombs", Of(ItemCategory.Bomb, id => id != "double_bomb")),
        new("tipped_darts", Of(ItemCategory.MissileWeapon, id => id.EndsWith("_dart"))),
        new("brews_elixirs", [.. Of(ItemCategory.Brew), .. Of(ItemCategory.Elixir)]),
        new("spells", Of(ItemCategory.Spell)),
        new("misc_consumables", ["gold", "energy_crystal", "dewdrop", .. Of(ItemCategory.Key),
            .. Of(ItemCategory.Catalyst), "stylus", "torch", "honeypot", "ankh",
            .. Of(ItemCategory.Quest, id => id != "amulet"), "kings_crown", "liquid_metal", "arcane_resin",
            .. Of(ItemCategory.Remains)])
    ];

    private static void Catalog(Control host, Control rows, int group, ulong pages, Action<int> read)
    {
        if (group == 2) { Bestiary(host, rows); return; }
        if (group == 3) { Lore(host, rows, pages, read); return; }
        var sections = group == 0 ? Equipment : Consumables;
        var known = SpdSessionNavigation.Progress.Discoveries;
        int Count(Section section) => section.Entries.Count(known.Contains);
        CatalogHeading(rows, group == 0 ? "equipment" : "consumables", sections.Sum(Count), sections.Sum(s => s.Entries.Length));
        foreach (var section in sections)
        {
            string key = section.Name;
            CatalogGroup(rows, T($"journal.catalog.{key}.title"), Count(section), section.Entries.Length);
            int i = 0;
            Control line = null!;
            foreach (string id in section.Entries)
            {
                if (i % 12 == 0) line = Row(rows, 17);
                bool seen = known.Contains(id);
                var texture = CatalogTexture(host as DungeonPage, key, id, seen);
                string? mark = seen ? TypeIcon(key, id) : null;
                CatalogCell(line, i++ % 12, id, texture, seen, () => ItemDetails(host, key, id, texture, seen), mark);
            }
        }
    }

    private static void CatalogHeading(Control rows, string id, int seen, int total) =>
        CatalogCaption(Row(rows, 9), T(CatalogText + "title_" + id), seen, total, heading: true);

    private static void CatalogGroup(Control rows, string title, int seen, int total) =>
        CatalogCaption(Row(rows, 8.5f), TitleCase(title), seen, total);

    // 标题和进度分别着色。先给完整计数留宽度，再排长标题，双栏故事共用同一行。
    private static void CatalogCaption(Control row, string title, int seen, int total, bool heading = false,
        float left = 0, float width = 216)
    {
        int size = heading ? 9 : 7;
        string count = $"({seen}/{total})" + (heading ? "" : ":");
        var font = SpdTypography.DialogFont(size);
        float countWidth = Mathf.Ceil(MenuWidgets.Font.GetStringSize(count, fontSize: size).X);
        const int gap = 2;
        float titleWidth = Mathf.Ceil(font.GetStringSize(title, fontSize: size).X);
        var name = Text(row, title, left, 0, titleWidth, 9, size, SpdUiAtlas.TitleGold, HorizontalAlignment.Left, font);
        if (!heading) titleWidth = Math.Max(titleWidth, SpdTypography.CaptionWidth(name));
        titleWidth = Math.Min(width - countWidth - gap, titleWidth);
        if (heading) left += Mathf.Round((width - titleWidth - gap - countWidth) / 2);
        name.Position = new(left, 0);
        name.Size = new(titleWidth, 9);
        var progress = Text(row, count, left + titleWidth + gap, 0, countWidth, 9, size, Colors.White);
        if (heading)
        {
            name.Name = "CatalogTitle";
            progress.Name = "CatalogCount";
        }
    }

    private static Button CatalogCell(Control line, int column, string id, Texture2D texture, bool seen, Action pressed,
        string? mark = null, bool lore = false)
    {
        var cell = Btn(line, "Catalog_" + id, "", column * 18, 0, 17, 17, pressed, "");
        Put(cell, new ColorRect { Color = new Color(seen ? "4b4e45" : lore ? "874e7c" : "7d4e73"),
            MouseFilter = Control.MouseFilterEnum.Ignore }, 0, 0, 17, 17);
        Put(cell, new TextureRect
        {
            Name = "Sprite", Texture = texture, MouseFilter = Control.MouseFilterEnum.Ignore,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = texture.GetWidth() > 16 || texture.GetHeight() > 16
                ? TextureRect.StretchModeEnum.KeepAspectCentered : TextureRect.StretchModeEnum.KeepCentered,
            Modulate = seen ? Colors.White : Colors.Black
        }, 0, 0, 16, 16);
        if (mark != null) Art(cell, "item_icons/" + mark, 10, 0, 7).Name = "TypeIcon";
        return cell;
    }

    internal static string? TypeIcon(string group, string id)
    {
        if (group is not ("potions" or "exotic_potions" or "scrolls" or "exotic_scrolls" or "rings")) return null;
        return id switch
        {
            "ring_sharpshooting" => "ring_sharpshoot",
            "potion_mind_vision" => "potion_mindvis", "potion_liquid_flame" => "potion_liqflame",
            "potion_toxic_gas" => "potion_toxicgas", "potion_invisibility" => "potion_invis",
            "potion_levitation" => "potion_levitate", "potion_paralytic_gas" => "potion_paragas",
            "potion_experience" => "potion_exp", "potion_of_magical_sight" => "potion_magisight",
            "potion_of_snap_freeze" => "potion_snapfreez", "potion_of_dragons_breath" => "potion_drgbreath",
            "potion_of_corrosive_gas" => "potion_corrogas", "potion_of_shrouding_fog" => "potion_shroudfog",
            "potion_of_storm_clouds" => "potion_strmcloud", "potion_of_earthen_armor" => "potion_eartharmr",
            "potion_of_cleansing" => "potion_cleanse", "potion_of_divine_inspiration" => "potion_divine",
            "scroll_remove_curse" => "scroll_remcurse", "scroll_mirror_image" => "scroll_mirrorimg",
            "scroll_recharging" => "scroll_recharge", "scroll_teleportation" => "scroll_teleport",
            "scroll_magic_mapping" => "scroll_magicmap", "scroll_retribution" => "scroll_retrib",
            "scroll_transmutation" => "scroll_transmute", "scroll_of_enchantment" => "scroll_enchant",
            "scroll_of_divination" => "scroll_divinate", "scroll_of_anti_magic" => "scroll_antimagic",
            "scroll_of_prismatic_image" => "scroll_prisimg", "scroll_of_mystical_energy" => "scroll_mystenrg",
            "scroll_of_sirens_song" => "scroll_siren", "scroll_of_psionic_blast" => "scroll_psiblast",
            "scroll_of_metamorphosis" => "scroll_metamorph", _ => id.Replace("_of_", "_")
        };
    }

    private static readonly Dictionary<string, Texture2D> CatalogTextures = [];

    private static Texture2D CatalogTexture(DungeonPage? game, string group, string id, bool seen)
    {
        // 单局图形不写入跨局缓存。标题页和仅在其他存档发现过的物品均用通用轮廓。
        string? holder = group switch
        {
            "potions" or "exotic_potions" => "potion",
            "scrolls" or "exotic_scrolls" => "scroll",
            "rings" => "ring",
            _ => null
        };
        if (holder != null && seen)
            return game?.IdentifiedCatalogSprite(id) ?? ArtTexture($"items/{holder}_holder");
        if (!seen && group == "exotic_potions") id = ItemDefinitionId.PotionHealing;
        id = group switch
        {
            "enchantments" => "worn_shortsword",
            "glyphs" => "armor_cloth",
            _ => id
        };
        if (!CatalogTextures.TryGetValue(id, out var texture))
            CatalogTextures[id] = texture = SpdUiAtlas.GetItemSprite(id);
        return texture;
    }

    private static void CatalogDetail(Control host, string title, Texture2D texture, bool seen, string description)
    {
        var layer = MenuLayer.Open(host, "CatalogDetail");
        layer.Detail(seen ? TitleCase(title) : "???", "items/something", description, configureIcon: image =>
        {
            image.Texture = texture;
            image.Modulate = seen ? Colors.White : Colors.Black;
        });
    }

    // 同一个类型可有多种背包外观。用定义和本地词表找出固定的图鉴说明。
    private static readonly Lazy<Dictionary<string, string>> CatalogKeys = new(() =>
    {
        var table = Table("items", "zhs");
        var keys = table.Keys.Where(k => k.EndsWith(".name")).Select(k => k[..^5]).ToArray();
        var result = new Dictionary<string, string>();
        foreach (var definition in ItemCatalog.All)
        {
            string id = definition.Id;
            string key = DungeonPage.ItemKey(id);
            if (key == "")
            {
                string raw = id.Replace("_", "");
                string suffix = definition.Category switch
                {
                    ItemCategory.Potion when !id.StartsWith("potion_of_") => "potionof" + raw[6..],
                    ItemCategory.Scroll when !id.StartsWith("scroll_of_") => "scrollof" + raw[6..],
                    ItemCategory.Ring => "ringof" + raw[4..],
                    ItemCategory.Armor when id.StartsWith("armor_") => raw[5..] + "armor",
                    _ => raw
                };
                key = keys.FirstOrDefault(k => k.EndsWith("." + suffix)) ??
                    keys.FirstOrDefault(k => table[k + ".name"] == definition.NameZh) ?? "";
            }
            if (key != "") result[id] = key;
        }
        return result;
    });

    internal static string CatalogItemKey(string id) => CatalogKeys.Value.GetValueOrDefault(id, "");

    private static void ItemDetails(Control host, string group, string id, Texture2D texture, bool seen)
    {
        var table = Table("items");
        string prefix = group switch
        {
            "enchantments" => id.StartsWith("ench_") ? "items.weapon.enchantments." : "items.weapon.curses.",
            "glyphs" => id.StartsWith("glyph_") ? "items.armor.glyphs." : "items.armor.curses.",
            _ => ""
        };
        string key = prefix == "" ? CatalogItemKey(id) :
            prefix + id[(id.StartsWith("curse_") ? 10 : id.IndexOf('_') + 1)..].Replace("_", "");
        if (!seen)
        {
            string type = group switch { "glyphs" => "glyph", "enchantments" => "enchantment", _ => "item" };
            string hint = table.GetValueOrDefault(key + ".discover_hint", table["items.item.discover_hint"]);
            CatalogDetail(host, "", texture, false, T(CatalogText + "not_seen_" + type) + "\n\n" + hint);
            return;
        }
        var def = ItemCatalog.TryGet(id, out var found) ? found : null;
        string fallback = def?.NameZh ?? (group == "glyphs" ? ArmorGlyphRules.Entries.First(e => e.Id == id).Name
            : WeaponModifierRules.Entries.First(e => e.Id == id).Prefix);
        string title = table.GetValueOrDefault(key + ".name", fallback).Replace("%s", "").Trim();
        string desc = table.GetValueOrDefault(key + ".desc", def?.DescriptionZh ?? fallback);
        if (desc.Contains('%')) desc = def?.DescriptionZh ?? fallback;
        if (def?.Category == ItemCategory.Weapon)
            desc += "\n\n" + T("items.weapon.melee.meleeweapon.stats_known")
                .Replace("%1$d", def.Tier.ToString()).Replace("%2$d", EquipmentRules.ComputeWeaponMin(def, 0).ToString())
                .Replace("%3$d", EquipmentRules.ComputeWeaponMax(def, 0).ToString())
                .Replace("%4$d", EquipmentRules.ComputeStrReq(def, 0).ToString());
        if (def?.Category == ItemCategory.Wand)
            desc += "\n\n" + DungeonPage.CatalogWandMarkup(host as DungeonPage, def);
        CatalogDetail(host, title, texture, true, desc);
    }
}
