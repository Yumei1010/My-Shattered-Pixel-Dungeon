using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.ui.spd;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.mechanics;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.presentation;

public sealed class ProjectileAimTests
{
    [Theory]
    [InlineData(4, 0)]
    [InlineData(-4, 0)]
    [InlineData(-3, -4)]
    [InlineData(3, 4)]
    [InlineData(0, -4)]
    [InlineData(0, 4)]
    public void KnifeTipTracksFlightWithoutSpinning(float dx, float dy)
    {
        var motion = CombatVisualRules.Projectile(ThrowingKnife, dx, dy, false);
        Assert.Equal(dx < 0, motion.FlipHorizontal);
        float tip = motion.AngleAt(.15f) - (motion.FlipHorizontal ? .75f : .25f) * MathF.PI;
        float distance = MathF.Sqrt(dx * dx + dy * dy);
        Assert.Equal(dx / distance, MathF.Cos(tip), 5);
        Assert.Equal(dy / distance, MathF.Sin(tip), 5);
    }

    [Fact]
    public void MissileSpinAndSpeedDependOnItemAndDirection()
    {
        foreach (string id in new[] { ThrowingKnife, ThrowingSpike, FishingSpear, ThrowingSpear, Kunai,
                     Javelin, Trident, Dart, PoisonDart, ParalyticDart, SpiritBowRules.Arrow })
        {
            var motion = CombatVisualRules.Projectile(id, 1, 0, false);
            Assert.Equal(0f, motion.AngularSpeed);
            Assert.Equal(id == SpiritBowRules.Arrow ? 360f : 240f, motion.Speed);
        }
        foreach (string id in new[] { Dart, PoisonDart, ParalyticDart })
            Assert.Equal(720f, CombatVisualRules.Projectile(id, -1, 1, true).Speed);

        foreach (var (id, turns) in new[] { (ThrowingStone, 2), (ThrowingClub, 2), (Tomahawk, 2),
                     (ThrowingHammer, 2), (ForceCube, 2), (Bolas, 4), (HeavyBoomerang, 4), (Shuriken, 6) })
        {
            var right = CombatVisualRules.Projectile(id, 1, 0, true);
            var left = CombatVisualRules.Projectile(id, -1, 0, true);
            Assert.Equal(240f, right.Speed);
            Assert.Equal(turns * MathF.Tau, right.AngularSpeed);
            Assert.Equal(-right.AngularSpeed, left.AngularSpeed);
        }
    }

    [Theory]
    [InlineData(1041, 1075, 1075, 1075)]
    [InlineData(1039, 1075, 1110, 1075)]
    [InlineData(1041, 1042, null, 1041)]
    public void TryDirectThenNearbyCellsBeforeFallingBackToTheSelectedEnemy(
        int blocker, int target, int? request, int hit)
    {
        var size = new GridSize(33, 35);
        var occupied = new bool[size.Length];
        occupied[target] = occupied[blocker] = true;
        var tiles = Enumerable.Repeat(TerrainType.Empty, size.Length).ToArray();
        int Cast(int cell) => Ballistica.Cast(size, tiles, occupied, 1037, cell).CollisionPos;
        int? found = ProjectileAim.Find(size, target, Cast);
        Assert.Equal(request, found);
        Assert.Equal(hit, Cast(found ?? target));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ConeVisualsUseOuterRaysWithoutChangingAffectedCells(bool fire)
    {
        var size = new GridSize(21, 21);
        var tiles = Enumerable.Repeat(TerrainType.Empty, size.Length).ToArray();
        var origin = size.PointToCell(5, 10);
        tiles[origin + 3] = TerrainType.Wall;
        var main = Ballistica.Cast(size, tiles, [], origin, origin + 9, BallisticaFlags.WontStop);
        var aim = fire ? WandAim.Fireblast(2) : WandAim.Regrowth(2);
        List<BallisticaResult> rays = [];
        var cells = WandCone.Cells(size, tiles, main, aim.Range, aim.Degrees, aim.RayFlags, rays);
        Assert.True(aim.Area(size, tiles, main).SetEquals(cells));
        Assert.Contains(rays, ray => ray.CollisionPos == origin + 2);
        Assert.Contains(rays, ray => ray.Distance > 2);
        Assert.All(rays, ray => Assert.Contains(ray.CollisionPos, cells));
    }

    [Fact]
    public void SearchClipsToGridWithoutWrappingOrRecastingDirectShot()
    {
        List<int> tried = [];
        Assert.Null(ProjectileAim.Find(new GridSize(6, 6), 6, c => { tried.Add(c); return 5; }));
        Assert.Equal([6, 0, 1, 2, 7, 8, 12, 13, 14, 18, 19, 20], tried);
    }

    [Fact]
    public void LowestMatchingCellWinsOnlyWhenDirectShotFails()
    {
        var size = new GridSize(7, 7);
        Assert.Equal(24, ProjectileAim.Find(size, 24, _ => 24));
        Assert.Equal(8, ProjectileAim.Find(size, 24, c => c == 24 ? 23 : 24));
    }
}
