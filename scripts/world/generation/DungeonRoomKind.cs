namespace MyShatteredPixelDungeon.scripts.world.generation;

public enum DungeonRoomKind
{
    Entrance = 0,
    Exit = 1,
    Standard = 2,
    WaterPool = 3,
    Overgrown = 4,
    SecretCache = 5,
    BossArena = 6,
    Tunnel = 7,
    Bridge = 8,
    Walkway = 9,
    RingTunnel = 10,
    RingBridge = 11,
    Special = 12,
    Secret = 13,
    MazeTunnel = 14
}

public enum MobKind
{
    Rat = 0,
    Snake = 1,
    Gnoll = 2,
    Crab = 3,
    Swarm = 4,
    Goo = 5,
    Piranha = 6,
    Mimic = 7,
    Wraith = 8,
    Statue = 9,
    RatKing = 10,
    MirrorImage = 11,
    Sheep = 12,
    Bee = 13,
    EarthGuardian, Ward, Lotus, GoldenMimic, GhostHero, NewbornFireElemental, Slime, Thief, SadGhost, Sentry,
    FetidRat, GnollTrickster, GreatCrab
}

public enum GroundItemKind
{
    Gold = 0,
    Dewdrop = 1,
    HealingPotion = 2,
    Ration = 3,
    StrengthPotion = 4,
    UpgradeScroll = 5,
    IdentifyScroll = 6,
    Equipment = 7
}
