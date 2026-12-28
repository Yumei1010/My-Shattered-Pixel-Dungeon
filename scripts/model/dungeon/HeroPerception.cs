// SPD 4.0.3 (0fbf411d), Level.updateFieldOfView, Dungeon.observe, EyeOfNewt. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using System.Collections.Immutable;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.visibility;

namespace MyShatteredPixelDungeon.scripts.model.dungeon;

internal static class HeroPerception
{
    private static readonly ImmutableArray<int> Near = ShadowCaster.GetRoundingRow(1);
    private static readonly ImmutableArray<int> Mind = ShadowCaster.GetRoundingRow(2);
    private static readonly ImmutableArray<int> Magical = ShadowCaster.GetRoundingRow(12);

    // 先确定自身能感知的区域，再按同一份视野判断每个目标。相邻敌人不能互相吞掉九格。
    public static ImmutableArray<bool> Combine(FloorRuntimeState floor, HeroState hero, int origin,
        ImmutableArray<bool> sight, bool enteringFloor = false)
    {
        if (!hero.IsAlive) return sight;
        bool mind = BuffRules.HasBuff(hero.Buffs, BuffKind.MindVision);
        int eye = hero.Belongings.Rank(ItemDefinitionId.EyeOfNewt);
        // 暗影融合只抑制常规视野，仍能感知身边九格，并保留灵视、透视和召唤物的视野。
        bool melded = !enteringFloor && BuffRules.HasBuff(hero.Buffs, BuffKind.Shadows);
        var rounding = BuffRules.HasBuff(hero.Buffs, BuffKind.MagicalSight) ? Magical : mind ? Mind : melded ? Near : default;
        var size = floor.Size;
        bool[]? local = null;
        if (!rounding.IsDefault)
        {
            local = melded ? new bool[size.Length] : sight.ToArray();
            var discoverable = floor.GetCachedDiscoverable();
            var center = size.CellToPoint(origin);
            int radius = rounding.Length - 1;
            for (int y = -radius; y <= radius; y++)
            for (int x = -radius; x <= radius; x++)
            {
                int dx = Math.Abs(x), dy = Math.Abs(y);
                if (Math.Min(dx, dy) > rounding[Math.Max(dx, dy)] ||
                    !size.ContainsPoint(center.X + x, center.Y + y)) continue;
                int cell = size.PointToCell(center.X + x, center.Y + y);
                local[cell] = discoverable[cell];
            }
        }

        bool[]? combined = null;
        if (mind || eye > 0)
        {
            bool stealthy = hero.Belongings.Rank(ItemDefinitionId.MimicTooth) > 0;
            foreach (var mob in floor.Mobs.Values)
            {
                if (!mob.IsAlive || (local?[mob.Cell] ?? sight[mob.Cell]) ||
                    mob.IsHiddenMimic && (stealthy || mob.Variant == MobVariant.EbonyMimic) ||
                    !mind && size.ChebyshevDistance(origin, mob.Cell) > eye + 1) continue;
                RevealAround(mob.Cell);
            }
        }
        // 觉察只感应本层物堆周围九格。预计算下一层视野时，旧层效果尚未移除。
        if (!enteringFloor && BuffRules.HasBuff(hero.Buffs, BuffKind.Awareness))
        {
            foreach (var cell in floor.Heaps.Keys) RevealAround(cell);
            foreach (var item in floor.Items) RevealAround(item.Cell);
        }
        return (combined ?? local) is { } result ? [.. result] : sight;

        void RevealAround(int cell)
        {
            combined ??= local == null ? sight.ToArray() : (bool[])local.Clone();
            var p = size.CellToPoint(cell);
            for (int y = p.Y - 1; y <= p.Y + 1; y++)
            for (int x = p.X - 1; x <= p.X + 1; x++)
                if (size.ContainsPoint(x, y)) combined[size.PointToCell(x, y)] = true;
        }
    }
}
