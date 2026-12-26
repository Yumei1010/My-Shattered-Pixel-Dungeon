using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace MyShatteredPixelDungeon.scripts.cqrs.persistence;

[Flags]
public enum PlayerBadges
{
    None = 0, Mage = 1, Rogue = 2, Huntress = 4, Duelist = 8, Cleric = 16, Goo = 32,
    GooChallenge = 64, SecondBoss = 128, FourthBoss = 256, Victory = 512,
    All = Mage | Rogue | Huntress | Duelist | Cleric | Goo | GooChallenge | SecondBoss | FourthBoss | Victory
}

public sealed record RankingEntry(Guid Id, DateOnly Date, string Hero, int Level, int Depth, long Gold, int Turns,
    long Seed, string? CustomSeed, string Cause, int Progress, int Treasure, int Exploration, int Boss, int Quest, bool Won)
{
    [JsonIgnore] public int Score => (Progress + Treasure + Exploration + Boss + Quest) * (Won ? 2 : 1);

    internal bool Valid() =>
        Id != Guid.Empty && Date != default && Hero is "warrior" or "mage" or "rogue" or "huntress" or "duelist" or "cleric" &&
        Level is >= 1 and <= 1000000 && Depth is >= 1 and <= 26 && Gold >= 0 && Turns >= 0 &&
        run.DungeonSeed.Matches(CustomSeed, Seed) && Cause is { Length: <= 1024 } &&
        Progress is >= 0 and <= 50000 && Treasure is >= 0 and <= 20000 &&
        Exploration is >= 0 and <= 50000 && Boss is >= 0 and <= 50000 && Quest is >= 0 and <= 50000;
}

public sealed record PlayerProgress
{
    public const int TableSize = 11;
    public int Version { get; init; } = 1;
    public ulong Pages { get; init; }
    public ulong ReadPages { get; init; }
    public PlayerBadges Badges { get; init; }
    public ImmutableArray<RankingEntry> Rankings { get; init; } = [];
    public Guid LastGame { get; init; }
    public int Games { get; init; }
    public int Wins { get; init; }

    public bool Has(PlayerBadges badge) => (Badges & badge) == badge;
    internal bool Valid() =>
        Version == 1 && Pages < 1UL << 53 && (ReadPages & ~Pages) == 0 && (Badges & ~PlayerBadges.All) == 0 &&
        Games >= 0 && Wins >= 0 && Wins <= Games && !Rankings.IsDefault && Rankings.Length <= TableSize &&
        Rankings.All(r => r != null && r.Valid()) && Rankings.DistinctBy(r => r.Id).Count() == Rankings.Length &&
        (Rankings.Length == 0 ? LastGame == Guid.Empty : Rankings.Any(r => r.Id == LastGame));
}
