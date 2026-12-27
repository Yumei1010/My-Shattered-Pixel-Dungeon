// GPL-3.0-or-later. SPD 4.0.3 (0fbf411d), FloatingText, RenderedText, Char, CharSprite.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using System.Globalization;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.generation;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed class DungeonFloatingText(int cell, float bottom, int defaultZoom, string text, uint rgba, string? icon = null)
{
    public const int FontSize = 9;
    public bool IsActionHint { get; init; }
    public int Cell { get; } = cell;
    public string Text { get; } = text;
    public uint Rgba { get; } = rgba;
    public string? Icon { get; } = icon;
    public float Bottom { get; private set; } = bottom;
    public float Height { get; } = MathF.Floor(FontSize * defaultZoom * .75f + .5f) / defaultZoom;
    public float Remaining { get; private set; } = 1;
    public float Alpha => MathF.Min(1, 2 * Remaining);

    public static DungeonFloatingText Combat(DungeonFeedbackEvent cue, float bottom, int defaultZoom,
        MobKind? target, MobVariant variant, Func<string, string> translate)
    {
        if (cue.Kind is DungeonFeedbackKind.HeroAttackMiss or DungeonFeedbackKind.MobAttackMiss)
        {
            var key = (target, variant) switch
            {
                (MobKind.Crab, MobVariant.HermitCrab) => "actors.mobs.hermitcrab.def_verb",
                (MobKind.GreatCrab, _) => "actors.mobs.greatcrab.def_verb",
                (MobKind.Slime, _) => "actors.mobs.slime.def_verb",
                (MobKind.Statue, _) => "actors.mobs.statue.def_verb",
                (MobKind.Sheep, _) => "actors.mobs.npcs.sheep.def_verb",
                _ => "actors.char.def_verb"
            };
            return new(cue.TargetCell, bottom, defaultZoom, translate(key), 0xffff00ff);
        }

        if (cue.Kind is DungeonFeedbackKind.HeroHealed or DungeonFeedbackKind.MobHealed or DungeonFeedbackKind.ExperienceGained)
            return new(cue.TargetCell, bottom, defaultZoom, cue.DisplayAmount.ToString(CultureInfo.InvariantCulture),
                0x00ff00ff, cue.Kind == DungeonFeedbackKind.ExperienceGained ? "experience" : "healing");

        // 未投影具体伤害来源的持续效果不从中文标签猜图标。
        string? icon = cue switch
        {
            { HeroDamage.IsHunger: true } => "hunger",
            { EffectBuff: BuffKind.Bleeding } => "bleeding",
            { EffectBuff: BuffKind.Burning } => "burning",
            { EffectBuff: BuffKind.Ooze } => "ooze",
            { EffectBuff: BuffKind.Poison } => "poison",
            { EffectBuff: BuffKind.Corrosion } => "corrosion",
            { EffectBuff: BuffKind.Corruption } => "corruption",
            { EffectBuff: BuffKind.Chill or BuffKind.Frost } => "frost",
            { DamageSource: DungeonDamageSource.Deferred } => "deferred",
            { DamageSource: DungeonDamageSource.ToxicGas } => "toxic",
            { DamageSource: DungeonDamageSource.Electricity } => "shocking",
            { DamageSource: DungeonDamageSource.Burning } => "burning",
            { DamageSource: DungeonDamageSource.Blast or DungeonDamageSource.Rockfall } => "phys_dmg",
            { DamageSource: DungeonDamageSource.Collision or DungeonDamageSource.Fall } => "phys_dmg_no_block",
            { DamageSource: DungeonDamageSource.Magic or DungeonDamageSource.Lightning or DungeonDamageSource.PsionicBlast } => "magic_dmg",
            { Kind: DungeonFeedbackKind.HeroSurpriseHit } => "hit_supr",
            { Kind: DungeonFeedbackKind.BuffDamage } => null,
            _ => "phys_dmg"
        };
        return new(cue.TargetCell, bottom, defaultZoom,
            cue.DisplayAmount.ToString(CultureInfo.InvariantCulture), 0xff0000ff, icon);
    }

    public bool Advance(float seconds)
    {
        Remaining = MathF.Max(0, Remaining - seconds);
        Bottom -= seconds * 16;
        return Remaining > 0;
    }

    // 压栈只缩短寿命，不改变上浮速度。同格相邻两条已分离时，更早的条目也不用移动。
    public void Push(List<DungeonFloatingText> active)
    {
        var below = this;
        int depth = 0;
        for (int i = active.Count - 1; i >= 0; i--)
        {
            var above = active[i];
            if (above.Cell != Cell) continue;
            var limit = below.Bottom - below.Height - 4;
            if (above.Bottom <= limit) break;
            above.Bottom = limit;
            above.Remaining = MathF.Min(above.Remaining, MathF.Max(0, 1 - ++depth / 5f));
            if (above.Remaining == 0) active.RemoveAt(i);
            below = above;
        }
        active.Add(this);
    }
}
