namespace MyShatteredPixelDungeon.scripts.world.random;

public interface IRandomStream
{
    int NextInt();
    int NextInt(int exclusiveMax);
    int NextInt(int min, int exclusiveMax);
    int IntRange(int min, int inclusiveMax);
    int NormalIntRange(int min, int inclusiveMax);
    long NextLong();
    float NextFloat();
    float NextFloat(float max);
    float NextFloat(float min, float max);
    float NormalFloat(float min, float max);
}
