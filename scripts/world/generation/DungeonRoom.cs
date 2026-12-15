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
    public static DungeonRoom FromSize(int id, DungeonRoomKind kind, int left, int top, int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 3);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 3);
        return new(id, kind, left, top, checked(left + (width - 1)), checked(top + (height - 1)));
    }

    public int Width => Right - Left + 1;
    public int Height => Bottom - Top + 1;
    public int InnerLeft => Left + 1;
    public int InnerTop => Top + 1;
    public int InnerRight => Right - 1;
    public int InnerBottom => Bottom - 1;
    public GridPoint Center => new(Left + (Right - Left) / 2, Top + (Bottom - Top) / 2);

    // 布局阶段允许共享墙线。旧生成器的 Overlaps 仍用于保留房间间距。
    public bool IntersectsArea(DungeonRoom other) =>
        Left < other.Right && Right > other.Left && Top < other.Bottom && Bottom > other.Top;

    public bool TrySharedWall(DungeonRoom other, out SharedWall wall)
    {
        wall = default;
        if (Right == other.Left || Left == other.Right)
        {
            var start = Math.Max(Top, other.Top);
            var end = Math.Min(Bottom, other.Bottom);
            if ((long)end - start < 2) return false;
            wall = new(Right == other.Left ? RoomSide.Right : RoomSide.Left,
                Math.Max(Left, other.Left), start + 1, end - 1);
            return true;
        }
        if (Bottom == other.Top || Top == other.Bottom)
        {
            var start = Math.Max(Left, other.Left);
            var end = Math.Min(Right, other.Right);
            if ((long)end - start < 2) return false;
            wall = new(Bottom == other.Top ? RoomSide.Bottom : RoomSide.Top,
                Math.Max(Top, other.Top), start + 1, end - 1);
            return true;
        }
        return false;
    }

    public bool ContainsInterior(int x, int y) =>
        x >= InnerLeft && x <= InnerRight && y >= InnerTop && y <= InnerBottom;

    public bool Overlaps(DungeonRoom other, int padding = 0) =>
        Left - padding <= other.Right &&
        Right + padding >= other.Left &&
        Top - padding <= other.Bottom &&
        Bottom + padding >= other.Top;
}

public enum RoomSide { Left, Top, Right, Bottom }

// First 和 Last 是去掉双方角点后的闭区间。
public readonly record struct SharedWall(RoomSide Side, int FixedAxis, int First, int Last)
{
    public int Count => Last - First + 1;

    public GridPoint Candidate(int index)
    {
        if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
        return Side is RoomSide.Left or RoomSide.Right
            ? new(FixedAxis, First + index)
            : new(First + index, FixedAxis);
    }

    public bool Contains(GridPoint point) => Side is RoomSide.Left or RoomSide.Right
        ? point.X == FixedAxis && point.Y >= First && point.Y <= Last
        : point.Y == FixedAxis && point.X >= First && point.X <= Last;
}
