using System.Text.Json.Nodes;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.simulation.combat;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;
using Xunit;
using static MyShatteredPixelDungeon.scripts.world.items.WeaponModifierRules;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class WeaponModifierTests : EquipmentCommandFixture
{
    private ItemInstance Weapon => Hero.EquippedWeapon!;
    private ItemInstance Stones => Bag.FindFirstInBackpackByDefinition(ItemDefinitionId.ThrowingStone)!;

    private async Task<MobState> Prepare(string id)
    {
        var ring = Give(ItemDefinitionId.RingArcana);
        ring.Level = 20;
        await Act(HeroIntent.Equip(ring.ItemId));
        Hero.MaxHp = Hero.Hp = 100;
        Weapon.Modifier = new(id);
        var mob = Target();
        mob.IsHiddenMimic = mob.IsPassiveNpc = false;
        mob.DamageMin = mob.DamageMax = 0;
        BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Paralysis, 20);
        return mob;
    }

    [Fact]
    public void CatalogMatchesSourceOrderGradesAndExclusion()
    {
        string[][] expected =
        [
            [Blazing, Chilling, Kinetic, Shocking, Venomous],
            [Blocking, Blooming, Eldritch, Elastic, Lucky, Projecting, Unstable, Vorpal],
            [Corrupting, Crystal, Grim, Vampiric],
            [Annoying, Displacing, Dazzling, Explosive, Friendly, Polarized, Pressurized, Sacrificial, Wayward, Wondrous]
        ];
        var a = new JavaRandomStream(30227);
        var b = new JavaRandomStream(30227);
        var seen = new HashSet<string>();
        WeaponModifier? previous = null;
        for (int i = 0; i < 2048; i++)
        {
            bool curse = i % 4 == 0;
            int grade = curse ? 3 : b.NextFloat(100) switch { < 50 => 0, < 90 => 1, _ => 2 };
            var pool = expected[grade].Where(id => id != previous?.Id).ToArray();
            previous = Roll(a, previous, curse);
            Assert.Equal(pool[b.NextInt(pool.Length)], previous.Id);
            Assert.Equal(curse, IsCurse(previous));
            Assert.True(Valid(Weapon.Definition, previous));
            Assert.True(Valid(Stones.Definition, previous));
            Assert.False(Valid(Hero.EquippedArmor!.Definition, previous));
            seen.Add(previous.Id);
        }
        Assert.Equal(27, seen.Count);
    }

    [Theory]
    [InlineData(Blazing, 1, 3)]
    [InlineData(Blooming, 1, 3)]
    [InlineData(Chilling, 1, 4)]
    [InlineData(Eldritch, 1, 4)]
    [InlineData(Elastic, 1, 5)]
    [InlineData(Blocking, 4, 40)]
    [InlineData(Lucky, 4, 40)]
    [InlineData(Corrupting, 5, 20)]
    [InlineData(Shocking, 1, 3)]
    [InlineData(Venomous, 1, 4)]
    [InlineData(Vorpal, 1, 4)]
    [InlineData(Annoying, 1, 20)]
    [InlineData(Dazzling, 1, 10)]
    [InlineData(Displacing, 1, 12)]
    [InlineData(Friendly, 1, 10)]
    [InlineData(Polarized, 1, 2)]
    [InlineData(Pressurized, 1, 8)]
    [InlineData(Sacrificial, 1, 10)]
    [InlineData(Wayward, 1, 4)]
    [InlineData(Wondrous, 1, 8)]
    public void LevelZeroTriggerThresholds(string id, int numerator, int denominator)
    {
        Assert.Equal(numerator / (float)denominator, WeaponEffects.Chance(id, 0, 1));
    }

    [Theory]
    [InlineData(Blazing, BuffKind.Burning)]
    [InlineData(Chilling, BuffKind.Chill)]
    [InlineData(Venomous, BuffKind.Poison)]
    [InlineData(Vorpal, BuffKind.Bleeding)]
    [InlineData(Dazzling, BuffKind.Blindness)]
    [InlineData(Friendly, BuffKind.Charm)]
    public async Task HitAffectsDefenderAndSurvivesReload(string id, BuffKind kind)
    {
        var mob = await Prepare(id);
        mob.Hp = mob.MaxHp = 500;
        await Act(HeroIntent.Step(1, 0));
        Assert.True(BuffRules.HasBuff(mob.Buffs, kind));
        if (id == Dazzling) Assert.True(BuffRules.HasBuff(Hero.Buffs, BuffKind.Blindness));
        if (id == Friendly)
        {
            Assert.True(BuffRules.IsCharmedBy(Hero.Buffs, mob.ActorId.Value));
            Assert.True(BuffRules.IsCharmedBy(mob.Buffs, Hero.ActorId.Value));
            var before = Time;
            await Act(HeroIntent.Step(1, 0));
            Assert.Equal(before, Time);
        }
        if (id == Venomous) Assert.InRange(BuffRules.GetBuff(mob.Buffs, kind)!.FlatPerTick, 2, 3);
        await Resume();
        Assert.Equal(id, Weapon.Modifier!.Id);
        Assert.True(BuffRules.HasBuff(Floor.Mobs[mob.ActorId].Buffs, kind));
    }

    [Theory]
    [InlineData(Blocking, BuffKind.Blocking)]
    [InlineData(Sacrificial, BuffKind.Bleeding)]
    [InlineData(Wayward, BuffKind.Wayward)]
    public async Task AttackerBuffHasGameplayEffect(string id, BuffKind kind)
    {
        await Prepare(id);
        await Act(HeroIntent.Step(1, 0));
        await Resume();
        var buff = BuffRules.GetBuff(Hero.Buffs, kind);
        Assert.NotNull(buff);
        if (id == Blocking)
        {
            Assert.Equal(0, WarriorRules.Absorb(Hero, buff.FlatPerTick));
            Assert.False(BuffRules.HasBuff(Hero.Buffs, kind));
        }
        if (id == Sacrificial) Assert.True(Hero.Hp < 100);
        if (id == Wayward)
        {
            Assert.Equal(0.2f, WeaponEffects.Accuracy(Hero, Weapon));
            await Act(HeroIntent.Step(1, 0));
            Assert.Equal(1f, WeaponEffects.Accuracy(Hero, Weapon));
        }
    }

    [Fact]
    public void KineticConsumesStoredDamageOnlyOnceAndDecays()
    {
        var mob = Target();
        Weapon.Modifier = new(Kinetic);
        var rng = new JavaRandomStream(91);
        mob.Hp = 2;
        void Hit(int amount) => WeaponEffects.DealDamage(Hero, mob, WeaponEffects.OnHit(Hero, mob, Weapon, amount, 1, rng), rng);
        Hit(10);
        var bonus = Assert.Single(Hero.Buffs, b => b.Kind == BuffKind.ConservedDamage);
        BuffRules.TickBuffOneTurn(bonus, 1, false, rng);
        Assert.Equal(7.8f, bonus.Remaining, 4);
        mob.Hp = 1;
        Hit(3);
        Assert.Equal(2, BuffRules.GetBuff(Hero.Buffs, BuffKind.ConservedDamage)!.Remaining);
        mob.Hp = 20;
        Hit(4);
        Assert.Equal(14, mob.Hp);
        Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.ConservedDamage));
    }

    [Fact]
    public void UnstableDrawsFifteenEffectsWithoutRecursingOrOverwritingWeapon()
    {
        var rng = new JavaRandomStream(882);
        var pool = Enumerable.Range(0, 1000).Select(_ => RollUnstable(rng)).ToHashSet();
        Assert.Equal(15, pool.Count);
        Assert.DoesNotContain(Projecting, pool);
        Assert.DoesNotContain(Unstable, pool);
        Weapon.Modifier = new(Unstable);
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.ConservedDamage, 3.2f);
        var mob = Target();
        Assert.True(WeaponEffects.OnHit(Hero, mob, Weapon, 5, 1, rng).Damage >= 9);
        Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.ConservedDamage));
        for (int i = 0; i < 500; i++) WeaponEffects.OnHit(Hero, mob, Weapon, 5, 1, rng);
        Assert.Equal(new WeaponModifier(Unstable), Weapon.Modifier);
    }

    [Fact]
    public void PolarizedRoundsHalfUpOrZerosDamage()
    {
        var rng = new JavaRandomStream(992);
        var oracle = new JavaRandomStream(992);
        Weapon.Modifier = new(Polarized);
        var mob = Target();
        for (int i = 0; i < 80; i++)
            Assert.Equal(oracle.NextFloat() < 0.5f ? 8 : 0, WeaponEffects.OnHit(Hero, mob, Weapon, 5, 1, rng).Damage);
    }

    [Fact]
    public async Task VampiricScalesWithMissingHealthAndCapsHealing()
    {
        var mob = await Prepare(Vampiric);
        Assert.Equal(0.05f, WeaponEffects.Chance(Vampiric, 5, 1));
        Assert.Equal(0.3f, WeaponEffects.Chance(Vampiric, 5, 0));
        Hero.Hp = 5;
        await Act(HeroIntent.Step(1, 0));
        Assert.True(Hero.Hp > 5);
        WeaponEffects.OnHit(Hero, mob, Weapon, 1000, 1, new JavaRandomStream(5));
        Assert.Equal(Hero.MaxHp, Hero.Hp);
    }

    [Theory]
    [InlineData(Lucky)]
    [InlineData(Corrupting)]
    [InlineData(Grim)]
    [InlineData(Kinetic)]
    public async Task LethalHitDispatchesOnceAndRestores(string id)
    {
        var mob = await Prepare(id);
        mob.Hp = id == Grim ? 30 : 1;
        var firstId = Floor.Items.Select(i => i.ItemId).ToHashSet();
        await Act(HeroIntent.Step(1, 0));
        Assert.False(mob.IsAlive);
        if (id == Lucky) Assert.Contains(Floor.Items, i => !firstId.Contains(i.ItemId) && i.Cell == mob.Cell);
        await Resume();
        if (id == Corrupting)
        {
            var ally = Assert.Single(Floor.Mobs.Values, m => m.IsAlive && m.IsHeroAlly);
            Assert.NotEqual(mob.ActorId, ally.ActorId);
            Assert.Equal(mob.Kind, ally.Kind);
            Assert.Equal(0, ally.ExpReward);
            Assert.Empty(ally.LootItems);
            Assert.True(BuffRules.HasBuff(ally.Buffs, BuffKind.Adrenaline));
        }
        if (id == Kinetic) Assert.True(BuffRules.HasBuff(Hero.Buffs, BuffKind.ConservedDamage));
    }

    [Theory]
    [InlineData(Annoying)]
    [InlineData(Shocking)]
    [InlineData(Eldritch)]
    public async Task BystanderEffectsExcludePrimaryTarget(string id)
    {
        var mob = await Prepare(id);
        var other = Floor.Mobs.Values.First(m => m != mob && m.IsAlive);
        other.Cell = mob.Cell + 1;
        Floor.SetTerrain(other.Cell, TerrainType.Empty);
        other.IsPassiveNpc = other.IsHiddenMimic = false;
        other.Hp = other.MaxHp = 500;
        other.AiState = MobAiState.Sleeping;
        BuffRules.ApplyDurationBuff(other.Buffs, BuffKind.Paralysis, 20);
        await Act(HeroIntent.Step(1, 0));
        if (id == Annoying) Assert.Equal(Hero.Cell, other.TargetCell);
        if (id == Shocking) Assert.True(other.Hp < 500);
        if (id == Eldritch)
        {
            Assert.True(BuffRules.HasBuff(other.Buffs, BuffKind.Terror));
            Assert.False(BuffRules.HasBuff(mob.Buffs, BuffKind.Terror));
        }
    }

    [Theory]
    [InlineData(Elastic)]
    [InlineData(Displacing)]
    [InlineData(Pressurized)]
    [InlineData(Blooming)]
    [InlineData(Wondrous)]
    public async Task WorldEffectsUseCurrentMapAndTarget(string id)
    {
        var mob = await Prepare(id);
        int origin = mob.Cell;
        for (int i = 1; i <= 3; i++) Floor.SetTerrain(origin + i, TerrainType.Empty);
        await Act(HeroIntent.Step(1, 0));
        if (id == Blooming) Assert.Equal(TerrainType.HighGrass, Floor.Terrain[origin]);
        if (id == Wondrous) Assert.Contains(Dungeon.CaptureLogs(), line => line.Contains("混沌魔力"));
        if (id == Pressurized) Assert.Equal(TerrainType.Water, Floor.Terrain[origin]);
        if (id is Elastic or Displacing or Pressurized) Assert.NotEqual(origin, mob.Cell);
        Assert.NotEqual(Hero.Cell, mob.Cell);
    }

    [Fact]
    public async Task ProjectingMeleeAndThrownThroughWall()
    {
        Weapon.Modifier = new(Projecting);
        var mob = Target();
        mob.Cell++;
        Floor.SetTerrain(mob.Cell, TerrainType.Empty);
        BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Paralysis, 20);
        Assert.Equal(2, Hero.WeaponReach);
        await Act(HeroIntent.MoveTo(mob.Cell));
        Assert.True(mob.Hp < 100);
        int hp = mob.Hp;
        Floor.SetTerrain(mob.Cell - 1, TerrainType.Wall);
        Stones.Modifier = new(Projecting);
        await Act(HeroIntent.Throw(Stones.ItemId, mob.Cell));
        Assert.True(mob.Hp < hp);
        Assert.Contains(Floor.Items, i => i.Cell == mob.Cell && i.Modifier?.Id == Projecting);
    }

    [Fact]
    public async Task CrossbowEnchantsDartWithoutChangingRecoveredDart()
    {
        var mob = await Prepare(Chilling);
        var bow = Give(ItemDefinitionId.Crossbow);
        bow.Modifier = Weapon.Modifier;
        await Act(HeroIntent.Equip(bow.ItemId));
        var dart = Give(ItemDefinitionId.Dart);
        await Act(HeroIntent.Throw(dart.ItemId, mob.Cell));
        Assert.True(BuffRules.HasBuff(mob.Buffs, BuffKind.Chill));
        Assert.Null(dart.Modifier);
    }

    [Fact]
    public async Task CrystalWearsWarnsRepairsAndBreaksWithoutDestroyingWeapon()
    {
        var mob = Target();
        Weapon.Modifier = new(Crystal, 10.1f, 10.1f);
        var rng = new JavaRandomStream(200);
        Assert.Equal(14, WeaponEffects.OnHit(Hero, mob, Weapon, 10, 1, rng).Damage);
        Assert.InRange(Weapon.Modifier!.Visual, 1, 10);
        var worn = Weapon.Modifier;
        await Resume();
        Assert.Equal(worn, Weapon.Modifier);
        RepairCrystals(Bag);
        Assert.Equal(worn.Durability + 0.2f, Weapon.Modifier!.Durability);
        Weapon.Modifier = new(Crystal, 1, 1);
        WeaponEffects.OnHit(Hero, Target(), Weapon, 2, 1, rng);
        Assert.Null(Weapon.Modifier);
        Assert.NotNull(Hero.EquippedWeapon);
    }

    [Fact]
    public async Task CrystalThrownCapsUsesAndGroundRejectsForgedModifier()
    {
        Stones.Modifier = new(Crystal);
        var id = Stones.MissileSetId;
        Assert.Equal(0, EquipmentRules.MissileWear(Stones.Definition, 20, Bag));
        Assert.Equal(100f / 30 + 0.001f, EquipmentRules.MissileWear(Stones.Definition, 20, Bag, modifier: Stones.Modifier), 4);
        await Act(HeroIntent.Throw(Stones.ItemId, Target().Cell));
        Assert.InRange(Stones.Durability, 66, 67);
        await Resume();
        Assert.Equal(Crystal, Stones.Modifier!.Id);
        var dropped = Assert.Single(Floor.Items, i => i.MissileSetId == id);
        Assert.Equal(Stones.Modifier, dropped.Modifier);
        var path = new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId);
        var doc = JsonNode.Parse(await File.ReadAllTextAsync(path))!;
        var ground = doc["dungeon"]!["floors"]![0]!["items"]!.AsArray().Single(i => (int)i!["itemId"]! == dropped.ItemId)!;
        ground["modifier"]!["id"] = "glyph_flow";
        Assert.False(RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).Success);
    }

    [Fact]
    public async Task ExplosiveCountdownSurvivesSaveAndDetonatesOnce()
    {
        var mob = await Prepare(Explosive);
        Weapon.Modifier = new(Explosive, 1);
        await Resume();
        Assert.Equal(1, Weapon.Modifier!.Durability);
        await Act(HeroIntent.Step(1, 0));
        // 此种子下首次命中消耗 0，不能以剩余 1 为由提前引爆。
        Assert.Equal(1, Weapon.Modifier!.Durability);
        Assert.Equal(100, Hero.Hp);
        await Act(HeroIntent.Step(1, 0));
        Assert.True(Hero.Hp < 100);
        Assert.Single(Dungeon.CaptureLogs(), log => log.Contains("爆炸了"));
        Assert.True(Floor.Mobs[mob.ActorId].Hp < 100);
    }

    [Fact]
    public async Task StoneRejectsDartAndRerollsWithoutRevealingCurses()
    {
        var stone = Give(ItemDefinitionId.StoneOfEnchantment, 2);
        var dart = Give(ItemDefinitionId.Dart);
        float before = Time;
        await Act(HeroIntent.UseItem(stone.ItemId, dart.ItemId));
        Assert.Equal(2, stone.Quantity);
        Assert.Equal(before, Time);
        Weapon.CursedKnown = false;
        Weapon.Modifier = new(Wayward);
        Assert.Null(Weapon.VisibleModifier);
        Assert.DoesNotContain("妄为", Weapon.FormatDisplayNameZh());
        await Act(HeroIntent.UseItem(stone.ItemId, Weapon.ItemId));
        Assert.NotNull(Weapon.Modifier);
        Assert.False(IsCurse(Weapon.Modifier));
        var first = Weapon.Modifier;
        await Act(HeroIntent.UseItem(stone.ItemId, Weapon.ItemId));
        Assert.NotEqual(first, Weapon.Modifier);
        Assert.Null(Bag.FindInBackpack(stone.ItemId));
        await Resume();
        Assert.NotNull(Weapon.Modifier);
    }

    [Fact]
    public void VorpalReplacesNormalDamageUnlessItWouldOverkill()
    {
        var mob = Target();
        var rng = new JavaRandomStream(99);
        mob.Hp = 6;
        Assert.Equal(0, WeaponEffects.DealDamage(Hero, mob, new WeaponHit(6, Vorpal), rng));
        Assert.Equal(6, mob.Hp);
        Assert.InRange(BuffRules.GetBuff(mob.Buffs, BuffKind.Bleeding)!.Remaining, 2.5f, 5f);
        mob.Buffs.Clear();
        Assert.Equal(7, WeaponEffects.DealDamage(Hero, mob, new WeaponHit(7, Vorpal), rng));
        Assert.Empty(mob.Buffs);
        Assert.False(mob.IsAlive);
    }

    [Theory]
    [InlineData(ItemDefinitionId.ThrowingStone)]
    [InlineData(ItemDefinitionId.HeavyBoomerang)]
    [InlineData(ItemDefinitionId.ForceCube)]
    public async Task ExplosionDamagesDetachedPieceAndConsumesOneRegularUse(string id)
    {
        var mob = Target();
        BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Paralysis, 20);
        var stack = id == ItemDefinitionId.ThrowingStone ? Stones : Give(id, 3);
        stack.Modifier = new(Explosive, 0);
        float wear = EquipmentRules.MissileWear(stack.Definition, 0, Bag);
        int landing = mob.Cell;
        await Act(HeroIntent.Throw(stack.ItemId, landing));
        Assert.Contains(Dungeon.CaptureLogs(), log => log.Contains("爆炸了"));
        Assert.Equal(2, stack.Quantity);
        Assert.Equal(100 - wear, stack.Durability, 3);
        Assert.InRange(stack.Modifier!.Durability, 90, 100);
        await Resume();
        var detached = id == ItemDefinitionId.HeavyBoomerang
            ? Assert.Single(Floor.ReturningBoomerangs).Item
            : Assert.Single(Floor.Items, i => i.MissileSetId == stack.MissileSetId).ToItemInstance();
        Assert.Equal(Math.Max(1, 100 - 9 * wear), detached.Durability, 3);
        Assert.Equal(new WeaponModifier(Explosive), detached.Modifier);
    }

    [Fact]
    public void ExplosiveSplittingAndMergingPreserveHeatOnlyOnce()
    {
        var stack = Stones;
        int count = stack.Quantity;
        stack.Modifier = new(Explosive, 60);
        Assert.True(Bag.TrySplitOrRemoveFromBackpack(stack.ItemId, 1, () => Dungeon.AllocateItemId(Run), out var part));
        Assert.Equal(new WeaponModifier(Explosive), part!.Modifier);
        part.Modifier = new(Explosive, 90);
        Assert.True(Bag.TryCollect(part));
        Assert.Equal(count, stack.Quantity);
        Assert.Equal(50, stack.Modifier!.Durability);
        Assert.False(Bag.TryCollect(part));
    }

    [Fact]
    public async Task ReEnchantingWhileOneStoneIsAwayPreventsStaleEffects()
    {
        var stack = Stones;
        int count = stack.Quantity;
        stack.Modifier = new(Chilling);
        await Act(HeroIntent.Throw(stack.ItemId, Target().Cell));
        var ground = Assert.Single(Floor.Items, i => i.MissileSetId == stack.MissileSetId);
        Assert.Equal(Chilling, ground.Modifier!.Id);
        await Act(HeroIntent.UseItem(Give(ItemDefinitionId.StoneOfEnchantment).ItemId, stack.ItemId));
        Assert.Null(ground.Modifier);
        var updated = stack.Modifier;
        Assert.NotEqual(Chilling, updated!.Id);
        await Resume();
        var loose = Assert.Single(Floor.Items, i => i.MissileSetId == stack.MissileSetId);
        Assert.Null(loose.Modifier);
        Floor.Items.Remove(loose);
        Assert.True(Bag.TryCollect(loose.ToItemInstance()));
        Assert.Equal(count, Stones.Quantity);
        Assert.Equal(updated, Stones.Modifier);
    }

    [Fact]
    public async Task BlockingExpiresWithoutAbsorbingAndDoesNotDuplicate()
    {
        await Prepare(Blocking);
        await Act(HeroIntent.Step(1, 0));
        await Act(HeroIntent.Step(1, 0));
        Assert.Single(Hero.Buffs, b => b.Kind == BuffKind.Blocking);
        for (int i = 0; i < 5; i++) await Act(HeroIntent.Wait());
        Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.Blocking));
    }

    [Fact]
    public async Task TargetGoneDoesNotWearCrystalOrSpendTime()
    {
        Weapon.Modifier = new(Crystal);
        var mob = Target();
        float before = Time;
        await Act(HeroIntent.Attack(mob.ActorId, mob.Cell + 1));
        Assert.Equal(before, Time);
        Assert.Equal(new WeaponModifier(Crystal), Weapon.Modifier);
    }

    [Theory]
    [InlineData(MobKind.Statue)]
    [InlineData(MobKind.Mimic)]
    public async Task CorruptingNeverClonesLoot(MobKind kind)
    {
        var old = await Prepare(Corrupting);
        var enemy = Floor.Mobs[old.ActorId] = MobState.Create(old.ActorId, kind, old.Cell);
        enemy.IsPassiveNpc = enemy.IsHiddenMimic = false;
        enemy.Hp = 1;
        enemy.AiState = MobAiState.Sleeping;
        var loot = ItemInstance.Create(Dungeon.AllocateItemId(Run), ItemDefinitionId.Dagger, 1, 0, true, false);
        enemy.LootItems.Add(loot);
        await Act(HeroIntent.Step(1, 0));
        await Resume();
        var ally = Assert.Single(Floor.Mobs.Values, m => m.IsAlive && m.IsHeroAlly);
        Assert.Equal(kind, ally.Kind);
        Assert.Equal(kind == MobKind.Statue, ally.LootItems.Any(i => i.ItemId == loot.ItemId));
        Assert.Equal(kind == MobKind.Mimic, Floor.Items.Any(i => i.ItemId == loot.ItemId));
        ally.MaxHp = 100;
        ally.Hp = 1;
        await Act(HeroIntent.Wait());
        Assert.False(ally.IsAlive);
        Assert.Single(Floor.Items, i => i.ItemId == loot.ItemId);
        Assert.Empty(ally.LootItems);
    }

    [Theory]
    [InlineData(MobKind.Statue)]
    [InlineData(MobKind.Wraith)]
    public async Task InorganicTargetsIgnoreBleedingAndVenom(MobKind kind)
    {
        var old = await Prepare(Vorpal);
        var mob = MobState.Create(old.ActorId, kind, old.Cell);
        var rng = new JavaRandomStream(30);
        Assert.Null(WeaponEffects.OnHit(Hero, mob, Weapon, 3, 1, rng).Effect);
        Weapon.Modifier = new(Venomous);
        WeaponEffects.OnHit(Hero, mob, Weapon, 3, 1, rng);
        Assert.Empty(mob.Buffs);
    }

    [Fact]
    public async Task CorruptedActorDecaysAndCannotGrantAnotherReward()
    {
        var mob = await Prepare(Corrupting);
        mob.Hp = 1;
        mob.MaxHp = 100;
        await Act(HeroIntent.Step(1, 0));
        var ally = Assert.Single(Floor.Mobs.Values, m => m.IsHeroAlly);
        int hp = ally.Hp;
        await Act(HeroIntent.Wait());
        Assert.Equal(hp - 1, ally.Hp);
        ally.Hp = 1;
        var exp = Hero.Exp;
        await Act(HeroIntent.Wait());
        Assert.False(ally.IsAlive);
        Assert.Equal(exp, Hero.Exp);
        await Resume();
        Assert.False(Floor.Mobs[ally.ActorId].IsAlive);
    }

    [Fact]
    public async Task InvalidWeaponAndBuffStatesRejectedAndMissingModifierIsLegacyPlainWeapon()
    {
        Weapon.Modifier = new(Crystal, 48, 40);
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Blocking, 5, 3);
        await Resume();
        var path = new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId);
        var doc = JsonNode.Parse(await File.ReadAllTextAsync(path))!;
        var hero = doc["dungeon"]!["hero"]!;
        var weapon = hero["equippedWeapon"]!.AsObject();
        var modifier = weapon["modifier"]!;
        modifier["visual"] = 50;
        Assert.False(RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).Success);
        modifier["visual"] = 40;
        modifier["id"] = Unstable;
        Assert.False(RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).Success);
        weapon.Remove("modifier");
        Assert.True(RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).Success);
        hero["buffs"]![0]!["flatPerTick"] = 0;
        Assert.False(RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).Success);
    }

    [Fact]
    public async Task CleanseAndUpgradeUseDistinctRules()
    {
        Stones.Modifier = new(Explosive, 10);
        await Act(HeroIntent.UseItem(Give(ItemDefinitionId.ScrollRemoveCurse).ItemId, Stones.ItemId));
        Assert.Null(Stones.Modifier);
        Weapon.Level = 3;
        Weapon.Modifier = new(Crystal, 31, 28);
        await Act(HeroIntent.UseItem(Give(ItemDefinitionId.ScrollUpgrade).ItemId, Weapon.ItemId));
        Assert.Equal(new WeaponModifier(Crystal), Weapon.Modifier);
        Weapon.Level = 8;
        await Act(HeroIntent.UseItem(Give(ItemDefinitionId.ScrollUpgrade).ItemId, Weapon.ItemId));
        Assert.Null(Weapon.Modifier);
    }
}
