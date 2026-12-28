using System.Collections.Immutable;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using System.Text.Json.Serialization;

namespace MyShatteredPixelDungeon.scripts.cqrs.persistence;

[Flags]
public enum PlayerBadges
{
    None = 0, Mage = 1, Rogue = 2, Huntress = 4, Duelist = 8, Cleric = 16, Goo = 32,
    GooChallenge = 64, SecondBoss = 128, FourthBoss = 256, Victory = 512, Starved = 1024,
    Level6 = 2048, Level12 = 4096, Level18 = 8192, Level24 = 16384, Level30 = 32768,
    Sacrificed = 65536,
    All = Sacrificed | Mage | Rogue | Huntress | Duelist | Cleric | Goo | GooChallenge | SecondBoss | FourthBoss | Victory | Starved |
          Level6 | Level12 | Level18 | Level24 | Level30
}

public sealed record RankedItem(string Definition, int Level, int Quantity, int Slot);

public sealed record RankingDetails(int Strength, int EffectiveStrength, long Duration, int Kills, int Food, int Crafted,
    bool PartialTotals, bool PartialGold, PlayerBadges Badges, WarriorState Warrior, ImmutableArray<RankedItem> Items)
{
    // 排行榜是历史装备快照，旧版第七格仍可查阅。
    private const int MaxRecordedSlots = 7;

    internal bool Valid(int level) =>
        Strength > 0 && EffectiveStrength > 0 && Duration >= 0 && Kills >= 0 && Food >= 0 && Crafted >= 0 &&
        (Badges & ~PlayerBadges.All) == 0 && Warrior != null && Warrior.Valid(level) &&
        !Items.IsDefault && Items.Length <= 6 + MaxRecordedSlots &&
        Items.All(i => i != null && ItemCatalog.TryGet(i.Definition, out _) && i.Slot is >= 0 and <= MaxRecordedSlots &&
            i.Quantity >= 0) && Items.Count(i => i.Slot == 0) <= 6 &&
        Items.Where(i => i.Slot != 0).Select(i => i.Slot).Distinct().Count() == Items.Count(i => i.Slot != 0);
}

public sealed record RankingEntry(Guid Id, DateOnly Date, string Hero, int Level, int Depth, long Gold, int Turns,
    long Seed, string? CustomSeed, string Cause, int Progress, int Treasure, int Exploration, int Boss, int Quest, bool Won, RankingDetails? Details = null)
{
    [JsonIgnore] public int Score => (Progress + Treasure + Exploration + Boss + Quest) * (Won ? 2 : 1);

    internal bool Valid() =>
        Id != Guid.Empty && Date != default && Hero is "warrior" or "mage" or "rogue" or "huntress" or "duelist" or "cleric" &&
        Level is >= 1 and <= 1000000 && Depth is >= 1 and <= 26 && Gold >= 0 && Turns >= 0 &&
        run.DungeonSeed.Matches(CustomSeed, Seed) && Cause is { Length: <= 1024 } &&
        Progress is >= 0 and <= 50000 && Treasure is >= 0 and <= 20000 &&
        Exploration is >= 0 and <= 50000 && Boss is >= 0 and <= 50000 && Quest is >= 0 and <= 50000 &&
        (Details == null || Details.Valid(Level));
}

public sealed record PlayerProgress
{
    public const int TableSize = 11;
    public int Version { get; init; } = 1;
    public ulong Pages { get; init; }
    public ulong ReadPages { get; init; }
    public PlayerBadges Badges { get; init; }
    public ImmutableHashSet<string> Discoveries { get; init; } = [];
    public ulong SlainKinds { get; init; }
    public bool EnteredSewers { get; init; }
    public ImmutableArray<RankingEntry> Rankings { get; init; } = [];
    public Guid LastGame { get; init; }
    public int Games { get; init; }
    public int Wins { get; init; }

    public bool Has(PlayerBadges badge) => (Badges & badge) == badge;
    internal bool Valid() =>
        Version == 1 && Pages < 1UL << 53 && (ReadPages & ~Pages) == 0 && (Badges & ~PlayerBadges.All) == 0 &&
        Discoveries is { Count: <= 512 } && Discoveries.All(CatalogDiscovery.Valid) &&
        (SlainKinds & ~RunMilestones.KnownKinds) == 0 &&
        Games >= 0 && Wins >= 0 && Wins <= Games && !Rankings.IsDefault && Rankings.Length <= TableSize &&
        Rankings.All(r => r != null && r.Valid()) && Rankings.DistinctBy(r => r.Id).Count() == Rankings.Length &&
        (Rankings.Length == 0 ? LastGame == Guid.Empty : Rankings.Any(r => r.Id == LastGame));
}
