using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class JournalNoteTests : EquipmentCommandFixture
{
    [Fact]
    public async Task P509_MixedNotesKeepTheirCreationOrderAcrossEditsDeletesAndResume()
    {
        var route = new JournalNote(1, null, "route", "");
        var type = new JournalNote(0, PotionFrost, "ice", "");
        await Act(HeroIntent.WriteJournalNote(route));
        await Act(HeroIntent.WriteNote(Bag.EquippedArmor!.ItemId, "mail"));
        await Act(HeroIntent.WriteJournalNote(type));
        await Act(HeroIntent.WriteNote(HeroIntent.WaterskinQuickSlotItemId, "water"));
        await Act(HeroIntent.WriteJournalNote(route with { ItemsBefore = 1 }));
        await Act(HeroIntent.WriteJournalNote(route with { Title = "exit" }));
        await Resume();
        Assert.Equal([0, 1, 2], Hero.JournalNotes.Select(n => n.ItemsBefore));
        var badge = Hero.JournalNotes[1];
        await Act(HeroIntent.WriteJournalNote(badge with { ItemsBefore = 0 }, 1, badge));
        await Act(HeroIntent.WriteNote(0, "frost", previous: type.ForItem()));
        Assert.Equal(badge with { Title = "frost" }, Hero.JournalNotes[1]);
        var mail = Hero.ItemNotes[0];
        await Act(HeroIntent.WriteNote(mail.ItemId, null, previous: mail));
        await Resume();
        Assert.Equal([0, 0, 1], Hero.JournalNotes.Select(n => n.ItemsBefore));
        Assert.Equal("water", Assert.Single(Hero.ItemNotes).Title);
        Assert.Equal(0, Dungeon.TurnCount);
    }

    [Fact]
    public void P509_MalformedNotePositionsOrDataAreNotRestorable()
    {
        var note = new JournalNote(1, null, "route", "");
        var food = new ItemNote(0, Ration, "food", "");
        Assert.True(JournalNote.Valid([note, note with { ItemsBefore = 1 }], [food], 1));
        Assert.False(JournalNote.Valid([note with { ItemsBefore = 1 }, note], [food], 1));
        Assert.False(JournalNote.Valid([note with { ItemsBefore = 1 }], [], 1));
        Assert.False(JournalNote.Valid([note with { ItemsBefore = -1 }], [], 1));
        Assert.False(JournalNote.Valid([note with { Body = null! }], [], 1));
        Assert.False(JournalNote.Valid([note with { Title = new string('x', 51) }], [], 1));
        Assert.False(JournalNote.Valid([null!], [], 1));
    }

    [Fact]
    public async Task P509_GlobalAndFloorNotesShareTheItemLimitAndSurviveResume()
    {
        var text = new JournalNote(0, null, "route", "[b]raw[/b]\n_x_");
        var floor = new JournalNote(1, null, "entrance", "");
        var first = Dungeon.BuildViewSnapshot().Hero;
        float now = Time;
        foreach (var note in new[] { text, floor, floor with { Title = "stairs" }, new(0, PotionFrost, "blue?", "") })
            await Act(HeroIntent.WriteJournalNote(note));
        Assert.False(Bag.IsTypeIdentified(PotionFrost));
        await Act(HeroIntent.WriteNote(Bag.EquippedArmor!.ItemId, "mail"));
        await Act(HeroIntent.WriteNote(HeroIntent.WaterskinQuickSlotItemId, "full"));
        await Act(HeroIntent.WriteJournalNote(text with { Title = "sixth" }));
        var snap = Dungeon.BuildViewSnapshot().Hero;
        Assert.Equal(0, first.NoteCount);
        Assert.Equal(5, snap.NoteCount);
        Assert.Single(snap.ItemNotes);
        Assert.Equal(4, snap.JournalNotes.Length);
        await Resume();
        Assert.Equal(snap.JournalNotes.ToArray(), Hero.JournalNotes.ToArray());
        var changed = text with { Title = "safe" };
        await Act(HeroIntent.WriteJournalNote(changed, 0, text));
        await Act(HeroIntent.WriteJournalNote(null, 0, text));
        await Act(HeroIntent.WriteJournalNote(floor with { Depth = 0 }, 1, floor));
        Assert.Equal(changed, Hero.JournalNotes[0]);
        Assert.Equal(floor, Hero.JournalNotes[1]);
        await Act(HeroIntent.WriteJournalNote(null, 1, floor));
        await Act(HeroIntent.WriteNote(HeroIntent.WaterskinQuickSlotItemId, "water"));
        await Resume();
        Assert.Equal("water", Dungeon.BuildViewSnapshot().Hero.NoteFor(null)!.Title);
        Assert.Equal(3, Hero.JournalNotes.Length);
        Assert.Equal(now, Time);
    }

    [Theory]
    [InlineData(RingMight)]
    [InlineData(ScrollRage)]
    [InlineData(PotionFrost)]
    public async Task P509_TypeNoteMatchesAnInventoryItemButDoesNotIdentifyItsAppearance(string type)
    {
        var note = new JournalNote(0, type, "unknown", "");
        bool known = Bag.IsTypeIdentified(type);
        await Act(HeroIntent.WriteJournalNote(note));
        await Act(HeroIntent.WriteJournalNote(note with { Title = "duplicate" }));
        Assert.Equal(known, Bag.IsTypeIdentified(type));
        Assert.Single(Hero.JournalNotes);
        int id = Give(type).ItemId;
        await Act(HeroIntent.WriteNote(id, "duplicate"));
        Assert.Empty(Hero.ItemNotes);
        await Resume();
        var snap = Dungeon.BuildViewSnapshot().Hero;
        var match = snap.NoteFor(snap.Backpack.First(i => i.DefinitionId == type));
        Assert.Equal(note.ForItem(), match);
        await Act(HeroIntent.WriteNote(0, "updated", previous: match));
        await Act(HeroIntent.WriteNote(0, null, previous: match));
        Assert.Equal("updated", Hero.JournalNotes[0].Title);
        await Act(HeroIntent.WriteNote(0, null, previous: Hero.JournalNotes[0].ForItem()));
        Assert.Empty(Hero.JournalNotes);
    }

    [Fact]
    public async Task P509_RejectsUnvisitedFloorsUnknownTypesAndOutdatedEdits()
    {
        var original = new JournalNote(1, null, "abc", "");
        await Act(HeroIntent.WriteJournalNote(original, 1));
        await Act(HeroIntent.WriteJournalNote(original, 0, original));
        await Act(HeroIntent.WriteJournalNote(null));
        await Act(HeroIntent.WriteJournalNote(original with { Depth = -1 }));
        await Act(HeroIntent.WriteJournalNote(original with { Depth = 2 }));
        await Act(HeroIntent.WriteJournalNote(original with { DefinitionId = PotionFrost }));
        foreach (var id in new[] { "", "absent", WornShortsword, Ration, "potion_of_shielding" })
            await Act(HeroIntent.WriteJournalNote(new(0, id, "bad", "")));
        await Act(HeroIntent.WriteJournalNote(original with { Body = new string('x', 501) }));
        await Act(HeroIntent.WriteJournalNote(original with { Title = " \t" }));
        Assert.Empty(Hero.JournalNotes);
        Assert.Equal(0, Dungeon.TurnCount);
    }
}
