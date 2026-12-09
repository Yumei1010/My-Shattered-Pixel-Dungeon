namespace MyShatteredPixelDungeon.scripts.model.random;

/// <summary>
/// 独立于规则随机状态的非规则音画变化随机源（不进入存档，不触碰 RandomModel / RuleRandomContext）。
/// </summary>
public sealed class CosmeticRandomProvider
{
    private readonly System.Random _random;

    public CosmeticRandomProvider()
    {
        _random = new System.Random();
    }

    public CosmeticRandomProvider(int seed)
    {
        _random = new System.Random(seed);
    }

    public float NextFloat() => _random.NextSingle();

    public float NextRange(float min, float max)
    {
        if (!float.IsFinite(min) || !float.IsFinite(max) || max < min)
            throw new ArgumentOutOfRangeException(nameof(max), max, "Cosmetic range requires finite min <= max.");

        return min + _random.NextSingle() * (max - min);
    }

    public int NextInt(int exclusiveMax)
    {
        if (exclusiveMax <= 0)
            return 0;

        return _random.Next(exclusiveMax);
    }
}
