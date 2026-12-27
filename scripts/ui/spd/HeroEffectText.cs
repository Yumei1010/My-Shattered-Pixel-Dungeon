using System.Globalization;
using System.Text.RegularExpressions;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

internal static class HeroEffectText
{
    private static string Key(BuffKind kind) => kind switch
    {
        BuffKind.Sungrass => "plants.sungrass$health",
        BuffKind.TimeBubble => "plants.swiftthistle$timebubble",
        BuffKind.FeatherFall => "items.potions.elixirs.elixiroffeatherfall$featherbuff",
        BuffKind.AquaHealing => "items.potions.elixirs.elixirofaquaticrejuvenation$aquahealing",
        BuffKind.Cleanse => "items.potions.exotic.potionofcleansing$cleanse",
        BuffKind.ChallengeArena => "items.scrolls.exotic.scrollofchallenge$challengearena",
        BuffKind.Enthralled => "items.scrolls.exotic.scrollofsirenssong$enthralled",
        BuffKind.Aggression => "items.stones.stoneofaggression$aggression",
        BuffKind.MagicCharge => "items.wands.wandofmagicmissile$magiccharge",
        BuffKind.RockArmor => "items.wands.wandoflivingearth$rockarmor",
        BuffKind.Wayward => "items.weapon.curses.wayward$waywardbuff",
        BuffKind.Blocking => "items.weapon.enchantments.blocking$blockbuff",
        BuffKind.ConservedDamage => "items.weapon.enchantments.kinetic$conserveddamage",
        BuffKind.ShurikenCooldown => "items.weapon.missiles.shuriken$shurikeninstanttracker",
        BuffKind.Illuminated => "actors.hero.spells.guidinglight$illuminated",
        BuffKind.HolyWeapon => "actors.hero.spells.holyweapon$holywepbuff",
        BuffKind.HolyWard => "actors.hero.spells.holyward$holyarmbuff",
        BuffKind.GravityChaos => "actors.buffs.gravitychaostracker",
        _ => "actors.buffs." + kind.ToString().ToLowerInvariant()
    };

    public static (string Name, string Description) Describe(BuffSnapshot buff)
    {
        string turns = buff.Remaining.ToString("0.##", CultureInfo.InvariantCulture);
        string value = buff.DetailValue.ToString();
        string left = MathF.Ceiling(buff.Remaining).ToString();
        if (buff.Kind == BuffKind.EarthenArmor)
        {
            int block = (int)MathF.Ceiling(buff.Remaining / 50);
            return (TitleCase(T("items.potions.exotic.potionofearthenarmor.name")),
                Local(buff.DescriptionZh, $"額外抵擋 0 至 {block} 點物理傷害，每 50 回合衰減一層。",
                    $"Blocks 0–{block} physical damage. One layer wears off every 50 turns."));
        }
        string key = Key(buff.Kind);
        var table = Table(key.Split('.')[0]);
        string name = TitleCase(table.GetValueOrDefault(key + ".name", buff.NameZh));
        if (!table.TryGetValue(key + ".desc", out var desc)) return (name, buff.DescriptionZh);

        // 不解析中文描述。持续时间、剩余总量和下一次生效值是不同的量。
        var (first, second) = buff.Kind switch
        {
            BuffKind.Healing => (value, left),
            BuffKind.Chill or BuffKind.Corrosion => (turns, value),
            BuffKind.PrismaticGuard or BuffKind.RockArmor => (left, value),
            BuffKind.Blocking or BuffKind.MagicCharge => (value, turns),
            BuffKind.Bleeding => (MathF.Round(buff.Remaining).ToString(), ""),
            BuffKind.ArcaneArmor => (MathF.Ceiling(buff.Remaining / 80).ToString(),
                ((buff.Remaining - 1) % 80 + 1).ToString(CultureInfo.InvariantCulture)),
            BuffKind.Barkskin => (left, "1"),
            _ => (turns, "")
        };
        desc = Format(desc, first, second);
        if (buff.Kind == BuffKind.TimeBubble && buff.DetailValue > 0)
            desc += "\n\n" + Local($"已延迟 {value} 次踩踏。", $"已延遲 {value} 次踩踏。", $"Deferred tile presses: {value}.");
        return (name, desc);
    }

    internal static string Format(string text, params int[] values) =>
        Format(text, Array.ConvertAll(values, v => v.ToString(CultureInfo.InvariantCulture)));

    private static string Format(string text, params string[] values)
    {
        int next = 0;
        return Regex.Replace(text, @"%%|%(?:[1-3]\$)?[ds]", match =>
        {
            if (match.Value == "%%") return "%";
            int index = match.Length == 4 ? match.Value[1] - '1' : next++;
            return index < values.Length ? values[index] : match.Value;
        });
    }
}
