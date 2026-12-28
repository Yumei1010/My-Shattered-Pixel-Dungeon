// SPD 4.0.3 (0fbf411d), ui/KeyDisplay.java and ui/MenuPane.java. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya, Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.world;
using MyShatteredPixelDungeon.scripts.world.items;

namespace MyShatteredPixelDungeon.scripts.presentation;

public static class HudKeyDisplay
{
    public const int Capacity = 6;

    // menu_button.png 从左到右是遗留提示、磨损、水晶、金、铁。只压缩显示，手册仍保留全部数量。
    public static int Fill(FloorId floor, ReadOnlySpan<JournalKey> keys, Span<int> slots)
    {
        Span<int> counts = stackalloc int[5];
        counts.Clear();
        foreach (var key in keys)
        {
            if (key.Count <= 0) continue;
            if (key.Depth < floor.Depth) counts[0] = 1;
            if (key.Depth != floor.Depth || floor.Branch != 0) continue;
            int index = key.Kind switch
            {
                KeyKind.Worn => 1, KeyKind.Crystal => 2, KeyKind.Golden => 3, KeyKind.Iron => 4,
                _ => throw new ArgumentOutOfRangeException(nameof(keys))
            };
            counts[index] = Math.Min(Capacity, counts[index] + Math.Min(key.Count, Capacity));
        }

        int total = 0;
        foreach (int count in counts) total += count;
        while (total > Capacity)
        {
            int most = 1;
            for (int i = 2; i < counts.Length; i++)
                if (counts[i] >= counts[most]) most = i;
            counts[most]--;
            total--;
        }
        int written = 0;
        for (int i = 0; i < counts.Length; i++)
        {
            slots.Slice(written, counts[i]).Fill(i);
            written += counts[i];
        }
        return written;
    }
}
