// GPL-3.0-or-later. Shattered Pixel Dungeon 4.0.3 (0fbf411d), levels/Patch and rooms/standard/PatchRoom.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.world.generation;

internal static class TerrainPatch
{
    public static bool[] Create(int width, int height, float fill, int passes, IRandomStream random)
    {
        int length = checked(width * height);
        var cells = new bool[length];
        var buffer = new bool[length];
        int delta = -(int)MathF.Floor(length * fill + 0.5f);
        float initial = passes == 0 ? fill : fill + (0.5f - fill) * 0.5f;
        for (int i = 0; i < length; i++)
        {
            cells[i] = random.NextFloat() < initial;
            if (cells[i]) delta++;
        }

        for (int step = 0; step < passes; step++)
        {
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                int votes = 0;
                for (int v = Math.Max(0, y - 1); v <= Math.Min(height - 1, y + 1); v++)
                for (int u = Math.Max(0, x - 1); u <= Math.Min(width - 1, x + 1); u++)
                    votes += cells[v * width + u] ? 1 : -1;
                int i = y * width + x;
                buffer[i] = votes >= 0;
                if (buffer[i] != cells[i]) delta += buffer[i] ? 1 : -1;
            }
            (cells, buffer) = (buffer, cells);
        }

        if (width <= 2 || height <= 2) return cells;
        bool grow = delta < 0;
        int stalled = 0;
        while (delta != 0)
        {
            int center, draws = 0;
            do
            {
                center = random.NextInt(1, width - 1) + random.NextInt(1, height - 1) * width;
                draws++;
            } while (cells[center] != grow && draws * 10 < length);
            int previous = delta;
            for (int y = -1; y <= 1 && delta != 0; y++)
            for (int x = -1; x <= 1 && delta != 0; x++)
            {
                int cell = center + y * width + x;
                if (cells[cell] == grow) continue;
                cells[cell] = grow;
                delta += grow ? 1 : -1;
            }
            if (previous != delta) stalled = 0;
            else if (++stalled > length * 16) throw new InvalidOperationException("Terrain patch fill stalled.");
        }
        return cells;
    }

    public static bool[] Connected(DungeonRoom room, GridPoint[] doors, IRandomStream random)
    {
        int w = room.Width - 2, h = room.Height - 2;
        float fill = 0.20f + Math.Min(room.Width * room.Height, 100) / 1024f;
        for (int attempt = 1; attempt <= 4096; attempt++)
        {
            var mask = Create(w, h, fill, 1, random);
            // 房间中心先抽样，随后由最后一个门内格覆盖搜索起点。
            if (room.Width % 2 == 0) random.NextInt(2);
            if (room.Height % 2 == 0) random.NextInt(2);
            int origin = 0;
            foreach (var door in doors)
            {
                int dx = door.X == room.Left ? 1 : door.X == room.Right ? -1 : 0;
                int dy = door.Y == room.Top ? 1 : door.Y == room.Bottom ? -1 : 0;
                origin = door.X + dx - room.InnerLeft + (door.Y + dy - room.InnerTop) * w;
                mask[origin] = mask[origin + dy * w + dx] = false;
            }
            if (AllOpenConnected(mask, w, h, origin))
            {
                for (int i = 0; i < mask.Length - w; i++)
                {
                    if (!mask[i] || mask[i + w]) continue;
                    if (i % w > 0 && !mask[i - 1]) mask[i + w - 1] = false;
                    if (i % w < w - 1 && !mask[i + 1]) mask[i + w + 1] = false;
                }
                return mask;
            }
            if (attempt % 101 == 0) fill = Math.Max(0, fill - 0.01f);
        }
        throw new InvalidOperationException("Unable to connect room patch.");
    }

    private static bool AllOpenConnected(bool[] blocked, int width, int height, int start)
    {
        var seen = (bool[])blocked.Clone();
        var queue = new Queue<int>();
        seen[start] = true;
        queue.Enqueue(start);
        while (queue.TryDequeue(out var cell))
        {
            int x = cell % width, y = cell / width;
            for (int v = Math.Max(0, y - 1); v <= Math.Min(height - 1, y + 1); v++)
            for (int u = Math.Max(0, x - 1); u <= Math.Min(width - 1, x + 1); u++)
            {
                int n = v * width + u;
                if (seen[n]) continue;
                seen[n] = true;
                queue.Enqueue(n);
            }
        }
        return !seen.Contains(false);
    }
}
