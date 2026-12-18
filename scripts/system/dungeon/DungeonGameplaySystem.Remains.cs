/*
 * Shattered Pixel Dungeon 4.0.3, items/remains, items/quest, items/journal, items/TengusMask,
 * items/Amulet, journal/Document, sprites/ItemSpriteSheet, 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    private static (bool, float, bool, string?, string?) UseRemains(RunId runId, DungeonModel dungeon,
        FloorRuntimeState floor, HeroState hero, ItemInstance item, HeroIntent intent, IRandomStream rng)
    {
        if (intent != HeroIntent.UseItem(item.ItemId) || !hero.Belongings.TryConsumeOneFromBackpack(item.ItemId, out _))
            return (false, 0, false, RunReasonCodes.InvalidTarget, "遗物无需指定目标。");

        switch (item.DefinitionId)
        {
            case SealShard:
                hero.Warrior = hero.Warrior with { Barrier = hero.Warrior.Barrier + (hero.MaxHp + 2) / 5,
                    ExternalBarrier = true, Decay = 0 };
                break;
            case TornPage:
                hero.Hp = Math.Min(hero.MaxHp, hero.Hp + (hero.MaxHp + 5) / 10);
                break;
            case BrokenHilt:
                int boost = Math.Max(2, hero.Level / 3);
                if (2 * boost > hero.Warrior.EmpowerHits * hero.Warrior.EmpowerDamage)
                    hero.Warrior = hero.Warrior with { EmpowerHits = 2, EmpowerDamage = boost };
                break;
            case BrokenStaff:
                foreach (var wand in hero.Belongings.EnumerateAllOwned().Where(i => i.CastWandId != null))
                    WandAndRingRules.AddWandCharge(wand, 1);
                break;
            case CloakScrap:
                foreach (var artifact in hero.Belongings.EquippedArtifacts.Where(i => !i.Cursed))
                    ArtifactRules.ChargeMagic(artifact, 4);
                break;
            case BowFragment:
                var cells = Neighbors(floor.Size, hero.Cell).Append(hero.Cell).Order().ToArray();
                for (int i = cells.Length - 1; i > 0; i--)
                {
                    int j = rng.NextInt(i + 1);
                    (cells[j], cells[i]) = (cells[i], cells[j]);
                }
                foreach (int cell in cells)
                    if (floor.Terrain[cell] is TerrainType.Empty or TerrainType.Embers or TerrainType.EmptyDeco)
                        floor.SetTerrain(cell, TerrainType.Grass);
                foreach (int cell in cells.TakeLast(5))
                    if (floor.Terrain[cell] is TerrainType.Grass or TerrainType.FurrowedGrass && !floor.Plants.ContainsKey(cell))
                        floor.SetTerrain(cell, TerrainType.HighGrass);
                break;
            default: throw new InvalidOperationException($"Missing remains effect: {item.DefinitionId}.");
        }
        hero.JustMovedThroughDoor = false;
        dungeon.AppendLog(runId, $"你使用了 _{item.Definition.NameZh}_。");
        dungeon.TouchMutation(runId);
        return (true, 1, false, null, null);
    }
}
