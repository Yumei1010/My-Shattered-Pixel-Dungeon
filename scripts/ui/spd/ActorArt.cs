using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.generation;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

// 地牢精灵、情境按钮与查看窗口共用同一套图集映射。
internal readonly record struct ActorArt(MobKind? Kind, MobVariant Variant, int Tier, string? HeroClass)
{
    public static ActorArt Hero(HeroSnapshot hero, string? disguise) =>
        new(null, MobVariant.None, Math.Clamp(hero.ArmorTier, 0, 6), disguise ?? hero.HeroClassId);

    public static ActorArt Mob(MobSnapshot mob, HeroSnapshot? hero) => mob.Kind switch
    {
        MobKind.MirrorImage => new(mob.Kind, mob.Variant, Math.Clamp(hero?.ArmorTier ?? 0, 0, 6), hero?.HeroClassId),
        MobKind.Statue => new(mob.Kind, mob.Variant, mob.Statue?.ArmorTier ?? 0, null),
        MobKind.Ward => new(mob.Kind, mob.Variant, Math.Clamp(mob.WardTier, 1, 6), null),
        _ => new(mob.Kind, mob.Variant, 0, null)
    };

    // MimicSprite.Ebony 隐匿时仍能看到淡淡的轮廓，地图和查看窗口共用同一透明度。
    public static float Opacity(MobSnapshot? mob) =>
        mob is { IsHiddenMimic: true, Variant: MobVariant.EbonyMimic } ? .2f : 1f;

    public SpriteFrames Load()
    {
        var stem = Variant switch
        {
            MobVariant.CrystalMimic => "mimic_crystal",
            MobVariant.EbonyMimic => "mimic_ebony",
            not MobVariant.None => Stem(Variant),
            _ => Kind switch
            {
                null => $"{ClassStem()}_tier_{Tier}",
                MobKind.MirrorImage => $"mirror_{ClassStem()}_tier_{Tier}",
                MobKind.SadGhost or MobKind.GhostHero => "ghost",
                MobKind.RatKing => "rat_king_normal",
                MobKind.Sentry => "sentry_red",
                MobKind.Ward => $"ward_tier_{Tier}",
                MobKind.Statue => $"statue_tier_{Tier}",
                MobKind.GoldenMimic => "mimic_golden",
                MobKind.NewbornFireElemental => "elemental_newborn_fire",
                _ => Stem(Kind.Value)
            }
        };
        const string root = "res://resource/animation/actors/";
        var path = root + stem + ".tres";
        if (ResourceLoader.Exists(path)) return GD.Load<SpriteFrames>(path);
        GD.PushWarning($"Missing actor animation: {path}");
        return GD.Load<SpriteFrames>(root + "rat.tres");
    }

    private string ClassStem()
    {
        var id = HeroClass?.ToLowerInvariant();
        return id is "mage" or "rogue" or "huntress" or "duelist" or "cleric" ? id : "warrior";
    }

    private static string Stem<T>(T kind) where T : struct, Enum =>
        System.Text.Json.JsonNamingPolicy.SnakeCaseLower.ConvertName(kind.ToString());
}
