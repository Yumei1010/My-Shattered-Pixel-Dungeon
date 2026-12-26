using MyShatteredPixelDungeon.scripts.presentation;
using static MyShatteredPixelDungeon.scripts.presentation.MessageTone;

namespace MyShatteredPixelDungeon.Tests.presentation;

public sealed class AdventureLogTests
{
    [Fact]
    public void P509_KeepOnlyTheLastFiveOldLinesAfterCombiningTwoGoldPickups()
    {
        var input = Enumerable.Range(0, 10).Select(i => new AdventureLine("history-" + i, NewLine: true))
            .Concat([new("floor", Highlight, true), new("gold ×37"), new("gold ×12"), new("starving", Negative),
                new("king", Negative, true)]);
        var lines = AdventureLog.Compose(input, _ => 1);
        Assert.Equal(["history-8", "history-9", "floor", "gold ×37 gold ×12", "starving", "king"],
            lines.Select(line => line.Text));
    }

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
