using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.dungeon;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    // 只存本次命令内真实走过的步子。传送、击退及不可见的中间格不参与补间。
    private sealed class VisibleWalks
    {
        private readonly Dictionary<ActorId, List<int>> _paths = [];

        public void Record(FloorRuntimeState floor, MobState mob, int to)
        {
            if (mob.IsHiddenMimic || !floor.Visibility.IsVisible(mob.Cell) || !floor.Visibility.IsVisible(to) ||
                !floor.Size.AreAdjacent(mob.Cell, to))
            {
                _paths.Remove(mob.ActorId);
                return;
            }
            if (!_paths.TryGetValue(mob.ActorId, out var path) || path[^1] != mob.Cell)
                _paths[mob.ActorId] = path = [mob.Cell];
            path.Add(to);
        }

        public DungeonViewSnapshot Attach(DungeonViewSnapshot snapshot)
        {
            if (_paths.Count == 0) return snapshot;
            List<MobWalk>? walks = null;
            foreach (var mob in snapshot.VisibleMobs)
            {
                if (mob.IsHiddenMimic || !_paths.TryGetValue(mob.ActorId, out var path) ||
                    path.Count < 3 || path[^1] != mob.Cell || path.Any(cell => !snapshot.Visible[cell])) continue;
                (walks ??= []).Add(new(mob.ActorId, [.. path]));
            }
            return walks == null ? snapshot : snapshot with { VisibleWalks = [.. walks] };
        }
    }
}
