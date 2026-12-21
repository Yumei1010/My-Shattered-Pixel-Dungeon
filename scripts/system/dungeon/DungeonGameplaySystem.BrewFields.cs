/*
 * Shattered Pixel Dungeon 4.0.3, items/Recipe, items/spells, items/potions and scenes/AlchemyScene.
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;
using MyShatteredPixelDungeon.scripts.simulation.combat;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    private static void TickBrewFields(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ActorModel actors, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        if (floor.Blizzard.Count != 0) SpreadGas(floor, floor.Blizzard);
        if (floor.Inferno.Count != 0) SpreadGas(floor, floor.Inferno);
        foreach (int cell in floor.Blizzard.Keys.ToArray())
        {
            floor.LiquidFire.Remove(cell);
            if (floor.Inferno.Remove(cell))
            {
                floor.Blizzard.Remove(cell);
                floor.Freezing.Remove(cell);
            }
            else floor.Freezing[cell] = 2;
        }
        foreach (int cell in floor.Inferno.Keys)
        {
            floor.Freezing.Remove(cell);
            floor.LiquidFire[cell] = 4;
        }

        var field = floor.Electricity;
        if (field.Count == 0) return;
        int width = floor.Size.Width;
        var queue = new Queue<int>(field.Keys);
        while (queue.TryDequeue(out int cell))
        {
            int power = field[cell];
            Spread(cell - 1);
            Spread(cell + 1);
            Spread(cell - width);
            Spread(cell + width);
            void Spread(int n)
            {
                if (!floor.Size.IsInteriorCell(n) || floor.Terrain[n] != TerrainType.Water ||
                    field.GetValueOrDefault(n) >= power) return;
                field[n] = power;
                queue.Enqueue(n);
            }
        }
        // 与读档后的字典插入顺序无关，先沿水传导再结算本轮伤害。
        foreach (int cell in field.Keys.OrderBy(n => n % width).ThenBy(n => n).ToArray())
        {
            int power = field[cell];
            if (power == 1) field.Remove(cell);
            else field[cell] = power - 1;
            var mob = FindAliveMobAt(floor, cell);
            var buffs = cell == hero.Cell ? hero.Buffs : mob?.Buffs;
            if (buffs == null || BuffRules.HasBuff(buffs, BuffKind.BlobImmunity) ||
                mob?.ElementalSpell == ItemDefinitionId.SummonElementalShock) continue;
            if (!BuffRules.IsParalyzed(buffs)) BuffRules.ApplyDurationBuff(buffs, BuffKind.Paralysis, power);
            if (power % 2 == 0) continue;
            int damage = (int)(rng.NextFloat(2 + floor.Depth / 5f) + .5f);
            if (cell == hero.Cell)
            {
                ApplyIndirectDamage(hero, ArmorGlyphEffects.ResistMagic(hero, damage, rng), cell, feedback,
                    DungeonDamageSource.Electricity);
                if (!hero.IsAlive)
                {
                    FatalDamage(runId, dungeon, "你死于电击。", cell, feedback);
                    return;
                }
            }
            else if (mob != null)
            {
                DamageMob(runId, dungeon, floor, mob, damage, feedback);
                if (!mob.IsAlive) HandleMobDeath(runId, dungeon, floor, hero, mob, actors, rng, feedback);
            }
        }
    }
}
