using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class ItemNoteTests : EquipmentCommandFixture
{
    [Fact]
    public async Task P508_IdenticalEquipmentAndReplacementConsumableSurviveResume()
    {
        int worn = Bag.EquippedArmor!.ItemId;
        int spare = Give(ArmorCloth).ItemId;
        int food = Bag.FindFirstInBackpackByDefinition(Ration)!.ItemId;
        var empty = Dungeon.BuildViewSnapshot().Hero;
        float before = Time;
        await Act(HeroIntent.WriteNote(worn, "Worn_7"));
        await Act(HeroIntent.WriteNote(spare, "备用", "二楼\n铁匠"));
        await Act(HeroIntent.WriteNote(food, "Share"));
        Assert.Equal(before, Time);
        Assert.True(empty.ItemNotes.IsDefaultOrEmpty);
        var annotated = Dungeon.BuildViewSnapshot().Hero;
        Assert.NotEqual(empty, annotated);
        await Resume();
        var resumed = Dungeon.BuildViewSnapshot().Hero;
        Assert.Equal("Worn_7", resumed.NoteFor(resumed.EquippedArmor)!.Title);
        Assert.Equal("二楼\n铁匠", resumed.NoteFor(resumed.Backpack.Single(i => i.ItemId == spare))!.Body);
        Assert.Equal(annotated.ItemNotes.ToArray(), resumed.ItemNotes.ToArray());

        await Act(HeroIntent.Drop(food));
        int replacement = Give(Ration).ItemId;
        Assert.NotEqual(food, replacement);
        var now = Dungeon.BuildViewSnapshot().Hero;
        Assert.Equal(new ItemNote(0, Ration, "Share", ""), now.NoteFor(now.Backpack.Single(i => i.ItemId == replacement)));
        Assert.False(Hero.ItemNotes[0].Matches(spare, ArmorCloth));
        await Act(HeroIntent.WriteNote(replacement, "double"));
        Assert.Equal(3, Hero.ItemNotes.Length);
    }

    [Fact]
    public async Task P508_StaleEditAndBadTextCannotOverwriteOrSpendTime()
    {
        int id = Bag.EquippedArmor!.ItemId;
        float before = Time;
        foreach (var title in new[] { "  ", "a\nb", new string('A', 51) })
            await Act(HeroIntent.WriteNote(id, title));
        await Act(HeroIntent.WriteNote(id, "valid", new string('x', 501)));
        await Act(HeroIntent.WriteNote(1000000, "missing"));
        Assert.Empty(Hero.ItemNotes);
        await Act(HeroIntent.WriteNote(id, new string('甲', 50), new string('乙', 500)));
        var first = Assert.Single(Hero.ItemNotes);
        await Act(HeroIntent.WriteNote(id, "new", previous: first));
        await Act(HeroIntent.WriteNote(id, "old", previous: first));
        await Act(HeroIntent.WriteNote(id, null, previous: first));
        var current = Assert.Single(Hero.ItemNotes);
        Assert.Equal("new", current.Title);
        await Act(HeroIntent.WriteNote(id, null, previous: current));
        Assert.Empty(Hero.ItemNotes);
        Assert.Equal(before, Time);
        await Resume();
        Assert.Empty(Hero.ItemNotes);
    }

    [Fact]
    public async Task P508_LimitAppliesOnlyToNewNotes()
    {
        for (int i = 0; i < ItemNote.Limit; i++)
            await Act(HeroIntent.WriteNote(Give(ArmorCloth).ItemId, i.ToString()));
        await Act(HeroIntent.WriteNote(HeroIntent.WaterskinQuickSlotItemId, "water"));
        Assert.Equal(ItemNote.Limit, Hero.ItemNotes.Length);
        var first = Hero.ItemNotes[0];
        await Act(HeroIntent.WriteNote(first.ItemId, "changed", previous: first));
        Assert.Equal("changed", Hero.ItemNotes[0].Title);
        await Act(HeroIntent.WriteNote(first.ItemId, null, previous: Hero.ItemNotes[0]));
        await Act(HeroIntent.WriteNote(HeroIntent.WaterskinQuickSlotItemId, "water"));
        Assert.Equal("water", Dungeon.BuildViewSnapshot().Hero.NoteFor(null)!.Title);
    }

    [Fact]
    public void P508_RejectDuplicatesForgedItemKeysAndInvalidSavedText()
    {
        var ring = ItemNote.Create(1, ItemCatalog.Get(RingMight), "ring", "");
        var wand = ItemNote.Create(2, ItemCatalog.Get(WandMagicMissile), "wand", "");
        var food = ItemNote.Create(3, ItemCatalog.Get(Ration), "food", "");
        Assert.True(ItemNote.Valid([ring, wand, food], 3));
        Assert.Equal(0, food.ItemId);
        Assert.False(ItemNote.Valid([ring, wand], 2));
        Assert.False(ItemNote.Valid([ring with { ItemId = 0 }], 3));
        Assert.False(ItemNote.Valid([food with { ItemId = 1 }], 3));
        Assert.False(ItemNote.Valid([food, food with { Body = "other" }], 3));
        Assert.False(ItemNote.Valid([ring, wand with { ItemId = ring.ItemId }], 3));
        Assert.False(ItemNote.Valid([food with { Body = null! }], 3));
        Assert.False(ItemNote.Valid([null!], 3));
    }
}
