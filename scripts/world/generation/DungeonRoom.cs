using MyShatteredPixelDungeon.scripts.world.grid;

namespace MyShatteredPixelDungeon.scripts.world.generation;

/// <summary>
/// 房间外包围矩形（含 1 格边界墙；内部可走区域为 [Left+1..Right-1, Top+1..Bottom-1]）。
/// </summary>
public readonly record struct DungeonRoom(
    int Id,
    DungeonRoomKind Kind,
    int Left,
    int Top,
    int Right,
    int Bottom)
{
    public int Width => Right - Left + 1;
    public int Height => Bottom - Top + 1;
    public int InnerLeft => Left + 1;
    public int InnerTop => Top + 1;
    public int InnerRight => Right - 1;
    public int InnerBottom => Bottom - 1;
    public GridPoint Center => new((Left + Right) / 2, (Top + Bottom) / 2);

    public bool ContainsInterior(int x, int y) =>
        x >= InnerLeft && x <= InnerRight && y >= InnerTop && y <= InnerBottom;

    public bool Overlaps(DungeonRoom other, int padding = 0) =>
        Left - padding <= other.Right &&
        Right + padding >= other.Left &&
        Top - padding <= other.Bottom &&
        Bottom + padding >= other.Top;
}
