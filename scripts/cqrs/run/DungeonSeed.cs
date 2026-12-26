using System.Globalization;

namespace MyShatteredPixelDungeon.scripts.cqrs.run;

// SPD 4.0.3, DungeonSeed、HeroSelectScene。自定义文本以 UTF-16 码元计算。
public static class DungeonSeed
{
    public const long Count = 5_429_503_678_976L;
    public const int MaxTextLength = 20;

    public static string Code(long seed)
    {
        // 早期项目局允许完整的 Int64，取模会展示另一个地牢的种子码。
        if (seed is < 0 or >= Count) return seed.ToString(CultureInfo.InvariantCulture);
        Span<char> code = stackalloc char[11];
        for (int i = 10; i >= 0; i--)
        {
            if (i is 3 or 7) code[i] = '-';
            else
            {
                code[i] = (char)('A' + seed % 26);
                seed /= 26;
            }
        }
        return new string(code);
    }

    public static long Natural(ulong value)
    {
        const string alphabet = "BCDFGHJKLMNPQRSTVWXYZ";
        long seed = 0;
        for (int i = 0; i < 9; i++)
        {
            seed = seed * 26 + (alphabet[(int)(value % 21)] - 'A');
            value /= 21;
        }
        return seed;
    }

    private static bool Space(char c) => c is ' ' or (>= '\t' and <= '\r');

    public static long? Parse(string text, out string display)
    {
        display = text;
        if (text.Length == 0) return null;
        var compact = string.Concat(text.Where(c => !Space(c)));
        var letters = compact.Replace("-", "");
        if (text.Length == 11 && text[3] == '-' && text[7] == '-') letters = letters.ToUpperInvariant();
        if (letters.Length == 9 && letters.All(char.IsAsciiLetterUpper))
        {
            long code = 0;
            foreach (var letter in letters) code = code * 26 + (letter - 'A');
            display = Code(code);
            return code;
        }

        if (long.TryParse(compact, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long number))
        {
            long seed = number % Count;
            if (seed != -1) return seed;
            display = string.Empty;
            return null;
        }

        long hash = 0;
        foreach (var c in text) hash = unchecked(hash * 31 + c);
        if (hash < 0) hash += long.MaxValue;
        return hash % Count;
    }

    public static bool Matches(string? text, long seed) => text == null ||
        text.Length is > 0 and <= MaxTextLength && !text.Any(char.IsControl)
        && Parse(text, out var canonical) == seed && canonical == text;
}
