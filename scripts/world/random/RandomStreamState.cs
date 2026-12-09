namespace MyShatteredPixelDungeon.scripts.world.random;

public sealed record RandomStreamState(
    string AlgorithmId,
    string State48Hex,
    string AdvanceCountHex);
