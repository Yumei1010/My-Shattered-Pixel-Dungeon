namespace MyShatteredPixelDungeon.scripts.cqrs.run;

public readonly record struct RequestId(Guid Value)
{
    public bool IsValid => Value != Guid.Empty;

    public static RequestId NewId() => new(Guid.NewGuid());

    public static RequestId Create(Guid value)
    {
        if (value == Guid.Empty)
            throw new ArgumentException("RequestId must not be empty.", nameof(value));

        return new RequestId(value);
    }

    public override string ToString() => Value.ToString("N");
}
