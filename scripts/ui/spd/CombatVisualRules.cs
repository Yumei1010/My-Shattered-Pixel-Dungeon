// SPD 4.0.3 (0fbf411d), Hero.damage, CharSprite.bloodBurstA. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public static class CombatVisualRules
{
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
