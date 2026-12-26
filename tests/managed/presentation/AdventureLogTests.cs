using MyShatteredPixelDungeon.scripts.presentation;
using static MyShatteredPixelDungeon.scripts.presentation.MessageTone;

namespace MyShatteredPixelDungeon.Tests.presentation;

public sealed class AdventureLogTests
{
    [Fact]
    public void P509_AdjacentMessagesMergeUntilColourBreakOrFullLine()
    {
        AdventureLine[] input = [new("a"), new("b"), new("c", Warning), new("d", Warning, true),
            new("e", Warning), new("f", Warning), new("g", Warning)];
        var lines = AdventureLog.Compose(input, text => text.Length);
        Assert.Equal(["d e f", "g"], lines.Select(line => line.Text));
        Assert.Equal(["a b", "c", "d e f g"], AdventureLog.Compose(input, _ => 1).Select(line => line.Text));
    }

    [Fact]
    public void P509_ExcludeNewestFromBudgetAndKeepWholeGroups()
    {
        AdventureLine[] messages = [new("aaa"), new("bb", Warning), new("123456", Positive), new("last")];
        Assert.Equal(3, AdventureLog.Compose(messages.Take(3), s => s.Length).Count);
        Assert.Equal("last", Assert.Single(AdventureLog.Compose(messages, s => s.Length)).Text);
        Assert.Empty(AdventureLog.Compose([new("  ")], _ => 1));
    }
}
