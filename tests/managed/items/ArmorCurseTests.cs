using System.Text.Json.Nodes;
using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.random;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.simulation.combat;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.plants;
using MyShatteredPixelDungeon.scripts.world.random;
using Xunit;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class ArmorCurseTests : EquipmentCommandFixture
{
    private ItemInstance Armor => Hero.EquippedArmor!;

    private async Task<MobState> Prepare(string curse, int skip = 0)
    {
        var ring = Give(ItemDefinitionId.RingArcana);
        ring.Level = 20;
        await Act(HeroIntent.Equip(ring.ItemId));
        Assert.True(WandAndRingRules.ComputeArcanaPowerMultiplier(Bag) > 20);
        Armor.Glyph = new(curse, GlyphGrade.Curse);
        var mob = Target();
        mob.AiState = MobAiState.Hunting;
        mob.TargetCell = Hero.Cell;
        mob.AttackSkill = 10000;
        mob.DamageMin = mob.DamageMax = 0;
        mob.IsHiddenMimic = mob.IsPassiveNpc = false;
        for (int i = 0; i < skip; i++) _arch.Context.GetModel<RandomModel>()!.NextFloat(Run);
        return mob;
    }

    [Theory]
    [InlineData(ArmorGlyphRules.AntiEntropy, 8)]
    [InlineData(ArmorGlyphRules.Corrosion, 10)]
    [InlineData(ArmorGlyphRules.Displacement, 20)]
    [InlineData(ArmorGlyphRules.Metabolism, 6)]
    [InlineData(ArmorGlyphRules.Multiplicity, 20)]
    [InlineData(ArmorGlyphRules.Overgrowth, 20)]
    [InlineData(ArmorGlyphRules.Stench, 8)]
    public void WeightedHitConsumesOneDrawAndMissConsumesNone(string id, int denominator)
    {
        var rng = new JavaRandomStream(30215);
        var reference = new JavaRandomStream(30215);
        Armor.Glyph = new(id, GlyphGrade.Curse);
        var attacker = Target();
        foreach (var level in new[] { 0, 8 })
        {
            Armor.Level = level;
            for (int i = 0; i < 128; i++)
            {
                string? triggered = null;
                var result = ArmorGlyphEffects.OnHit(rng, Hero, attacker, default, default, 8, curse: c => triggered = c);
                var expected = reference.NextFloat() < 1f / denominator;
                Assert.Equal(expected ? id : null, triggered);
                Assert.Equal(expected && id == ArmorGlyphRules.Displacement ? 0 : 8, result);
            }
        }
        Assert.False(ArmorGlyphEffects.RollAgainstHero(rng, Hero, attacker, new AttackRoll(0, 1, 1),
            new DefenseRoll(10, 0), curse: _ => throw new InvalidOperationException("Miss triggered a curse.")).Hit);
        reference.NextFloat(0);
        reference.NextFloat(10);
        Assert.Equal(reference.NextFloat(), rng.NextFloat());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AntiEntropyFreezesAdjacentAndBurnsOnlyOnLand(bool wet)
    {
        var mob = await Prepare(ArmorGlyphRules.AntiEntropy);
        if (wet)
        {
            Floor.SetTerrain(Hero.Cell, TerrainType.Water);
            Floor.SetTerrain(mob.Cell, TerrainType.Water);
        }
        BuffRules.ApplyBurning(mob.Buffs);
        await Act(HeroIntent.Wait());
        Assert.False(BuffRules.HasBuff(mob.Buffs, BuffKind.Burning));
        Assert.InRange(BuffRules.GetBuff(mob.Buffs, BuffKind.Frost)!.Remaining, wet ? 29 : 9, wet ? 30 : 10);
        Assert.Equal(!wet, BuffRules.HasBuff(Hero.Buffs, BuffKind.Burning));
    }

    [Fact]
    public async Task CorrosionReplacesOozeAndHonorsImmunity()
    {
        var mob = await Prepare(ArmorGlyphRules.Corrosion);
        BuffRules.ApplyOoze(mob.Buffs);
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.BlobImmunity, 20f);
        await Act(HeroIntent.Wait());
        Assert.InRange(BuffRules.GetBuff(mob.Buffs, BuffKind.Ooze)!.Remaining, 9f, 10f);
        Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.Ooze));
        await Resume();
        Assert.True(BuffRules.HasBuff(Floor.Mobs[mob.ActorId].Buffs, BuffKind.Ooze));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DisplacementCancelsHitEvenWithoutDestination(bool blocked)
    {
        var mob = await Prepare(ArmorGlyphRules.Displacement);
        mob.DamageMin = mob.DamageMax = 30;
        int before = Hero.Cell;
        if (blocked)
        {
            Floor.IsLocked = true;
            for (int i = 0; i < Floor.Size.Length; i++)
                if (i != before && i != mob.Cell) Floor.SetTerrain(i, TerrainType.Wall);
        }
        await Act(HeroIntent.Wait());
        Assert.Equal(100, Hero.Hp);
        Assert.Equal(blocked, before == Hero.Cell);
    }

    [Fact]
    public async Task DisplacementActivatesPlantAtTheOnlyValidLanding()
    {
        var mob = await Prepare(ArmorGlyphRules.Displacement);
        int destination = Hero.Cell - 1;
        Floor.IsLocked = true;
        for (int i = 0; i < Floor.Size.Length; i++)
            if (i != Hero.Cell && i != mob.Cell) Floor.SetTerrain(i, TerrainType.Wall);
        Floor.SetTerrain(destination, TerrainType.Empty);
        Floor.Plants[destination] = new PlantRuntimeState { Cell = destination, Kind = PlantKind.Starflower };
        await Act(HeroIntent.Wait());
        Assert.Equal(destination, Hero.Cell);
        Assert.False(Floor.Plants.ContainsKey(destination));
        Assert.True(BuffRules.HasBuff(Hero.Buffs, BuffKind.Bless));
    }

    [Theory]
    [InlineData(91, 0, 95, 40)]
    [InlineData(99, 0, 100, 10)]
    [InlineData(100, 0, 100, 0)]
    [InlineData(91, 450, 91, 450)]
    public async Task MetabolismTradesTenHungerPerHealth(int hp, int hunger, int expectedHp, int cost)
    {
        await Prepare(ArmorGlyphRules.Metabolism);
        Hero.Hp = hp;
        Hero.Hunger.Level = hunger;
        await Act(HeroIntent.Wait());
        Assert.Equal(expectedHp, Hero.Hp);
        Assert.InRange(Hero.Hunger.Level, cost, cost + 1f);
    }

    [Fact]
    public async Task OvergrowthActivatesWithoutConsumingExistingPlant()
    {
        await Prepare(ArmorGlyphRules.Overgrowth);
        var plant = new PlantRuntimeState { Cell = Hero.Cell, Kind = PlantKind.Rotberry };
        Floor.Plants[Hero.Cell] = plant;
        await Act(HeroIntent.Wait());
        Assert.Same(plant, Floor.Plants[plant.Cell]);
        var logs = Dungeon.BuildViewSnapshot().RecentLogs;
        Assert.Contains(logs, line => line.Contains("丛生"));
        Assert.Contains(logs, line => Enum.GetValues<PlantKind>().Any(k =>
            k != PlantKind.Rotberry && line.Contains(PlantCatalog.GetNameZh(k))));
    }

    [Fact]
    public async Task StenchSpreadsPersistsAndDamagesOnlyExposedActors()
    {
        var mob = await Prepare(ArmorGlyphRules.Stench);
        var center = Hero.Cell;
        Floor.SetTerrain(center - 1, TerrainType.Wall);
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.BlobImmunity, 10);
        await Act(HeroIntent.Wait());
        Assert.True(Floor.ToxicGas.ContainsKey(center));
        Assert.False(Floor.ToxicGas.ContainsKey(center - 1));
        Assert.Contains(center, Dungeon.BuildViewSnapshot().VisibleToxicGas);
        Assert.Equal(100, Hero.Hp);
        var saved = Floor.ToxicGas.OrderBy(p => p.Key).ToArray();
        Armor.Glyph = null;
        await Resume();
        Assert.Equal(saved, Floor.ToxicGas.OrderBy(p => p.Key));
        BuffRules.RemoveBuff(Hero.Buffs, BuffKind.BlobImmunity);
        await Act(HeroIntent.Wait());
        Assert.Equal(99, Hero.Hp);
        Assert.True(Floor.Mobs[mob.ActorId].Hp < 100);
        var path = new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId);
        var doc = JsonNode.Parse(await File.ReadAllTextAsync(path))!;
        var gas = doc["dungeon"]!["floors"]![0]!["toxicGas"]!;
        gas[center.ToString()] = -1;
        Assert.False(RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).Success);
    }

    [Theory]
    [InlineData(0, MobKind.Rat)]
    [InlineData(1, MobKind.MirrorImage)]
    [InlineData(2, MobKind.MirrorImage)]
    [InlineData(3, MobKind.Rat)]
    public async Task MultiplicityRegistersOneIndependentActor(int skip, MobKind expected)
    {
        var mob = await Prepare(ArmorGlyphRules.Multiplicity, skip);
        var stuck = ItemInstance.Create(Dungeon.AllocateItemId(Run), ItemDefinitionId.Dart, 1, 0, true, false);
        mob.StuckMissiles.Add(stuck);
        var before = Floor.Mobs.Keys.ToHashSet();
        await Act(HeroIntent.Wait());
        var copy = Assert.Single(Floor.Mobs.Values, m => !before.Contains(m.ActorId));
        Assert.Equal(expected, copy.Kind);
        Assert.True(Floor.Size.AreAdjacent(Hero.Cell, copy.Cell));
        Assert.NotEqual(mob.Cell, copy.Cell);
        Assert.Empty(copy.StuckMissiles);
        Assert.Empty(copy.LootItems);
        Assert.Equal(copy.MaxHp, copy.Hp);
        if (copy.Kind == MobKind.MirrorImage)
        {
            Assert.True(copy.IsPassiveNpc);
            Assert.Equal(1, copy.Hp);
            Assert.True(BuffRules.HasBuff(copy.Buffs, BuffKind.Invisibility));
        }
        else
        {
            Assert.Equal(mob.Kind, copy.Kind);
            Assert.Equal(mob.MaxHp, copy.MaxHp);
        }
        Armor.Glyph = null;
        await Resume();
        Assert.True(_arch.Context.GetModel<ActorModel>()!.TryGetEntry(copy.ActorId, out _));
        Assert.Equal(copy.Kind, Floor.Mobs[copy.ActorId].Kind);
        Assert.Single(Floor.Mobs[mob.ActorId].StuckMissiles);
        if (expected != MobKind.MirrorImage) return;

        var image = Floor.Mobs[copy.ActorId];
        var attacker = Floor.Mobs[mob.ActorId];
        image.Cell = attacker.Cell + Floor.Size.Width;
        Floor.SetTerrain(image.Cell, TerrainType.Empty);
        attacker.DrMax = 0;
        var hp = attacker.Hp;
        await Act(HeroIntent.Wait());
        Assert.True(attacker.Hp < hp);
        Assert.False(BuffRules.HasBuff(image.Buffs, BuffKind.Invisibility));
        Assert.Equal(100, Hero.Hp);
        await Resume();
    }

    [Fact]
    public async Task NoFreeNeighborDoesNotSpawnOrOverwriteAnything()
    {
        var mob = await Prepare(ArmorGlyphRules.Multiplicity);
        var center = Floor.Size.CellToPoint(Hero.Cell);
        for (int y = -1; y <= 1; y++)
        for (int x = -1; x <= 1; x++)
        {
            int cell = Floor.Size.PointToCell(center.X + x, center.Y + y);
            if (cell != Hero.Cell && cell != mob.Cell) Floor.SetTerrain(cell, TerrainType.Wall);
        }
        var ids = Floor.Mobs.Keys.ToArray();
        await Act(HeroIntent.Wait());
        Assert.Equal(ids, Floor.Mobs.Keys);
        Assert.Contains(Dungeon.BuildViewSnapshot().RecentLogs, line => line.Contains("分身"));
    }

    [Fact]
    public async Task GasDissipatesAndLethalExposureEndsRun()
    {
        Floor.ToxicGas[Hero.Cell] = 1;
        await Act(HeroIntent.Wait());
        Assert.Empty(Floor.ToxicGas);
        Assert.Equal(99, Hero.Hp);
        Hero.Hp = 1;
        Hero.Warrior = Hero.Warrior with { Cooldown = 100 };
        Floor.ToxicGas[Hero.Cell] = 250;
        await Act(HeroIntent.Wait());
        Assert.True(Dungeon.IsGameOver);
        Assert.False(Hero.IsAlive);
    }

    [Fact]
    public async Task InvalidMirrorSaveIsRejected()
    {
        await Prepare(ArmorGlyphRules.Multiplicity, 1);
        await Act(HeroIntent.Wait());
        await Resume();
        var file = new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId);
        var doc = JsonNode.Parse(await File.ReadAllTextAsync(file))!;
        var copy = doc["dungeon"]!["floors"]![0]!["mobs"]!.AsArray().Single(m => (string?)m!["kindId"] == "mirror_image")!;
        copy["expReward"] = 100;
        Assert.False(RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).Success);
    }
}
