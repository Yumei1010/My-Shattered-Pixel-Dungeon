using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MyShatteredPixelDungeon.scripts.persistence;

/// <summary>
/// 显式版本化的稳定边界单局存档文档 DTO：
/// 仅使用稳定定义 ID、基础数值与显式版本字段，不依赖 C# 类全名或 Godot 资源 UID。
/// </summary>
public sealed record RunSaveDocument
{
    [JsonRequired]
    public int SchemaVersion { get; init; } = SaveFormatConstants.CurrentSchemaVersion;
    [JsonRequired]
    public string RuleVersion { get; init; } = SaveFormatConstants.RuleVersion;
    public string SavedAtUtc { get; init; } = string.Empty;
    public RunHeaderSaveDto? Run { get; init; }
    public JsonElement Random { get; init; }
    public ActorScheduleSaveDto? Actors { get; init; }
    public DungeonSaveDto? Dungeon { get; init; }
}

public sealed record FloorIdSaveDto(int Depth, int Branch);

public sealed record RunHeaderSaveDto
{
    public string RunId { get; init; } = string.Empty;
    public long StateRevision { get; init; }
    public FloorIdSaveDto? CurrentFloor { get; init; }
    public List<FloorIdSaveDto> VisitedFloors { get; init; } = [];
    public long NextActionSequence { get; init; }
    public float SimulationNow { get; init; }
    public int? CurrentActorId { get; init; }
}

public sealed record ActorScheduleEntrySaveDto
{
    public int ActorId { get; init; }
    public float Time { get; init; }
    public int Priority { get; init; }
    public long RegistrationOrder { get; init; }
    public bool Active { get; init; }
}

public sealed record ActorScheduleSaveDto
{
    public int NextActorIdValue { get; init; }
    public List<ActorScheduleEntrySaveDto> Entries { get; init; } = [];
}

public sealed record ActorBuffSaveDto
{
    public string KindId { get; init; } = string.Empty;
    public float Remaining { get; init; }
    public float PercentPerTick { get; init; }
    public bool SpareAllies { get; init; }
    public int VialRank { get; init; }
    public int FlatPerTick { get; init; }
    public bool Acted { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float PartialHeal { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int[]? ArenaCells { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int[]? DelayedPresses { get; init; }
}

public sealed record ItemInstanceSaveDto
{
    internal static ItemInstanceSaveDto FromItem(ItemInstance item) => new()
    {
        ItemId = item.ItemId,
        DefinitionId = item.DefinitionId,
        Quantity = item.Quantity,
        Level = item.Level,
        Identified = item.Identified,
        Cursed = item.Cursed,
        CursedKnown = item.CursedKnown,
        ContainerId = item.ContainerId,
        MissileSetId = item.MissileSetId,
        Augment = item.Augment,
        Durability = item.Durability,
        SpentTipDurability = item.SpentTipDurability,
        CurCharges = item.CurCharges,
        MaxCharges = item.MaxCharges,
        PartialCharge = item.PartialCharge,
        CurChargeKnown = item.CurChargeKnown,
        ImbuedWandId = item.ImbuedWandId,
        Regrowth = item.Regrowth,
        ResinBonus = item.ResinBonus,
        Artifact = item.Artifact,
        GhostWeapon = item.GhostWeapon is { } weapon ? FromItem(weapon) : null,
        GhostArmor = item.GhostArmor is { } armor ? FromItem(armor) : null,
        ClassArmor = item.ClassArmor,
        Bonuses = item.Bonuses,
        Seal = item.Seal,
        Modifier = item.Modifier,
        Glyph = item.Glyph,
        IdentificationReady = item.IdentificationReady,
        AvailableUsesToId = item.AvailableUsesToId,
        UsesLeftToId = item.UsesLeftToId
    };

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int ContainerId { get; init; }
    public int ItemId { get; init; }
    public string DefinitionId { get; init; } = string.Empty;
    public int Quantity { get; init; } = 1;
    public int Level { get; init; }
    public bool Identified { get; init; } = true;
    public bool Cursed { get; init; }
    public bool CursedKnown { get; init; }
    public int MissileSetId { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public EquipmentAugment Augment { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public EquipmentBonuses Bonuses { get; init; }
    public float Durability { get; init; } = 100f;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public float? SpentTipDurability { get; init; }
    public int CurCharges { get; init; }
    public int MaxCharges { get; init; }
    public float PartialCharge { get; init; }
    public bool CurChargeKnown { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ImbuedWandId { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RegrowthUsage? Regrowth { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int ResinBonus { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public ArtifactState? Artifact { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public ItemInstanceSaveDto? GhostWeapon { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public ItemInstanceSaveDto? GhostArmor { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ClassArmorState? ClassArmor { get; init; }
    public SealLink? Seal { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WeaponModifier? Modifier { get; init; }
    public ArmorGlyph? Glyph { get; init; }
    public bool IdentificationReady { get; init; }
    public float AvailableUsesToId { get; init; }
    public float UsesLeftToId { get; init; }
}

public sealed record QuickSlotSaveDto
{
    public int SlotIndex { get; init; }
    public int MissileSetId { get; init; }
    public string KindId { get; init; } = "empty";
    public int ItemId { get; init; }
    public string DefinitionId { get; init; } = string.Empty;
}

public sealed record IdentificationTableSaveDto
{
    public Dictionary<string, string> PotionLabels { get; init; } = [];
    public Dictionary<string, string> ScrollLabels { get; init; } = [];
    public Dictionary<string, string> RingLabels { get; init; } = [];
    public List<string> KnownTypes { get; init; } = [];
}

public sealed record TrinketTimersSaveDto
{
    public int Wand { get; init; }
    public int Thrown { get; init; }
    public int? CenserLeft { get; init; }
    public int CheckDelay { get; init; }
    public CenserShot? Pending { get; init; }

    // 旧版把当前层进度挂在英雄上。只读旧字段，新存档一律写入对应楼层。
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int SpawnDepth { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float SpawnProgress { get; init; }

    public static TrinketTimersSaveDto Capture(TrinketTimers timers) => new()
    {
        Wand = timers.Wand, Thrown = timers.Thrown, CenserLeft = timers.CenserLeft,
        CheckDelay = timers.CheckDelay, Pending = timers.Pending
    };

    public TrinketTimers Restore() => new()
    {
        Wand = Wand, Thrown = Thrown, CenserLeft = CenserLeft, CheckDelay = CheckDelay, Pending = Pending
    };
}

public sealed record VaultDepositDto(int Gold, int Energy, ItemInstanceSaveDto?[] Equipped,
    List<ItemInstanceSaveDto> Pack, List<QuickSlotSaveDto> Slots,
    Dictionary<int, int> MissileUpgrades, Dictionary<string, int> ArtifactIds);

public sealed record HeroSaveDto
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public VaultDepositDto? Deposit { get; init; }
    public int ActorId { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public QuestProgress Quests { get; init; } = new();
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public ArmorAbility? ArmorAbility { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PendingScroll? PendingScroll { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ItemNote[]? ItemNotes { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JournalNote[]? JournalNotes { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool PendingResurrection { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool IntuitionUsed { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PendingPotion? PendingPotion { get; init; }
    public WarriorState Warrior { get; init; } = new();
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TrinketTimersSaveDto Trinkets { get; init; } = new();
    public WealthProgress? Wealth { get; init; }
    public string HeroClassId { get; init; } = string.Empty;
    public string NameZh { get; init; } = string.Empty;
    public int Cell { get; init; }
    public bool FacingLeft { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float FlowUntil { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int RootArmor { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int DeferredDamage { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float DeferredAt { get; init; }
    public bool JustMovedThroughDoor { get; init; }
    public int Hp { get; init; }
    public int MaxHp { get; init; }
    public int Level { get; init; }
    public int Exp { get; init; }
    public int Strength { get; init; }
    public int AttackSkill { get; init; }
    public int DefenseSkill { get; init; }
    public int Gold { get; init; }
    public long? GoldCollected { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool IncompleteGoldHistory { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CustomSeed { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public RunMilestones Milestones { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int DroppedWaterskinId { get; init; }
    public int DewCharges { get; init; }
    public int MaxDewCharges { get; init; }
    public int RegenCounter { get; init; }
    public float HungerLevel { get; init; }
    public float HungerPartialDamage { get; init; }
    public float HungerPartialRegen { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool BerrySeedPending { get; init; }
    public float NextBuffTickTime { get; init; } = 1.0f;
    public List<ActorBuffSaveDto> Buffs { get; init; } = [];
    public ItemInstanceSaveDto? EquippedWeapon { get; init; }
    public ItemInstanceSaveDto? EquippedArmor { get; init; }
    public ItemInstanceSaveDto? EquippedRing1 { get; init; }
    public ItemInstanceSaveDto? EquippedRing2 { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public ItemInstanceSaveDto? EquippedArtifact1 { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public ItemInstanceSaveDto? EquippedArtifact2 { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public Dictionary<string, int>? ArtifactIds { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int AlchemyEnergy { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public AlchemyState Alchemy { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int ToolkitId { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool GhostQuestCompleted { get; init; }
    public List<ItemInstanceSaveDto> Backpack { get; init; } = [];
    public List<string> IdentifiedTypes { get; init; } = [];
    public IdentificationTableSaveDto? Identification { get; init; }
    public Dictionary<int, int> MissileUpgrades { get; init; } = [];
    public List<QuickSlotSaveDto> QuickSlots { get; init; } = [];
    public List<KeyEntrySaveDto> Keys { get; init; } = [];
}

public sealed record KeyEntrySaveDto
{
    public int Depth { get; init; }
    public string KindId { get; init; } = string.Empty;
    public int Count { get; init; }
}

public sealed record WellSaveDto
{
    public int Cell { get; init; }
    public string KindId { get; init; } = string.Empty;
}

public sealed record MobSaveDto
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Theft { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Detected { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int TricksterCombo { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int CrabSteps { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float SentryCharge { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int? DustAttacks { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int? PotCell { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool ExileAlerted { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? PotHolderId { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WandSummon? Summon { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int RootArmor { get; init; }
    public int ActorId { get; init; }
    public string KindId { get; init; } = string.Empty;
    public string NameZh { get; init; } = string.Empty;
    public int Cell { get; init; }
    public bool FacingLeft { get; init; }
    public int Hp { get; init; }
    public int MaxHp { get; init; }
    public int AttackSkill { get; init; }
    public int DefenseSkill { get; init; }
    public int DamageMin { get; init; }
    public int DamageMax { get; init; }
    public int DrMax { get; init; }
    public int ExpReward { get; init; }
    public int MaxExpLevel { get; init; }
    public float MoveSpeed { get; init; } = 1.0f;
    public bool Flying { get; init; }
    public bool IsBoss { get; init; }
    public int PumpedUp { get; init; }
    public int SplitGeneration { get; init; }
    public bool ThiefArtifact { get; init; }
    public world.generation.MobVariant Variant { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ElementalSpell { get; init; }
    public bool IsHiddenMimic { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool IsPrismatic { get; init; }
    public bool IsPassiveNpc { get; init; }
    public string AiStateId { get; init; } = string.Empty;
    public int TargetCell { get; init; }
    public bool SawHeroLastTurn { get; init; }
    public float NextBuffTickTime { get; init; } = 1.0f;
    public List<ActorBuffSaveDto> Buffs { get; init; } = [];
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float OffFloorDelay { get; init; }
    public List<ItemInstanceSaveDto> StuckMissiles { get; init; } = [];
    public List<ItemInstanceSaveDto> LootItems { get; init; } = [];
}

public sealed record GroundItemSaveDto
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<ItemInstanceSaveDto>? BagContents { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int FuseTurns { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Page { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Aflame { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int? NoiseCountdown { get; init; }
    public bool Falling { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Hidden { get; init; }
    public bool FellThroughPit { get; init; }
    public int ItemId { get; init; }
    public string DefinitionId { get; init; } = string.Empty;
    public int Quantity { get; init; }
    public int Level { get; init; }
    public bool Identified { get; init; } = true;
    public bool Cursed { get; init; }
    public bool CursedKnown { get; init; }
    public int MissileSetId { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public EquipmentAugment Augment { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public EquipmentBonuses Bonuses { get; init; }
    public float Durability { get; init; } = 100f;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public float? SpentTipDurability { get; init; }
    public int CurCharges { get; init; }
    public int MaxCharges { get; init; }
    public float PartialCharge { get; init; }
    public bool CurChargeKnown { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ImbuedWandId { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RegrowthUsage? Regrowth { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int ResinBonus { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public ArtifactState? Artifact { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public ItemInstanceSaveDto? GhostWeapon { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public ItemInstanceSaveDto? GhostArmor { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ClassArmorState? ClassArmor { get; init; }
    public SealLink? Seal { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WeaponModifier? Modifier { get; init; }
    public ArmorGlyph? Glyph { get; init; }
    public bool IdentificationReady { get; init; }
    public float AvailableUsesToId { get; init; }
    public float UsesLeftToId { get; init; }
    public int Cell { get; init; }
}

public sealed record TrapSaveDto
{
    public int Cell { get; init; }
    public string KindId { get; init; } = string.Empty;
    public bool Visible { get; init; }
    public bool Active { get; init; } = true;
}

public sealed record PlantSaveDto
{
    public int Cell { get; init; }
    public string KindId { get; init; } = string.Empty;
}

public sealed record GroundHeapSaveDto
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool HoldsWaterskin { get; init; }
    public int Cell { get; init; }
    public string KindId { get; init; } = string.Empty;
    public List<ItemInstanceSaveDto> Items { get; init; } = [];
}

public sealed record BoomerangSaveDto(ItemInstanceSaveDto Item, int From, int Destination, int Remaining);

public sealed record GooBattleSaveDto
{
    public required float RegenTurns { get; init; }
    public required int SlamsAtHero { get; init; }
    public required bool Qualified { get; init; }
}

public sealed record FloorSaveDto
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public WandmakerSite? Wandmaker { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public ItemInstanceSaveDto? SmithPickaxe { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public SmithSite? Smith { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public VaultSite? Vault { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool KeysReplaced { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public Dictionary<int, KeyWall>? KeyWalls { get; init; }
    public int Depth { get; init; }
    public int Branch { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool FireExtinguished { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool HeroMarkedForSacrifice { get; init; }
    public int SacrificeRemaining { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? SacrificeBonusSpawns { get; init; }
    public world.generation.SewerDropCounts Drops { get; init; }
    public world.generation.SewerGenerationState? Generation { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float RespawnProgress { get; init; }
    public long FloorSeed { get; init; }
    public int Width { get; init; }
    public int Height { get; init; }
    public int EntranceCell { get; init; }
    public int ExitCell { get; init; }
    public bool IsBossFloor { get; init; }
    public bool IsLocked { get; init; }
    public bool BossDefeated { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GooBattleSaveDto? Battle { get; init; }
    public List<int>? Terrain { get; init; } = [];
    public List<byte>? TileVariance { get; init; } = [];
    public List<bool>? Visible { get; init; } = [];
    public List<bool>? Visited { get; init; } = [];
    public List<bool>? Mapped { get; init; } = [];
    public List<TrapSaveDto> Traps { get; init; } = [];
    public List<PlantSaveDto> Plants { get; init; } = [];
    public List<GroundHeapSaveDto> Heaps { get; init; } = [];
    public List<WellSaveDto> Wells { get; init; } = [];
    public List<MobSaveDto> Mobs { get; init; } = [];
    public List<BoomerangSaveDto> ReturningBoomerangs { get; init; } = [];
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<int, int>? ToxicGas { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<int, int>? ParalyticGas { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<int, int>? CorrosiveGas { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? CorrosiveGasStrength { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<int, int>? SmokeScreen { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<int, int>? LiquidFire { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<int, int>? Regrowth { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<int, int>? Freezing { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<int, int>? StormCloud { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<int, int>? Electricity { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<int, int>? Blizzard { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<int, int>? Inferno { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<int, int>? StenchGas { get; init; }
    public Dictionary<int, int>? ConfusionGas { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<WandCountdown>? Novas { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WandCountdown? Sinkhole { get; init; }
    public List<GroundItemSaveDto> Items { get; init; } = [];
}

public sealed record DungeonSaveDto
{
    public FloorIdSaveDto? CurrentFloor { get; init; }
    public int TurnCount { get; init; }
    public bool IsGameOver { get; init; }
    public string? DeathCauseZh { get; init; }
    public int NextItemId { get; init; }
    public long NextRegistrationOrder { get; init; }
    public HeroSaveDto? Hero { get; init; }
    public List<FloorSaveDto> Floors { get; init; } = [];
    public List<string> Logs { get; init; } = [];
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public AdventureMessage?[]? LogMessages { get; init; }
}
