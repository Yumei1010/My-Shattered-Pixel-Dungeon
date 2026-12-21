// SPD 4.0.3 (0fbf411d), Hero.damage, interrupt, resume, ready. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using System.Collections.Immutable;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public static class TravelInterruption
{
    public static bool FromDamage(ImmutableArray<DungeonFeedbackEvent> feedback, bool resumed, bool lostHp)
    {
        bool hasDamage = false;
        foreach (var cue in feedback)
        {
            if (cue.HeroDamage is not { } hit) continue;
            hasDamage = true;
            // 普通伤害在扣盾前即可打断。主动续走、饥饿及延迟伤害只在重伤时打断。
            if (!resumed && !hit.IsHunger && cue.DamageSource != DungeonDamageSource.Deferred) return true;
            if (CombatVisualRules.FlashIntensity(hit) > 0) return true;
        }
        // 旧投影和没有独立伤害反馈的生命扣减仍按净损失停步。
        return !hasDamage && lostHp;
    }
}
