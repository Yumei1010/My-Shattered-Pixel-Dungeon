using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.world;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.visibility;

namespace MyShatteredPixelDungeon.scripts.model.dungeon;

public enum MobAiState
{
    Sleeping = 0,
    Wandering = 1,
    Hunting = 2
}

public sealed record HeroClassProfile(
    string Id,
    string NameZh,
    string WeaponNameZh,
    int WeaponMin,
    int WeaponMax,
    int ArmorDrMax);

public static class HeroClassProfiles
{
    public static HeroClassProfile GetOrDefault(string? heroClassId) => (heroClassId ?? "warrior").ToLowerInvariant() switch
    {
        "mage" => new("mage", "法师", "法师魔杖", 1, 7, 2),
        "rogue" => new("rogue", "盗贼", "匕首", 1, 8, 2),
        "huntress" => new("huntress", "女猎手", "灵能手套", 1, 6, 2),
        "duelist" => new("duelist", "决斗家", "细剑", 1, 8, 2),
        "cleric" => new("cleric", "牧师", "木杖", 1, 7, 2),
        _ => new("warrior", "战士", "破旧的短剑", 1, 8, 2)
    };
}

public sealed class HeroState
{
    public required ActorId ActorId { get; init; }
    public required string HeroClassId { get; init; }
    public required string NameZh { get; init; }
    public int Cell { get; set; }
    public bool FacingLeft { get; set; }
    public bool JustMovedThroughDoor { get; set; }
    public int Hp { get; set; } = 20;
    public int MaxHp { get; set; } = 20;
    public int Level { get; set; } = 1;
    public int Exp { get; set; }
    public int Strength { get; set; } = 10;
    public int AttackSkill { get; set; } = 10;
    public int DefenseSkill { get; set; } = 5;
    public int Gold { get; set; }
    public int ArmorTier { get; set; } = 1;
    public required string WeaponNameZh { get; set; }
    public int WeaponMin { get; set; } = 1;
    public int WeaponMax { get; set; } = 8;
    public int ArmorDrMax { get; set; } = 2;
    public int DewCharges { get; set; } = 3;
    public int MaxDewCharges { get; set; } = 20;
    public int HealingPotions { get; set; } = 1;
    public int Rations { get; set; } = 1;
    public int RegenCounter { get; set; }
    public bool IsAlive => Hp > 0;
}

public sealed class MobState
{
    public required ActorId ActorId { get; init; }
    public required MobKind Kind { get; init; }
    public required string NameZh { get; init; }
    public int Cell { get; set; }
    public bool FacingLeft { get; set; }
    public int Hp { get; set; }
    public int MaxHp { get; set; }
    public int AttackSkill { get; set; }
    public int DefenseSkill { get; set; }
    public int DamageMin { get; set; }
    public int DamageMax { get; set; }
    public int DrMax { get; set; }
    public int ExpReward { get; set; }
    public int MaxExpLevel { get; set; }
    public MobAiState AiState { get; set; } = MobAiState.Sleeping;
    public int TargetCell { get; set; } = -1;
    public bool SawHeroLastTurn { get; set; }
    public bool IsAlive => Hp > 0;

    public static MobState Create(ActorId actorId, MobKind kind, int cell) => kind switch
    {
        // 原版 Snake.java：HP=4, defenseSkill=25, attackSkill=10, dmg=1..4, EXP=2, maxLvl=7
        MobKind.Snake => new()
        {
            ActorId = actorId,
            Kind = kind,
            NameZh = "下水道蛇",
            Cell = cell,
            Hp = 4,
            MaxHp = 4,
            AttackSkill = 10,
            DefenseSkill = 25,
            DamageMin = 1,
            DamageMax = 4,
            DrMax = 0,
            ExpReward = 2,
            MaxExpLevel = 7
        },
        // 原版 Gnoll.java：HP=12, defenseSkill=4, attackSkill=10, dmg=1..6, dr=0..2, EXP=2, maxLvl=8
        MobKind.Gnoll => new()
        {
            ActorId = actorId,
            Kind = kind,
            NameZh = "豺狼侦察兵",
            Cell = cell,
            Hp = 12,
            MaxHp = 12,
            AttackSkill = 10,
            DefenseSkill = 4,
            DamageMin = 1,
            DamageMax = 6,
            DrMax = 2,
            ExpReward = 2,
            MaxExpLevel = 8
        },
        // 原版 Rat.java：HP=8, defenseSkill=2, attackSkill=8, dmg=1..4, dr=0..1, EXP=1, maxLvl=5
        _ => new()
        {
            ActorId = actorId,
            Kind = MobKind.Rat,
            NameZh = "巨鼠",
            Cell = cell,
            Hp = 8,
            MaxHp = 8,
            AttackSkill = 8,
            DefenseSkill = 2,
            DamageMin = 1,
            DamageMax = 4,
            DrMax = 1,
            ExpReward = 1,
            MaxExpLevel = 5
        }
    };
}

public sealed class GroundItemState
{
    public required int ItemId { get; init; }
    public required GroundItemKind Kind { get; init; }
    public required int Quantity { get; set; }
    public required int Cell { get; set; }
}

public sealed class FloorRuntimeState
{
    public required FloorId FloorId { get; init; }
    public required int Depth { get; init; }
    public required long FloorSeed { get; init; }
    public required GridSize Size { get; init; }
    public required TerrainType[] Terrain { get; init; }
    public required byte[] TileVariance { get; init; }
    public required int EntranceCell { get; init; }
    public required int ExitCell { get; init; }
    public required FloorVisibilityState Visibility { get; init; }
    public Dictionary<ActorId, MobState> Mobs { get; } = [];
    public List<GroundItemState> Items { get; } = [];
}
