using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.dungeon;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    private enum DamageMode { Normal, Deferred, Hunger }

    private static void ApplyIndirectDamage(HeroState hero, int damage, int source, List<DungeonFeedbackEvent> feedback,
        DungeonDamageSource origin = DungeonDamageSource.Unknown)
    {
        int taken = ApplyHeroDamage(hero, damage, out var beat);
        feedback.Add(new(DungeonFeedbackKind.BuffDamage, source, hero.Cell, taken) { HeroDamage = beat, DamageSource = origin });
    }

    // 先结算本次伤害，记录触发护盾和扣血后的值。复活、回血、下一次攻击不回写这一拍。
    private static int ApplyHeroDamage(HeroState hero, int damage, out HeroDamageBeat beat,
        DamageMode mode = DamageMode.Normal)
    {
        static HeroVitals Read(HeroState h) => HeroVitals.From(h.Hp, h.MaxHp, h.Warrior, h.BlockingShield);
        var before = Read(hero);
        int absorbed = 0;
        if (mode == DamageMode.Normal)
            damage = WarriorRules.Absorb(hero, damage, out absorbed);
        hero.Hp = Math.Max(0, hero.Hp - damage);
        beat = new(before, Read(hero), absorbed, mode == DamageMode.Hunger);
        return damage;
    }
}
