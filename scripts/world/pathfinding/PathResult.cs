using System.Collections.Immutable;

namespace MyShatteredPixelDungeon.scripts.world.pathfinding;

public sealed record PathResult(PathStatus Status, ImmutableArray<int> Steps)
{
    public static PathResult AlreadyAtTarget { get; } = new(PathStatus.AlreadyAtTarget, ImmutableArray<int>.Empty);
    public static PathResult Unreachable { get; } = new(PathStatus.Unreachable, ImmutableArray<int>.Empty);

    public static PathResult Found(ImmutableArray<int> steps)
    {
        if (steps.IsDefaultOrEmpty)
            throw new ArgumentException("A Found PathResult must contain at least one step.", nameof(steps));

        return new PathResult(PathStatus.Found, steps);
    }

    public bool Equals(PathResult? other)
    {
        if (ReferenceEquals(this, other))
            return true;
        if (other is null || Status != other.Status || Steps.IsDefault != other.Steps.IsDefault)
            return false;
        if (Steps.IsDefault)
            return true;
        return Steps.AsSpan().SequenceEqual(other.Steps.AsSpan());
    }

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Status);
        hash.Add(Steps.IsDefault);
        if (!Steps.IsDefault)
        {
            foreach (var step in Steps)
                hash.Add(step);
        }
        return hash.ToHashCode();
    }
}
