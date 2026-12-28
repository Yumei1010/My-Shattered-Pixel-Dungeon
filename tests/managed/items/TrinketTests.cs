using System.Text.Json.Nodes;
using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.model.random;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.world;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.simulation.combat;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class TrinketTests : EquipmentCommandFixture
{
    public static TheoryData<string> Ids => new(ItemCatalog.All.Where(d => d.Category == ItemCategory.Trinket).Select(d => d.Id));

    [Theory, MemberData(nameof(Ids))]
    public async Task P306_GradesAndOwnership(string id)
    {
        var item = Give(id);
        int key = item.ItemId;
        for (int level = 0; level <= 3; level++)
        {
            if (level > 0)
            {
                int cost = TrinketRules.UpgradeCost(item)!.Value;
                Hero.AlchemyEnergy = cost - 1;
                Assert.False(Hero.TryUpgradeTrinket(item, level - 1));
                Assert.Equal(cost - 1, Hero.AlchemyEnergy);
                Hero.AlchemyEnergy = cost + 20;
                Assert.True(Hero.TryUpgradeTrinket(item, level - 1));
                Assert.False(Hero.TryUpgradeTrinket(item, level - 1));
                Assert.Equal(20, Hero.AlchemyEnergy);
            }
            Assert.False(item.CanUpgrade);
            Assert.Equal(level + 1, Bag.Rank(id));
            Assert.Equal(level == 3 ? (int?)null : id is ParchmentScrap or WondrousResin or MossyClump
                ? 10 + level * 5 : 6 + 2 * level, TrinketRules.UpgradeCost(item));
            Assert.Equal(level, Dungeon.BuildViewSnapshot().Hero.Backpack.Single(i => i.ItemId == key).Level);
            await Resume();
            item = Bag.FindInBackpack(key)!;
            Assert.Equal(level, item.Level);
        }
        Assert.False(Hero.TryUpgradeTrinket(item, 3));
        await Act(HeroIntent.Drop(key));
        Assert.False(Hero.TryUpgradeTrinket(item, 3));
        Assert.Equal(0, Bag.Rank(id));
        await Resume();
        Assert.Equal(3, Floor.Items.Single(i => i.ItemId == key).Level);
        Assert.Equal(0, Bag.Rank(id));
        await Act(HeroIntent.Wait());
        Assert.Equal(4, Bag.Rank(id));
    }

    [Fact]
    public void P306_CatalystOnceAndPairedPlans()
    {
        int normals = 0;
        for (int seed = 0; seed < 12; seed++)
        {
            SewerGenerationState? prior = null;
            int count = 0;
            for (int depth = 1; depth <= 5; depth++)
            {
                var plain = SewerFloorGenerator.GenerateNext(seed, depth, prior);
                count += plain.GroundItems.Count(s => s.DefinitionId == TrinketCatalyst);
                if (!plain.HeapSpawns.IsDefault)
                    count += plain.HeapSpawns.Sum(h => h.Items.Count(s => s.DefinitionId == TrinketCatalyst));
                count += plain.MobSpawns.Where(m => !m.CarriedLoot.IsDefault)
                    .Sum(m => m.CarriedLoot.Count(s => s.DefinitionId == TrinketCatalyst));
                if (depth is >= 2 and <= 4)
                {
                    bool normal = plain.Generation!.Feeling == SewerFeeling.Normal;
                    if (normal) normals++;
                    foreach (int rank in Enumerable.Range(1, 4))
                    {
                        var id = FloorId.Create(depth);
                        var rng = new JavaRandomStream(FloorSeedRules.ForFloor(seed, id));
                        var start = rng.Capture();
                        var floor = new FloorCreation(id, 0, rng, default);
                        SewerFloorPlan.Prepare(seed, floor, prior);
                        var after = rng.Capture();
                        foreach (var input in new[] { new FloorTrinkets { Moss = rank }, new FloorTrinkets { Mechanism = rank } })
                        {
                            rng.Restore(start);
                            var plan = SewerFloorPlan.Prepare(seed, floor, prior, input);
                            Assert.Equal(after, rng.Capture());
                            if (!normal) Assert.Equal(plain.Generation.Feeling, plan.State.Feeling);
                            else if (rank == 4) Assert.Contains(plan.State.Feeling, input.Moss > 0
                                ? new[] { SewerFeeling.Grass, SewerFeeling.Water } : [SewerFeeling.Chasm, SewerFeeling.Traps]);
                        }
                    }
                }
                prior = plain.Generation;
            }
            Assert.Equal(1, count);
        }
        Assert.True(normals > 10);
    }

    [Theory]
    [InlineData(MossyClump)]
    [InlineData(TrapMechanism)]
    [InlineData(CrackedSpyglass)]
    [InlineData(ParchmentScrap)]
    [InlineData(ExoticCrystals)]
    [InlineData(MimicTooth)]
    [InlineData(RatSkull)]
    public async Task P306_OldFloorAfterRemoval(string id)
    {
        var item = Give(id);
        item.Level = 3;
        var input = FloorTrinkets.Capture(Bag);
        Hero.Cell = Floor.ExitCell;
        await Act(HeroIntent.Descend());
        Assert.Equal(input, Floor.Generation!.Trinkets);
        var terrain = Floor.Terrain.ToArray();
        if (id == CrackedSpyglass) Assert.InRange(Floor.Items.Count(i => i.Hidden), 1, 2);
        await Act(HeroIntent.Drop(item.ItemId));
        await Resume();
        Assert.Equal(0, Bag.Rank(id));
        Assert.Equal(input, Floor.Generation!.Trinkets);
        Assert.Equal(terrain, Floor.Terrain);
        if (id == CrackedSpyglass) Assert.InRange(Floor.Items.Count(i => i.Hidden), 1, 2);
        Hero.Cell = Floor.ExitCell;
        await Act(HeroIntent.Descend());
        Assert.Equal(3, Floor.Depth);
        Assert.Equal(default, Floor.Generation!.Trinkets);
        await Resume();
        Hero.Cell = Floor.EntranceCell;
        await Act(HeroIntent.Ascend());
        Assert.Equal(input, Floor.Generation!.Trinkets);
        Assert.Equal(terrain, Floor.Terrain);
    }

    [Theory]
    [InlineData(1, 2, 1.5f, .84f, .25f, 19)]
    [InlineData(2, 4, 2f, .73f, .46f, 13)]
    [InlineData(3, 7, 1f, .66f, .65f, 9)]
    [InlineData(4, 10, 0f, .6f, .8f, 6)]
    public void P306_CurvesAndRollOrder(int rank, int enchant, float curse, float regen, float stone, int cap)
    {
        Assert.Equal(enchant, TrinketRules.EnchantFactor(rank));
        Assert.Equal(curse, TrinketRules.CurseFactor(rank));
        Assert.Equal(regen, TrinketRules.RegenFactor(rank));
        Assert.Equal(stone, TrinketRules.StoneChance(rank));
        Assert.Equal(cap, TrinketRules.HealCap(rank, 100));
        foreach (int hour in new[] { 7, 8, 19, 20 })
            Assert.Equal(hour is 7 or 20 ? 1 + rank * .25f : 1 - rank * .05f, TrinketRules.SpawnFactor(rank, hour), 5);
        for (int seed = 0; seed < 24; seed++)
        {
            var expected = new JavaRandomStream(seed);
            var actual = new JavaRandomStream(seed);
            expected.NormalIntRange(0, 0);
            int damage = expected.NextFloat() < .25f * rank
                ? expected.NextFloat() < .6f ? 15 : 3 : expected.NormalIntRange(3, 15);
            var attack = new AttackRoll(CombatRules.InfiniteSkill, 3, 15, Hero: true, CloverRank: rank);
            Assert.Equal(damage, CombatRules.RollAttack(actual, attack, new DefenseRoll(0, 0)).Damage);
            Assert.Equal(expected.Capture(), actual.Capture());
        }
    }

    [Fact]
    public async Task P306_ShardManualIdentifyAfterReload()
    {
        var shard = Give(ShardOfOblivion);
        var wand = ItemInstance.Create(Dungeon.AllocateItemId(Run), WandMagicMissile, 1, 0, false, false);
        Assert.True(Bag.TryCollect(wand));
        var identify = HeroIntent.UseItem(shard.ItemId, wand.ItemId);
        await Act(identify);
        Assert.False(wand.Identified);
        wand.UsesLeftToId = wand.AvailableUsesToId = 1;
        await Act(HeroIntent.Zap(wand.ItemId, Hero.Cell + 1));
        Assert.False(wand.Identified);
        Assert.True(wand.IdentificationReady);
        Assert.True(Hero.Trinkets.Wand > 0);
        await Resume();
        float before = Time;
        await Act(identify);
        Assert.Equal(before, Time);
        Assert.True(Bag.FindInBackpack(wand.ItemId)!.Identified);
        Assert.NotNull(Bag.FindInBackpack(shard.ItemId));
        Assert.Single(Dungeon.BuildViewSnapshot().LogMessages, m => m?.Action == AdventureAction.ShardIdentified);
        await Resume();
    }

    [Fact]
    public async Task P306_SaltVialAndDeferredHealing()
    {
        Give(SaltCube).Level = 3;
        var vial = Give(VialOfBlood);
        vial.Level = 3;
        Hero.Hp = 10;
        float hunger = Hero.Hunger.Level;
        var potion = Give(PotionHealing);
        await Act(HeroIntent.UseItem(potion.ItemId));
        Assert.Equal(hunger + .5f, Hero.Hunger.Level);
        Assert.Equal(16, Hero.Hp);
        var healing = Assert.Single(Hero.Buffs, b => b.Kind == BuffKind.Healing);
        Assert.Equal(4, healing.VialRank);
        await Act(HeroIntent.Drop(vial.ItemId));
        await Resume();
        Assert.Equal(4, Assert.Single(Hero.Buffs, b => b.Kind == BuffKind.Healing).VialRank);
        Assert.Equal(0, Bag.Rank(VialOfBlood));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task P306_CenserCountdownAndPending(int level)
    {
        var item = Give(ChaoticCenser);
        item.Level = level;
        await Act(HeroIntent.Wait());
        int average = 300 / (level + 1);
        var timers = Hero.Trinkets;
        Assert.InRange(timers.CenserLeft!.Value + timers.CheckDelay, (int)(average * .833f), (int)(average * 1.2f));
        Target();
        timers.CheckDelay = 1;
        timers.CenserLeft = 0;
        await Act(HeroIntent.Wait());
        var shot = Assert.IsType<CenserShot>(Hero.Trinkets.Pending);
        Assert.InRange(shot.Gas, 0, 8);
        Assert.True(Floor.Visibility.IsVisible(shot.Cell));
        await Resume();
        Assert.Equal(shot, Hero.Trinkets.Pending);
        await Act(HeroIntent.Wait());
        Assert.Null(Hero.Trinkets.Pending);
        await Resume();
        Assert.Null(Hero.Trinkets.Pending);
        await Act(HeroIntent.Drop(item.ItemId));
        int? paused = Hero.Trinkets.CenserLeft;
        await Act(HeroIntent.Search());
        Assert.Equal(paused, Hero.Trinkets.CenserLeft);
    }

    [Fact]
    public async Task P306_StenchDoesNotUseFullParalysis()
    {
        int cell = Hero.Cell + 1;
        Floor.SetTerrain(cell, TerrainType.Empty);
        Hero.Trinkets.Pending = new(1, cell, 2);
        await Act(HeroIntent.Wait());
        Assert.NotEmpty(Floor.StenchGas);
        Assert.Empty(Floor.ParalyticGas);
        await Resume();
        Assert.NotEmpty(Floor.StenchGas);
    }

    [Fact]
    public async Task P306_EyeNarrowsSightAndSensesThroughWall()
    {
        var mob = Target();
        mob.Cell = Hero.Cell + 2;
        Floor.SetTerrain(mob.Cell, TerrainType.Empty);
        Floor.SetTerrain(Hero.Cell + 1, TerrainType.Wall);
        BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Paralysis, 10);
        await Act(HeroIntent.Wait());
        Assert.False(Dungeon.BuildViewSnapshot().Visible[mob.Cell]);
        Assert.DoesNotContain(Dungeon.BuildViewSnapshot().VisibleMobs, m => m.ActorId == mob.ActorId);
        var eye = Give(EyeOfNewt);
        await Act(HeroIntent.Wait());
        Assert.Contains(Dungeon.BuildViewSnapshot().VisibleMobs, m => m.ActorId == mob.ActorId);
        Assert.True(Floor.Visibility.IsVisible(mob.Cell));
        Assert.True(Dungeon.BuildViewSnapshot().Visible[mob.Cell + 1]);
        await Act(HeroIntent.Drop(eye.ItemId));
        Assert.DoesNotContain(Dungeon.BuildViewSnapshot().VisibleMobs, m => m.ActorId == mob.ActorId);
        Assert.False(Floor.Visibility.IsVisible(mob.Cell));
        Assert.True(Floor.Visibility.IsVisited(mob.Cell));
    }

    [Fact]
    public async Task P306_StoneDropAndRemoval()
    {
        var seed = Give(PetrifiedSeed);
        seed.Level = 3;
        int cell = Hero.Cell + 1;
        Floor.SetTerrain(cell, TerrainType.HighGrass);
        var random = _arch.Context.GetModel<RandomModel>()!;
        for (int i = 0; i < 1000; i++)
        {
            var state = random.CaptureForSave(Run);
            if (random.NextFloat(Run) >= .05f || random.NextFloat(Run) >= .8f) continue;
            random.RestoreForRun(Run, state);
            int count = Bag.CountByCategory(ItemCategory.Runestone);
            await Act(HeroIntent.Step(1, 0));
            Assert.Equal(count + 1, Bag.CountByCategory(ItemCategory.Runestone));
            return;
        }
        Assert.Fail("Missing deterministic grass loot roll.");
    }

    [Fact]
    public async Task P306_DialRemovalRestoresBaseRate()
    {
        var dial = Give(DimensionalSundial);
        dial.Level = 3;
        await Act(HeroIntent.Wait());
        Assert.Equal(0f, Floor.RespawnProgress);
        Hero.Cell = Floor.ExitCell;
        await Act(HeroIntent.Descend());
        await Act(HeroIntent.Wait());
        float progress = Floor.RespawnProgress;
        Assert.InRange(progress, .015f, .061f);
        await Resume();
        Assert.Equal(progress, Floor.RespawnProgress);
        await Act(HeroIntent.Drop(dial.ItemId));
        Assert.Equal(progress + (Floor.Generation!.Feeling == SewerFeeling.Dark ? .03f : .02f), Floor.RespawnProgress, 6);
    }

    [Fact]
    public void P306_SeedPairsForEquipmentAndBonusLoot()
    {
        bool exotic = false, ebony = false, rare = false;
        for (int seed = 0; seed < 24; seed++)
        {
            var plain = SewerFloorGenerator.GenerateNext(seed, 1, null);
            var scrap = SewerFloorGenerator.GenerateNext(seed, 1, null, trinkets: new() { Scrap = 4 });
            var glass = SewerFloorGenerator.GenerateNext(seed, 1, null, trinkets: new() { Glass = 4 });
            Assert.Equal(plain.GroundItems.ToArray(), glass.GroundItems.Where(i => !i.Hidden).ToArray());
            Assert.InRange(glass.GroundItems.Count(i => i.Hidden), 1, 2);
            Assert.Equal(plain.GroundItems.Select(i => i.Cell), scrap.GroundItems.Select(i => i.Cell));
            foreach (var gear in scrap.GroundItems)
            {
                var category = ItemCatalog.Get(gear.ResolvedDefinitionId).Category;
                if (category == ItemCategory.Armor) Assert.NotNull(gear.Glyph);
                if (category is ItemCategory.Weapon or ItemCategory.MissileWeapon) Assert.NotNull(gear.Modifier);
            }
            var skull = SewerFloorGenerator.GenerateNext(seed, 1, null, trinkets: new() { Skull = 4 });
            rare |= skull.MobSpawns.Any(m => m.Variant == MobVariant.Albino);
            var tooth = SewerFloorGenerator.GenerateNext(seed, 1, null, trinkets: new() { Tooth = 4 });
            ebony |= tooth.MobSpawns.Any(m => m.Variant == MobVariant.EbonyMimic);
            var crystals = SewerFloorGenerator.GenerateNext(seed, 1, null, trinkets: new() { Crystals = 4 });
            exotic |= crystals.GroundItems.Any(i => ScrollRules.Exotic(i.ResolvedDefinitionId)
                || PotionRules.KnowledgeKey(i.ResolvedDefinitionId) != i.ResolvedDefinitionId);
        }
        Assert.True(rare && ebony && exotic);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public async Task P306_FerretAtHitBoundary(int rank)
    {
        if (rank > 0) Give(FerretTuft).Level = rank - 1;
        var target = Target();
        target.AiState = MobAiState.Hunting;
        target.SawHeroLastTurn = true;
        target.DefenseSkill = Hero.AttackSkill = 10;
        var random = _arch.Context.GetModel<RandomModel>()!;
        for (int i = 0; i < 1000; i++)
        {
            var state = random.CaptureForSave(Run);
            float roll = random.NextFloat(Run) / random.NextFloat(Run);
            int step = Math.Max(1, rank);
            if (roll < 1 + .125f * (step - 1) || roll >= 1 + .125f * step) continue;
            random.RestoreForRun(Run, state);
            await Act(HeroIntent.Step(1, 0));
            Assert.Equal(rank == 0, target.Hp < 100);
            return;
        }
        Assert.Fail("No matching hit roll.");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public async Task P306_ResinExtraZapChargesOnce(int rank)
    {
        if (rank > 0) Give(WondrousResin).Level = rank - 1;
        var wand = Give(WandMagicMissile);
        int charges = wand.CurCharges;
        int cell = Hero.Cell + 1;
        Floor.SetTerrain(cell, TerrainType.Empty);
        var random = _arch.Context.GetModel<RandomModel>()!;
        for (int i = 0; i < 20000; i++)
        {
            var state = random.CaptureForSave(Run);
            float extra = random.NextFloat(Run);
            if (extra >= .125f * Math.Max(1, rank)) continue;
            random.NextFloat(Run);
            // 正向失控选中召唤，镜像替代敌群。
            if (random.NextFloat(Run, 100) is not (>= 90 and < 99) || random.NextInt(Run, 8) != 3) continue;
            random.RestoreForRun(Run, state);
            var before = Time;
            await Act(HeroIntent.Zap(wand.ItemId, cell));
            Assert.Equal(before + 1, Time);
            Assert.Equal(charges - 1, wand.CurCharges);
            Assert.Equal(rank > 0, Floor.Mobs.Values.Any(m => m.Kind == MobKind.MirrorImage));
            await Resume();
            return;
        }
        Assert.Fail("No matching resin roll.");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task P306_ResinFreeMetamorphosis(bool discard)
    {
        var source = Give(WondrousResin);
        source.Level = 3;
        var wand = Give(WandMagicMissile);
        int cell = Hero.Cell + 1, charges = wand.CurCharges;
        Floor.SetTerrain(cell, TerrainType.Empty);
        var random = _arch.Context.GetModel<RandomModel>()!;
        for (int i = 0; i < 100000; i++)
        {
            var state = random.CaptureForSave(Run);
            if (random.NextFloat(Run) >= .5f) continue;
            random.NextFloat(Run);
            if (random.NextFloat(Run, 100) < 99 || random.NextInt(Run, 8) != 3) continue;
            random.RestoreForRun(Run, state);
            var before = Time;
            bool known = Bag.IsTypeIdentified(ScrollMetamorphosis);
            await Act(HeroIntent.Zap(wand.ItemId, cell));
            Assert.True(Hero.PendingScroll?.FromResin);
            await Resume();
            var choice = Hero.PendingScroll!;
            Assert.False(ScrollSelection.Valid(Hero, choice with { ItemId = wand.ItemId }));
            Assert.False(ScrollSelection.Valid(Hero, choice with { FromBook = true }));
            Assert.False(ScrollSelection.Valid(Hero, choice with { DefinitionId = ScrollEnchantment }));
            await Act(HeroIntent.ReadScroll(source.ItemId, slot: 1, pending: true));
            Assert.NotEmpty(Hero.PendingScroll!.Options);
            await Resume();
            await Act(HeroIntent.ReadScroll(source.ItemId, pending: true, discard: discard, option: discard ? -1 : 0));
            Assert.Null(Hero.PendingScroll);
            Assert.Equal(discard ? 0 : 1, Hero.Warrior.Replacements?.Count ?? 0);
            Assert.Equal(before + 1, Time);
            Assert.Equal(known, Bag.IsTypeIdentified(ScrollMetamorphosis));
            Assert.Equal(charges - 1, Bag.FindInBackpack(wand.ItemId)!.CurCharges);
            Assert.NotNull(Bag.FindInBackpack(source.ItemId));
            return;
        }
        Assert.Fail("No matching metamorphosis roll.");
    }

    [Fact]
    public async Task P306_RejectMalformedSave()
    {
        Give(ChaoticCenser);
        await Act(HeroIntent.Wait());
        await Resume();
        var path = new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId);
        foreach (var field in new[] { "level", "timers", "generation" })
        {
            var root = JsonNode.Parse(File.ReadAllText(path))!;
            var dungeon = root["dungeon"]!;
            var hero = dungeon["hero"]!;
            if (field == "level") hero["backpack"]!.AsArray().Last()!["level"] = 4;
            if (field == "timers") hero["trinkets"]!["checkDelay"] = 7;
            if (field == "generation") dungeon["floors"]![0]!["generation"]!["trinkets"]!["moss"] = 6;
            Assert.False(RunSaveCodec.DeserializeAndValidate(root.ToJsonString()).Success);
        }
    }
}
