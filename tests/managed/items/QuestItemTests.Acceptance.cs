using System.Text.Json.Nodes;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed partial class QuestItemTests
{
    private HeroIntent EnterAuditVault(float exploration = .5f, float? remaining = null)
    {
        Enter(17);
        Enter(17, 1);
        Floor.AssignSite(vault: new(113, false, exploration, remaining, 112, 111));
        int id = Dungeon.AllocateItemId(Run);
        var temporary = new HeroBelongingsState();
        Assert.True(temporary.TryCollect(ItemInstance.Create(id, EscapeCrystal, 1, 0, true, false)));
        Assert.True(Hero.StoreForVault(Floor, temporary));
        return new(HeroIntentKind.EscapeVault, ItemId: id);
    }

    private JsonNode SavedDungeon()
    {
        string path = new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId);
        return JsonNode.Parse(File.ReadAllText(path))!["dungeon"]!;
    }

    [Theory]
    [InlineData(ScrollUpgrade)]
    [InlineData(ScrollEnchantment)]
    [InlineData(StoneOfEnchantment)]
    public async Task P308_AuditUniqueLootEvenAtFullScore(string definition)
    {
        var leave = EnterAuditVault();
        Give(ImpStatue);
        var item = Give(definition);
        var claim = leave with { TargetItemId = item.ItemId };
        await Act(claim);
        Assert.Equal(1, Dungeon.CurrentBranch);
        Assert.DoesNotContain(Dungeon.BuildViewSnapshot().QuestOptions, o => o.Intent == claim);
        Assert.Equal(1, Bag.CountByDefinition(definition));
        await Resume();
    }

    [Theory]
    [InlineData("rogue", CloakOfShadows)]
    [InlineData("cleric", HolyTome)]
    public async Task P308_AuditMirrorLeftBehind(string holder, string definition)
    {
        await StartHero(holder);
        int original = Bag.Artifact(definition)!.ItemId;
        var leave = EnterAuditVault();
        await Act(new(HeroIntentKind.ClaimMirror, TargetCell: 111, ItemId: leave.ItemId));
        int copy = Bag.FindFirstInBackpackByDefinition(definition)!.ItemId;
        Assert.NotEqual(original, copy);
        await Act(HeroIntent.Drop(copy));
        Assert.Contains(Floor.Items, i => i.ItemId == copy);
        await Resume();
        await Act(leave);
        Assert.Equal(0, Dungeon.CurrentBranch);
        await Resume();
        Assert.Equal(original, Bag.Artifact(definition)!.ItemId);
        Assert.Equal(original, Assert.Single(Bag.EnumerateAllOwned(), i => i.DefinitionId == definition).ItemId);
        Assert.DoesNotContain(Dungeon.CaptureFloors(), f => f.Vault != null);
        await Act(leave);
        Assert.Equal(original, Bag.Artifact(definition)!.ItemId);
    }

    [Theory]
    [InlineData("badReservation")]
    [InlineData("overlap")]
    [InlineData("unknownArtifact")]
    [InlineData("unidentified")]
    [InlineData("blockedReturn")]
    [InlineData("wallReturn")]
    public async Task P308_AuditDepositCorruption(string field)
    {
        await StartHero("rogue");
        EnterAuditVault();
        Assert.True(Dungeon.TryGetFloor(17, out var city));
        city.SetTerrain(18, TerrainType.Wall);
        await Resume();
        var dungeon = SavedDungeon();
        var deposit = dungeon["hero"]!["deposit"]!;
        var ids = deposit["artifactIds"]!;
        switch (field)
        {
            case "badReservation": ids[HolyTome] = -1; break;
            case "overlap": ids[HolyTome] = deposit["equipped"]![0]!["itemId"]!.GetValue<int>(); break;
            case "unknownArtifact": ids[Gold] = 1; break;
            case "unidentified": deposit["equipped"]![4]!["identified"] = false; break;
            case "blockedReturn":
            case "wallReturn":
                var vault = dungeon["floors"]!.AsArray().Single(f => f!["vault"] != null)!["vault"]!;
                vault["returnCell"] = field == "blockedReturn" ? 0 : 18;
                break;
        }
        Assert.False(RunSaveCodec.DeserializeAndValidate(dungeon.Root.ToJsonString()).Success);
    }

    [Fact]
    public async Task P308_AuditOriginalOnCityFloor()
    {
        await StartHero("rogue");
        int original = Bag.Artifact(CloakOfShadows)!.ItemId;
        var leave = EnterAuditVault();
        var stored = Hero.Deposit!.Gear;
        Assert.True(stored.TryDetachForGround(original, 1, () => Dungeon.AllocateItemId(Run), out var cloak));
        Assert.True(Dungeon.TryGetFloor(17, out var city));
        city.Items.Add(GroundItemState.FromItemInstance(cloak!, 114));
        await Act(new(HeroIntentKind.ClaimMirror, TargetCell: 111, ItemId: leave.ItemId));
        await Resume();
        await Act(leave);
        await Resume();
        Assert.Equal(original, Floor.Items.Single(i => i.DefinitionId == CloakOfShadows).ItemId);
        Assert.Equal(0, Bag.CountByDefinition(CloakOfShadows));
    }

    [Theory]
    [InlineData("smithFavor")]
    [InlineData("wandDelivered")]
    public async Task P308_AuditCompletionWithoutSite(string key)
    {
        await Resume();
        var dungeon = SavedDungeon();
        var quests = dungeon["hero"]!["quests"]!;
        if (key == "smithFavor") quests[key] = 2000;
        else quests[key] = true;
        Assert.False(RunSaveCodec.DeserializeAndValidate(dungeon.Root.ToJsonString()).Success);
    }

    [Fact]
    public async Task P308_AuditAlreadyReservedArtifactIsNotOffered()
    {
        int original = Give(TalismanOfForesight).ItemId;
        var leave = EnterAuditVault();
        var second = Give(TalismanOfForesight);
        var claim = leave with { TargetItemId = second.ItemId };
        await Act(claim);
        Assert.Equal(1, Dungeon.CurrentBranch);
        Assert.DoesNotContain(Dungeon.BuildViewSnapshot().QuestOptions, o => o.Intent == claim);
        await Act(leave);
        await Resume();
        Assert.Equal(original, Bag.FindFirstInBackpackByDefinition(TalismanOfForesight)!.ItemId);
    }

    [Theory]
    [InlineData(.049f, null, 0)]
    [InlineData(.05f, null, 50)]
    [InlineData(.25f, .3f, 450)]
    [InlineData(.25f, 0f, 1000)]
    public async Task P308_AuditScoreBoundary(float exploration, float? remaining, int score)
    {
        var leave = EnterAuditVault(exploration, remaining);
        Assert.Equal(score, Floor.Vault!.Score(Bag));
        await Act(leave);
        Assert.Equal(score >= 50 ? 0 : 1, Dungeon.CurrentBranch);
        await Resume();
        Assert.Equal(score >= 50 ? (int?)score : null, Hero.Quests.VaultScore);
    }

    [Fact]
    public async Task P308_AuditDuplicateKeys()
    {
        Ground(IronKey, 2);
        await Act(HeroIntent.Wait());
        await Resume();
        var dungeon = SavedDungeon();
        var keys = dungeon["hero"]!["keys"]!.AsArray();
        var duplicate = keys[0]!.DeepClone();
        duplicate["count"] = 100;
        keys.Add(duplicate);
        Assert.False(RunSaveCodec.DeserializeAndValidate(dungeon.Root.ToJsonString()).Success);
    }

    [Theory]
    [InlineData(Gold)]
    [InlineData(IronKey)]
    public async Task P308_AuditCounterOverflow(string definition)
    {
        if (definition == Gold) Hero.Gold = int.MaxValue - 1;
        else Hero.KeyRing.AddKey(1, KeyKind.Iron, int.MaxValue - 1);
        int id = Ground(definition, 2);
        await Act(HeroIntent.Wait());
        Assert.Equal(int.MaxValue - 1, definition == Gold ? Hero.Gold : Hero.KeyRing.GetCount(1, KeyKind.Iron));
        Assert.Contains(Floor.Items, i => i.ItemId == id && i.Quantity == 2);
        await Resume();
    }

    [Fact]
    public async Task P308_AuditSmithCursedEquippedAndReplay()
    {
        Enter(12);
        Floor.AssignSite(smith: new(113, false));
        int id = Give(Pickaxe).ItemId;
        await Act(HeroIntent.Equip(id));
        Hero.EquippedWeapon!.Cursed = true;
        Give(DarkGold, 39);
        var give = new HeroIntent(HeroIntentKind.GiveSmith, ItemId: id, TargetCell: 113);
        await Act(give);
        await Resume();
        Assert.Equal(1950, Hero.Quests.SmithFavor);
        Assert.True(Floor.SmithPickaxe!.Cursed);
        int other = Give(Pickaxe).ItemId;
        Give(DarkGold, 2);
        await Act(give with { ItemId = other });
        Assert.Equal(2, Bag.CountByDefinition(DarkGold));
        Assert.Equal(id, Floor.SmithPickaxe.ItemId);
        Assert.Equal(1950, Hero.Quests.SmithFavor);
    }

    [Fact]
    public async Task P308_AuditUnreachableBeacon()
    {
        Enter(17, 1);
        int id = Give(VaultBeacon).ItemId;
        foreach (int c in new[] { 17, 31, 32 }) Floor.SetTerrain(c, TerrainType.Wall);
        await Act(HeroIntent.UseItem(id));
        Assert.Equal(112, Hero.Cell);
        Assert.Equal(1, Bag.CountByDefinition(VaultBeacon));
        Assert.Equal(0, Time);
    }

    [Fact]
    public async Task P308_AuditAscentWrongLocationAndLock()
    {
        Enter(25);
        int id = Ground(Amulet);
        await Act(HeroIntent.Wait());
        await Act(new(HeroIntentKind.KeepAmulet, ItemId: id));
        var begin = new HeroIntent(HeroIntentKind.BeginAscent, ItemId: id);
        await Act(begin);
        Assert.Equal(AmuletStage.Staying, Hero.Quests.Amulet);
        Hero.Cell = Floor.EntranceCell;
        Floor.IsLocked = true;
        await Act(begin);
        Assert.Equal(AmuletStage.Staying, Hero.Quests.Amulet);
        Assert.Equal(0, Time);
    }
}
