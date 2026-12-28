using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.persistence;
using System.Collections.Immutable;
using System.Text.Json.Serialization;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.world;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.mechanics;
using MyShatteredPixelDungeon.scripts.world.plants;
using MyShatteredPixelDungeon.scripts.world.traps;

namespace MyShatteredPixelDungeon.scripts.cqrs.dungeon;

public enum DungeonFeedbackKind
{
    HeroMoved = 0,
    HeroAttackHit = 1,
    HeroAttackMiss = 2,
    HeroSurpriseHit = 3,
    MobAttackHit = 4,
    MobAttackMiss = 5,
    MobDied = 6,
    HeroHealed = 7,
    LevelUp = 8,
    DoorOpened = 9,
    SecretFound = 10,
    GrassTrampled = 11,
    ItemPickedUp = 12,
    FloorChanged = 13,
    HeroDied = 14,
    ItemUpgraded = 15,
    ItemIdentified = 16,
    StrengthIncreased = 17,
    EquipmentChanged = 18,
    ProjectileThrown = 19,
    BuffDamage = 20,
    BuffApplied = 21,
    BuffCleared = 22,
    TrapTriggered = 23,
    BossPumpUp = 24,
    BossSlain = 25,
    MobSplit = 26,
    MobHealed = 27,
    WandZapped = 28,
    RingIdentified = 29,
    PotionShattered = 30,
    HeroTeleported = 31,
    QuickSlotChanged = 32,
    BossLocked = 33,
    BossEnraged = 34,
    SearchPulse = 35,
    ExperienceGained = 36,
    BadgeEarned = 37,
    GhostSpoke = 38,
    ArmorInscribed = 39,
    PotionDrunk = 40,
    PlantGrown = 41,
    PlantWithered = 42,
    SentryCharging = 43,
    WellUsed = 44,
    ChainCast = 45,
    Sacrifice = 46,
    SacrificeMarked = 47,
    TalismanScan = 48,
    SpellbookRead = 49,
    ArmbandSurprise = 50,
    HeroRevived = 51
}

public readonly record struct HeroVitals(int Hp, int MaxHp, long Shield)
{
    public static HeroVitals From(int hp, int maxHp, WarriorState? warrior, int blocking) =>
        new(hp, maxHp, (long)(warrior?.Shield ?? 0) + (warrior?.Barrier ?? 0) + blocking);
}

// 同一击可以激活纹章再消耗护盾，吸收量无法从前后净差推导。
public sealed record HeroDamageBeat(HeroVitals Before, HeroVitals After, int Absorbed, bool IsHunger)
{
    [JsonIgnore]
    public long ShieldGranted => After.Shield + Absorbed - Before.Shield;
}

public enum DungeonDamageSource
{
    Unknown, Blast, Fall, Collision, Lightning, PsionicBlast, ToxicGas, Electricity, Deferred, Magic, Rockfall, Burning
}

// 施法时确定的命中反馈，不依赖可见怪物列表，也不携带目标身份或属性。
public enum WandImpactKind { None, Hit, Guardian }

public readonly record struct DungeonFeedbackEvent(
    DungeonFeedbackKind Kind,
    int SourceCell,
    int TargetCell,
    int Amount = 0,
    string Label = "")
{
    // 同格可有多个物品，拾取反馈只引用动作前已可见的地面实例。
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? PickedUpItemId { get; init; }

    // 与真正拾取内容物分开，不靠本地化日志判断容器音效。
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GroundHeapKind? OpenedHeap { get; init; }

    // 命中和落空都释放猛击，绕柱取消不能仅凭蓄力清零推断出手。
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool IsGooSlam { get; init; }

    // 连续出手时，最后一拍的表情不能覆盖前一次出手。
    [JsonIgnore] public MobEmote? AttackEmote { get; init; }

    // 井在结算时已变成干井，表现层不能从最终地形或本地化文案判断水的种类。
    [JsonIgnore] public WellKind? TriggeredWell { get; init; }

    [JsonIgnore] public WandImpactKind WandImpact { get; init; }

    // 投物在井口碰撞后可能弹到相邻格，弹道终点仍是井格。
    [JsonIgnore] public int? ReboundCell { get; init; }

    // 玩家可以走到回旋镖的折返点，不能根据出发格推测返程。
    [JsonIgnore] public bool IsBoomerangReturn { get; init; }

    // 锁链指向的角色可能在落地时触发陷阱或死亡，不能从回合末位置推断牵引落点。
    [JsonIgnore] public int? PullLanding { get; init; }

    // 保留探查时的扇形范围，施放后护符可能已经升级或耗尽。
    [JsonIgnore] public ImmutableArray<int> ScannedCells { get; init; }

    // 圣杯穿透防御后的原始伤害决定是否播放暗影，实际扣血还会受护盾影响。
    [JsonIgnore] public int PrickDamage { get; init; }

    [JsonIgnore] public bool IsRapierLunge { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool IsParried { get; init; }

    // 盛怒卷轴也会通知惊动事件。真实陷阱可能已被摧毁，不能查结算后的地形或译名。
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TrapKind? TriggeredTrap { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public HeroDamageBeat? HeroDamage { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public DungeonDamageSource DamageSource { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public BuffKind? EffectBuff { get; init; }

    // 持续治疗的飘字按本跳药力显示，实际生命值仍以生命上限为界。
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Overheal { get; init; }

    [JsonIgnore]
    public int DisplayAmount => Amount + Overheal + (HeroDamage?.Absorbed ?? 0);
}

public sealed record BuffSnapshot(
    BuffKind Kind,
    string NameZh,
    float Remaining,
    string DescriptionZh,
    string? DisguiseClassId = null)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int EstimatedDamage { get; init; }

    // 状态详情中的第二个量，例如下次治疗量、腐蚀伤害或减速百分比。
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int DetailValue { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool SpareAllies { get; init; }
}

public sealed record QuickSlotSnapshot(
    int SlotIndex,
    QuickSlotBindingKind Kind,
    int ItemId,
    string DefinitionId,
    string DisplayNameZh,
    string BadgeText,
    bool Available,
    ItemSpriteRect SpriteRect,
    bool RequiresAim,
    bool RequiresItemTarget,
    bool IsWand,
    BallisticaFlags AimCollisionFlags);

public sealed record IdentificationEntrySnapshot(
    ItemCategory Category,
    string DefinitionId,
    string LabelId,
    string UnidentifiedNameZh,
    string KnownNameZh,
    bool IsKnown,
    ItemSpriteRect SpriteRect);

public sealed record EquipmentStatsSnapshot(int Tier, int Minimum, int Maximum,
    int ExcessStrengthBonus = 0, int RemainingUses = 0, int MaxUses = 0);

public sealed record WandInfoSnapshot(string DefinitionId, int Power, int ResinBonus,
    int? RegrowthRemaining, int ChargesPerCast, int BaseLevel);

public sealed record ItemSnapshot(
    int ItemId,
    string DefinitionId,
    string DisplayNameZh,
    string DescriptionZh,
    ItemCategory Category,
    int Quantity,
    int Level,
    bool Identified,
    bool Cursed,
    int StrReq,
    string StatSummaryZh,
    bool Upgradable,
    bool Equippable,
    bool RequiresTargetToUse,
    bool Throwable = false,
    ItemSpriteRect SpriteRect = default,
    bool TypeIdentified = true,
    int CurCharges = 0,
    int MaxCharges = 0,
    bool CurChargeKnown = false,
    bool QuickSlottable = false,
    int BoundQuickSlot = -1,
    bool IsWand = false,
    bool DefaultThrowAction = false,
    BallisticaFlags AimCollisionFlags = BallisticaFlags.Projectile,
    EquipmentStatsSnapshot? EquipmentStats = null, SealLink? Seal = null, ArmorGlyph? Glyph = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int ContainerId = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] EquipmentAugment Augment = EquipmentAugment.None,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] WeaponModifier? Modifier = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ClassArmorState? ClassArmor = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int ProjectingRange = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] EquipmentBonuses Bonuses = default,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool CanDetectMagic = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] WandAim Aim = default,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ArtifactState? Artifact = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? GhostWeapon = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? GhostArmor = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool HasGhost = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool CanOutfitGhost = false)
{
    [JsonIgnore]
    public WandInfoSnapshot? WandInfo { get; init; }

    [JsonIgnore]
    public ItemSnapshot? GhostWeaponInfo { get; init; }
    [JsonIgnore]
    public ItemSnapshot? GhostArmorInfo { get; init; }

    [JsonIgnore]
    public bool CursedKnown { get; init; }

    [JsonIgnore]
    public bool FullyIdentified => Identified && (Category != ItemCategory.Wand || CurChargeKnown && CursedKnown);

    public (ItemDefinition Definition, int Current, int Next, bool Resin) UpgradePreview()
    {
        var def = ClassArmor is { } armor
            ? ClassArmorRules.Definition(DefinitionId, armor.Tier) : ItemCatalog.Get(DefinitionId);
        bool resin = Category == ItemCategory.Wand && WandInfo is { ResinBonus: > 0 };
        int current = FullyIdentified ? Level : 0;
        int next = current + (resin ? 0 : 1);
        // 注能装备的真等级 6k+5 对应已知等级 7k+6。法杖继续按不含树脂的基础等级判断。
        if (Bonuses.CurseInfused && (WandInfo is { } wand ? wand.BaseLevel % 6 == 5 : current % 7 == 6))
            next++;
        return (def, current, next, resin);
    }

    [JsonIgnore]
    public bool CanBrew { get; init; }

    [JsonIgnore]
    public bool LastThrow { get; init; }
    [JsonIgnore]
    public bool IntuitionUsed { get; init; }
    [JsonIgnore]
    public bool CanShoot => Category == ItemCategory.SpiritBow;
    [JsonIgnore]
    public bool CanTip => DefinitionId == ItemDefinitionId.Dart;
    [JsonIgnore]
    public bool CanClean => DartRules.IsTipped(DefinitionId);
    [JsonIgnore]
    public int Capacity => Category == ItemCategory.Bag ? HeroBelongingsState.BagCapacity : 0;
}

public readonly record struct JournalKey(int Depth, KeyKind Kind, int Count);

public sealed record HeroSnapshot(
    ActorId ActorId,
    string HeroClassId,
    string NameZh,
    int Cell,
    bool FacingLeft,
    int Hp,
    int MaxHp,
    int Level,
    int Exp,
    int MaxExp,
    int Strength,
    int Gold,
    int ArmorTier,
    string WeaponNameZh,
    int WeaponMin,
    int WeaponMax,
    int DewCharges,
    int MaxDewCharges,
    int HealingPotions,
    int Rations,
    bool IsAlive,
    int StrengthPotions,
    int UpgradeScrolls,
    int IdentifyScrolls,
    int WeaponStrReq,
    int WeaponReach,
    string ArmorNameZh,
    int ArmorDrMin,
    int ArmorDrMax,
    int ArmorStrReq,
    ItemSnapshot? EquippedWeapon,
    ItemSnapshot? EquippedArmor,
    ImmutableArray<ItemSnapshot> Backpack,
    int BackpackCapacity,
    HungerStatus HungerStatus,
    int HungerLevel,
    int HungerStarvingThreshold,
    ImmutableArray<BuffSnapshot> Buffs,
    int MissileCount,
    string? PrimaryMissileDefinitionId,
    int EffectiveStrength = 10,
    ItemSnapshot? EquippedRing1 = null,
    ItemSnapshot? EquippedRing2 = null,
    ImmutableArray<QuickSlotSnapshot> QuickSlots = default,
    int IronKeys = 0,
    int GoldenKeys = 0,
    int CrystalKeys = 0, WarriorState? Warrior = null, int ShieldLimit = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int RootArmor = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int DeferredDamage = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] float DeferredAt = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ArmorAbility? ArmorAbility = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] PendingPotion? PendingPotion = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] PendingScroll? PendingScroll = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool PendingResurrection = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ItemSnapshot? EquippedArtifact1 = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ItemSnapshot? EquippedArtifact2 = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int AlchemyEnergy = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int ToolkitId = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool GhostQuestCompleted = false,
    QuestProgress? Quests = null,
    int WornKeys = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] AlchemyState Alchemy = default,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int BlockingShield = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ImmutableArray<ItemNote> ItemNotes = default,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] long GoldCollected = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool IncompleteGoldHistory = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? CustomSeed = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ulong ReadPages = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Tutorial = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool WaterskinLost = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] PlayerBadges RunBadges = PlayerBadges.None,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ImmutableArray<JournalNote> JournalNotes = default,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ImmutableArray<JournalKey> JournalKeys = default)
{
    [JsonIgnore] public int WeaponCharges => HeroClassId == "duelist" && Quests != null ? (int)Quests.WeaponCharge : 0;
    [JsonIgnore] public int WeaponChargeCap => HeroClassId == "duelist" ? Quests?.WeaponCap(Level) ?? 0 : 0;

    [JsonIgnore]
    public int NoteCount => ItemNotes.AsSpan().Length + JournalNotes.AsSpan().Length;

    public ItemNote? NoteFor(ItemSnapshot? item)
    {
        int id = item?.ItemId ?? HeroIntent.WaterskinQuickSlotItemId;
        string type = item?.DefinitionId ?? ItemDefinitionId.Waterskin;
        if (!ItemNotes.IsDefaultOrEmpty && ItemNotes.FirstOrDefault(n => n.Matches(id, type)) is { } specific)
            return specific;
        return JournalNotes.IsDefaultOrEmpty ? null : JournalNotes.FirstOrDefault(n => n.DefinitionId == type)?.ForItem();
    }

    [JsonIgnore]
    public HeroVitals Vitals => PendingResurrection ? new(0, MaxHp, 0) : HeroVitals.From(Hp, MaxHp, Warrior, BlockingShield);

    [JsonIgnore]
    public ImmutableArray<ArmorAbilityChoice> ArmorAbilityChoices =>
        ArmorAbility == null && EquippedArmor != null &&
        (EquippedArmor.ClassArmor != null || Backpack.Any(item => item.DefinitionId == ItemDefinitionId.KingsCrown))
            ? ClassArmorRules.Choices(HeroClassId) : [];

    public int UsedBackpackSlots => Backpack.Count(i => i.ContainerId == 0 && i.Category != ItemCategory.Bag);

    public bool Equals(HeroSnapshot? other)
    {
        if (ReferenceEquals(this, other)) return true;
        if (other is null) return false;
        return ActorId == other.ActorId
               && string.Equals(HeroClassId, other.HeroClassId, StringComparison.Ordinal)
               && string.Equals(NameZh, other.NameZh, StringComparison.Ordinal)
               && Cell == other.Cell
               && FacingLeft == other.FacingLeft
               && Hp == other.Hp
               && BlockingShield == other.BlockingShield
               && MaxHp == other.MaxHp
               && Level == other.Level
               && Exp == other.Exp
               && MaxExp == other.MaxExp
               && Strength == other.Strength
               && EffectiveStrength == other.EffectiveStrength
               && Gold == other.Gold && GoldCollected == other.GoldCollected
               && IncompleteGoldHistory == other.IncompleteGoldHistory && CustomSeed == other.CustomSeed
               && ReadPages == other.ReadPages && Tutorial == other.Tutorial
               && WaterskinLost == other.WaterskinLost && RunBadges == other.RunBadges
               && ArmorTier == other.ArmorTier
               && string.Equals(WeaponNameZh, other.WeaponNameZh, StringComparison.Ordinal)
               && WeaponMin == other.WeaponMin
               && WeaponMax == other.WeaponMax
               && DewCharges == other.DewCharges
               && MaxDewCharges == other.MaxDewCharges
               && HealingPotions == other.HealingPotions
               && Rations == other.Rations
               && IsAlive == other.IsAlive
               && StrengthPotions == other.StrengthPotions
               && UpgradeScrolls == other.UpgradeScrolls
               && IdentifyScrolls == other.IdentifyScrolls
               && WeaponStrReq == other.WeaponStrReq
               && WeaponReach == other.WeaponReach
               && string.Equals(ArmorNameZh, other.ArmorNameZh, StringComparison.Ordinal)
               && ArmorDrMin == other.ArmorDrMin
               && ArmorDrMax == other.ArmorDrMax
               && ArmorStrReq == other.ArmorStrReq
               && Equals(EquippedWeapon, other.EquippedWeapon)
               && Equals(EquippedArmor, other.EquippedArmor)
               && Equals(EquippedRing1, other.EquippedRing1)
               && Equals(EquippedRing2, other.EquippedRing2)
               && Equals(EquippedArtifact1, other.EquippedArtifact1) && Equals(EquippedArtifact2, other.EquippedArtifact2)
               && AlchemyEnergy == other.AlchemyEnergy && ToolkitId == other.ToolkitId && GhostQuestCompleted == other.GhostQuestCompleted
               && BackpackCapacity == other.BackpackCapacity
               && Backpack.AsSpan().SequenceEqual(other.Backpack.AsSpan())
               && HungerStatus == other.HungerStatus
               && HungerLevel == other.HungerLevel
               && HungerStarvingThreshold == other.HungerStarvingThreshold
               && Buffs.AsSpan().SequenceEqual(other.Buffs.AsSpan())
               && MissileCount == other.MissileCount
               && string.Equals(PrimaryMissileDefinitionId, other.PrimaryMissileDefinitionId, StringComparison.Ordinal)
               && (QuickSlots.IsDefault ? ReadOnlySpan<QuickSlotSnapshot>.Empty : QuickSlots.AsSpan())
                  .SequenceEqual(other.QuickSlots.IsDefault ? ReadOnlySpan<QuickSlotSnapshot>.Empty : other.QuickSlots.AsSpan())
               && IronKeys == other.IronKeys
               && ItemNotes.AsSpan().SequenceEqual(other.ItemNotes.AsSpan())
               && JournalNotes.AsSpan().SequenceEqual(other.JournalNotes.AsSpan())
               && JournalKeys.AsSpan().SequenceEqual(other.JournalKeys.AsSpan())
               && GoldenKeys == other.GoldenKeys
               && CrystalKeys == other.CrystalKeys && PendingResurrection == other.PendingResurrection && PendingScroll == other.PendingScroll && PendingPotion == other.PendingPotion && Warrior == other.Warrior && ShieldLimit == other.ShieldLimit
               && RootArmor == other.RootArmor && DeferredDamage == other.DeferredDamage && DeferredAt == other.DeferredAt
               && ArmorAbility == other.ArmorAbility && Quests == other.Quests && WornKeys == other.WornKeys && Alchemy == other.Alchemy;
    }

    public override int GetHashCode() => HashCode.Combine(ActorId, Cell, Hp, MaxHp, Level, Exp, Gold, Backpack.Length);
}

public sealed record TrapSnapshot(
    int Cell,
    TrapKind Kind,
    string NameZh,
    bool Active);

public sealed record PlantSnapshot(
    int Cell,
    PlantKind Kind,
    string NameZh);

public sealed record GroundHeapSnapshot(
    int Cell,
    GroundHeapKind Kind,
    string NameZh,
    ItemCategory? CrystalHint);

public sealed record WellSnapshot(
    int Cell,
    WellKind Kind,
    string NameZh);

public sealed record BossSnapshot(
    ActorId ActorId,
    string NameZh,
    int Hp,
    int MaxHp,
    bool IsEnraged,
    int PumpedUp);

// 检视石像只显示装备名称和可见词缀，不泄露强化等级、鉴定状态或物品编号。
public sealed record StatueGear(string WeaponId, string? Enchantment, string? ArmorId, string? Glyph)
{
    public int ArmorTier => ArmorId == null ? 0 : ItemCatalog.Get(ArmorId).Tier;
}

public sealed record MobSnapshot(
    ActorId ActorId,
    MobKind Kind,
    string NameZh,
    int Cell,
    bool FacingLeft,
    int Hp,
    int MaxHp,
    bool IsSleeping,
    ImmutableArray<BuffSnapshot> Buffs = default,
    bool IsBoss = false,
    bool IsEnraged = false,
    int PumpedUp = 0,
    bool IsHiddenMimic = false,
    bool IsPassiveNpc = false,
    int WardTier = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] MobVariant Variant = MobVariant.None,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Stealthy = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ItemCategory? CrystalHint = null)
{
    [JsonIgnore] public StatueGear? Statue { get; init; }
    [JsonIgnore] public MobEmote Emote { get; init; }
    [JsonIgnore] public int WardLevel { get; init; }
    [JsonIgnore] public bool SentryCharging { get; init; }
    [JsonIgnore] public bool Flying { get; init; }

    public bool Equals(MobSnapshot? other)
    {
        if (ReferenceEquals(this, other)) return true;
        if (other is null) return false;
        return ActorId == other.ActorId
               && Kind == other.Kind
               && string.Equals(NameZh, other.NameZh, StringComparison.Ordinal)
               && Cell == other.Cell
               && FacingLeft == other.FacingLeft
               && Hp == other.Hp
               && MaxHp == other.MaxHp
               && IsSleeping == other.IsSleeping
               && Emote == other.Emote && SentryCharging == other.SentryCharging && Flying == other.Flying
               && IsBoss == other.IsBoss
               && IsEnraged == other.IsEnraged
               && PumpedUp == other.PumpedUp
               && IsHiddenMimic == other.IsHiddenMimic
               && IsPassiveNpc == other.IsPassiveNpc
               && WardTier == other.WardTier && WardLevel == other.WardLevel && Variant == other.Variant && Stealthy == other.Stealthy
               && CrystalHint == other.CrystalHint && Statue == other.Statue
               && (Buffs.IsDefault ? ReadOnlySpan<BuffSnapshot>.Empty : Buffs.AsSpan())
                  .SequenceEqual(other.Buffs.IsDefault ? ReadOnlySpan<BuffSnapshot>.Empty : other.Buffs.AsSpan());
    }

    public override int GetHashCode() => HashCode.Combine(ActorId, Kind, Cell, Hp, MaxHp, IsSleeping, PumpedUp, IsHiddenMimic);
}

public sealed record GroundItemSnapshot(
    int ItemId,
    GroundItemKind Kind,
    int Quantity,
    int Cell,
    string DefinitionId,
    string DisplayNameZh,
    int Level,
    bool Identified,
    ItemSpriteRect SpriteRect = default,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool IsLit = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Hidden = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ItemSnapshot? MissileDetails = null)
{
    [JsonIgnore] public ItemSnapshot? Details { get; init; } = MissileDetails;
    [JsonIgnore] public ItemSnapshot? WandDetails => Details is { WandInfo: not null } ? Details : null;
    [JsonIgnore] public WeaponModifier? Modifier { get; init; }
    [JsonIgnore] public ArmorGlyph? Glyph { get; init; }
}

public sealed record QuestOption(string Key, string Caption, HeroIntent Intent,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ItemSnapshot? Reward = null);

public readonly record struct MobWalk(ActorId ActorId, ImmutableArray<int> Cells)
{
    [JsonIgnore] public MobEmote FirstStepEmote { get; init; }
}

public enum RoomLandmark { Alchemy, Garden, DistantWell, HealthWell, AwarenessWell, SacrificialFire, Statue }
public readonly record struct RoomFeatureSnapshot(int Cell, SewerRoomStyle Style, int X, int Y, int Width, int Height);

public sealed record DungeonViewSnapshot(
    RunId RunId,
    FloorId FloorId,
    int Depth,
    long FloorSeed,
    GridSize Size,
    int EntranceCell,
    int ExitCell,
    int TurnCount,
    bool IsGameOver,
    string? DeathCauseZh,
    HeroSnapshot Hero,
    ImmutableArray<TerrainType> Terrain,
    ImmutableArray<byte> TileVariance,
    ImmutableArray<bool> Visible,
    ImmutableArray<bool> Visited,
    ImmutableArray<MobSnapshot> VisibleMobs,
    ImmutableArray<GroundItemSnapshot> KnownItems,
    ImmutableArray<string> RecentLogs,
    ImmutableArray<DungeonFeedbackEvent> Feedback,
    ImmutableArray<TrapSnapshot> KnownTraps = default,
    bool IsFloorLocked = false,
    bool BossDefeated = false,
    BossSnapshot? ActiveBoss = null,
    ImmutableArray<IdentificationEntrySnapshot> IdentificationCatalog = default,
    ImmutableArray<PlantSnapshot> KnownPlants = default,
    ImmutableArray<GroundHeapSnapshot> KnownHeaps = default,
    ImmutableArray<WellSnapshot> KnownWells = default,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ImmutableArray<int> VisibleToxicGas = default,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ImmutableArray<int> VisibleParalyticGas = default,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ImmutableArray<int> VisibleConfusionGas = default,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ImmutableArray<int> VisibleCorrosiveGas = default,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ImmutableArray<int> VisibleSmokeScreen = default,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ImmutableArray<int> VisibleLiquidFire = default,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ImmutableArray<int> VisibleFreezing = default,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ImmutableArray<int> VisibleStormCloud = default,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ImmutableArray<QuestOption> QuestOptions = default,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ImmutableArray<int> VisibleElectricity = default,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ImmutableArray<int> VisibleBlizzard = default,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ImmutableArray<int> VisibleInferno = default,
    GooBattle? Battle = null,
    bool AtSewerExit = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ImmutableArray<bool> MappedOnly = default,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ImmutableArray<int> VisibleEternalFire = default,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ImmutableArray<int> VisibleStenchGas = default,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ImmutableArray<MobWalk> VisibleWalks = default,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ImmutableArray<AdventureMessage?> LogMessages = default,
    [property: JsonIgnore] long LogSequence = 0)
{
    [JsonIgnore] public ImmutableArray<(int Depth, SewerFeeling Feeling)> FloorFeelings { get; init; }
    [JsonIgnore] public SewerFeeling Feeling => FloorId.Branch == 0 ? FeelingAt(Depth) : SewerFeeling.Normal;

    public SewerFeeling FeelingAt(int depth)
    {
        foreach (var entry in FloorFeelings.AsSpan())
            if (entry.Depth == depth) return entry.Feeling;
        return SewerFeeling.Normal;
    }

    [JsonIgnore] public float SimulationNow { get; init; }
    [JsonIgnore] public ImmutableArray<(int Depth, RoomLandmark Kind)> RoomLandmarks { get; init; }
    [JsonIgnore] public ImmutableArray<int> KnownAlchemyPots { get; init; }
    [JsonIgnore] public (int Cell, int Remaining)? VisibleSacrificialFire { get; init; }
    [JsonIgnore] public ImmutableArray<int> VisibleFoliage { get; init; }
    [JsonIgnore] public int? DistantWellCell { get; init; }
    [JsonIgnore] public ImmutableArray<RoomFeatureSnapshot> KnownRoomFeatures { get; init; }
}
