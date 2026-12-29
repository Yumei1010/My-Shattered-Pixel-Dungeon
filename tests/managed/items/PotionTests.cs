using System.Text.Json.Nodes;
using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.events;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.traps;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class PotionTests : EquipmentCommandFixture
{
    private List<DungeonFeedbackEvent> ObserveFeedback()
    {
        var cues = new List<DungeonFeedbackEvent>();
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e => cues.AddRange(e.Snapshot.Feedback));
        return cues;
    }

    public static IEnumerable<object[]> Potions => ItemCatalog.All
        .Where(i => i.Category == ItemCategory.Potion).Select(i => new object[] { i.Id });

#if DEBUG
    [Fact]
    public void P303_MatchBothFrozenPotionLists()
    {
        foreach (string category in new[] { "potion", "exotic_potion" })
        {
            var ids = EquipmentCatalogTests.Entries("playable_entries", package: "P3-03")
                .Where(e => e.GetProperty("category").GetString() == category)
                .Select(e => e.GetProperty("id").GetString()).Order().ToArray();
            Assert.Equal(12, ids.Length);
            Assert.Equal(ids, Potions.Select(p => (string)p[0])
                .Where(id => ItemCatalog.AllPotionIds.Contains(id) == (category == "potion")).Order());
        }
    }
#endif

    [Fact]
    public async Task P303_PairsShareLabelsAndKnowledgeButNotStacksOrSlots()
    {
        var ids = Potions.Select(p => (string)p[0]).Except(ItemCatalog.AllPotionIds).ToArray();
        Assert.Equal(ItemCatalog.AllPotionIds.Order(), ids.Select(PotionRules.KnowledgeKey).Order());
        foreach (var exotic in ids)
        {
            var regular = PotionRules.KnowledgeKey(exotic);
            Assert.True(Bag.Identification.TryGetAppearance(regular, out var a));
            Assert.True(Bag.Identification.TryGetAppearance(exotic, out var b));
            Assert.Equal(a.LabelId, b.LabelId);
            Assert.Equal(a.SpriteRect with { Y = a.SpriteRect.Y + 16 }, b.SpriteRect);
            Assert.Equal(Bag.IsTypeIdentified(regular), Bag.IsTypeIdentified(exotic));
        }
        var ordinary = Give(PotionToxicGas);
        var pair = Give(PotionCorrosiveGas);
        await Act(HeroIntent.BindQuickSlot(4, pair.ItemId));
        Bag.MarkTypeIdentified(ordinary.DefinitionId);
        await Resume();
        var view = Dungeon.BuildViewSnapshot().Hero;
        Assert.True(view.QuickSlots[4].RequiresAim);
        Assert.Equal(PotionCorrosiveGas, view.QuickSlots[4].DefinitionId);
        Assert.Equal(2, view.Backpack.Count(i => PotionRules.KnowledgeKey(i.DefinitionId) == PotionToxicGas &&
            i.TypeIdentified && i.DefaultThrowAction));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(6, 1)]
    [InlineData(11, 1)]
    [InlineData(12, 0)]
    [InlineData(29, 0)]
    public async Task P509_LevelUpOnlyAnnouncesAnEarnedTalentPoint(int level, int earned)
    {
        Hero.Level = level;
        Hero.UpdateMaxHpForRingsAndLevel(boostHp: true);
        await Act(HeroIntent.UseItem(Give(PotionExperience).ItemId));
        Assert.Equal(1, Time);
        await Resume();
        Assert.Equal(level + 1, Hero.Level);
        var actions = Dungeon.BuildViewSnapshot().LogMessages.Select(line => line?.Action).ToArray();
        Assert.Single(actions, action => action == AdventureAction.LevelUp);
        Assert.Equal(earned, actions.Count(action => action == AdventureAction.TalentPoint));
        if (earned == 1) Assert.Equal(AdventureAction.TalentPoint, actions[Array.IndexOf(actions, AdventureAction.LevelUp) + 1]);
    }

    [Theory]
    [MemberData(nameof(Potions))]
    public async Task P303_DrinkAndResume(string id)
    {
        int source = Give(id).ItemId;
        int cell = Hero.Cell + 1;
        Floor.SetTerrain(cell, TerrainType.Empty);
        Hero.Hp = 70;
        Hero.Hunger.Level = 300;
        if (id == PotionDragonsBreath) Target();
        if (id is PotionCleansing or PotionMagicalSight) BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Blindness, 10);
        var cues = ObserveFeedback();
        await Act(id switch
        {
            PotionMastery => HeroIntent.UseItem(source, Hero.EquippedWeapon!.ItemId),
            PotionDragonsBreath => HeroIntent.DrinkAt(source, cell),
            PotionDivineInspiration => HeroIntent.DrinkForTier(source, 1),
            _ => HeroIntent.UseItem(source)
        });
        Assert.Equal(1, Time);
        Assert.Equal(id, Assert.Single(cues, f => f.Kind == DungeonFeedbackKind.PotionDrunk).Label);
        if (id == PotionShielding)
            Assert.Equal(70, Assert.Single(cues, f => f.EffectBuff == BuffKind.Barrier).Amount);
        Assert.Null(Bag.FindInBackpack(source));
        Assert.True(Bag.IsTypeIdentified(id));
        await Resume();
        Assert.True(Bag.IsTypeIdentified(PotionRules.KnowledgeKey(id)));
        bool Has(BuffKind k) => BuffRules.HasBuff(Hero.Buffs, k);
        Assert.True(id switch
        {
            PotionStrength => Hero.Strength == 16,
            PotionHealing => Hero.Hp > 70 && Has(BuffKind.Healing),
            PotionMindVision => Has(BuffKind.MindVision),
            PotionHaste => Has(BuffKind.Haste),
            PotionLevitation => Has(BuffKind.Levitation),
            PotionInvisibility => Has(BuffKind.Invisibility),
            PotionPurity => Has(BuffKind.BlobImmunity),
            PotionExperience => Hero.Level == 2,
            PotionToxicGas => Floor.ToxicGas.Count > 1 && Hero.Hp < 70,
            PotionParalyticGas => Floor.ParalyticGas.Count > 1 && Has(BuffKind.Paralysis),
            PotionLiquidFlame => Has(BuffKind.Burning),
            PotionFrost => Has(BuffKind.Chill) || Has(BuffKind.Frost),
            PotionMastery => Hero.EquippedWeapon!.Bonuses.Mastered,
            PotionShielding => Hero.Warrior.Barrier is 69 or 70,
            PotionMagicalSight => Has(BuffKind.MagicalSight) && !Has(BuffKind.Blindness),
            PotionSnapFreeze => Has(BuffKind.Frost) && Has(BuffKind.Roots),
            PotionStamina => Has(BuffKind.Stamina),
            PotionEarthenArmor => Has(BuffKind.EarthenArmor),
            PotionCleansing => Has(BuffKind.Cleanse) && !Has(BuffKind.Blindness) && Hero.Hunger.Level <= 1,
            PotionDivineInspiration => Hero.Warrior.Available(1, 1) == 2,
            PotionDragonsBreath => Floor.Mobs.Values.Any(m => BuffRules.HasBuff(m.Buffs, BuffKind.Cripple)
                && BuffRules.HasBuff(m.Buffs, BuffKind.Burning)),
            PotionCorrosiveGas => Floor.CorrosiveGas.Count > 1 && Has(BuffKind.Corrosion),
            PotionStormClouds => Floor.StormCloud.Count > 1 && Floor.Terrain[cell] == TerrainType.Water,
            PotionShroudingFog => Floor.SmokeScreen.Count > 1,
            _ => false
        }, id);
    }

    [Fact]
    public async Task HealingAtFullHpStillShowsTheDoseWithoutAddingHp()
    {
        var cues = ObserveFeedback();
        await Act(HeroIntent.UseItem(Give(PotionHealing).ItemId));
        var tick = Assert.Single(cues, f => f.Kind == DungeonFeedbackKind.HeroHealed);
        Assert.Equal(0, tick.Amount);
        Assert.Equal(24, tick.DisplayAmount);
        Assert.Equal(Hero.MaxHp, Hero.Hp);
    }

    [Theory]
    [InlineData(ElixirDragonsBlood)]
    [InlineData(ElixirFeatherFall)]
    [InlineData(ElixirIcyTouch)]
    [InlineData(ElixirToxicEssence)]
    [InlineData(ElixirHoneyedHealing)]
    [InlineData(ElixirAquaticRejuvenation)]
    [InlineData(ElixirArcaneArmor)]
    [InlineData(ElixirMight)]
    [InlineData(UnstableBrew)]
    public async Task AlchemyDrinkEmitsTheResolvedEffectOnce(string id)
    {
        var cues = ObserveFeedback();
        await Act(HeroIntent.UseItem(Give(id).ItemId));
        string effect = Assert.Single(cues, c => c.Kind == DungeonFeedbackKind.PotionDrunk).Label;
        if (id == UnstableBrew) Assert.Contains(effect, ItemCatalog.AllPotionIds);
        else Assert.Equal(id, effect);
    }

    [Theory]
    [InlineData(49, 39)]
    [InlineData(11, 1)]
    [InlineData(10, 0)]
    [InlineData(1, 0)]
    public async Task FeatherFallSpendsTenTurnsPerLandingAndPersists(int remaining, int expected)
    {
        await Act(HeroIntent.UseItem(Give(ElixirFeatherFall).ItemId));
        var feather = BuffRules.GetBuff(Hero.Buffs, BuffKind.FeatherFall);
        Assert.NotNull(feather);
        Assert.Equal(49f, feather.Remaining);
        feather.Remaining = remaining;

        var before = (Hero.Hp, Time, Dungeon.TurnCount);
        await Jump(2);
        AssertFeather(expected);
        await Resume();
        AssertFeather(expected);
        if (expected > 0)
        {
            await Jump(3);
            AssertFeather(Math.Max(0, expected - 10));
        }

        async Task Jump(int nextDepth)
        {
            int gap = Hero.Cell + 1;
            Floor.SetTerrain(gap, TerrainType.Chasm);
            await Act(HeroIntent.Jump(Floor.Depth, Hero.Cell, gap));
            Assert.Equal(nextDepth, Floor.Depth);
            Assert.Equal(before, (Hero.Hp, Time, Dungeon.TurnCount));
            Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.Cripple));
            Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.Bleeding));
        }

        void AssertFeather(int turns)
        {
            var buff = BuffRules.GetBuff(Hero.Buffs, BuffKind.FeatherFall);
            if (turns == 0) Assert.Null(buff);
            else Assert.Equal((float)turns, buff?.Remaining ?? 0f);
        }
    }

    [Theory]
    [MemberData(nameof(Potions))]
    public async Task P303_ThrowVisibleBottleAndResume(string id)
    {
        int source = Give(id).ItemId;
        int cell = Hero.Cell + 1;
        Floor.SetTerrain(cell, TerrainType.Empty);
        bool known = Bag.IsTypeIdentified(id);
        if (id == PotionCleansing) BuffRules.ApplyDurationBuff(Target().Buffs, BuffKind.Cripple, 5);
        var cues = ObserveFeedback();
        await Act(HeroIntent.Throw(source, cell));
        Assert.DoesNotContain(cues, f => f.Kind == DungeonFeedbackKind.PotionDrunk);
        Assert.Equal(1, Time);
        Assert.Null(Bag.FindInBackpack(source));
        await Resume();
        Assert.Equal(known || PotionRules.CanThrow(ItemCatalog.Get(id)), Bag.IsTypeIdentified(id));
        Assert.Equal(15, Hero.Strength);
        Assert.False(Hero.EquippedWeapon!.Bonuses.Mastered);
        Assert.Equal(0, Hero.Warrior.InspiredTiers);
        if (id == PotionLevitation) Assert.NotEmpty(Floor.ConfusionGas);
        if (id == PotionCleansing) Assert.Contains(Floor.Mobs.Values, m =>
            BuffRules.HasBuff(m.Buffs, BuffKind.Cleanse) && !BuffRules.HasBuff(m.Buffs, BuffKind.Cripple));
    }

    [Theory]
    [InlineData(PotionMastery)]
    [InlineData(PotionDragonsBreath)]
    [InlineData(PotionDivineInspiration)]
    public async Task P303_UnidentifiedChoicesBlockReplayAndSurviveResume(string id)
    {
        int source = Give(id, 2).ItemId;
        int target = Hero.EquippedArmor!.ItemId;
        int req = Hero.ArmorStrReq;
        var first = ObserveFeedback();
        await Act(HeroIntent.UseItem(source));
        Assert.DoesNotContain(first, f => f.Kind == DungeonFeedbackKind.PotionDrunk);
        Assert.Equal(new PendingPotion(source, id), Dungeon.BuildViewSnapshot().Hero.PendingPotion);
        Assert.Equal(1, Bag.FindInBackpack(source)!.Quantity);
        await Resume();
        await Act(HeroIntent.Wait());
        await Act(HeroIntent.ResolvePotion(source + 1, target));
        await Act(HeroIntent.ResolvePotion(source, source, Hero.Cell, 5));
        if (id == PotionDivineInspiration) await Act(HeroIntent.ResolvePotion(source, discard: true));
        Assert.Equal(0, Time);
        Assert.NotNull(Hero.PendingPotion);
        var resolve = id switch
        {
            PotionMastery => HeroIntent.ResolvePotion(source, target),
            PotionDragonsBreath => HeroIntent.ResolvePotion(source, cell: Hero.Cell + 1),
            _ => HeroIntent.ResolvePotion(source, tier: 2)
        };
        var resolved = ObserveFeedback();
        await Act(resolve);
        Assert.Null(Hero.PendingPotion);
        await Act(resolve);
        Assert.Equal(id, Assert.Single(resolved, f => f.Kind == DungeonFeedbackKind.PotionDrunk).Label);
        await Act(HeroIntent.UseItem(source));
        if (id == PotionMastery)
        {
            Assert.Equal(req - 2, Hero.ArmorStrReq);
            await Act(HeroIntent.UseItem(source, target));
        }
        if (id == PotionDivineInspiration)
        {
            Assert.Equal(0, Hero.Warrior.Available(1, 2));
            Assert.Equal(2, Hero.Warrior.Available(6, 2));
            await Act(HeroIntent.DrinkForTier(source, 2));
        }
        Assert.Equal(1, Time);
        Assert.Equal(1, Bag.FindInBackpack(source)!.Quantity);
    }

    [Theory]
    [InlineData(PotionMastery)]
    [InlineData(PotionDragonsBreath)]
    public async Task P303_LastUnknownBottleCanBeDiscardedOnce(string id)
    {
        int source = Give(id).ItemId;
        await Act(HeroIntent.UseItem(source));
        await Resume();
        Assert.Null(Bag.FindInBackpack(source));
        var cues = ObserveFeedback();
        await Act(HeroIntent.ResolvePotion(source, discard: true));
        Assert.DoesNotContain(cues, f => f.Kind == DungeonFeedbackKind.PotionDrunk);
        Assert.Equal(1, Time);
        Assert.Null(Hero.PendingPotion);
    }

    [Fact]
    public async Task P303_ExternalShieldAndInspiredTiersPersistWithoutWarriorTalents()
    {
        await StartHero("mage");
        await Act(HeroIntent.UseItem(Give(PotionShielding).ItemId));
        int stack = Give(PotionDivineInspiration, 5).ItemId;
        for (int tier = 1; tier <= 4; tier++)
            await Act(HeroIntent.DrinkForTier(stack, tier));
        await Resume();
        Assert.Equal(15, Hero.Warrior.InspiredTiers);
        Assert.NotEqual(0, Hero.Warrior.Barrier);
        Assert.Empty(Hero.Warrior.Ranks);
        await Act(HeroIntent.DrinkForTier(stack, 1));
        Assert.Equal(5, Time);
        Assert.Equal(1, Bag.FindInBackpack(stack)!.Quantity);
    }

    [Fact]
    public async Task P303_CorrosionCanOutlastDartDamageLimit()
    {
        Hero.Hp = Hero.MaxHp = 1000;
        Floor.CorrosiveGas[Hero.Cell] = 50000;
        for (int i = 0; i < 30; i++) await Act(HeroIntent.Wait());
        var corrosion = BuffRules.GetBuff(Hero.Buffs, BuffKind.Corrosion)!;
        Assert.True(corrosion.FlatPerTick > 32);
        await Resume();
        Assert.Equal(corrosion.FlatPerTick, BuffRules.GetBuff(Hero.Buffs, BuffKind.Corrosion)!.FlatPerTick);
    }

    [Fact]
    public async Task P303_RejectCorruptPotionState()
    {
        await Act(HeroIntent.UseItem(Give(PotionStamina).ItemId));
        Floor.SmokeScreen[Hero.Cell] = 10;
        await Act(HeroIntent.UseItem(Give(PotionMastery).ItemId));
        await Resume();
        var json = await File.ReadAllTextAsync(new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId));
        void Bad(Action<JsonNode, JsonNode> change)
        {
            var data = JsonNode.Parse(json)!;
            var d = data["dungeon"]!;
            change(d["hero"]!, d["floors"]![0]!);
            Assert.False(RunSaveCodec.DeserializeAndValidate(data.ToJsonString()).Success);
        }
        Bad((h, _) => h["pendingPotion"]!["definitionId"] = PotionStrength);
        Bad((h, _) => h["pendingPotion"]!["itemId"] = Hero.EquippedWeapon!.ItemId);
        Bad((h, _) => h["warrior"]!["inspiredTiers"] = 16);
        Bad((h, _) => h["buffs"]![0]!["remaining"] = 101);
        Bad((_, f) => f["smokeScreen"]!["0"] = 10);
        Bad((_, f) => f["smokeScreen"]![Hero.Cell.ToString()] = 0);
    }

    [Theory]
    [InlineData(PotionStamina, BuffKind.Stamina, 99)]
    [InlineData(PotionMagicalSight, BuffKind.MagicalSight, 49)]
    [InlineData(PotionEarthenArmor, BuffKind.EarthenArmor, 99)]
    [InlineData(PotionCleansing, BuffKind.Cleanse, 4)]
    public async Task P303_ProlongDoesNotStack(string id, BuffKind kind, int remaining)
    {
        int stack = Give(id, 2).ItemId;
        await Act(HeroIntent.UseItem(stack));
        await Act(HeroIntent.UseItem(stack));
        await Resume();
        Assert.Equal(remaining, Assert.Single(Hero.Buffs, b => b.Kind == kind).Remaining);
        if (id == PotionCleansing)
        {
            BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Roots, 10);
            BuffRules.SetBleeding(Hero.Buffs, 5);
            Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.Roots));
            Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.Bleeding));
        }
        if (id == PotionStamina)
        {
            Floor.SetTerrain(Hero.Cell + 1, TerrainType.Empty);
            await Act(HeroIntent.Step(1, 0));
            Assert.Equal(2f + 2f / 3f, Time, 4);
        }
        if (id == PotionMagicalSight)
        {
            Floor.SetTerrain(Hero.Cell + 1, TerrainType.Wall);
            BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Blindness, 10);
            await Act(HeroIntent.Wait());
            Assert.True(Floor.Visibility.IsVisible(Hero.Cell + 2));
            Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.Blindness));
        }
    }

    [Fact]
    public async Task P303_StormCloudFloodsUnpressedTrapAndExtinguishes()
    {
        int cell = Hero.Cell + 1;
        Floor.SetTerrain(cell, TerrainType.SecretTrap);
        Floor.Traps[cell] = new TrapRuntimeState { Cell = cell, Kind = TrapKind.Alarm, Active = true, Visible = false };
        Floor.LiquidFire[cell] = 5;
        await Act(HeroIntent.Throw(Give(PotionStormClouds).ItemId, cell));
        await Resume();
        Assert.Equal(TerrainType.Water, Floor.Terrain[cell]);
        Assert.False(Floor.Traps.ContainsKey(cell));
        Assert.False(Floor.LiquidFire.ContainsKey(cell));
        Assert.True(Floor.StormCloud[cell] > 0);
    }

    [Theory]
    [InlineData(TerrainType.Barricade)]
    [InlineData(TerrainType.Bookshelf)]
    public async Task P510_LiquidFlameSpreadsToSolidFuelWithoutOpeningItUntilBurnout(TerrainType fuel)
    {
        int here = Hero.Cell, wall = here + 1;
        Floor.SetTerrain(here - 1, TerrainType.Water);
        Floor.SetTerrain(wall, fuel);
        Floor.SetTerrain(wall + 1, TerrainType.Empty);
        Floor.SetTerrain(wall - Floor.Size.Width, TerrainType.Wall);
        Floor.SetTerrain(wall + Floor.Size.Width, TerrainType.Wall);
        await Act(HeroIntent.Throw(Give(PotionLiquidFlame).ItemId, wall));
        Assert.True(BuffRules.HasBuff(Hero.Buffs, BuffKind.Burning));
        Assert.Equal(1, Floor.LiquidFire[here - 1]);
        Assert.DoesNotContain(wall + 1, Floor.LiquidFire.Keys);
        int hp = Hero.Hp;
        for (int remaining = 4; remaining > 0; remaining--)
        {
            Assert.Equal(fuel, Floor.Terrain[wall]);
            Assert.Equal(remaining, Floor.LiquidFire[wall]);
            await Resume();
            Assert.Equal(fuel, Floor.Terrain[wall]);
            Assert.Equal(remaining, Floor.LiquidFire[wall]);
            await Act(remaining == 4 ? HeroIntent.Step(-1, 0) : HeroIntent.Wait());
            Assert.Equal(here - 1, Hero.Cell);
            Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.Burning));
            Assert.DoesNotContain(here - 1, Floor.LiquidFire.Keys);
            Assert.InRange(hp - Hero.Hp, 1, 3);
        }
        Assert.Equal(TerrainType.Embers, Floor.Terrain[wall]);
        Assert.DoesNotContain(wall, Floor.LiquidFire.Keys);
        Assert.Equal(5, Time);
    }

    [Fact]
    public async Task P510_FlameStopsAtColdAndSpreadsOnlyOneCellPerTick()
    {
        int here = Hero.Cell;
        for (int i = 1; i <= 4; i++) Floor.SetTerrain(here + i, TerrainType.RegionDeco);
        Floor.LiquidFire[here + 1] = 2;
        Floor.SetTerrain(here + 1 - Floor.Size.Width, TerrainType.RegionDecoAlt);
        Floor.LiquidFire[here + 1 - Floor.Size.Width] = 1;
        await Act(HeroIntent.Wait());
        Assert.Equal(TerrainType.EmptySp, Floor.Terrain[here + 1 - Floor.Size.Width]);
        Assert.Equal(4, Floor.LiquidFire[here + 2]);
        Assert.DoesNotContain(here + 3, Floor.LiquidFire.Keys);
        Assert.DoesNotContain(here + 4, Floor.LiquidFire.Keys);
        Floor.Freezing[here + 2] = 1;
        Floor.Freezing[here + 3] = 3;
        await Act(HeroIntent.Wait());
        Assert.DoesNotContain(here + 3, Floor.LiquidFire.Keys);
        Assert.Equal(TerrainType.Water, Floor.Terrain[here + 1]);
        Assert.Equal(TerrainType.RegionDeco, Floor.Terrain[here + 2]);
        Assert.DoesNotContain(here + 2, Floor.LiquidFire.Keys);
        Assert.DoesNotContain(here + 2, Floor.Freezing.Keys);
    }

    [Fact]
    public async Task P303_FreezingAccumulatesAfterResumeAndFireCancelsCold()
    {
        int cell = Hero.Cell + 1;
        Floor.SetTerrain(cell, TerrainType.Empty);
        await Act(HeroIntent.Throw(Give(PotionFrost).ItemId, cell));
        Assert.Equal(9, Floor.Freezing[cell]);
        await Resume();
        Floor.LiquidFire[cell] = 2;
        await Act(HeroIntent.RestStep());
        Assert.False(Floor.LiquidFire.ContainsKey(cell));
        Assert.False(Floor.Freezing.ContainsKey(cell));
        Assert.True(BuffRules.HasBuff(Hero.Buffs, BuffKind.Chill));
        for (int i = 0; i < 3; i++) await Act(HeroIntent.RestStep());
        Assert.True(BuffRules.HasBuff(Hero.Buffs, BuffKind.Frost));
        Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.Chill));
        Assert.Equal(5, Floor.Freezing[Hero.Cell]);
    }

    [Fact]
    public async Task P303_FrozenBackpackPurityCancelsRemainingColdDuringTick()
    {
        int source = Give(PotionPurity).ItemId;
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Chill, 9);
        Floor.Freezing[Hero.Cell] = 10;
        Floor.Freezing[Hero.Cell + 1] = 10;
        Floor.SetTerrain(Hero.Cell + 1, TerrainType.Empty);
        await Act(HeroIntent.Wait());
        Assert.Null(Bag.FindInBackpack(source));
        Assert.Empty(Floor.Freezing);
        await Resume();
        Assert.True(BuffRules.HasBuff(Hero.Buffs, BuffKind.Frost));
    }

    [Fact]
    public async Task P303_SnapFreezeGroundsMobAndPreservesUniquePotion()
    {
        var mob = Target();
        Floor.SetTerrain(mob.Cell, TerrainType.Water);
        var unique = Give(PotionMastery);
        await Act(HeroIntent.Throw(Give(PotionSnapFreeze).ItemId, mob.Cell));
        await Resume();
        var buffs = Floor.Mobs[mob.ActorId].Buffs;
        Assert.Equal(29, BuffRules.GetBuff(buffs, BuffKind.Frost)!.Remaining);
        Assert.Equal(9, BuffRules.GetBuff(buffs, BuffKind.Roots)!.Remaining);
        Assert.NotNull(Bag.FindInBackpack(unique.ItemId));
        Assert.Empty(Floor.Freezing);
    }

    [Fact]
    public async Task P303_SmokeObscuresMonsterSightOnlyAndPurityClearsFields()
    {
        var mob = Target();
        int center = mob.Cell;
        mob.Cell++;
        Floor.SetTerrain(mob.Cell, TerrainType.Empty);
        await Act(HeroIntent.Throw(Give(PotionShroudingFog).ItemId, center));
        await Resume();
        await Act(HeroIntent.Wait());
        Assert.False(Floor.Mobs[mob.ActorId].SawHeroLastTurn);
        Assert.True(Floor.Visibility.IsVisible(mob.Cell));
        Assert.NotEmpty(Dungeon.BuildViewSnapshot().VisibleSmokeScreen);
        Floor.StormCloud[center] = Floor.CorrosiveGas[center] = Floor.LiquidFire[center] = 15;
        await Act(HeroIntent.Throw(Give(PotionPurity).ItemId, center));
        Assert.False(Floor.SmokeScreen.ContainsKey(center));
        Assert.Empty(Floor.StormCloud);
        Assert.Empty(Floor.CorrosiveGas);
        Assert.Empty(Floor.LiquidFire);
    }

    [Fact]
    public async Task P303_DragonConeRejectsSelfStopsAtWallsAndResumes()
    {
        int source = Give(PotionDragonsBreath).ItemId;
        int here = Hero.Cell;
        for (int i = 1; i <= 4; i++) Floor.SetTerrain(here + i, TerrainType.Empty);
        Floor.SetTerrain(here + 3, TerrainType.Wall);
        await Act(HeroIntent.DrinkAt(source, here));
        await Act(HeroIntent.DrinkAt(source, Floor.Size.Length));
        Assert.False(Bag.IsTypeIdentified(PotionDragonsBreath));
        Assert.Equal(0, Time);
        await Act(HeroIntent.DrinkAt(source, here + 4));
        await Resume();
        Assert.False(Floor.LiquidFire.ContainsKey(here + 1));
        Assert.Equal(4, Floor.LiquidFire[here + 2]);
        Assert.False(Floor.LiquidFire.ContainsKey(here + 4));
        Assert.False(Floor.LiquidFire.ContainsKey(here - 1));
    }

    [Fact]
    public async Task P303_CleansingEmptyThrowAndUnseenAcidDoNotIdentify()
    {
        int cell = Hero.Cell + 1;
        Floor.SetTerrain(cell, TerrainType.Empty);
        await Act(HeroIntent.Throw(Give(PotionCleansing).ItemId, cell));
        Assert.False(Bag.IsTypeIdentified(PotionCleansing));
        Floor.Visibility.ApplyCurrentFov(new bool[Floor.Size.Length]);
        await Act(HeroIntent.Throw(Give(PotionCorrosiveGas).ItemId, cell));
        Assert.False(Bag.IsTypeIdentified(PotionCorrosiveGas));
        await Resume();
        int before = Hero.Hp;
        await Act(HeroIntent.Wait());
        Assert.True(Hero.Hp < before);
        Assert.True(BuffRules.GetBuff(Hero.Buffs, BuffKind.Corrosion)!.FlatPerTick > 4);
    }
}
