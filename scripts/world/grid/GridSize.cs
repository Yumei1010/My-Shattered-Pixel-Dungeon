namespace MyShatteredPixelDungeon.scripts.world.grid;

public readonly record struct GridSize
{
    public int Width { get; }
    public int Height { get; }
    public int Length { get; }

    public GridSize(int width, int height)
    {
        if (width <= 0)
            throw new ArgumentOutOfRangeException(nameof(width), width, "Grid width must be positive.");
        if (height <= 0)
            throw new ArgumentOutOfRangeException(nameof(height), height, "Grid height must be positive.");

        Width = width;
        Height = height;
        Length = checked(width * height);
    }

    public bool IsValid => Width > 0 && Height > 0 && Length > 0;

    public bool ContainsPoint(int x, int y) =>
        IsValid && (uint)x < (uint)Width && (uint)y < (uint)Height;

    public bool ContainsPoint(GridPoint point) => ContainsPoint(point.X, point.Y);

    public bool ContainsCell(int cell) => IsValid && (uint)cell < (uint)Length;

    public bool IsInterior(int x, int y) =>
        IsValid && Width >= 3 && Height >= 3 && x > 0 && x < Width - 1 && y > 0 && y < Height - 1;

    public bool IsInterior(GridPoint point) => IsInterior(point.X, point.Y);

    public bool IsInteriorCell(int cell)
    {
        if (!ContainsCell(cell))
            return false;

        var point = CellToPoint(cell);
        return IsInterior(point.X, point.Y);
    }

    public GridPoint CellToPoint(int cell)
    {
        if (!ContainsCell(cell))
            throw new ArgumentOutOfRangeException(nameof(cell), cell, $"Cell index must be in [0, {Length - 1}].");

        return new GridPoint(cell % Width, cell / Width);
    }

    public int PointToCell(int x, int y)
    {
        if (!ContainsPoint(x, y))
            throw new ArgumentOutOfRangeException(nameof(x), $"Point ({x}, {y}) is outside grid size {Width}x{Height}.");

        return x + y * Width;
    }

    public int PointToCell(GridPoint point) => PointToCell(point.X, point.Y);

    public int ChebyshevDistance(int cellA, int cellB)
    {
        var a = CellToPoint(cellA);
        var b = CellToPoint(cellB);
        return Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));
    }

    public int EuclideanDistanceSquared(int cellA, int cellB)
    {
        var a = CellToPoint(cellA);
        var b = CellToPoint(cellB);
        var dx = a.X - b.X;
        var dy = a.Y - b.Y;
        return checked(dx * dx + dy * dy);
    }

    public float EuclideanDistance(int cellA, int cellB) =>
        MathF.Sqrt(EuclideanDistanceSquared(cellA, cellB));

    public bool AreAdjacent(int cellA, int cellB) => ChebyshevDistance(cellA, cellB) == 1;

    public override string ToString() => $"{Width}x{Height}";
}
