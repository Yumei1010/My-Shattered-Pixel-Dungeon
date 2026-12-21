using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.simulation.combat;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.visibility;
using MyShatteredPixelDungeon.Tests.items;
using Xunit;

namespace MyShatteredPixelDungeon.Tests.dungeon;

public sealed class PiranhaPoolTests : EquipmentCommandFixture
{
    protected override long RunSeed => 0;

    [Fact]
    public async Task SleepingFishDisappearBehindTheClosedDoorButThePoolRemainsKnown()
    {
        Assert.Equal(37, Floor.Size.Width);
        var fish = Floor.Mobs.Values.Where(m => m.Kind == MobKind.Piranha).OrderBy(m => m.Cell).ToArray();
        Assert.Equal(new[] { 394, 505, 507 }, fish.Select(m => m.Cell));
        Assert.All(fish, m => Assert.Equal(TerrainType.Water, Floor.Terrain[m.Cell]));
        Assert.Equal(TerrainType.Door, Floor.Terrain[578]);
        Assert.Equal(TerrainType.EmptySp, Floor.Terrain[543]);

        // 同一座生成鱼池，从木板看鱼，再回到关着的门外。保留先前的探索记忆。
        await ObserveAndExport(543, "visible");
        var room = Dungeon.BuildViewSnapshot();
        Assert.Equal(3, room.VisibleMobs.Count(m => m.Kind == MobKind.Piranha && m.IsSleeping));
        await ObserveAndExport(615, "memory");
        var outside = Dungeon.BuildViewSnapshot();
        Assert.All(fish, m =>
        {
            Assert.True(outside.Visited[m.Cell]);
            Assert.False(outside.Visible[m.Cell]);
        });
        Assert.DoesNotContain(outside.VisibleMobs, m => m.Kind == MobKind.Piranha);

        var attacker = Floor.Mobs.Values.Single(m => m.Cell == 505);
        attacker.AiState = MobAiState.Hunting;
        attacker.TargetCell = 543;
        await ObserveAndExport(543, "attack");

        async Task ObserveAndExport(int cell, string variant)
        {
            Hero.Cell = cell;
            var blocking = TerrainRules.BuildLosBlockingMask(Floor.GetCachedFlags());
            Floor.Visibility.ApplyCurrentFov(ShadowCaster.CastShadow(Floor.Size, cell, blocking,
                CombatRules.DefaultHeroViewDistance).AsSpan());
            await Resume();
            if (Environment.GetEnvironmentVariable("SPD_P507_POOL") is not { Length: > 0 } root) return;
            var dest = Directory.CreateDirectory(Path.Combine(root, variant));
            File.Copy(new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId),
                Path.Combine(dest.FullName, "slot_1.json"), true);
            await File.WriteAllTextAsync(Path.Combine(dest.FullName, "desktop.json"),
                """{"Language":"zhs","SystemFont":true,"Zoom":2,"MusicMuted":true,"EffectsMuted":true}""");
        }
    }
}
