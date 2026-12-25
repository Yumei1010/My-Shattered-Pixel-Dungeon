// SPD 4.0.3 (0fbf411d), CharHealthIndicator, TargetHealthIndicator, HealthBar, Char.incomingDOT. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.simulation.buffs;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public readonly record struct MobHealthBar(float Inset, int Rise, float Width, int Height,
    int HealthWidth, int ProtectedWidth, int DotWidth)
{
    public static MobHealthBar? Project(MobSnapshot mob, bool target, float spritePixels, int zoom)
    {
        if (mob.IsHiddenMimic || mob.Hp <= 0 || mob.MaxHp <= 0 || spritePixels <= 0 || zoom <= 0) return null;

        double shield = 0, incoming = 0;
        foreach (var buff in mob.Buffs.AsSpan())
        {
            if (buff.Remaining <= 0) continue;
            if (buff.Kind == BuffKind.Barrier) shield += buff.Remaining;
            incoming += buff.EstimatedDamage;
        }

        if (!target && mob.Hp >= mob.MaxHp && shield == 0 && incoming == 0) return null;
        float width = target ? spritePixels : spritePixels * (4 / 6f);
        double maximum = Math.Max(mob.Hp + shield, mob.MaxHp);
        int Pixels(double value) => (int)MathF.Ceiling((float)(Math.Min(value, maximum) / maximum) * width);
        int protectedWidth = Pixels(mob.Hp + shield);
        return new(target ? 0 : spritePixels / 6, (target ? 3 : 2) * zoom, width, (target ? 2 : 1) * zoom,
            Pixels(mob.Hp), protectedWidth, Math.Min(protectedWidth, Pixels(incoming)));
    }
}
