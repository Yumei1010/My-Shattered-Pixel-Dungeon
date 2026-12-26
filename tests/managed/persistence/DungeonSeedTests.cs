using MyShatteredPixelDungeon.scripts.cqrs.run;
using Xunit;

namespace MyShatteredPixelDungeon.Tests.persistence;

public sealed class DungeonSeedTests
{
    // 由仓库桌面发行版 4.0.4 build 937 的 DungeonSeed.formatText/convertFromText/convertToCode 实测。
    [Theory]
    [InlineData("ABCDEFGHI", "ABC-DEF-GHI", 8687205886, "ABC-DEF-GHI")]
    [InlineData("abc-def-ghi", "ABC-DEF-GHI", 8687205886, "ABC-DEF-GHI")]
    [InlineData("ABCDE FGHI", "ABC-DEF-GHI", 8687205886, "ABC-DEF-GHI")]
    [InlineData("abcdefghi", "abcdefghi", 4074933826149, "TNJ-CEN-IOR")]
    [InlineData("AAA-AAA-AAA", "AAA-AAA-AAA", 0, "AAA-AAA-AAA")]
    [InlineData("ZZZ-ZZZ-ZZZ", "ZZZ-ZZZ-ZZZ", 5429503678975, "ZZZ-ZZZ-ZZZ")]
    [InlineData(" 1 2 3 ", " 1 2 3 ", 123, "AAA-AAA-AET")]
    [InlineData("5429503678977", "5429503678977", 1, "AAA-AAA-AAB")]
    [InlineData("龙骑士", "龙骑士", 40512979, "AAA-DKR-ALN")]
    [InlineData("🌊", "🌊", 1773134, "AAA-ADW-WZM")]
    [InlineData("9223372036854775808", "9223372036854775808", 3336975079459, "PZM-FQI-LVV")]
    [InlineData("12345678901234567890", "12345678901234567890", 852059117942, "ECC-FVX-AEG")]
    [InlineData("20260401", "20260401", 20260401, "AAA-BSI-TAF")]
    public void StockTextFormattingAndCode(string input, string display, long seed, string code)
    {
        Assert.Equal(seed, DungeonSeed.Parse(input, out var formatted));
        Assert.Equal(display, formatted);
        Assert.Equal(code, DungeonSeed.Code(seed));
        Assert.True(DungeonSeed.Matches(display, seed));
        Assert.Equal(seed, DungeonSeed.Parse(code, out _));
    }

    [Fact]
    public void MissingSeedsAndFullWidthLegacyValues()
    {
        Assert.Null(DungeonSeed.Parse("", out _));
        Assert.Null(DungeonSeed.Parse("-1", out _));
        Assert.Equal("-9223372036854775808", DungeonSeed.Code(long.MinValue));
        Assert.Equal("9223372036854775807", DungeonSeed.Code(long.MaxValue));
        Assert.False(DungeonSeed.Matches("abc-def-ghi", 8687205886));
        Assert.False(DungeonSeed.Matches("11", 12));
        Assert.False(DungeonSeed.Matches("1\n1", 11));
    }

    [Fact]
    public void NaturalSeedHasNineConsonants()
    {
        foreach (var value in new ulong[] { 0, 1, 20, 21, 1037, ulong.MaxValue })
        {
            var seed = DungeonSeed.Natural(value);
            string code = DungeonSeed.Code(seed);
            Assert.Matches("^[B-DF-HJ-NP-TV-Z]{3}(-[B-DF-HJ-NP-TV-Z]{3}){2}$", code);
            Assert.Equal(seed, DungeonSeed.Parse(code, out _));
        }
    }
}
