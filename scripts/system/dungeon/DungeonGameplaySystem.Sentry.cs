// GPL-3.0-or-later. SPD 4.0.3 (0fbf411d), SentryRoom.Sentry.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.simulation.combat;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    // 按英雄实际支付的时间蓄力，急速与长动作不能一律按怪物的一拍计算。
    private static void ChargeSentry(RunId runId, DungeonModel dungeon, FloorRuntimeState floor,
        HeroState hero, MobState sentry, float cost, Func<MobState, int, bool> sees, IRandomStream rng,
        List<DungeonFeedbackEvent> feedback)
    {
        var point = floor.Size.CellToPoint(hero.Cell);
        if (floor.Terrain[hero.Cell] != TerrainType.EmptySp || floor.SentryZone(sentry.Cell) is not { } zone ||
            !zone.Room.ContainsInterior(point.X, point.Y) || !sees(sentry, hero.Cell) ||
            dungeon.CaptureFloors().Any(f => f.Heaps.Values.Any(h => h.Kind == GroundHeapKind.LostBackpack)))
        {
            sentry.SentryCharge = 0;
            return;
        }
        if (sentry.SentryCharge == 0)
        {
            sentry.SentryCharge = zone.Delay;
            feedback.Add(new(DungeonFeedbackKind.SentryCharging, sentry.Cell, sentry.Cell));
            dungeon.AppendLog(runId, "红色哨卫开始蓄力，快离开特殊地板！");
        }
        sentry.SentryCharge -= cost;
        if (sentry.SentryCharge > .001f) return;
        sentry.SentryCharge = 1;
        if (!CombatRules.Hits(rng, 20 + floor.Depth * 2, HeroDefense(hero).Evasion, 2))
        {
            feedback.Add(new(DungeonFeedbackKind.MobAttackMiss, sentry.Cell, hero.Cell, 0, "闪避"));
            return;
        }
        int damage = ApplyHeroDamage(hero, rng.NormalIntRange(2 + floor.Depth / 2, 4 + floor.Depth), out var damageBeat);
        dungeon.AppendLog(runId, $"红色哨卫的射线击中了你，造成 {damage} 点伤害。");
        feedback.Add(new(DungeonFeedbackKind.MobAttackHit, sentry.Cell, hero.Cell, damage, $"-{damage}")
            { HeroDamage = damageBeat, DamageSource = DungeonDamageSource.Magic });
        if (!hero.IsAlive) FatalDamage(runId, dungeon, "红色哨卫", sentry.Cell, feedback);
    }
}
