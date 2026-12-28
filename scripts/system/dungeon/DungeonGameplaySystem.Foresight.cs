/*
 * Shattered Pixel Dungeon 4.0.3, items/artifacts/TalismanOfForesight, actors/hero/Hero and levels/Level,
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.mechanics;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    private static float? Scry(FloorRuntimeState floor, HeroState hero, ItemInstance talisman, int target,
        List<DungeonFeedbackEvent> feedback)
    {
        if (talisman.CurCharges < 5) return null;
        var size = floor.Size;
        int origin = hero.Cell;
        float distance = size.EuclideanDistance(origin, target);
        int maxDistance = Math.Min(talisman.CurCharges, 5 + 2 * talisman.Level);
        if (distance > maxDistance || distance < 5)
        {
            // 距离过短时沿原方向延伸到五格，外框会截断射线。
            int limit = distance > maxDistance ? maxDistance : 5;
            var ray = Ballistica.Cast(size, floor.Terrain, [], origin, target, BallisticaFlags.WontStop);
            foreach (int cell in ray.Path)
            {
                if (size.EuclideanDistance(origin, cell) > limit) break;
                target = cell;
            }
            distance = size.EuclideanDistance(origin, target);
        }
        var core = Ballistica.Cast(size, floor.Terrain, [], origin, target, BallisticaFlags.StopTarget);
        float angle = MathF.Floor(160 * (float)Math.Pow(.95, distance) + .5f);
        var area = WandCone.Cells(size, floor.Terrain, core, int.MaxValue, angle, BallisticaFlags.StopTarget);
        feedback.Add(new(DungeonFeedbackKind.TalismanScan, origin, target) { ScannedCells = [.. area] });
        var state = talisman.Artifact!;
        var awareness = state.Awareness.IsDefaultOrEmpty ? new List<ArtifactAwareness>() : state.Awareness.ToList();
        int tiles = 0, exp = state.Exp, duration = 5 + 2 * talisman.Level;
        var discoverable = floor.GetCachedDiscoverable();
        foreach (int cell in area)
        {
            bool unseen = !floor.Visibility.IsVisited(cell);
            if (unseen && discoverable[cell] && !floor.Visibility.IsMapped(cell))
            {
                floor.Visibility.MarkMapped(cell);
                tiles++;
            }
            var terrain = floor.Terrain[cell];
            if (RevealSecret(floor, cell))
            {
                exp += terrain == TerrainType.SecretDoor ? 100 : 5;
                feedback.Add(new(DungeonFeedbackKind.SecretFound, origin, cell));
            }
            if (FindAliveMobAt(floor, cell) is { } mob && (IsEnemy(mob) || mob.IsHiddenMimic))
            {
                if (!floor.Visibility.IsVisible(cell) && !mob.Detected)
                {
                    exp += 20;
                    mob.Detected = true;
                }
                Remember(mob.ActorId.Value, cell);
            }
            if (floor.Heaps.ContainsKey(cell) || floor.Items.Any(i => i.Cell == cell))
            {
                if (unseen) exp += 10;
                Remember(0, cell);
            }
        }
        exp += (int)Math.Min(tiles, 2 * distance);
        int threshold = 50 + 50 * talisman.Level;
        if (exp >= threshold && talisman.Level < 10)
        {
            exp -= threshold;
            ArtifactRules.Upgrade(talisman);
        }
        talisman.Artifact = state with { Exp = exp, Awareness = [.. awareness] };
        talisman.CurCharges = (int)(talisman.CurCharges - distance);
        return 1f;

        void Remember(int actor, int cell)
        {
            int index = awareness.FindIndex(a => a.Depth == floor.Depth && a.Actor == actor && (actor != 0 || a.Cell == cell));
            var next = new ArtifactAwareness(actor, floor.Depth, cell, duration);
            if (index < 0) awareness.Add(next);
            else awareness[index] = next;
        }
    }

    // 重新观察时，生物的感知位置跟随角色，物品的感知位置固定在原楼层格。
    private static void UpdateTalisman(FloorRuntimeState floor, HeroState hero)
    {
        if (hero.Belongings.Artifact(TalismanOfForesight) is not { Artifact: { } state } talisman) return;
        bool enabled = !talisman.Cursed && !hero.MagicImmune;
        if (enabled && !state.Awareness.IsDefaultOrEmpty)
        {
            bool[]? seen = null;
            foreach (var a in state.Awareness)
            {
                if (a.Depth != floor.Depth) continue;
                int cell = a.Cell;
                if (a.Actor != 0)
                {
                    if (!floor.Mobs.TryGetValue(new ActorId(a.Actor), out var mob) || !mob.IsAlive) continue;
                    cell = mob.Cell;
                }
                seen ??= floor.Visibility.CaptureVisible().ToArray();
                seen[cell] = true;
                foreach (int n in Neighbors(floor.Size, cell)) seen[n] = true;
            }
            if (seen != null) floor.Visibility.ApplyCurrentFov(seen);
        }

        bool warning = enabled && floor.Traps.Values.Any(trap => trap.Active && !trap.Visible
            && floor.Visibility.IsVisible(trap.Cell) && floor.Terrain[trap.Cell] == TerrainType.SecretTrap
            && floor.Size.ChebyshevDistance(hero.Cell, trap.Cell) <= 3);
        if (state.Warning != warning) talisman.Artifact = state with { Warning = warning };
    }

    private static float SearchWithTalisman(HeroState hero, int doors, int traps)
    {
        if (!hero.MagicImmune && hero.Belongings.Artifact(TalismanOfForesight) is { } talisman)
        {
            if (talisman.Cursed) return 10;
            talisman.CurCharges = Math.Min(talisman.MaxCharges, talisman.CurCharges + 10 * doors + 2 * traps);
            if (talisman.CurCharges == talisman.MaxCharges) talisman.PartialCharge = 0;
        }
        return HeroHungerState.SearchExtraHunger;
    }
}
