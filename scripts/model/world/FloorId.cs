namespace MyShatteredPixelDungeon.scripts.model.world;

public readonly record struct FloorId(int Depth, int Branch) : IComparable<FloorId>
{
    public bool IsValid => Depth >= 1 && Branch >= 0;

    public static FloorId Create(int depth, int branch = 0)
    {
        if (depth < 1)
            throw new ArgumentOutOfRangeException(nameof(depth), depth, "Floor depth must be at least 1.");
        if (branch < 0)
            throw new ArgumentOutOfRangeException(nameof(branch), branch, "Floor branch must be non-negative.");

        return new FloorId(depth, branch);
    }

    public int CompareTo(FloorId other)
    {
        var depthCompare = Depth.CompareTo(other.Depth);
        return depthCompare != 0 ? depthCompare : Branch.CompareTo(other.Branch);
    }

    public override string ToString() => $"{Depth}:{Branch}";
}
