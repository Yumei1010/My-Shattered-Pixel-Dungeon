namespace MyShatteredPixelDungeon.scripts.presentation;

public enum MessageTone { Normal, Highlight, Warning, Positive, Negative }

public readonly record struct AdventureLine(string Text, MessageTone Tone = MessageTone.Normal, bool NewLine = false);

public static class AdventureLog
{
    // 最新一组不计入旧消息的行数预算。只移除整个旧组，保留单条长文本。
    public static IReadOnlyList<AdventureLine> Compose(IEnumerable<AdventureLine> messages, Func<string, int> measure,
        int budget = 5)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(budget);
        List<AdventureLine> groups = [];
        List<int> heights = [];
        int used = 0;
        foreach (var message in messages)
        {
            if (string.IsNullOrWhiteSpace(message.Text)) continue;
            if (!message.NewLine && groups.Count > 0 && groups[^1].Tone == message.Tone && heights[^1] < budget)
            {
                var combined = groups[^1].Text + " " + message.Text;
                groups[^1] = groups[^1] with { Text = combined };
                heights[^1] = measure(combined);
                continue;
            }
            if (groups.Count != 0) used += heights[^1];
            groups.Add(message);
            heights.Add(measure(message.Text));
            while (used > budget)
            {
                used -= heights[0];
                heights.RemoveAt(0);
                groups.RemoveAt(0);
            }
        }
        return groups;
    }
}
