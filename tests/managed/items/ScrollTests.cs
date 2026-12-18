using System.Text.Json.Nodes;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.generation;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class ScrollTests : EquipmentCommandFixture
{
    public static IEnumerable<object[]> Scrolls => ItemCatalog.All.Where(i => i.Category == ItemCategory.Scroll)
        .Select(i => new object[] { i.Id });

    private bool Has(BuffKind kind) => BuffRules.HasBuff(Hero.Buffs, kind);
    private int Source(string id, int count = 1)
    {
        var item = ItemInstance.Create(Dungeon.AllocateItemId(Run), id, count, 0, false, false);
        Assert.True(Bag.TryCollect(item));
        return item.ItemId;
    }

#if DEBUG
    [Fact]
    public void P303_FrozenScrollListsMatch()
    {
        foreach (string category in new[] { "scroll", "exotic_scroll" })
        {
            var ids = EquipmentCatalogTests.Entries("playable_entries", package: "P3-03")
                .Where(e => e.GetProperty("category").GetString() == category)
                .Select(e => e.GetProperty("id").GetString()).Order().ToArray();
            Assert.Equal(12, ids.Length);
            Assert.Equal(ids, Scrolls.Select(p => (string)p[0]).Where(id =>
                ScrollRules.Exotic(id) == (category == "exotic_scroll")).Order());
        }
    }
#endif

    [Fact]
    public async Task P303_RunesShareKnowledgeNotStacks()
    {
        var exotic = Scrolls.Select(e => (string)e[0]).Where(ScrollRules.Exotic).ToArray();
        Assert.Equal(ItemCatalog.AllScrollIds.Order(), exotic.Select(ScrollRules.KnowledgeKey).Order());
        foreach (string id in exotic)
        {
            Assert.True(Bag.Identification.TryGetAppearance(id, out var ex));
            Assert.True(Bag.Identification.TryGetAppearance(ScrollRules.KnowledgeKey(id), out var reg));
            Assert.Equal(reg.LabelId, ex.LabelId);
            Assert.Equal(reg.SpriteRect with { Y = reg.SpriteRect.Y + 16 }, ex.SpriteRect);
        }
        int scroll = Source(ScrollTerror);
        int pair = Source(ScrollDread);
        await Act(HeroIntent.BindQuickSlot(4, pair));
        await Act(HeroIntent.UseItem(scroll));
        await Resume();
        Assert.True(Bag.FindInBackpack(pair)!.Identified);
        Assert.Equal(ScrollDread, Dungeon.BuildViewSnapshot().Hero.QuickSlots[4].DefinitionId);
        Assert.Null(Bag.FindInBackpack(scroll));
    }

    [Theory]
    [MemberData(nameof(Scrolls))]
    public async Task P303_ReadAndResumeEachScroll(string id)
    {
        int source = Source(id);
        int start = Hero.Cell;
        int targetId = Hero.EquippedWeapon!.ItemId;
        string before = Hero.EquippedWeapon.DefinitionId;
        if (id == ScrollRemoveCurse) Hero.EquippedWeapon.Cursed = true;
        if (id == ScrollIdentify) targetId = Source(PotionStrength);
        var mob = Target();
        if (id == ScrollLullaby) mob.AiState = MobAiState.Hunting;
        if (id == ScrollPassage) Hero.Cell = start - 1;
        if (id == ScrollForesight) Floor.SetTerrain(start + 2, TerrainType.SecretDoor);
        int known = Bag.IdentifiedTypes.Count;
        int hp = Hero.Hp;
        await Act(id switch
        {
            ScrollSirensSong => HeroIntent.ReadScroll(source, cell: mob.Cell),
            ScrollMetamorphosis => HeroIntent.ReadScroll(source, slot: 1),
            ScrollEnchantment or ScrollUpgrade or ScrollTransmutation or ScrollIdentify or ScrollRemoveCurse
                => HeroIntent.UseItem(source, targetId),
            _ => HeroIntent.UseItem(source)
        });
        if (id is ScrollEnchantment or ScrollMetamorphosis)
        {
            Assert.Equal(0, Time);
            Assert.NotNull(Hero.PendingScroll);
            await Act(HeroIntent.ReadScroll(source, pending: true, option: 0));
        }
        Assert.Null(Hero.PendingScroll);
        Assert.Null(Bag.FindInBackpack(source));
        Assert.True(Bag.IsTypeIdentified(id));
        Assert.Equal(1, Time);
        Assert.True(Hero.IsAlive);
        await Resume();
        Assert.True(Bag.IsTypeIdentified(ScrollRules.KnowledgeKey(id)));
        var enemy = Floor.Mobs.GetValueOrDefault(mob.ActorId);
        bool Affected(BuffKind kind) => enemy != null && BuffRules.HasBuff(enemy.Buffs, kind);
        Assert.True(id switch
        {
            ScrollUpgrade => Hero.EquippedWeapon!.Level == 1,
            ScrollIdentify => Bag.IsTypeIdentified(PotionStrength),
            ScrollRemoveCurse => !Hero.EquippedWeapon!.Cursed,
            ScrollMirrorImage => Floor.Mobs.Values.Count(m => m.Kind == MobKind.MirrorImage && m.IsHeroAlly) == 2,
            ScrollRecharging => Has(BuffKind.Recharging),
            ScrollTeleportation => Hero.Cell != start,
            ScrollLullaby => Affected(BuffKind.Drowsy) && Has(BuffKind.Drowsy),
            ScrollMagicMapping => Floor.Visibility.CaptureMapped().Count(x => x) > Floor.Size.Length / 4,
            ScrollRage => Affected(BuffKind.Amok),
            ScrollRetribution => enemy?.Hp < 100 && Has(BuffKind.Blindness) && Has(BuffKind.Weakness),
            ScrollTerror => Affected(BuffKind.Terror),
            ScrollTransmutation => Hero.EquippedWeapon!.DefinitionId != before,
            ScrollEnchantment => Hero.EquippedWeapon!.Modifier != null,
            ScrollDivination => Bag.IdentifiedTypes.Count == known + 4,
            ScrollAntiMagic => Has(BuffKind.MagicImmune),
            ScrollPrismaticImage => Floor.Mobs.Values.Any(m => m.IsPrismatic && m.IsHeroAlly && m.MaxHp == 12),
            ScrollMysticalEnergy => Has(BuffKind.ArtifactRecharge) && !Has(BuffKind.Recharging),
            ScrollPassage => Hero.Cell == Floor.EntranceCell,
            ScrollSirensSong => Affected(BuffKind.Enthralled) && enemy is { IsHeroAlly: true, ExpReward: 0 },
            ScrollForesight => Has(BuffKind.Foresight) && Floor.Terrain[start + 2] == TerrainType.Door,
            ScrollChallenge => Has(BuffKind.ChallengeArena) && Hero.Hunger.Level == 0,
            ScrollPsionicBlast => Hero.Hp < hp && Has(BuffKind.Weakness) && Has(BuffKind.Blindness)
                && enemy is not { IsAlive: true },
            ScrollDread => Affected(BuffKind.Dread),
            ScrollMetamorphosis => Hero.Warrior.Replacements?.Count == 1,
            _ => false
        }, id);
    }

    [Theory]
    [MemberData(nameof(Scrolls))]
    public async Task P303_BlindReadAndInvalidThrowAreFreeThenThrowIntact(string id)
    {
        int source = Source(id, 2);
        bool known = Bag.IsTypeIdentified(id);
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Blindness, 3);
        await Act(HeroIntent.UseItem(source));
        await Act(HeroIntent.Throw(source, -1));
        Assert.Equal(2, Bag.FindInBackpack(source)!.Quantity);
        Assert.Equal(0, Time);
        Assert.Null(Hero.PendingScroll);
        int cell = Hero.Cell + 1;
        Floor.SetTerrain(cell, TerrainType.Empty);
        await Act(HeroIntent.Throw(source, cell));
        await Resume();
        Assert.Equal(1, Time);
        Assert.Equal(1, Bag.FindInBackpack(source)!.Quantity);
        Assert.Contains(Floor.Items, i => i.Cell == cell && i.DefinitionId == id && i.Quantity == 1);
        Assert.Equal(known, Bag.IsTypeIdentified(id));
    }

    [Theory]
    [InlineData(ScrollUpgrade)]
    [InlineData(ScrollIdentify)]
    [InlineData(ScrollRemoveCurse)]
    [InlineData(ScrollTransmutation)]
    [InlineData(ScrollMetamorphosis)]
    [InlineData(ScrollEnchantment)]
    [InlineData(ScrollSirensSong)]
    public async Task P303_PendingChoiceRejectsStaleIdsAndChargesOnce(string id)
    {
        int source = Source(id, 2);
        bool known = Bag.IsTypeIdentified(id);
        await Act(HeroIntent.UseItem(source, 99999));
        Assert.Equal(2, Bag.FindInBackpack(source)!.Quantity);
        await Act(HeroIntent.UseItem(source));
        Assert.Equal(0, Time);
        Assert.Equal(known ? 2 : 1, Bag.FindInBackpack(source)!.Quantity);
        if (known)
        {
            Assert.Null(Hero.PendingScroll);
            return;
        }
        await Resume();
        Assert.Equal(id, Hero.PendingScroll!.DefinitionId);
        await Act(HeroIntent.Wait());
        await Act(HeroIntent.ReadScroll(source + 1, pending: true, discard: true));
        await Act(HeroIntent.ReadScroll(source, target: source, pending: true));
        Assert.Equal(0, Time);
        await Act(HeroIntent.ReadScroll(source, pending: true, discard: true));
        await Act(HeroIntent.ReadScroll(source, pending: true, discard: true));
        Assert.Null(Hero.PendingScroll);
        Assert.Equal(1, Time);
        Assert.Equal(1, Bag.FindInBackpack(source)!.Quantity);
        await Act(HeroIntent.UseItem(source));
        Assert.Null(Hero.PendingScroll);
        Assert.Equal(1, Time);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task P303_EnchantmentOptionsCannotBeRerolledOrForged(bool armor)
    {
        int source = Source(ScrollEnchantment);
        int target = (armor ? Hero.EquippedArmor : Hero.EquippedWeapon)!.ItemId;
        await Act(HeroIntent.UseItem(source));
        await Act(HeroIntent.ReadScroll(source, target, pending: true));
        var options = Hero.PendingScroll!.Options;
        Assert.Equal(3, options.Distinct().Count());
        await Resume();
        Assert.Equal(options.ToArray(), Hero.PendingScroll!.Options.ToArray());
        var path = new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId);
        var save = JsonNode.Parse(await File.ReadAllTextAsync(path))!;
        var pending = save["dungeon"]!["hero"]!["pendingScroll"]!;
        pending["options"]![1] = options[0];
        Assert.False(RunSaveCodec.DeserializeAndValidate(save.ToJsonString()).Success);
        await Act(HeroIntent.ReadScroll(source, target, pending: true));
        await Act(HeroIntent.ReadScroll(source, pending: true, option: 3));
        Assert.Equal(0, Time);
        Assert.Equal(options.ToArray(), Hero.PendingScroll!.Options.ToArray());
        await Act(HeroIntent.ReadScroll(source, pending: true, option: 1));
        await Resume();
        Assert.Equal(options[1], armor ? Hero.EquippedArmor!.Glyph?.Id : Hero.EquippedWeapon!.Modifier?.Id);
        Assert.Equal(1, Time);
    }

    [Fact]
    public async Task P303_ReplaceTalentPreservesSpentPointsAndActivatesNewEffect()
    {
        Hero.Level = 7;
        await Act(HeroIntent.Train(WarriorTalent.IronStomach, 0));
        int source = Source(ScrollMetamorphosis);
        await Act(HeroIntent.ReadScroll(source, slot: 5));
        var choices = Hero.PendingScroll!.Options;
        Assert.Equal(5, choices.Length);
        await Resume();
        await Act(HeroIntent.ReadScroll(source, pending: true, option: choices.IndexOf("energizing_meal")));
        await Resume();
        Assert.Equal(0, Hero.Warrior.Rank(WarriorTalent.IronStomach));
        Assert.Equal(1, Hero.Warrior.TransformedRank("energizing_meal"));
        Assert.Equal(0, Hero.Warrior.Available(7, 2));
        await Act(HeroIntent.UseItem(Bag.FindFirstInBackpackByDefinition(Ration)!.ItemId));
        Assert.True(Has(BuffKind.Recharging));
    }

    [Fact]
    public async Task P303_AntiMagicBlocksWandsAndScrollsUntilExpiry()
    {
        var wand = Give(WandFrost);
        wand.InitializeMagicState();
        var source = Source(ScrollMagicMapping);
        await Act(HeroIntent.UseItem(Source(ScrollAntiMagic)));
        await Resume();
        await Act(HeroIntent.Zap(wand.ItemId, Hero.Cell + 1));
        await Act(HeroIntent.UseItem(source));
        Assert.Equal(1, Time);
        Assert.NotNull(Bag.FindInBackpack(source));
        for (int i = 0; i < 19; i++) await Act(HeroIntent.Wait());
        Assert.False(Has(BuffKind.MagicImmune));
        await Act(HeroIntent.UseItem(source));
        Assert.Null(Bag.FindInBackpack(source));
    }

    [Theory]
    [InlineData(ScrollDread, ScrollTerror)]
    [InlineData(ScrollUpgrade, ScrollEnchantment)]
    [InlineData(PotionHealing, PotionShielding)]
    [InlineData(PotionMastery, PotionStrength)]
    public async Task P303_TransmutationConvertsOneAndMergesIntoCounterpart(string id, string counterpart)
    {
        int stack = Source(id, 2);
        int other = Source(counterpart);
        int scroll = Source(ScrollTransmutation, 2);
        bool known = Bag.IsTypeIdentified(id);
        await Act(HeroIntent.BindQuickSlot(4, stack));
        await Act(HeroIntent.UseItem(scroll, stack));
        await Resume();
        Assert.Equal(1, Bag.FindInBackpack(stack)!.Quantity);
        Assert.Equal(2, Bag.FindInBackpack(other)!.Quantity);
        Assert.Equal(4, Bag.QuickSlots.FindSlotForItem(stack));
        await Act(HeroIntent.UseItem(scroll, stack));
        await Resume();
        Assert.Null(Bag.FindInBackpack(stack));
        Assert.Equal(3, Bag.FindInBackpack(other)!.Quantity);
        Assert.Equal(4, Bag.QuickSlots.FindSlotForItem(other));
        Assert.Equal(known, Bag.IsTypeIdentified(counterpart));
    }

    [Fact]
    public async Task P303_TransmutationChangesOnlyOneSeed()
    {
        var stack = Give(SeedIcecap, 2);
        await Act(HeroIntent.UseItem(Source(ScrollTransmutation), stack.ItemId));
        await Resume();
        Assert.Equal(1, Bag.CountByDefinition(SeedIcecap));
        Assert.Equal(0, Bag.CountByDefinition(SeedRotberry));
        Assert.Equal(2, ItemCatalog.AllSeedIds.Sum(Bag.CountByDefinition));
    }

    [Fact]
    public async Task P303_LullabyDelaysSleepAndDamageWakesBothActors()
    {
        Hero.Hp -= 10;
        var mob = Target();
        BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Paralysis, 10);
        await Act(HeroIntent.UseItem(Source(ScrollLullaby)));
        Assert.Equal(4, BuffRules.GetBuff(Hero.Buffs, BuffKind.Drowsy)!.Remaining);
        await Resume();
        for (int i = 0; i < 4; i++) await Act(HeroIntent.Wait());
        await Resume();
        mob = Floor.Mobs[mob.ActorId];
        Assert.True(Has(BuffKind.MagicalSleep));
        Assert.True(BuffRules.HasBuff(mob.Buffs, BuffKind.MagicalSleep));
        Hero.Hp--;
        mob.Hp--;
        Assert.False(Has(BuffKind.MagicalSleep));
        Assert.False(BuffRules.HasBuff(mob.Buffs, BuffKind.MagicalSleep));
        await Resume();
    }

    [Fact]
    public async Task P303_LullabyHealsAndWakesAtFullHp()
    {
        Hero.Hp -= 10;
        await Act(HeroIntent.UseItem(Source(ScrollLullaby)));
        for (int i = 0; i < 4; i++) await Act(HeroIntent.Wait());
        Assert.True(Has(BuffKind.MagicalSleep));
        await Act(HeroIntent.Wait());
        Assert.Equal(Hero.MaxHp, Hero.Hp);
        Assert.False(Has(BuffKind.MagicalSleep));
        await Resume();
    }

    [Fact]
    public async Task P303_ArenaEndsOnLeavingEvenWithoutClockTick()
    {
        await Act(HeroIntent.UseItem(Source(ScrollChallenge)));
        await Resume();
        Assert.True(Has(BuffKind.ChallengeArena));
        Hero.Cell = Floor.ExitCell;
        Assert.False(Has(BuffKind.ChallengeArena));
        await Resume();
        Assert.False(Has(BuffKind.ChallengeArena));
    }

    [Fact]
    public async Task P303_WoundedGuardCanReturnAcrossFloorsAndBeHealed()
    {
        Target();
        int source = Source(ScrollPrismaticImage, 2);
        await Act(HeroIntent.UseItem(source));
        var guard = Assert.Single(Floor.Mobs.Values, m => m.IsPrismatic);
        guard.Hp = 3;
        Hero.Cell = Floor.ExitCell;
        await Act(HeroIntent.Descend());
        await Resume();
        Assert.True(Has(BuffKind.PrismaticGuard));
        Target();
        await Act(HeroIntent.Wait());
        await Resume();
        guard = Assert.Single(Floor.Mobs.Values, m => m.IsPrismatic);
        Assert.Equal(12, guard.MaxHp);
        Assert.InRange(guard.Hp, 1, 3);
        await Act(HeroIntent.UseItem(source));
        await Resume();
        Assert.True(Assert.Single(Floor.Mobs.Values, m => m.IsPrismatic).Hp > 3);
    }

    [Fact]
    public async Task P303_PassageReturnsAcrossFloorsAndConsumesOnce()
    {
        Hero.Cell = Floor.ExitCell;
        await Act(HeroIntent.Descend());
        Assert.Equal(2, Floor.Depth);
        await Act(HeroIntent.UseItem(Source(ScrollPassage, 2)));
        await Resume();
        Assert.Equal(1, Floor.Depth);
        Assert.Equal(Floor.EntranceCell, Hero.Cell);
        Assert.Equal(1, Bag.CountByDefinition(ScrollPassage));
    }
}
