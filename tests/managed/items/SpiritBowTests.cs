using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.events;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.world.mechanics;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class SpiritBowTests : EquipmentCommandFixture
{
    private ItemInstance Bow => Bag.Backpack.Single(x => x.DefinitionId == SpiritBow);
    private ItemSnapshot View => Dungeon.BuildViewSnapshot().Hero.Backpack.Single(x => x.CanShoot);

    [Fact]
    public async Task HuntressStartsWithBowInSlotOneAndKeepsHerGloves()
    {
        Assert.DoesNotContain(Bag.Backpack, i => i.DefinitionId == SpiritBow);
        await StartHero("huntress");
        var view = View;
        Assert.True(view.Identified && view.QuickSlottable && view.Throwable);
        Assert.False(view.Upgradable || view.Equippable || view.DefaultThrowAction);
        Assert.Equal(Gloves, Hero.EquippedWeapon!.DefinitionId);
        Assert.Equal(0, view.BoundQuickSlot);
        Assert.True(Dungeon.BuildViewSnapshot().Hero.QuickSlots[0].RequiresAim);
        Assert.Equal(0, Bow.MissileSetId);
        Assert.False(ItemCatalog.TryGet(SpiritBowRules.Arrow, out _));
    }

    [Fact]
    public async Task AllLevelsAndBothVaultRewardsMatchTheJavaProbe()
    {
        await StartHero("huntress");
        var result = new StringBuilder();
        for (int i = 1; i <= 30; i++)
        {
            Hero.Level = i;
            var view = View;
            var stats = view.EquipmentStats!;
            Assert.Equal(view.StrReq, EquipmentRules.ComputeMissileStrReq(Bow.Definition, view.Level));
            Assert.Equal(0, Bow.Level);
            result.Append($"{i}/{view.Level}/{view.StrReq}/{stats.Minimum}/{stats.Maximum}\n");
        }
        foreach (string holder in new[] { "huntress", "duelist" })
        {
            var reward = VaultMirrorRules.CreateWeapon(holder, 1000, new JavaRandomStream(456));
            var def = reward.Definition;
            Assert.True(reward.Identified && reward.CursedKnown && !reward.Cursed);
            Assert.Equal(WeaponModifierRules.Chilling, reward.Modifier!.Id);
            var level = reward.EffectiveLevel(Hero.Level);
            var (min, max) = def.Id == SpiritBow
                ? SpiritBowRules.Damage(Hero.Level, 0)
                : (EquipmentRules.ComputeWeaponMin(def, level), EquipmentRules.ComputeWeaponMax(def, level));
            var name = def.Id == SpiritBow ? "SpiritBow" : "MirrorSword";
            result.Append($"{name}/{level}/{EquipmentRules.ComputeStrReq(def, level)}/{min}/{max}/Chilling\n");
        }
        Assert.Equal("5DA540520BB364C60FA852CDAEDD0D6D9A8B3412F83B41D284A7D36CFB11EE88",
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(result.ToString()))));
    }

    [Fact]
    public async Task CannotEquipUpgradeOrShootWithAnotherItemOrInvalidCell()
    {
        await StartHero("huntress");
        int id = Bow.ItemId;
        var scroll = Give(ScrollUpgrade);
        float time = Time;
        await Act(HeroIntent.Equip(id));
        await Act(HeroIntent.UseItem(scroll.ItemId, id));
        await Act(HeroIntent.Shoot(id, -1));
        await Act(HeroIntent.Shoot(id, Hero.Cell));
        await Act(HeroIntent.Shoot(scroll.ItemId, Hero.Cell + 1));
        Assert.Equal(time, Time);
        Assert.Equal(id, Bow.ItemId);
        Assert.Same(scroll, Bag.FindInBackpack(scroll.ItemId));
        Assert.Equal(Gloves, Hero.EquippedWeapon!.DefinitionId);
    }

    [Fact]
    public async Task CrystalWearStaysOnBowAndShotsHaveNoInventoryIdentity()
    {
        await StartHero("huntress");
        var bow = Bow;
        bow.Modifier = new(WeaponModifierRules.Crystal);
        var mob = Target();
        BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Paralysis, 10);
        int next = Dungeon.NextItemId, groundCount = Floor.Items.Count;
        float time = Time;
        await Act(HeroIntent.Shoot(bow.ItemId, mob.Cell));
        Assert.True(mob.Hp < 100);
        Assert.True(Time > time);
        Assert.True(bow.Modifier!.Durability < 100);
        Assert.Equal(100, bow.Durability);
        Assert.Equal(next, Dungeon.NextItemId);
        Assert.Equal(groundCount, Floor.Items.Count);
        Assert.Same(bow, Bow);
        Assert.Equal(Gloves, Hero.EquippedWeapon!.DefinitionId);
        await Resume();
        Assert.Equal(bow.ItemId, Bow.ItemId);
        Assert.Equal(bow.Modifier, Bow.Modifier);
        Assert.Equal(0, View.BoundQuickSlot);
        Assert.Equal(next, Dungeon.NextItemId);
    }

    [Theory]
    [InlineData(ThrowingStone, true)]
    [InlineData(SpiritBow, false)]
    public async Task BlindShotReportsSurpriseAtCollisionWithoutRevealingTarget(string weapon, bool visited)
    {
        if (weapon == SpiritBow) await StartHero("huntress");
        var item = Bag.Backpack.Single(i => i.DefinitionId == weapon);
        var mob = Target();
        int hit = mob.Cell = Hero.Cell + 2;
        Floor.SetTerrain(hit, TerrainType.Empty);
        BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Paralysis, 5);
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Blindness, 5);
        var sight = new bool[Floor.Size.Length];
        sight[Hero.Cell] = sight[Hero.Cell + 1] = true;
        var explored = sight.ToArray();
        explored[hit] = visited;
        Floor.Visibility.RestoreState(sight, explored, new bool[Floor.Size.Length]);
        var before = Dungeon.BuildViewSnapshot();
        Assert.False(before.Visible[hit]);
        Assert.DoesNotContain(before.VisibleMobs, m => m.ActorId == mob.ActorId);

        var cues = new List<DungeonFeedbackEvent>();
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e => cues.AddRange(e.Snapshot.Feedback));
        // 瞄准敌人身后一格，伏击标记应落在实际碰撞格。
        await Act(weapon == SpiritBow ? HeroIntent.Shoot(item.ItemId, hit + 1) : HeroIntent.Throw(item.ItemId, hit + 1));

        Assert.True(mob.Hp < 100);
        Assert.Equal(hit, Assert.Single(cues, e => e.Kind == DungeonFeedbackKind.HeroSurpriseHit).TargetCell);
        var after = Dungeon.BuildViewSnapshot();
        Assert.False(after.Visible[hit]);
        Assert.Equal(visited, after.Visited[hit]);
        Assert.DoesNotContain(after.VisibleMobs, m => m.ActorId == mob.ActorId);
    }

    [Fact]
    public async Task WallStopsArrowUnlessProjectingAndThrowStillDropsBow()
    {
        await StartHero("huntress");
        int id = Bow.ItemId;
        var mob = Target();
        int wall = mob.Cell++;
        Floor.SetTerrain(mob.Cell, TerrainType.Empty);
        Floor.SetTerrain(wall, TerrainType.Wall);
        BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Paralysis, 20);
        float time = Time;
        await Act(HeroIntent.Shoot(id, mob.Cell));
        Assert.Equal(time + EquipmentRules.ThrowTime, Time);
        Assert.Equal(100, mob.Hp);
        Assert.Equal(id, Bow.ItemId);
        Bow.Modifier = new(WeaponModifierRules.Projecting);
        Assert.Equal(4, View.ProjectingRange);
        Assert.Equal(BallisticaFlags.StopTarget, WeaponModifierRules.ProjectileFlags(View.ProjectingRange, 4, true, 0));
        Assert.Equal(BallisticaFlags.Projectile, WeaponModifierRules.ProjectileFlags(View.ProjectingRange, 5, true, 0));
        Assert.Equal(BallisticaFlags.Projectile, WeaponModifierRules.ProjectileFlags(View.ProjectingRange, 1, false, TerrainFlags.Solid));
        await Act(HeroIntent.Shoot(id, mob.Cell));
        Assert.True(mob.Hp < 100);
        Floor.SetTerrain(wall, TerrainType.Empty);
        await Act(HeroIntent.Throw(id, wall));
        Assert.Null(Bag.FindOwnedAnywhere(id));
        Assert.Contains(Floor.Items, i => i.ItemId == id && i.Cell == wall && i.DefinitionId == SpiritBow);
        time = Time;
        await Act(HeroIntent.Shoot(id, mob.Cell));
        Assert.Equal(time, Time);
    }

    [Fact]
    public async Task SharpshootingChangesDamageOnlyAndCanReduceItToZero()
    {
        await StartHero("huntress");
        var ring = Give(RingSharpshooting);
        ring.Level = 2;
        await Act(HeroIntent.Equip(ring.ItemId));
        Hero.Level = 10;
        var view = View;
        Assert.Equal(2, view.Level);
        Assert.Equal(9, view.StrReq);
        Assert.Equal(new EquipmentStatsSnapshot(1, 6, 16, Hero.EffectiveStrength - 9), view.EquipmentStats);
        Assert.Contains("+2", view.DisplayNameZh);
        Assert.Equal(view.DisplayNameZh, Dungeon.BuildViewSnapshot().Hero.QuickSlots[0].DisplayNameZh);
        Assert.Equal((0, 0), SpiritBowRules.Damage(1, -8));
        await Resume();
        Assert.Equal(0, Bow.Level);
        Assert.Equal(view.EquipmentStats, View.EquipmentStats);
    }

    [Fact]
    public async Task GroundAndInventoryProjectTheSameLevelAndRejectStoredBonuses()
    {
        await StartHero("huntress");
        Hero.Level = 15;
        int id = Bow.ItemId;
        Bow.Modifier = new(WeaponModifierRules.Chilling);
        var view = View;
        async Task<JsonNode> ReadSave()
        {
            await Resume();
            var path = new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId);
            return JsonNode.Parse(await File.ReadAllTextAsync(path))!;
        }
        void RejectForgedLevel(JsonNode doc, JsonNode items)
        {
            var item = items.AsArray().Single(x => (int)x!["itemId"]! == id)!;
            item["level"] = 3;
            Assert.False(RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).Success);
        }
        var bag = await ReadSave();
        RejectForgedLevel(bag, bag["dungeon"]!["hero"]!["backpack"]!);
        await Act(HeroIntent.Drop(id, 1));
        var floor = await ReadSave();
        RejectForgedLevel(floor, floor["dungeon"]!["floors"]![0]!["items"]!);
        var ground = Assert.Single(Dungeon.BuildViewSnapshot().KnownItems, item => item.ItemId == id);
        Assert.Equal(view.DisplayNameZh, ground.DisplayNameZh);
        Assert.Equal(3, ground.Level);
        Assert.Equal(0, Floor.Items.Single(i => i.ItemId == id).Level);
    }

    [Fact]
    public async Task BowAcceptsEnchantmentAndAugmentationWithoutNormalUpgrade()
    {
        await StartHero("huntress");
        var stone = Give(StoneOfEnchantment);
        await Act(HeroIntent.UseItem(stone.ItemId, Bow.ItemId));
        Assert.NotNull(Bow.Modifier);
        Assert.Null(Bag.FindInBackpack(stone.ItemId));
        var aug = Give(StoneOfAugmentation);
        await Act(HeroIntent.AugmentEquipment(aug.ItemId, Bow.ItemId, EquipmentAugment.Speed));
        Assert.Equal(EquipmentAugment.Speed, View.Augment);
        var modifier = Bow.Modifier;
        await Resume();
        Assert.Equal(modifier, Bow.Modifier);
        Assert.Equal(EquipmentAugment.Speed, View.Augment);
    }
}
