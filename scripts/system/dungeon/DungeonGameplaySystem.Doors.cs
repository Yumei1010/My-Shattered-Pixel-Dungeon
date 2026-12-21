// SPD 4.0.3 (0fbf411d), Char.move, Door and Level.occupyCell. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.world.grid;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    // 在坐标提交后判断，交换位置留下的同伴、散落物和容器都能撑住门。
    private static void LeaveDoor(FloorRuntimeState floor, HeroState hero, int from)
    {
        if (floor.Terrain[from] != TerrainType.OpenDoor || hero.Cell == from || FindAliveMobAt(floor, from) != null
            || floor.Heaps.ContainsKey(from) || floor.Items.Any(item => item.Cell == from)) return;
        floor.SetTerrain(from, TerrainType.Door);
        if (floor.Visibility.IsVisible(from)) RecomputeHeroFov(floor, hero);
    }

    private static void EnterDoor(FloorRuntimeState floor, HeroState hero, int to, List<DungeonFeedbackEvent>? feedback)
    {
        if (floor.Terrain[to] != TerrainType.Door) return;
        floor.SetTerrain(to, TerrainType.OpenDoor);
        if (!floor.Visibility.IsVisible(to)) return;
        RecomputeHeroFov(floor, hero);
        feedback?.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.DoorOpened, to, to));
    }

    private static void MoveMobThroughDoor(FloorRuntimeState floor, HeroState hero, MobState mob, int to,
        List<DungeonFeedbackEvent>? feedback)
    {
        int from = mob.Cell;
        mob.Cell = to;
        LeaveDoor(floor, hero, from);
        EnterDoor(floor, hero, to, feedback);
    }
}
