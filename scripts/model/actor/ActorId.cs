using System.Globalization;

namespace MyShatteredPixelDungeon.scripts.model.actor;

public readonly record struct ActorId(int Value) : IComparable<ActorId>
{
    public bool IsValid => Value > 0;

    public static ActorId Create(int value)
    {
        if (value <= 0)
            throw new ArgumentOutOfRangeException(nameof(value), value, "ActorId must be a positive integer.");

        return new ActorId(value);
    }

    public int CompareTo(ActorId other) => Value.CompareTo(other.Value);

    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);
}
