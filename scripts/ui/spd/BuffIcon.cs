// SPD 4.0.3 (0fbf411d), BuffIndicator, Buff.icon and Buff.tintIcon. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.simulation.buffs;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

// 同一张底图可能表示多种状态。颜色作用于控件，不能修改共享的 AtlasTexture。
public readonly record struct BuffIcon(string Name, Color Tint)
{
    public BuffIcon(string name) : this(name, Colors.White) { }
    public AtlasTexture Texture => GD.Load<AtlasTexture>($"res://resource/art/buffs_large/{Name}.tres");

    public static BuffIcon Shield => new("armor", new(.5f, 1, 2));

    public static BuffIcon? For(BuffSnapshot buff) => buff.Kind switch
    {
        BuffKind.MindVision => new("mind_vision"),
        BuffKind.MagicalSight => new("mind_vision", new(1, 1.67f, 1)),
        BuffKind.Levitation => new("levitation", new(1, 2.1f, 2.5f)),
        BuffKind.FeatherFall => new("levitation", new(1, 2, 1.25f)),
        BuffKind.Burning => new("fire"),
        BuffKind.Poison => new("poison", new(.6f, .2f, .6f)),
        BuffKind.Corrosion => new("poison", new(1, .5f, 0)),
        BuffKind.Paralysis => new("paralysis"),
        BuffKind.Slow => new("time", new(1, .33f, .2f)),
        BuffKind.TimeBubble => new("time", new(1, 1, 0)),
        BuffKind.Ooze => new("ooze"),
        BuffKind.Amok => new("amok"),
        BuffKind.Terror => new("terror"),
        BuffKind.Dread => new("terror", new(1, 0, 0)),
        BuffKind.Roots => new("roots"),
        BuffKind.Invisibility => new("invisible"),
        BuffKind.Shadows => new("shadows"),
        BuffKind.Weakness => new("weakness"),
        BuffKind.Wayward => new("weakness", new(1, 1, 0)),
        BuffKind.Chill => new("frost"),
        BuffKind.Frost => new("frost", new(0, .75f, 1)),
        BuffKind.Blindness => new("blindness"),
        BuffKind.MagicImmune => new("combo", new(0, 1, 0)),
        BuffKind.Sungrass => new("herb_healing"),
        BuffKind.Barrier or BuffKind.Blocking => Shield,
        BuffKind.ArcaneArmor => new("armor", new(1, .5f, 2)),
        BuffKind.ChallengeArena => new("armor", new(1, 0, 0)),
        BuffKind.PrismaticGuard => new("armor", new(1, 1, 2)),
        BuffKind.RockArmor => new("armor", new(.6f, .6f, .6f)),
        BuffKind.Charm or BuffKind.Enthralled => new("heart"),
        BuffKind.Light => new("light"),
        BuffKind.Cripple => new("cripple"),
        BuffKind.Barkskin or BuffKind.EarthenArmor => new("barkskin"),
        BuffKind.BlobImmunity => new("immunity"),
        BuffKind.Cleanse => new("immunity", new(1, 0, 2)),
        BuffKind.Bleeding => new("bleeding"),
        BuffKind.Drowsy => new("drowsy"),
        BuffKind.MagicalSleep => new("magic_sleep"),
        BuffKind.Foresight => new("foresight"),
        BuffKind.Vertigo => new("vertigo"),
        BuffKind.GravityChaos => new("vertigo", buff.SpareAllies ? new(0, 1, 0) : new(1, 0, 0)),
        BuffKind.Recharging => new("recharging", new(1, 1, 0)),
        BuffKind.ArtifactRecharge => new("recharging", new(0, 1, 0)),
        BuffKind.Corruption or BuffKind.Doom => new("corrupt"),
        BuffKind.Bless => new("bless"),
        BuffKind.Haste => new("haste", new(1, .8f, 0)),
        BuffKind.Stamina => new("haste", new(.5f, 1, .5f)),
        BuffKind.WellFed => new("well_fed"),
        BuffKind.Healing => new("healing"),
        BuffKind.AquaHealing => new("healing", new(0, .75f, .75f)),
        BuffKind.ConservedDamage => new("weapon", new(1,
            Math.Clamp((10 - buff.Remaining) * .2f, 0, 1), Math.Clamp((5 - buff.Remaining) * .2f, 0, 1))),
        BuffKind.Vulnerable => new("vulnerable"),
        BuffKind.Hex => new("hex"),
        BuffKind.MagicCharge => new("upgrade", new(.2f, .6f, 1)),
        BuffKind.Adrenaline => new("upgrade", new(1, 0, 0)),
        BuffKind.Invulnerability => new("ankh"),
        BuffKind.Aggression => new("targeted"),
        BuffKind.FireImbue => new("imbue", new(2, .75f, 0)),
        BuffKind.FrostImbue => new("imbue", new(0, 2, 3)),
        BuffKind.ToxicImbue when buff.Remaining > 0 => new("imbue", new(1, 1.5f, 0)),
        BuffKind.HeroDisguise => new("disguise"),
        BuffKind.HolyWeapon => new("holy_weapon"),
        BuffKind.HolyWard => new("holy_armor"),
        BuffKind.Illuminated => new("illuminated"),
        BuffKind.ShurikenCooldown => new("thrown_wep", new(.6f, .6f, .6f)),
        // BuffIndicator.NONE 不占栏位。沙漏的时间冻结由装备状态单独提供。
        BuffKind.Awareness or BuffKind.DartAwareness or BuffKind.SheepLife or BuffKind.TimeStasis => null,
        _ => null
    };
}
