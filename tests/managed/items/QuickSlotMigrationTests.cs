using System.Text.Json.Nodes;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class QuickSlotMigrationTests : EquipmentCommandFixture
{
    [Theory]
    [InlineData("rogue", 1)]
    [InlineData("mage", 0)]
    [InlineData("duelist", 1)]
    [InlineData("huntress", -1)]
    [InlineData("cleric", -1)]
    public async Task OldPresetKeepsItemsAndRestoresClassShortcuts(string hero, int legacyLast)
    {
        await StartHero(hero);
        var expected = Bag.QuickSlots.Slots.ToArray();
        if (hero is "mage" or "duelist") Bag.QuickSlots.BindWaterskin(0);
        Bag.QuickSlots.BindItem(1, Give(PotionHealing));
        Bag.QuickSlots.BindItem(2, Bag.Backpack.Single(i => i.DefinitionId == Ration));
        if (hero is not ("mage" or "duelist")) Bag.QuickSlots.BindWaterskin(3);
        await Resume();
        var doc = await Saved();
        var slots = doc["dungeon"]!["hero"]!["quickSlots"]!.AsArray();
        Assert.Equal(6, slots.Count);
        var last = legacyLast < 0 ? QuickSlotBinding.Empty : expected[legacyLast];
        slots.Add(new JsonObject { ["slotIndex"] = 6, ["kindId"] = RunSaveCodec.ToQuickSlotKindId(last.Kind),
            ["itemId"] = last.ItemId, ["definitionId"] = last.DefinitionId });
        var loaded = RunSaveCodec.DeserializeAndValidate(doc.ToJsonString());
        Assert.True(loaded.Success);
        var bag = loaded.Value!.Hero.Belongings;
        Assert.Equal(expected, bag.QuickSlots.Slots);
        Assert.Equal(1, bag.CountByDefinition(PotionHealing));
        Assert.Equal(1, bag.CountByDefinition(Ration));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CustomLayoutOnlyUsesFreeSlotAndValidatesSeventh(bool full)
    {
        if (full)
            for (int i = 2; i < 6; i++)
                Bag.QuickSlots.BindItem(i, Give(new[] { PotionHealing, PotionStrength, ScrollUpgrade, ScrollIdentify }[i - 2]));
        await Resume();
        var doc = await Saved();
        var slots = doc["dungeon"]!["hero"]!["quickSlots"]!.AsArray();
        var last = new JsonObject { ["slotIndex"] = 6, ["kindId"] = "placeholder", ["definitionId"] = ThrowingKnife };
        slots.Insert(0, last);
        var loaded = RunSaveCodec.DeserializeAndValidate(doc.ToJsonString());
        Assert.True(loaded.Success);
        var expected = Bag.QuickSlots.Slots.ToArray();
        if (!full) expected[2] = QuickSlotBinding.Placeholder(ThrowingKnife);
        Assert.Equal(expected, loaded.Value!.Hero.Belongings.QuickSlots.Slots);
        last["slotIndex"] = 5;
        Assert.Equal(SaveErrorCode.ValidationFailed, RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).ErrorCode);
        last["slotIndex"] = 6;
        last["kindId"] = "item";
        last["itemId"] = 999999;
        Assert.Equal(SaveErrorCode.ValidationFailed, RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).ErrorCode);
    }

    private async Task<JsonNode> Saved()
    {
        var path = new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId);
        return JsonNode.Parse(await File.ReadAllTextAsync(path))!;
    }
}
