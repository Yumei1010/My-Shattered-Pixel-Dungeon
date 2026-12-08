using System.Globalization;

namespace MyShatteredPixelDungeon.scripts.model.simulation;

public readonly record struct ActionId(long Value) : IComparable<ActionId>
{
    public bool IsValid => Value > 0;

    public static ActionId Create(long value)
    {
        if (value <= 0)
            throw new ArgumentOutOfRangeException(nameof(value), value, "ActionId must be a positive 64-bit integer.");

        return new ActionId(value);
    }

    public int CompareTo(ActionId other) => Value.CompareTo(other.Value);

    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);
}
