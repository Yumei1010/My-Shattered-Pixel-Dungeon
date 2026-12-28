// SPD 4.0.3 (0fbf411d), Hero.damage, CharSprite.bloodBurstA, MissileSprite.setup. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public static class CombatVisualRules
{
    public readonly record struct ProjectileMotion(float Speed, float StartAngle, float AngularSpeed, bool FlipHorizontal)
    {
        public float AngleAt(float seconds) => StartAngle + AngularSpeed * seconds;
    }

    public static ProjectileMotion Projectile(string id, float dx, float dy, bool crossbow)
    {
        bool dart = DartRules.IsDart(id);
        float speed = dart && crossbow ? 720 : id == SpiritBowRules.Arrow ? 360 : 240;
        int turnsPerSecond = id switch
        {
            ThrowingKnife or ThrowingSpike or FishingSpear or ThrowingSpear or Kunai or Javelin or Trident
                or SpiritBowRules.Arrow => 0,
            HeavyBoomerang or Bolas => 4,
            Shuriken => 6,
            _ => dart ? 0 : 2
        };
        // 图集中的尖端朝右上。向左时先镜像贴图，补偿尖端方向并反转自转。
        bool left = dx < 0;
        float angle = MathF.Atan2(dy, dx) + (left ? .75f : .25f) * MathF.PI;
        return new(speed, angle, (left ? -1 : 1) * turnsPerSecond * MathF.Tau, left);
    }

    public static float FlashIntensity(HeroDamageBeat beat)
    {
        float Health(HeroVitals h) => beat.IsHunger ? h.Hp : h.Hp + h.Shield;
        return FlashIntensity(Health(beat.Before), Health(beat.After), beat.After.MaxHp);
    }

    public static float FlashIntensity(float before, float after, int maximum)
    {
        if (before <= 0 || after >= before || maximum <= 0) return 0;
        if (after <= 0) return 1 / 3f;
        float loss = (before - after) / before;
        float intensity = .25f * loss * loss / (after / maximum);
        return intensity < .05f ? 0 : Math.Min(1 / 3f, intensity);
    }

    public static int SplashCount(int damage, int maximum) =>
        damage <= 0 || maximum <= 0 ? 0 : (int)Math.Min(9, 9 * Math.Sqrt((double)damage / maximum));
}
