namespace MyShatteredPixelDungeon.scripts.model.run;

public readonly record struct RunId(Guid Value)
{
    public bool IsValid => Value != Guid.Empty;

    public static RunId NewId() => new(Guid.NewGuid());

    public static RunId Create(Guid value)
    {
        if (value == Guid.Empty)
            throw new ArgumentException("RunId must not be empty.", nameof(value));

        return new RunId(value);
    }

    public override string ToString() => Value.ToString("N");
}
