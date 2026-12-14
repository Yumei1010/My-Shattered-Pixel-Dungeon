// Shattered Pixel Dungeon 4.0.3 (0fbf411d), Talent and WndHeroInfo.
// Copyright (C) 2012-2015 Oleg Dolya, 2014-2026 Evan Debenham. GPL-3.0-or-later.
using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

internal static class HeroPreview
{
    private record Profile(string Gear, string Tier1, string Tier2, string Shared, string First, string Second, string Skills);
    private static readonly Dictionary<string, Profile> Profiles = new()
    {
        ["warrior"] = new("seal worn_shortsword scroll_isaz", "hearty_meal veterans_intuition provoked_anger iron_will",
            "iron_stomach liquid_willpower runic_transference lethal_momentum improvised_projectiles", "hold_fast strongman",
            "berserker endless_rage deathless_fury enraged_catalyst", "gladiator cleave lethal_defense enhanced_combo", "heroic_leap shockwave endure"),
        ["mage"] = new("mages_staff wand_magic_missile scroll_isaz", "empowering_meal scholars_intuition lingering_magic backup_barrier",
            "energizing_meal inscribed_power wand_preservation arcane_vision shield_battery", "desperate_power ally_warp",
            "battlemage empowered_strike mystical_charge excess_charge", "warlock soul_eater soul_siphon necromancers_minions", "elemental_blast wild_magic warp_beacon"),
        ["rogue"] = new("artifact_cloak dagger scroll_isaz", "cached_rations thiefs_intuition sucker_punch protective_shadows",
            "mystical_meal inscribed_stealth wide_search silent_steps rogues_foresight", "enhanced_rings light_cloak",
            "assassin enhanced_lethality assassins_reach bounty_hunter", "freerunner evasive_armor projectile_momentum speedy_stealth", "smoke_bomb death_mark shadow_clone"),
        ["huntress"] = new("spirit_bow gloves scroll_isaz", "natures_bounty survivalists_intuition followup_strike natures_aid",
            "invigorating_meal liquid_nature rejuvenating_steps heightened_senses durable_projectiles", "point_blank seer_shot",
            "sniper farsight shared_enchantment shared_upgrades", "warden durable_tips barkskin shielding_dew", "spectral_blades natures_power spirit_hawk"),
        ["duelist"] = new("rapier war_hammer throwing_spike scroll_isaz", "strengthening_meal adventurers_intuition patient_strike aggressive_barrier",
            "focused_meal liquid_agility weapon_recharging lethal_haste swift_equip", "precise_assault deadly_followup",
            "champion varied_charge twin_upgrades combined_lethality", "monk unencumbered_spirit monastic_vigor combined_energy", "challenge elemental_strike feint"),
        ["cleric"] = new("artifact_tome cudgel scroll_isaz", "satiated_spells holy_intuition searing_light shield_of_light",
            "enlightening_meal recall_inscription sunray divine_sense bless", "cleanse light_reading",
            "priest holy_lance hallowed_ground mnemonic_prayer", "paladin lay_on_hands aura_of_protection wall_of_light", "ascended_form trinity power_of_many")
    };

    internal static string ClassIcon(string id) => Profiles[id].Gear.Split(' ')[0];

    public static void Open(Control host, string id)
    {
        var p = Profiles[id];
        var gear = p.Gear.Split(' ');
        const string prefix = "windows.wndheroinfo.";
        MenuLayer.Open(host).Tabs(132, 136, ["items/" + gear[0], "talent", "items/mask", "items/crown"], (body, index) =>
        {
            string[] keys = ["", "talents", "subclasses", "abilities"];
            string key = prefix + keys[index];
            var title = index == 0 ? T("actors.hero.heroclass." + id) : T(key);
            Text(body, title, 0, 0, 120, 12, 9, SpdUiAtlas.TitleGold);
            var rows = Rows(Put(body, new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }, 0, 15, 120, 109));
            if (index == 0)
            {
                int n = 0;
                foreach (var paragraph in T("actors.hero.heroclass." + id + "_desc").Split("\n\n"))
                {
                    var row = Line(rows);
                    Art(row, "items/" + gear[Math.Min(n++, gear.Length - 1)], 0, 0, 14).SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
                    Rich(row, paragraph).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                }
                return;
            }
            Rich(rows, T(key + "_msg"));
            if (index == 1)
            {
                Talents(host, rows, p.Tier1, 1);
                Talents(host, rows, p.Tier2, 2);
                return;
            }
            foreach (var entry in index == 2 ? new[] { p.First, p.Second } : p.Skills.Split(' '))
            {
                string token = entry.Split(' ')[0];
                string path = index == 2 ? "actors.hero.herosubclass." + token : "actors.hero.abilities." + id + "." + token.Replace("_", "");
                var row = Line(rows);
                Rich(row, T(path + (index == 2 ? "_short_desc" : ".short_desc"))).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                var button = Btn(row, "Info_" + token, "", 0, 0, 14, 14, () =>
                {
                    var detail = MenuLayer.Open(host, "AbilityDetail");
                    if (index == 2)
                        detail.Detail(T(path), "hero_icons/" + token, T(path + "_desc"), footer: r => Talents(host, r, p.Shared + entry[token.Length..], 3));
                    else detail.Detail(T(path + ".name"), "hero_icons/" + token, T(path + ".desc"));
                }, "");
                button.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
                Art(button, "info", 0, 0, 14);
            }
        }, right: true);
    }

    private static HBoxContainer Line(Control rows)
    {
        var line = new HBoxContainer { CustomMinimumSize = new(0, 18) };
        line.AddThemeConstantOverride("separation", 2);
        rows.AddChild(line);
        return line;
    }

    private static void Talents(Control host, Control rows, string list, int tier)
    {
        string[] ids = list.Split(' ');
        Text(Row(rows, 12), tier == 3 ? T("windows.wndheroinfo.talents") : Language == "eng" ? $"Tier {tier}" : $"{tier}层", 0, 0, 118, 12, 9, SpdUiAtlas.TitleGold);
        var line = Row(rows, 28);
        for (int i = 0; i < ids.Length; i++)
        {
            var id = ids[i];
            var key = "actors.hero.talent." + id;
            var b = Btn(line, "Talent_" + id, "", (i + .5f) * 116 / ids.Length - 10, 0, 20, 26,
                () => MenuLayer.Open(host, "TalentDetail").Detail(T(key + ".title"), "talents/" + id, T(key + ".desc")));
            Art(b, "talents/" + id, 2, 2, 16);
            int count = tier == 3 ? 3 : 2;
            for (int j = 0; j < count; j++) Box(b, "grey_button_tr", 2 + j * 16f / count, 19, 16f / count, 5).MouseFilter = Control.MouseFilterEnum.Ignore;
        }
        Put(rows, new ColorRect { Color = Colors.Black, CustomMinimumSize = new(0, 1) }, 0, 0, 118, 1);
    }
}
