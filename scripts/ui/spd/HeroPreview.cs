// Shattered Pixel Dungeon 4.0.3 (0fbf411d), Talent and WndHeroInfo.
// Copyright (C) 2012-2015 Oleg Dolya, 2014-2026 Evan Debenham. GPL-3.0-or-later.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.persistence;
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

    private static readonly Dictionary<string, (int Cost, string Talents)> ArmorSkills = new()
    {
        ["ascended_form"] = (50, "divine_intervention judgement flash heroic_energy"),
        ["power_of_many"] = (35, "beaming_ray life_link stasis heroic_energy"),
        ["trinity"] = (25, "body_form mind_form spirit_form heroic_energy"),
        ["challenge"] = (50, "close_the_gap invigorating_victory elimination_match heroic_energy"),
        ["elemental_strike"] = (25, "elemental_reach striking_force directed_power heroic_energy"),
        ["feint"] = (35, "feigned_retreat expose_weakness counter_ability heroic_energy"),
        ["natures_power"] = (35, "growing_power natures_wrath wild_momentum heroic_energy"),
        ["spectral_blades"] = (25, "fan_of_blades projecting_blades spirit_blades heroic_energy"),
        ["spirit_hawk"] = (35, "eagle_eye go_for_the_eyes swift_spirit heroic_energy"),
        ["elemental_blast"] = (35, "blast_radius elemental_power reactive_barrier heroic_energy"),
        ["warp_beacon"] = (35, "telefrag remote_beacon longrange_warp heroic_energy"),
        ["wild_magic"] = (25, "wild_power fire_everything conserved_magic heroic_energy"),
        ["death_mark"] = (25, "fear_the_reaper deathly_durability double_mark heroic_energy"),
        ["shadow_clone"] = (35, "shadow_blade cloned_armor perfect_copy heroic_energy"),
        ["smoke_bomb"] = (50, "hasty_retreat body_replacement shadow_step heroic_energy"),
        ["endure"] = (50, "sustained_retribution shrug_it_off even_the_odds heroic_energy"),
        ["heroic_leap"] = (35, "body_slam impact_wave double_jump heroic_energy"),
        ["shockwave"] = (35, "expanding_wave striking_wave shock_force heroic_energy"),
    };

    internal static string ClassIcon(string id) => Profiles[id].Gear.Split(' ')[0];

    public static void Open(Control host, string id)
    {
        var p = Profiles[id];
        var gear = p.Gear.Split(' ');
        const string prefix = "windows.wndheroinfo.";
        var tabs = new List<string> { "items/" + gear[0], "talent" };
        var progress = SpdSessionNavigation.Progress;
        if (progress.Has(PlayerBadges.SecondBoss))
        {
            tabs.Add("items/mask");
            if (progress.Has(PlayerBadges.FourthBoss)) tabs.Add("items/crown");
        }
        MenuLayer.Open(host).Tabs(132, 136, [.. tabs], (body, index) =>
        {
            string[] keys = ["", "talents", "subclasses", "abilities"];
            string key = prefix + keys[index];
            var title = index == 0 ? T("actors.hero.heroclass." + id) : T(key);
            Text(body, TitleCase(title), 0, 0, 120, 12, 9, SpdUiAtlas.TitleGold, font: SpdTypography.DialogFont(9));
            var rows = Rows(Put(body, new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }, 0, 18, 120, body.Size.Y - 18));
            if (index != 1) rows.AddThemeConstantOverride("separation", 8);
            if (index == 0)
            {
                int n = 0;
                foreach (var paragraph in T("actors.hero.heroclass." + id + "_desc").Split("\n\n"))
                {
                    var row = Line(rows);
                    // 职业装备在 20 像素图标列内按原尺寸居中，小图标不拉伸。
                    var item = Art(row, "items/" + gear[Math.Min(n++, gear.Length - 1)], 0, 0, 20);
                    item.StretchMode = TextureRect.StretchModeEnum.KeepCentered;
                    item.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
                    Rich(row, paragraph).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                }
                return;
            }
            Rich(rows, T(key + "_msg"));
            if (index == 1)
            {
                Talents(host, rows, p.Tier1, 1);
                bool second = progress.Has(PlayerBadges.Level6);
                if (second) Talents(host, rows, p.Tier2, 2);
                bool third = second && progress.Has(PlayerBadges.Level12 | PlayerBadges.SecondBoss);
                if (third && progress.Has(PlayerBadges.FourthBoss)) return;
                string hint = !second ? "unlock_tier2" : !third ? "unlock_tier3" : "unlock_tier4";
                rows.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
                rows.AddChild(TierLock(hint));
                return;
            }
            foreach (var entry in index == 2 ? new[] { p.First, p.Second } : p.Skills.Split(' '))
            {
                string token = entry.Split(' ')[0];
                string path = index == 2 ? "actors.hero.herosubclass." + token : "actors.hero.abilities." + id + "." + token.Replace("_", "");
                var row = Line(rows);
                Rich(row, T(path + (index == 2 ? "_short_desc" : ".short_desc"))).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                var button = Btn(row, "Info_" + token, "", 0, 0, 20, 20,
                    () => ShowAbility(host, id, token, index == 2), "");
                button.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
                Art(button, "info", 3, 3, 14);
            }
        }, right: true);
    }

    internal static string ArmorToken(string ability) => ArmorSkills.Keys.First(token =>
        token.Replace("_", "").Equals(ability, StringComparison.OrdinalIgnoreCase));

    internal static void ShowAbility(Control host, string id, string token, bool subclass)
    {
        var detail = MenuLayer.Open(host, "AbilityDetail");
        if (subclass)
        {
            var p = Profiles[id];
            string entry = p.First.StartsWith(token + " ", StringComparison.Ordinal) ? p.First : p.Second;
            string key = "actors.hero.herosubclass." + token;
            detail.Detail(T(key), "hero_icons/" + token, T(key + "_desc"),
                footer: r => Talents(host, r, p.Shared + entry[token.Length..], 3));
            return;
        }
        var skill = ArmorSkills[token];
        string path = "actors.hero.abilities." + id + "." + token.Replace("_", "");
        var cost = T("actors.hero.abilities.armorability.cost").Replace("%d", skill.Cost.ToString());
        detail.Detail(T(path + ".name"), "hero_icons/" + token, T(path + ".desc") + "\n\n" + cost,
            footer: r => Talents(host, r, skill.Talents, 4, id));
    }

    private static HBoxContainer Line(Control rows)
    {
        var line = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Pass };
        line.AddThemeConstantOverride("separation", 0);
        rows.AddChild(line);
        return line;
    }

    private static void Talents(Control host, Control rows, string list, int tier, string? hero = null)
    {
        Text(Row(rows, 12), tier >= 3 ? T("windows.wndheroinfo.talents") : TierTitle(tier), 0, 0, 118, 12, 9,
            SpdUiAtlas.TitleGold, font: SpdTypography.DialogFont(9));
        BindTalentLine(host, Row(rows, 28), list, tier, hero);
        Put(rows, new ColorRect { Color = Colors.Black, CustomMinimumSize = new(0, 1) }, 0, 0, 118, 1);
    }

    internal static string TierTitle(int tier) => TitleCase(T("ui.talentspane.tier").Replace("%d", tier.ToString()));

    internal static ColorRect TierLock(string hint)
    {
        var block = new ColorRect
        {
            Name = "TierLock",
            Color = new Color(0x222222ff),
            CustomMinimumSize = new(0, 20),
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        var locked = Text(block, T("ui.talentspane." + hint), 0, 0, 0, 0, 6);
        locked.Name = "TierUnlockHint";
        locked.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        locked.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        return block;
    }

    internal static void BindHeroTier(Control host, Control line, string id, int tier) =>
        BindTalentLine(host, line, tier == 1 ? Profiles[id].Tier1 : Profiles[id].Tier2, tier, id);

    private static void BindTalentLine(Control host, Control line, string list, int tier, string? hero)
    {
        string[] ids = list.Split(' ');
        for (int i = 0; i < ids.Length; i++)
        {
            string id = ids[i];
            string key = "actors.hero.talent." + id;
            string icon = "talents/" + (id == "heroic_energy" ? $"{id}_{hero}" : id);
            var button = AddTalentButton(line, i, ids.Length, tier, id, icon);
            button.Pressed += () =>
            {
                SpdUiAudio.PlayClick(button);
                MenuLayer.Open(host, "TalentDetail").Detail(T(key + ".title"), icon, T(key + ".desc"));
            };
        }
    }

    internal static TextureButton AddTalentButton(Control line, int index, int count, int tier, string id, string icon)
    {
        var button = GD.Load<PackedScene>("res://scenes/ui/component/talent/talent_button.tscn").Instantiate<TextureButton>();
        button.Name = "Talent_" + id;
        button.TextureNormal = GD.Load<Texture2D>($"res://resource/art/talent_button/max_points_{Math.Max(2, tier)}.tres");
        button.GetNode<TextureRect>("%Glyph").Texture = GD.Load<Texture2D>($"res://resource/art/{icon}.tres");
        line.AddChild(button);
        // 图标间及两端共 count + 1 份空隙。预览、局内与排行详情的行宽不同。
        float anchor = (index + 1f) / (count + 1);
        float width = button.CustomMinimumSize.X;
        button.AnchorLeft = button.AnchorRight = anchor;
        button.OffsetLeft = (anchor - 1) * width;
        button.OffsetRight = anchor * width;
        return button;
    }
}
