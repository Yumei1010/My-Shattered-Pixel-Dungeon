// SPD 4.0.3 (0fbf411d), CharHealthIndicator, TargetHealthIndicator, HealthBar, Char.incomingDOT. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.simulation.buffs;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public readonly record struct MobHealthBar(float Inset, int Rise, float Width, int Height,
    int HealthWidth, int ProtectedWidth, int DotWidth)
{
    public static MobHealthBar? Project(MobSnapshot mob, int depth, bool target, float spritePixels, int zoom)
    {
        if (mob.IsHiddenMimic || mob.Hp <= 0 || mob.MaxHp <= 0 || spritePixels <= 0 || zoom <= 0) return null;

        double shield = 0, incoming = 0;
        bool pendingDamage = false;
        if (!mob.Buffs.IsDefaultOrEmpty)
        {
            foreach (var buff in mob.Buffs)
            {
                if (buff.Remaining <= 0) continue;
                double turns = Math.Ceiling(buff.Remaining);
                switch (buff.Kind)
                {
                    case BuffKind.Barrier: shield += buff.Remaining; break;
                    case BuffKind.Bleeding: incoming += Math.Floor(4d * buff.Remaining + .5); break;
                    case BuffKind.Corruption: incoming += mob.MaxHp; break;
                    case BuffKind.Ooze:
                        incoming += depth < 5 ? Math.Floor(turns / 2) : depth == 5 ? turns : turns * (1 + depth / 5);
                        break;
                    case BuffKind.Poison:
                        // Poison.totalIncomingDMG 累加 1 + i/3，按完整的三回合分组求和。
                        double groups = Math.Floor(turns / 3);
                        incoming += turns + groups * (turns + 1) - 3 * groups * (groups + 1) / 2;
                        break;
                    case BuffKind.Burning or BuffKind.Corrosion:
                        // 快照未给出下次伤害，只显示血条，不在绘制时掷骰或猜测暗段长度。
                        pendingDamage = true;
                        break;
                }
            }
        }

        if (!target && mob.Hp >= mob.MaxHp && shield == 0 && incoming == 0 && !pendingDamage) return null;
        float width = target ? spritePixels : spritePixels * (4 / 6f);
        double maximum = Math.Max(mob.Hp + shield, mob.MaxHp);
        int Pixels(double value) => (int)MathF.Ceiling((float)(Math.Min(value, maximum) / maximum) * width);
        int protectedWidth = Pixels(mob.Hp + shield);
        return new(target ? 0 : spritePixels / 6, (target ? 3 : 2) * zoom, width, (target ? 2 : 1) * zoom,
            Pixels(mob.Hp), protectedWidth, Math.Min(protectedWidth, Pixels(incoming)));
    }
}
