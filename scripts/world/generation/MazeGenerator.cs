// GPL-3.0-or-later. Shattered Pixel Dungeon 4.0.3 (0fbf411d), levels/features/Maze.java.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.random;
using MyShatteredPixelDungeon.scripts.world.pathfinding;

namespace MyShatteredPixelDungeon.scripts.world.generation;

/// <summary>
/// 迷宫连接房与秘密迷宫共用的墙体生成规则。
/// </summary>
public static class MazeGenerator
{
    public const bool Empty = false;
    public const bool Filled = true;

    public static bool[,] GenerateConnection(DungeonRoom room, ReadOnlySpan<GridPoint> doors, IRandomStream rng)
    {
        int w = room.Width, h = room.Height;
        bool requireCenter = Math.Min(w, h) is >= 5 and <= 7;
        for (int attempt = 0; attempt < 256; attempt++)
        {
            var maze = Generate(room, doors, rng);
            if (!requireCenter || maze[w / 2, h / 2]) return maze;
        }
        throw new InvalidOperationException($"Maze connection failed to fill its center ({w}x{h}).");
    }

    // 只在房间局部求距离，距离相同时按行优先取首格。
    public static GridPoint FarthestCell(bool[,] maze, GridPoint entrance)
    {
        ArgumentNullException.ThrowIfNull(maze);
        var size = new GridSize(maze.GetLength(0), maze.GetLength(1));
        var open = new bool[size.Length];
        for (int y = 0; y < size.Height; y++)
        for (int x = 0; x < size.Width; x++)
            open[x + y * size.Width] = !maze[x, y];
        int start = size.PointToCell(entrance);
        if (!open[start]) throw new ArgumentException("Maze entrance must be open.", nameof(entrance));
        var distances = new GridPathfinder().BuildDistanceMap(size, start, open);
        int best = start;
        for (int i = 0; i < distances.Length; i++)
            if (distances[i] != GridPathfinder.UnreachableDistance && distances[i] > distances[best]) best = i;
        return size.CellToPoint(best);
    }

    public static bool[,] Generate(DungeonRoom room, ReadOnlySpan<GridPoint> doors, IRandomStream rng, bool allowDiagonals = false)
    {
        ArgumentNullException.ThrowIfNull(rng);
        var maze = new bool[room.Width, room.Height];
        int w = room.Width;
        int h = room.Height;

        for (int x = 0; x < w; x++)
        for (int y = 0; y < h; y++)
        {
            if (x == 0 || x == w - 1 || y == 0 || y == h - 1)
                maze[x, y] = Filled;
        }

        foreach (var door in doors)
        {
            int dx = door.X - room.Left;
            int dy = door.Y - room.Top;
            if (dx >= 0 && dx < w && dy >= 0 && dy < h)
                maze[dx, dy] = Empty;
        }

        return Generate(maze, rng, allowDiagonals);
    }

    public static bool[,] Generate(bool[,] maze, IRandomStream rng, bool allowDiagonals = false)
    {
        ArgumentNullException.ThrowIfNull(maze);
        ArgumentNullException.ThrowIfNull(rng);
        int w = maze.GetLength(0);
        int h = maze.GetLength(1);

        if (w < 3 || h < 3)
            throw new ArgumentException("A maze needs an interior.", nameof(maze));
        if (!maze.Cast<bool>().Any(filled => filled))
            throw new ArgumentException("A maze needs a starting wall.", nameof(maze));

        int fails = 0;
        while (fails < 2500)
        {
            int x, y;
            do
            {
                x = rng.NextInt(w);
                y = rng.NextInt(h);
            } while (!maze[x, y]);

            if (!TryDecideDirection(maze, w, h, x, y, rng, allowDiagonals, out int dx, out int dy))
            {
                fails++;
            }
            else
            {
                fails = 0;
                int moves = 0;
                do
                {
                    x += dx;
                    y += dy;
                    maze[x, y] = Filled;
                    moves++;
                } while (rng.NextInt(moves) == 0 && CheckValidMove(maze, w, h, x, y, dx, dy, allowDiagonals));
            }
        }

        return maze;
    }

    private static bool TryDecideDirection(
        bool[,] maze,
        int w,
        int h,
        int x,
        int y,
        IRandomStream rng,
        bool allowDiagonals,
        out int dx,
        out int dy)
    {
        if (rng.NextInt(4) == 0 && CheckValidMove(maze, w, h, x, y, 0, -1, allowDiagonals))
        {
            dx = 0; dy = -1; return true;
        }
        if (rng.NextInt(3) == 0 && CheckValidMove(maze, w, h, x, y, 1, 0, allowDiagonals))
        {
            dx = 1; dy = 0; return true;
        }
        if (rng.NextInt(2) == 0 && CheckValidMove(maze, w, h, x, y, 0, 1, allowDiagonals))
        {
            dx = 0; dy = 1; return true;
        }
        if (CheckValidMove(maze, w, h, x, y, -1, 0, allowDiagonals))
        {
            dx = -1; dy = 0; return true;
        }

        dx = 0; dy = 0;
        return false;
    }

    private static bool CheckValidMove(
        bool[,] maze,
        int w,
        int h,
        int x,
        int y,
        int dx,
        int dy,
        bool allowDiagonals)
    {
        int sideX = 1 - Math.Abs(dx);
        int sideY = 1 - Math.Abs(dy);

        x += dx;
        y += dy;
        if (x <= 0 || x >= w - 1 || y <= 0 || y >= h - 1)
            return false;
        if (maze[x, y] || maze[x + sideX, y + sideY] || maze[x - sideX, y - sideY])
            return false;

        x += dx;
        y += dy;
        if (x <= 0 || x >= w - 1 || y <= 0 || y >= h - 1)
            return false;
        if (maze[x, y])
            return false;
        if (!allowDiagonals && (maze[x + sideX, y + sideY] || maze[x - sideX, y - sideY]))
            return false;

        return true;
    }
}
