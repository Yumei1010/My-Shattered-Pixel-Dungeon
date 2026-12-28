// SPD 4.0.3 (0fbf411d), GameScene.endIntro, Badges.validate*Unlock. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya, Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.persistence;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.command;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    // EntranceRoom.placeEarlyGuidePages 在水和草之前落书。项目在成图后补放，
    // 所以水面也可承载指南，首局优先选择入口可见且不被下沿遮住的格子。
    private List<int> EntranceGuideCells(FloorRuntimeState floor, DungeonRoom room, HashSet<int> used,
        HeroState? tutorialHero)
    {
        var candidates = new List<int>();
        for (int y = room.InnerTop; y <= room.InnerBottom; y++)
        for (int x = room.InnerLeft; x <= room.InnerRight; x++)
        {
            int cell = floor.Size.PointToCell(x, y);
            if (cell == floor.EntranceCell || used.Contains(cell)) continue;
            if (floor.Terrain[cell] is TerrainType.Empty or TerrainType.EmptySp or TerrainType.Grass
                or TerrainType.EmptyDeco or TerrainType.Water or TerrainType.HighGrass)
                candidates.Add(cell);
        }
        if (tutorialHero != null)
        {
            // 桶后能见的格子仍可能需要绕过未探索区。首击自动寻路只使用入场视野。
            var visible = ComputeHeroFov(floor, tutorialHero, tutorialHero.Cell);
            var path = TerrainRules.BuildPassableMask(floor.GetCachedFlags());
            for (int i = 0; i < path.Length; i++)
                path[i] &= visible[i] && room.ContainsInterior(i % floor.Size.Width, i / floor.Size.Width);
            foreach (var mob in floor.Mobs.Values) path[mob.Cell] = false;
            var steps = _pathfinder.BuildDistanceMap(floor.Size, tutorialHero.Cell, path);
            if (candidates.Any(i => steps[i] != int.MaxValue))
                candidates.RemoveAll(i => steps[i] == int.MaxValue);
        }
        int lastRow = floor.Size.PointToCell(room.InnerLeft, room.InnerBottom);
        if (candidates.Any(i => i < lastRow)) candidates.RemoveAll(i => i >= lastRow);
        if (candidates.Any(i => floor.Terrain[i] != TerrainType.HighGrass))
            candidates.RemoveAll(i => floor.Terrain[i] == TerrainType.HighGrass);
        return candidates;
    }

    private static void BeginTutorial(SewerFloorData data, FloorRuntimeState floor, HeroState hero)
    {
        var entrance = data.Rooms.FirstOrDefault(r => r.Kind == DungeonRoomKind.Entrance);
        if (entrance == default || (hero.Quests.Pages & 1) == 0 &&
            !floor.Items.Any(i => i.DefinitionId == ItemDefinitionId.Guidebook)) return;
        var doors = new List<int>();
        for (int y = entrance.Top; y <= entrance.Bottom; y++)
        for (int x = entrance.Left; x <= entrance.Right; x++)
        {
            if (x > entrance.Left && x < entrance.Right && y > entrance.Top && y < entrance.Bottom) continue;
            int cell = floor.Size.PointToCell(x, y);
            if (floor.Terrain[cell] is not (TerrainType.Door or TerrainType.SecretDoor)) continue;
            floor.SetTerrain(cell, TerrainType.SecretDoor);
            doors.Add(cell);
        }
        hero.Milestones = hero.Milestones with { TutorialDoors = [.. doors] };
    }

    private bool TryReadPage(HeroState hero, int index)
    {
        if (hero.PendingResurrection || index is < 0 or >= 53 || (hero.Quests.Pages & (1UL << index)) == 0 ||
            (hero.Milestones.ReadPages & (1UL << index)) != 0) return false;
        hero.Milestones = hero.Milestones with { ReadPages = hero.Milestones.ReadPages | (1UL << index) };
        if (index == 0 && hero.Milestones.TutorialDoors.HasValue)
        {
            hero.RevealTutorialDoors(dungeonModel.CurrentFloor);
            RecomputeHeroFov(dungeonModel.CurrentFloor, hero);
        }
        return true;
    }

    private async Task RecordProgressAsync(RunRequestContext context, HeroState hero,
        PlayerBadges previous = PlayerBadges.None, List<DungeonFeedbackEvent>? feedback = null)
    {
        if (hero.EquippedWeapon is { Definition.Category: ItemCategory.Weapon, Definition.Tier: >= 2 } weapon &&
            hero.WeaponStrReq <= hero.EffectiveStrength &&
            (weapon.Identified || EquipmentRules.ComputeStrReq(weapon.Definition, 0) <= hero.EffectiveStrength))
            hero.Milestones = hero.Milestones.Award(PlayerBadges.Duelist);

        // 全局首次解锁才播图标。已解锁的局内成就只记日志，读档和重新查询不触发。
        if (feedback != null && hero.CustomSeed == null && playerProgress.Current is { } known)
        {
            var changed = hero.Milestones.Badges & ~previous;
            if (changed != 0)
            {
                var highestLevel = RunMilestones.LevelBadges.LastOrDefault(flag => (changed & flag) != 0);
                foreach (var badge in Enum.GetValues<PlayerBadges>())
                {
                    if (badge is PlayerBadges.None or PlayerBadges.All || (changed & badge) == 0) continue;
                    if (RunMilestones.LevelBadges.Contains(badge) && badge != highestLevel) continue;
                    bool fresh = !known.Has(badge);
                    if (fresh)
                        feedback.Add(new(DungeonFeedbackKind.BadgeEarned, hero.Cell, hero.Cell, (int)badge));
                    if (fresh || badge == highestLevel ||
                        badge is PlayerBadges.Goo or PlayerBadges.GooChallenge or PlayerBadges.Starved or PlayerBadges.Sacrificed)
                    {
                        // 徽章在回合末汇总，但 SacrificialFire.sacrifice 先报告英雄献祭，再报告奖励。
                        dungeonModel.AppendLog(context.RunId, fresh ? "解锁徽章" : "取得徽章",
                            new(AdventureAction.Badge, Amount: (int)badge, Extra: fresh ? 1 : 0),
                            before: badge == PlayerBadges.Sacrificed ? AdventureAction.SacrificeReward : null);
                    }
                }
            }
        }

        if (playerProgress.Current is { } progress &&
            (dungeonModel.IsGameOver || playerProgress.Dirty || !progress.EnteredSewers || (hero.Quests.Pages & ~progress.Pages) != 0 ||
             (hero.Milestones.ReadPages & ~progress.ReadPages) != 0 ||
             hero.CustomSeed == null && !progress.Has(hero.Milestones.Badges) ||
             (hero.Milestones.SlainKinds & ~progress.SlainKinds) != 0 ||
             CatalogDiscovery.Observed(hero).Any(id => !progress.Discoveries.Contains(id))))
            await cqrs.SendAsync(new RecordPlayerProgressCommand(context)).ConfigureAwait(false);
    }
}
