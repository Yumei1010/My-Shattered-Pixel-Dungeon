using System.Collections.Immutable;

namespace MyShatteredPixelDungeon.scripts.world.random;

public sealed record RandomStackState(
    int SchemaVersion,
    string RootSeedHex,
    ImmutableArray<RandomStreamState> Frames)
{
    public bool Equals(RandomStackState? other)
    {
        if (ReferenceEquals(this, other))
            return true;
        if (other is null)
            return false;

        if (SchemaVersion != other.SchemaVersion
            || !string.Equals(RootSeedHex, other.RootSeedHex, StringComparison.Ordinal)
            || Frames.IsDefault != other.Frames.IsDefault)
        {
            return false;
        }

        if (Frames.IsDefault)
            return true;

        return Frames.AsSpan().SequenceEqual(other.Frames.AsSpan());
    }

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(SchemaVersion);
        hash.Add(RootSeedHex, StringComparer.Ordinal);
        hash.Add(Frames.IsDefault);
        if (!Frames.IsDefault)
        {
            foreach (var frame in Frames)
                hash.Add(frame);
        }

        return hash.ToHashCode();
    }
}
