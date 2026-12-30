using System.Collections.Immutable;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.world;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.plants;
using MyShatteredPixelDungeon.scripts.world.random;
using MyShatteredPixelDungeon.scripts.world.traps;
using MyShatteredPixelDungeon.scripts.world.visibility;

namespace MyShatteredPixelDungeon.scripts.model.dungeon;

// Goo / LockedFloor，Shattered Pixel Dungeon 4.0.3 (0fbf411d)，GPL-3.0-or-later。
// Pixel Dungeon © 2012–2015 Oleg Dolya，Shattered Pixel Dungeon © 2014–2026 Evan Debenham。
public readonly record struct GooBattle(float RegenTurns, int SlamsAtHero, bool Qualified)
{
    public static GooBattle Start => new(50, 0, true);
    public GooBattle Tick() => RegenTurns >= 1 ? this with { RegenTurns = RegenTurns - 1 } : this;
    public GooBattle Hit(int damage) => this with { RegenTurns = Math.Min(50, RegenTurns + 1.5f * damage) };
    public GooBattle Heal() => this with { RegenTurns = RegenTurns - 1.5f, Qualified = false };
    public GooBattle Slam() => this with { SlamsAtHero = SlamsAtHero + 1, Qualified = false };
    public int Score(bool defeated) => (defeated ? 1000 : 0) - 100 * SlamsAtHero;
}

public enum MobAiState
{
    Sleeping = 0,
    Wandering = 1,
    Hunting = 2,
    Passive = 3,
    Fleeing = 4
}

public enum MobEmote { None, Sleep, Alert, Lost }

public sealed record HeroClassProfile(
    string Id,
    string NameZh,
    string StarterWeaponDefinitionId);

public static class HeroClassProfiles
{
    public static HeroClassProfile GetOrDefault(string? heroClassId) => (heroClassId ?? "warrior").ToLowerInvariant() switch
    {
        "mage" => new("mage", "法师", ItemDefinitionId.MagesStaff),
        "rogue" => new("rogue", "盗贼", ItemDefinitionId.Dagger),
        "huntress" => new("huntress", "女猎手", ItemDefinitionId.Gloves),
        "duelist" => new("duelist", "决斗家", ItemDefinitionId.Rapier),
        "cleric" => new("cleric", "牧师", ItemDefinitionId.Cudgel),
        _ => new("warrior", "战士", ItemDefinitionId.WornShortsword)
    };
}

public sealed record VaultDeposit(HeroBelongingsState Gear, int Gold, int Energy)
{
    public bool CanBringBack(int score, ItemInstance item) => VaultSite.CanKeep(score, item) &&
        (item.Artifact == null || Gear.CanClaimArtifact(item.DefinitionId, item.ItemId));
}

public sealed class HeroState
{
    internal int PrismaticMaxHp => 10 + 5 * Level / 2;
    public required ActorId ActorId { get; init; }
    public required string HeroClassId { get; init; }
    public QuestProgress Quests { get; internal set; } = new();
    public ArmorAbility? ArmorAbility { get; internal set; }

    public bool TryChooseArmorAbility(int armorId, int? crownId, ArmorAbility? choice, IRandomStream rng)
    {
        if (ArmorAbility != null || EquippedArmor is not { } armor || armor.ItemId != armorId)
            return false;
        var options = ClassArmorRules.Choices(HeroClassId);
        if (options.IsEmpty || choice != null && !options.Any(o => o.Ability == choice)) return false;

        if (crownId is { } id)
        {
            if (armor.ClassArmor != null || Belongings.FindInBackpack(id)?.DefinitionId != ItemDefinitionId.KingsCrown)
                return false;
            // 所有前置条件通过后才消耗选择随机数。无冠补选不能随机。
            choice ??= options[rng.NextInt(options.Length)].Ability;
            if (!Belongings.TryConsumeOneFromBackpack(id, out _)) return false;
            ClassArmorRules.Upgrade(armor, HeroClassId);
        }
        else if (armor.ClassArmor == null || choice == null) return false;
        ArmorAbility = choice;
        return true;
    }

    public required string NameZh { get; init; }
    private int _cell;
    public int Cell
    {
        get => _cell;
        set
        {
            if (_cell != value)
            {
                RootArmor = 0;
                BuffRules.RemoveBuff(Buffs, BuffKind.Sungrass);
                if (BuffRules.GetBuff(Buffs, BuffKind.ChallengeArena) is { } arena && !arena.ArenaCells!.Contains(value))
                    Buffs.Remove(arena);
            }
            _cell = value;
        }
    }
    public int RootArmor { get; set; }
    public int DeferredDamage { get; set; }
    public float DeferredAt { get; set; }
    public bool FacingLeft { get; set; }
    public float FlowUntil { get; set; }
    public bool JustMovedThroughDoor { get; set; }
    public int Hp
    {
        get;
        set
        {
            if (PendingResurrection) return;
            if (value < field && (InStasis || BuffRules.HasBuff(Buffs, BuffKind.Invulnerability))) value = Math.Min(field, MaxHp);
            if (value < field) BuffRules.RemoveBuff(Buffs, BuffKind.MagicalSleep);
            field = value;
        }
    } = 20;
    public int MaxHp { get; set; } = 20;
    public int Level { get; set; } = 1;
    public int AlchemyEnergy { get; set; }
    public AlchemyState Alchemy { get; set; }
    // 由炼金流程在确认配方后调用。旧报价、旧实例及重复提交均不能继续扣能。
    public bool TryUpgradeTrinket(ItemInstance item, int expectedLevel)
    {
        if (Belongings.FindInBackpack(item.ItemId) != item || item.Level != expectedLevel ||
            TrinketRules.UpgradeCost(item) is not { } cost || !TryPayAlchemy(cost)) return false;
        item.Level++;
        return true;
    }

    internal bool TryPayAlchemy(int cost)
    {
        var kit = ToolkitId == 0 ? null : Belongings.Artifact(ItemDefinitionId.AlchemistsToolkit);
        if (cost < 0 || ToolkitId != 0 && (kit?.ItemId != ToolkitId || kit.Cursed || kit.Artifact?.Timer != 0 || MagicImmune))
            return false;
        int charge = Math.Min(kit?.CurCharges ?? 0, cost);
        if (AlchemyEnergy < cost - charge) return false;
        if (kit != null) kit.CurCharges -= charge;
        AlchemyEnergy -= cost - charge;
        return true;
    }

    public int ToolkitId { get; set; }
    public bool GhostQuestCompleted { get; set; }
    public int Exp { get; set; }
    public int Strength { get; set; } = 10;
    public int AttackSkill { get; set; } = 10;
    public int DefenseSkill { get; set; } = 5;
    public int Gold { get; set; }
    public long GoldCollected { get; internal set; }
    public bool IncompleteGoldHistory { get; internal set; }
    public string? CustomSeed { get; init; }
    public RunMilestones Milestones { get; internal set; }

    internal void RevealTutorialDoors(FloorRuntimeState floor)
    {
        if (Milestones.TutorialDoors is not { } doors) return;
        foreach (int cell in doors)
            if (floor.Terrain[cell] == TerrainType.SecretDoor) floor.SetTerrain(cell, TerrainType.Door);
        Milestones = Milestones with { TutorialDoors = null };
    }

    internal void CollectGold(int amount)
    {
        Gold = checked(Gold + amount);
        GoldCollected += Math.Min(amount, long.MaxValue - GoldCollected);
    }
    // 持有时水袋仅占专用槽。落地后按物品 ID 找回，复活遗失时则跟随对应的背包。
    internal GroundHeapState? WaterskinBag { get; set; }
    internal int DroppedWaterskinId { get; set; }
    internal bool HasWaterskin => WaterskinBag == null && DroppedWaterskinId == 0;
    public int DewCharges { get; set; }
    public int MaxDewCharges { get; set; } = 20;
    public int RegenCounter { get; set; }
    public HeroHungerState Hunger { get; } = new();
    public List<ActorBuffState> Buffs { get; } = [];
    public float NextBuffTickTime { get; set; } = 1.0f;
    public VaultDeposit? Deposit { get; internal set; }

    public bool StoreForVault(FloorRuntimeState destination, HeroBelongingsState temporary)
    {
        if (destination.Vault?.Valid(destination.FloorId, destination.Size) != true ||
            Deposit != null || Quests.VaultScore != null || temporary.SharesItemIdWith(Belongings) ||
            Belongings.CountByDefinition(ItemDefinitionId.EscapeCrystal) != 0 ||
            temporary.CountByDefinition(ItemDefinitionId.EscapeCrystal) != 1) return false;
        Deposit = new(Belongings, Gold, AlchemyEnergy);
        Gold = AlchemyEnergy = 0;
        SwitchEquipment(temporary);
        return true;
    }

    internal void SwitchEquipment(HeroBelongingsState bag)
    {
        var knowledge = _belongings.Identification;
        bag.Identification.Restore(knowledge.PotionLabels, knowledge.ScrollLabels, knowledge.RingLabels, knowledge.KnownTypes);
        _belongings.MagicSuppressed = null;
        _belongings = bag;
        bag.MagicSuppressed = () => MagicImmune;
    }

    private HeroBelongingsState _belongings = new();
    public bool InStasis => BuffRules.HasBuff(Buffs, BuffKind.TimeStasis);
    public bool MagicImmune => BuffRules.HasBuff(Buffs, BuffKind.MagicImmune);
    public HeroState() => _belongings.MagicSuppressed = () => MagicImmune;
    public HeroBelongingsState Belongings
    {
        get => _belongings;
        init
        {
            _belongings = value;
            _belongings.MagicSuppressed = () => MagicImmune;
        }
    }
    public HeroKeyRingState KeyRing { get; } = new();

    public bool IsAlive => Hp > 0;

    public ItemInstance? EquippedWeapon => Belongings.EquippedWeapon;
    public ItemInstance? EquippedArmor => Belongings.EquippedArmor;
    public ItemInstance? ActiveGlyphArmor => MagicImmune || BuffRules.HasBuff(Buffs, BuffKind.HolyWard) &&
        EquippedArmor?.Glyph?.Grade != GlyphGrade.Curse ? null : EquippedArmor;
    public ItemInstance? EquippedRing1 => Belongings.EquippedRing1;
    public ItemInstance? EquippedRing2 => Belongings.EquippedRing2;

    public bool PendingResurrection { get; set; }
    public bool IntuitionUsed { get; set; }
    public PendingScroll? PendingScroll { get; set; }
    public ImmutableArray<ItemNote> ItemNotes { get; set; } = [];
    public ImmutableArray<JournalNote> JournalNotes { get; set; } = [];
    public PendingPotion? PendingPotion { get; set; }
    public WarriorState Warrior { get; set; } = new();
    public int BlockingShield => BuffRules.GetBuff(Buffs, BuffKind.Blocking)?.FlatPerTick ?? 0;
    public TrinketTimers Trinkets { get; init; } = new();
    public WealthProgress? Wealth { get; set; }
    public int ShieldLimit => EquippedArmor?.Seal is null ? 0 : 3 + 2 * EquippedArmor.Definition.Tier + Warrior.Rank(WarriorTalent.IronWill);
    public int EffectiveStrength => Math.Max(1, Strength + WarriorRules.StrengthBonus(this) + WandAndRingRules.ComputeMightStrengthBonus(Belongings));

    public string WeaponNameZh => EquippedWeapon?.FormatDisplayNameZh(Belongings.Identification)
        ?? (WandAndRingRules.HasEquippedRing(Belongings, ItemDefinitionId.RingForce) ? "武力空手" : "徒手");
    public int WeaponMin => EquippedWeapon is { } w
        ? EquipmentRules.ComputeWeaponMin(w.Definition, w.EquipmentLevel)
        : (WandAndRingRules.HasEquippedRing(Belongings, ItemDefinitionId.RingForce)
            ? WandAndRingRules.ComputeForceUnarmedRange(Belongings, EffectiveStrength).Min
            : 1);
    public int WeaponMax => EquippedWeapon is { } w
        ? EquipmentRules.ComputeWeaponMax(w.Definition, w.EquipmentLevel)
        : (WandAndRingRules.HasEquippedRing(Belongings, ItemDefinitionId.RingForce)
            ? WandAndRingRules.ComputeForceUnarmedRange(Belongings, EffectiveStrength).Max
            : Math.Max(1, EffectiveStrength - 8));
    public int WeaponStrReq => EquippedWeapon is { } w ? EquipmentRules.ComputeStrReq(w.Definition, w.EquipmentLevel) : 10;
    public int WeaponReach => (EquippedWeapon?.Definition.Reach ?? 1)
        + (!MagicImmune && !BuffRules.HasBuff(Buffs, BuffKind.HolyWeapon) && EquippedWeapon?.Modifier?.Id == WeaponModifierRules.Projecting
            ? (int)MathF.Floor(WandAndRingRules.ComputeArcanaPowerMultiplier(Belongings) + 0.5f) : 0);

    public string ArmorNameZh => EquippedArmor?.FormatDisplayNameZh(Belongings.Identification) ?? "无护甲";
    public int ArmorTier => EquippedArmor?.Definition.AppearanceTier ?? 0;
    public int ArmorDrMin => EquippedArmor is { } a ? EquipmentRules.ComputeArmorDrMin(a.Definition, a.EquipmentLevel, a.Augment) : 0;
    public int ArmorDrMax => EquippedArmor is { } a ? EquipmentRules.ComputeArmorDrMax(a.Definition, a.EquipmentLevel, a.Augment) : 0;
    public int ArmorStrReq => EquippedArmor is { } a ? EquipmentRules.ComputeStrReq(a.Definition, a.EquipmentLevel) : 10;

    /// <summary>
    /// 按原版 Hero.updateHT 重算最大生命值（基础 20 + 5*(Level-1) 乘以根骨之戒倍率）。
    /// </summary>
    public void UpdateMaxHpForRingsAndLevel(bool boostHp)
    {
        var oldMax = MaxHp;
        var baseMax = 20 + 5 * Math.Max(0, Level - 1);
        var mult = WandAndRingRules.ComputeMightHtMultiplier(Belongings);
        var boost = (int)(4 + baseMax / 20f + .5f);
        MaxHp = Math.Max(1, (int)MathF.Floor(baseMax * mult + 0.5f)) + (int)(Alchemy.MightLevels * boost / 5f + .5f);
        if (boostHp)
            Hp += Math.Max(0, MaxHp - oldMax);
        Hp = Math.Min(Hp, MaxHp);
    }

    public int HealingPotions => Belongings.CountByDefinition(ItemDefinitionId.PotionHealing);
    public int Rations => Belongings.CountByDefinition(ItemDefinitionId.Ration);
    public int StrengthPotions => Belongings.CountByDefinition(ItemDefinitionId.PotionStrength);
    public int UpgradeScrolls => Belongings.CountByDefinition(ItemDefinitionId.ScrollUpgrade);
    public int IdentifyScrolls => Belongings.CountByDefinition(ItemDefinitionId.ScrollIdentify);
    public int MissileCount => Belongings.CountByCategory(ItemCategory.MissileWeapon);
    public string? PrimaryMissileDefinitionId => Belongings.FindFirstInBackpackByCategory(ItemCategory.MissileWeapon)?.DefinitionId;
}

public sealed record WandSummon(int Level, int Tier = 0, int Shots = 0)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public int WardHealth => Tier switch { 4 => 35, 5 => 54, 6 => 84, _ => 1 };
    [System.Text.Json.Serialization.JsonIgnore]
    public int WardSight => 3 + Tier;
    public static int GuardianThreshold(int level) => 8 + 4 * level;
    public static int GuardianDrMax(int level) => 3 + 3 * level;
    public static int GuardianDamageMax(int depth) => 4 + depth / 2;
    public bool ValidFor(MobKind kind, int maxHp, bool alive)
    {
        if (Level is < 0 or > 1000000) return false;
        if (kind == MobKind.Ward)
            return Tier is >= 1 and <= 6 && Shots >= 0 && (Tier > 3 ? Shots == 0 : Shots < 2 * Tier - 1 || !alive)
                && maxHp == WardHealth;
        return Tier == 0 && Shots == 0 && kind switch
        {
            MobKind.EarthGuardian => maxHp == 2 * GuardianThreshold(Level),
            MobKind.Lotus => maxHp == 25 + 3 * Level,
            _ => false
        };
    }
}

public sealed class MobState
{
    public int Theft { get; set; }
    public bool Detected { get; set; }
    public required ActorId ActorId { get; init; }
    public required MobKind Kind { get; init; }
    public required string NameZh { get; set; }
    public string? ElementalSpell { get; internal set; }
    public bool ThiefArtifact { get; internal set; }
    public MobVariant Variant { get; internal set; }

    public static bool VariantMatches(MobKind kind, MobVariant variant) => variant switch
    {
        MobVariant.None => true,
        MobVariant.CausticSlime => kind == MobKind.Slime,
        MobVariant.Bandit => kind == MobKind.Thief,
        MobVariant.Albino => kind == MobKind.Rat,
        MobVariant.GnollExile => kind == MobKind.Gnoll,
        MobVariant.HermitCrab => kind == MobKind.Crab,
        MobVariant.PhantomPiranha => kind == MobKind.Piranha,
        MobVariant.CrystalMimic or MobVariant.EbonyMimic => kind == MobKind.Mimic,
        _ => false
    };

    internal void InitializeVariant(MobVariant variant)
    {
        if (!VariantMatches(Kind, variant)) throw new ArgumentException("Incompatible mob variant.", nameof(variant));
        Variant = variant;
        switch (variant)
        {
            case MobVariant.CausticSlime: NameZh = "酸液史莱姆"; break;
            case MobVariant.Bandit: NameZh = "强盗"; break;
            case MobVariant.Albino: NameZh = "白化老鼠"; Hp = MaxHp = 12; ExpReward = 2; break;
            case MobVariant.GnollExile:
                NameZh = "豺狼人流寇";
                Hp = MaxHp = 24;
                DefenseSkill = 6;
                AttackSkill = 15;
                DamageMin = 1;
                DamageMax = 10;
                DrMax = 2;
                AiState = MobAiState.Passive;
                break;
            case MobVariant.HermitCrab: NameZh = "寄居蟹"; Hp = MaxHp = 25; MoveSpeed = 1; break;
            case MobVariant.PhantomPiranha: NameZh = "幻影食人鱼"; break;
            case MobVariant.CrystalMimic: NameZh = "水晶拟态怪"; break;
            case MobVariant.EbonyMimic: NameZh = "黑檀拟态怪"; break;
        }
    }
    private int _cell;
    public int Cell
    {
        get => _cell;
        set
        {
            if (_cell != value)
            {
                RootArmor = 0;
                BuffRules.RemoveBuff(Buffs, BuffKind.Sungrass);
                if (BuffRules.GetBuff(Buffs, BuffKind.ChallengeArena) is { } arena && !arena.ArenaCells!.Contains(value))
                    Buffs.Remove(arena);
            }
            _cell = value;
        }
    }
    public int RootArmor { get; set; }
    public bool FacingLeft { get; set; }
    public int Hp
    {
        get;
        set
        {
            if (Kind is MobKind.Sheep or MobKind.SadGhost or MobKind.Sentry && value < field) return;
            if (value < field) BuffRules.RemoveBuff(Buffs, BuffKind.MagicalSleep);
            field = value;
        }
    }
    internal int DamageBeforeBarrier(int amount, bool attack = false)
    {
        if (amount <= 0 || Kind is MobKind.Sheep or MobKind.Lotus or MobKind.SadGhost or MobKind.Sentry || BuffRules.HasBuff(Buffs, BuffKind.Invulnerability)) return 0;
        if (Kind == MobKind.Slime && amount >= 5)
            amount = (int)(4 + (Math.Sqrt(8d * (amount - 4) + 1) - 1) / 2);
        if (attack && BuffRules.HasBuff(Buffs, BuffKind.Vulnerable)) amount = (int)(amount * 1.33f + .5f);
        if (BuffRules.HasBuff(Buffs, BuffKind.Doom)) amount = (int)(amount * 1.67f);
        return amount;
    }

    // 分裂、改写最大生命和死亡移除不经过伤害结算。
    public int TakeDamage(int amount, bool attack = false)
    {
        amount = DamageBeforeBarrier(amount, attack);
        if (amount == 0) return 0;
        if (AiState is not (MobAiState.Hunting or MobAiState.Fleeing)) AlertOnNextAct = true;
        if (BuffRules.GetBuff(Buffs, BuffKind.Barrier) is { } barrier)
        {
            var absorbed = Math.Min(amount, (int)barrier.Remaining);
            barrier.Remaining -= absorbed;
            amount -= absorbed;
            if (barrier.IsExpired) Buffs.Remove(barrier);
        }
        Hp = Math.Max(0, Hp - amount);
        return amount;
    }

    public int MaxHp { get; set; }
    public int AttackSkill { get; set; }
    public int DefenseSkill { get; set; }
    public int DamageMin { get; set; }
    public int DamageMax { get; set; }
    public int DrMax { get; set; }
    public int ExpReward { get; set; }
    public int MaxExpLevel { get; set; }
    public float MoveSpeed { get; set; } = 1.0f;
    public bool NaturallyFlying { get; private set; }
    public bool Flying
    {
        get => NaturallyFlying || BuffRules.HasBuff(Buffs, BuffKind.Levitation);
        set => NaturallyFlying = value;
    }
    public bool IsBoss { get; set; }
    public int PumpedUp { get; set; }
    public int SplitGeneration { get; set; }
    public bool IsHiddenMimic { get; set; }
    private bool _isPassiveNpc;
    public bool IsPassiveNpc
    {
        get => Kind is MobKind.MirrorImage or MobKind.GhostHero or MobKind.Sheep or MobKind.Ward or MobKind.Lotus or MobKind.EarthGuardian || _isPassiveNpc;
        set => _isPassiveNpc = value;
    }
    public MobAiState AiState
    {
        get;
        set
        {
            field = value;
            if (value != MobAiState.Passive) ExileAlerted = false;
            if (value == MobAiState.Sleeping) ResetEmote();
        }
    } = MobAiState.Sleeping;
    public bool ExileAlerted { get; internal set; }

    // Mob.act 的表情只管显示，不参与察觉判定或存档。受击后等自己的下一次行动才亮起。
    internal MobEmote Emote { get; set; }
    internal bool AlertOnNextAct { get; set; }

    internal void ResetEmote()
    {
        Emote = MobEmote.None;
        AlertOnNextAct = false;
    }

    internal void ShowBeckon()
    {
        if (AiState != MobAiState.Passive && !IsHiddenMimic && !IsPassiveNpc)
            Emote = MobEmote.Alert;
    }

    internal void AlertToHero(int cell)
    {
        if (AiState is MobAiState.Fleeing or MobAiState.Hunting) return;
        AlertOnNextAct = true;
        TargetCell = cell;
        if (AiState == MobAiState.Passive) ExileAlerted = true;
        else AiState = MobAiState.Hunting;
    }

    public int TricksterCombo { get; internal set; }
    public int CrabSteps { get; internal set; }
    public float SentryCharge { get; internal set; }
    public bool IsGhostTarget => Kind is MobKind.FetidRat or MobKind.GnollTrickster or MobKind.GreatCrab;
    // 一区的三种任务怪按小型首领结算，只有正式首领触发封层。
    public bool IsMiniboss => IsGhostTarget;
    public bool IsBossOrMiniboss => IsBoss || IsMiniboss;
    public int? DustAttacks { get; set; }
    // PotCell 为 -1 表示英雄持罐。被盗时仅 PotHolder 有值，失去目标时两者均为空。
    public int? PotCell { get; set; }
    public ActorId? PotHolder { get; internal set; }
    public WandSummon? Summon { get; internal set; }
    public bool Immovable => StationarySummon || Kind == MobKind.Sentry;
    public bool StationarySummon => Kind is MobKind.Ward or MobKind.Lotus;
    public int TargetCell { get; set; } = -1;
    public bool SawHeroLastTurn { get; set; }
    public float NextBuffTickTime { get; set; } = 1.0f;
    public List<ActorBuffState> Buffs { get; } = [];
    // 只在离层时记录剩余行动时间。当前楼层以 ActorModel 为准。
    public float OffFloorDelay { get; set; }
    public List<ItemInstance> StuckMissiles { get; } = [];
    public List<ItemInstance> LootItems { get; } = [];
    internal ItemInstance? StatueArmor => Kind == MobKind.Statue
        ? LootItems.Find(item => item.Definition.Category == ItemCategory.Armor) : null;
    public bool IsAlive => Hp > 0;
    public bool IsPrismatic { get; internal set; }
    public bool IsHeroAlly => ElementalSpell != null || Kind is MobKind.MirrorImage or MobKind.GhostHero or MobKind.Ward or MobKind.EarthGuardian || BuffRules.HasBuff(Buffs, BuffKind.Enthralled) || BuffRules.HasBuff(Buffs, BuffKind.Corruption);
    public bool OozeImmune => Kind == MobKind.Goo;
    public bool IsEnraged => Kind == MobKind.Goo && Hp * 2 <= MaxHp;

    private static MobState CreateGhostTarget(ActorId id, MobKind kind, int cell)
    {
        var (name, hp, attack, defense, damage, dr, exp, cap) = kind switch
        {
            MobKind.FetidRat => ("腐臭老鼠", 20, 12, 5, 4, 1, 4, 5),
            MobKind.GnollTrickster => ("豺狼诡术师", 20, 16, 5, 6, 2, 5, 8),
            MobKind.GreatCrab => ("巨大螃蟹", 25, 12, 0, 7, 4, 6, 9),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        return new MobState
        {
            ActorId = id, Kind = kind, Cell = cell, NameZh = name, AiState = MobAiState.Wandering,
            Hp = hp, MaxHp = hp, AttackSkill = attack, DefenseSkill = defense, DamageMin = 1,
            DamageMax = damage, DrMax = dr, ExpReward = exp, MaxExpLevel = cap
        };
    }

    private static MobState CreateMimic(ActorId actorId, MobKind kind, int cell, int depth)
    {
        bool golden = kind == MobKind.GoldenMimic;
        int level = Math.Max(1, golden ? (int)(depth * 1.33f + .5f) : depth);
        return new MobState()
        {
            ActorId = actorId,
            Kind = kind,
            NameZh = golden ? "金色拟态怪" : "拟态怪",
            Cell = cell,
            Hp = (1 + level) * 6,
            MaxHp = (1 + level) * 6,
            AttackSkill = 6 + level,
            DefenseSkill = 2 + level / 2,
            DamageMin = 1 + level,
            DamageMax = 2 + 2 * level,
            DrMax = 1 + level / 2,
            ExpReward = 0,
            MaxExpLevel = 29,
            IsHiddenMimic = !golden
        };
    }

    public static MobState Create(ActorId actorId, MobKind kind, int cell, int depth = 1) => kind switch
    {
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
        MobKind.Crab => new()
        {
            ActorId = actorId,
            Kind = kind,
            NameZh = "下水道巨蟹",
            Cell = cell,
            Hp = 15,
            MaxHp = 15,
            AttackSkill = 12,
            DefenseSkill = 5,
            DamageMin = 1,
            DamageMax = 7,
            DrMax = 4,
            MoveSpeed = 2.0f,
            ExpReward = 4,
            MaxExpLevel = 9
        },
        MobKind.FetidRat or MobKind.GnollTrickster or MobKind.GreatCrab => CreateGhostTarget(actorId, kind, cell),
        MobKind.Sentry => new()
        {
            ActorId = actorId, Kind = kind, NameZh = "红色哨卫", Cell = cell,
            Hp = 1, MaxHp = 1, IsPassiveNpc = true, AiState = MobAiState.Sleeping
        },
        MobKind.SadGhost => new()
        {
            ActorId = actorId, Kind = kind, NameZh = "悲伤幽灵", Cell = cell,
            Hp = 1, MaxHp = 1, Flying = true, IsPassiveNpc = true, AiState = MobAiState.Wandering
        },
        MobKind.Slime => new()
        {
            ActorId = actorId, Kind = kind, NameZh = "史莱姆", Cell = cell,
            Hp = 20, MaxHp = 20, AttackSkill = 12, DefenseSkill = 5, DamageMin = 2,
            DamageMax = 5, ExpReward = 4, MaxExpLevel = 9
        },
        MobKind.Thief => new()
        {
            ActorId = actorId, Kind = kind, NameZh = "小偷", Cell = cell,
            Hp = 20, MaxHp = 20, AttackSkill = 12, DefenseSkill = 12, DamageMin = 1,
            DamageMax = 10, DrMax = 3, ExpReward = 5, MaxExpLevel = 11
        },
        MobKind.Swarm => new()
        {
            ActorId = actorId,
            Kind = kind,
            NameZh = "苍蝇群",
            Cell = cell,
            Hp = 50,
            MaxHp = 50,
            AttackSkill = 10,
            DefenseSkill = 5,
            DamageMin = 1,
            DamageMax = 4,
            DrMax = 0,
            Flying = true,
            ExpReward = 3,
            MaxExpLevel = 9
        },
        MobKind.Goo => new()
        {
            ActorId = actorId,
            Kind = kind,
            NameZh = "粘咕",
            Cell = cell,
            Hp = 100,
            MaxHp = 100,
            AttackSkill = 10,
            DefenseSkill = 8,
            DamageMin = 1,
            DamageMax = 8,
            DrMax = 2,
            IsBoss = true,
            ExpReward = 10,
            MaxExpLevel = 29
        },
        MobKind.Piranha => new()
        {
            ActorId = actorId,
            Kind = kind,
            NameZh = "深水食人鱼",
            Cell = cell,
            Hp = 10 + Math.Max(1, depth) * 5,
            MaxHp = 10 + Math.Max(1, depth) * 5,
            AttackSkill = 20 + Math.Max(1, depth) * 2,
            DefenseSkill = 10 + Math.Max(1, depth) * 2,
            DamageMin = Math.Max(1, depth),
            DamageMax = 4 + Math.Max(1, depth) * 2,
            DrMax = Math.Max(1, depth),
            MoveSpeed = 2.0f,
            ExpReward = 0,
            MaxExpLevel = 29
        },
        MobKind.Mimic or MobKind.GoldenMimic => CreateMimic(actorId, kind, cell, depth),
        MobKind.NewbornFireElemental => new()
        {
            ActorId = actorId, Kind = kind, Cell = cell, NameZh = "新生火元素", Flying = true,
            Hp = 60, MaxHp = 60, AttackSkill = 15, DefenseSkill = 12, DamageMin = 10, DamageMax = 12,
            DrMax = 5, AiState = MobAiState.Hunting, ExpReward = 10, MaxExpLevel = 12
        },
        MobKind.Wraith => new()
        {
            ActorId = actorId,
            Kind = kind,
            NameZh = "怨灵",
            Cell = cell,
            Hp = 1,
            MaxHp = 1,
            AttackSkill = 10 + Math.Max(1, depth),
            DefenseSkill = (10 + Math.Max(1, depth)) * 5,
            DamageMin = 1 + Math.Max(1, depth) / 2,
            DamageMax = 2 + Math.Max(1, depth),
            DrMax = 0,
            Flying = true,
            AiState = MobAiState.Hunting,
            ExpReward = 0,
            MaxExpLevel = 29
        },
        MobKind.Statue => new()
        {
            ActorId = actorId,
            Kind = kind,
            NameZh = "活化石像",
            Cell = cell,
            Hp = 15 + Math.Max(1, depth) * 5,
            MaxHp = 15 + Math.Max(1, depth) * 5,
            AttackSkill = 9 + Math.Max(1, depth),
            DefenseSkill = 4 + Math.Max(1, depth),
            DamageMin = 2 + Math.Max(1, depth),
            DamageMax = 6 + Math.Max(1, depth) * 2,
            DrMax = Math.Max(1, depth),
            IsPassiveNpc = true,
            AiState = MobAiState.Sleeping,
            ExpReward = 0,
            MaxExpLevel = 29
        },
        MobKind.Ward or MobKind.Lotus or MobKind.EarthGuardian => new()
        {
            ActorId = actorId, Kind = kind, Cell = cell,
            NameZh = kind switch { MobKind.Ward => "哨卫", MobKind.Lotus => "黄金莲", _ => "大地守卫" },
            IsPassiveNpc = true, AiState = MobAiState.Hunting, Flying = kind == MobKind.Ward,
            Hp = 1, MaxHp = 1
        },
        MobKind.Bee => new()
        {
            ActorId = actorId, Kind = kind, NameZh = "金色蜜蜂", Cell = cell, Flying = true,
            AiState = MobAiState.Wandering, Hp = (depth + 2) * 4, MaxHp = (depth + 2) * 4,
            AttackSkill = 9 + depth, DefenseSkill = 9 + depth, DamageMin = (depth + 2) * 4 / 10, DamageMax = depth + 2
        },
        MobKind.Sheep => new()
        {
            ActorId = actorId, Kind = kind, NameZh = "魔法绵羊", Cell = cell, Hp = 1, MaxHp = 1,
            AiState = MobAiState.Wandering, IsPassiveNpc = true
        },
        MobKind.GhostHero => new()
        {
            ActorId = actorId, Kind = kind, NameZh = "悲伤幽灵", Cell = cell, Hp = 40, MaxHp = 40,
            Flying = true, IsPassiveNpc = true, AiState = MobAiState.Wandering, TargetCell = -1
        },
        MobKind.MirrorImage => new()
        {
            ActorId = actorId, Kind = kind, NameZh = "镜像", Cell = cell, Hp = 1, MaxHp = 1,
            DefenseSkill = 1, IsPassiveNpc = true, AiState = MobAiState.Hunting
        },
        MobKind.RatKing => new()
        {
            ActorId = actorId,
            Kind = kind,
            NameZh = "鼠王",
            Cell = cell,
            Hp = 100,
            MaxHp = 100,
            AttackSkill = 0,
            DefenseSkill = 1000,
            DamageMin = 0,
            DamageMax = 0,
            DrMax = 100,
            MoveSpeed = 2.0f,
            IsPassiveNpc = true,
            AiState = MobAiState.Sleeping,
            ExpReward = 0,
            MaxExpLevel = 29
        },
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
    internal ItemInstance[]? BagContents { get; init; }
    public bool Hidden { get; set; }
    public bool FellThroughPit { get; set; }
    public int FuseTurns { get; set; }
    public int Page { get; init; }
    public bool Aflame { get; set; }
    public int? NoiseCountdown { get; set; }
    public bool IsLit => FuseTurns > 0 || NoiseCountdown.HasValue;

    public required int ItemId { get; init; }
    public required GroundItemKind Kind { get; init; }
    public required string DefinitionId { get; init; }
    public required int Quantity { get; set; }
    public int Level { get; set; }
    public bool Identified { get; set; } = true;
    public bool Cursed { get; set; }
    public bool CursedKnown { get; set; }
    public int MissileSetId { get; init; }
    public EquipmentAugment Augment { get; set; }
    public float Durability
    {
        get;
        set
        {
            field = value;
            SpentTipDurability = null;
        }
    } = EquipmentRules.MaxMissileDurability;
    internal float? SpentTipDurability { get; set; }
    public int CurCharges { get; set; }
    public int MaxCharges { get; set; }
    public float PartialCharge { get; set; }
    public bool CurChargeKnown { get; set; }
    public string? ImbuedWandId { get; set; }
    public RegrowthUsage? Regrowth { get; set; }
    public int ResinBonus { get; set; }
    public ClassArmorState? ClassArmor { get; set; }
    public EquipmentBonuses Bonuses { get; set; }
    public SealLink? Seal { get; set; }
    public WeaponModifier? Modifier { get; set; }
    public ArmorGlyph? Glyph { get; set; }
    public bool IdentificationReady { get; set; }
    public float AvailableUsesToId { get; set; }
    public float UsesLeftToId { get; set; }
    public required int Cell { get; set; }
    public ArtifactState? Artifact { get; set; }
    public ItemInstance? GhostWeapon { get; set; }
    public ItemInstance? GhostArmor { get; set; }

    internal void CopyKnowledge(ItemInstance item)
    {
        CursedKnown = item.CursedKnown;
        Identified = item.Identified;
        IdentificationReady = item.IdentificationReady;
        AvailableUsesToId = item.AvailableUsesToId;
        UsesLeftToId = item.UsesLeftToId;
    }

    public ItemInstance ToItemInstance()
    {
        var inst = new ItemInstance
        {
            BagContents = BagContents,
            ItemId = ItemId,
            DefinitionId = DefinitionId,
            Quantity = Quantity,
            Level = Level,
            Identified = Identified,
            Cursed = Cursed,
            CursedKnown = CursedKnown,
            MissileSetId = MissileSetId,
            Augment = Augment,
            Durability = Durability,
            SpentTipDurability = SpentTipDurability,
            CurCharges = CurCharges,
            MaxCharges = MaxCharges,
            PartialCharge = PartialCharge,
            CurChargeKnown = CurChargeKnown,
            ImbuedWandId = ImbuedWandId,
            Regrowth = Regrowth,
            ResinBonus = ResinBonus,
            Artifact = Artifact,
            GhostWeapon = GhostWeapon?.CloneWithNewId(GhostWeapon.ItemId, 1),
            GhostArmor = GhostArmor?.CloneWithNewId(GhostArmor.ItemId, 1),
            ClassArmor = ClassArmor,
            Bonuses = Bonuses,
            Seal = Seal,
            Modifier = Modifier,
            Glyph = Glyph,
            IdentificationReady = IdentificationReady,
            AvailableUsesToId = AvailableUsesToId,
            UsesLeftToId = UsesLeftToId
        };
        if (inst.Definition.Category == ItemCategory.Wand && inst.MaxCharges <= 0)
            inst.InitializeMagicState();
        else if (inst.Definition.Category == ItemCategory.Ring && !inst.Identified && !inst.IdentificationReady && inst.UsesLeftToId <= 0f)
            inst.UsesLeftToId = WandAndRingRules.RingLevelsToIdentify;
        return inst;
    }

    public static GroundItemState FromItemInstance(ItemInstance item, int cell, int page = 0) => new()
    {
        Page = page,
        BagContents = item.BagContents,
        ItemId = item.ItemId,
        Kind = InferGroundKind(item.DefinitionId),
        DefinitionId = item.DefinitionId,
        Quantity = item.Quantity,
        Level = item.Level,
        Identified = item.Identified,
        Cursed = item.Cursed,
        CursedKnown = item.CursedKnown,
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
        GhostWeapon = item.GhostWeapon?.CloneWithNewId(item.GhostWeapon.ItemId, 1),
        GhostArmor = item.GhostArmor?.CloneWithNewId(item.GhostArmor.ItemId, 1),
        ClassArmor = item.ClassArmor,
        Bonuses = item.Bonuses,
        Seal = item.Seal,
        Modifier = item.Modifier,
        Glyph = item.Glyph,
        IdentificationReady = item.IdentificationReady,
        AvailableUsesToId = item.AvailableUsesToId,
        UsesLeftToId = item.UsesLeftToId,
        Cell = cell
    };

    public static GroundItemKind InferGroundKind(string definitionId) => definitionId switch
    {
        ItemDefinitionId.Gold => GroundItemKind.Gold,
        ItemDefinitionId.Dewdrop => GroundItemKind.Dewdrop,
        ItemDefinitionId.PotionHealing => GroundItemKind.HealingPotion,
        ItemDefinitionId.Ration => GroundItemKind.Ration,
        ItemDefinitionId.PotionStrength => GroundItemKind.StrengthPotion,
        ItemDefinitionId.ScrollUpgrade => GroundItemKind.UpgradeScroll,
        ItemDefinitionId.ScrollIdentify => GroundItemKind.IdentifyScroll,
        _ => GroundItemKind.Equipment
    };
}

public sealed record ReturningBoomerang(ItemInstance Item, int From, int Destination, int Remaining)
{
    public const int FlightTicks = 5;
}

public sealed record WandCountdown(int Cell, int Remaining, bool SpareAllies = false);

public sealed record KeyWall(TerrainType Original, int Turns);

public sealed partial class FloorRuntimeState
{
    internal float LotusPreservation(int cell)
    {
        float chance = 0;
        foreach (var lotus in Mobs.Values)
            if (lotus is { IsAlive: true, Kind: MobKind.Lotus, Summon: { Level: var level } }
                && Size.EuclideanDistanceSquared(cell, lotus.Cell) <= (long)level * level)
                chance = Math.Max(chance, .4f + .04f * level);
        return Math.Min(1, chance);
    }

    internal IEnumerable<(string Id, int InstanceId, ArtifactState State)> EnumerateArtifacts()
    {
        foreach (var item in Items.Concat(FallingItems))
            if (item.Artifact is { } state) yield return (item.DefinitionId, item.ItemId, state);
        foreach (var item in Heaps.Values.SelectMany(h => h.Items)
                     .Concat(Mobs.Values.SelectMany(m => m.LootItems.Concat(m.StuckMissiles))))
            if (item.Artifact is { } state) yield return (item.DefinitionId, item.ItemId, state);
    }

    public void AssignSite(WandmakerSite? maker = null, SmithSite? smith = null, VaultSite? vault = null)
    {
        if (Wandmaker != null || Smith != null || Vault != null ||
            maker?.Valid(FloorId, Size) == false || smith?.Valid(FloorId, Size) == false ||
            vault?.Valid(FloorId, Size) == false || maker == null && smith == null && vault == null)
            throw new ArgumentException("Incompatible or duplicate quest location.");
        Wandmaker = maker;
        Smith = smith;
        Vault = vault;
    }

    public WandmakerSite? Wandmaker { get; internal set; }
    public ItemInstance? SmithPickaxe { get; internal set; }
    public SmithSite? Smith { get; internal set; }
    public VaultSite? Vault { get; internal set; }
    public bool KeysReplaced { get; set; }
    public Dictionary<int, KeyWall> KeyWalls { get; } = [];
    private TerrainFlags[]? _flagsCache;
    private bool[]? _discoverableCache;
    private bool[]? _openSpaceCache;

    public required FloorId FloorId { get; init; }
    public required int Depth { get; init; }
    public GroundItemSpec? SacrificePrize { get; internal set; }
    public int SacrificeRemaining { get; internal set; }
    internal const int InitialSacrificeSpawns = 3;
    public int SacrificeBonusSpawns { get; internal set; } = InitialSacrificeSpawns;
    internal HashSet<ActorId>? SacrificeMarks { get; set; }
    public SewerDropCounts Drops { get; internal set; }
    public DungeonRoom? WeakFloor { get; internal set; }
    public DungeonRoom? PitRoom { get; internal set; }
    public Dictionary<int, int> ToxicGas { get; } = [];
    public Dictionary<int, int> ParalyticGas { get; } = [];
    public Dictionary<int, int> CorrosiveGas { get; } = [];
    public int CorrosiveGasStrength { get; internal set; }
    public int PotionCorrosionStrength => 2 + Depth / 5;
    public Dictionary<int, int> SmokeScreen { get; } = [];
    public Dictionary<int, int> LiquidFire { get; } = [];
    public Dictionary<int, int> Regrowth { get; } = [];
    public Dictionary<int, int> Freezing { get; } = [];
    public Dictionary<int, int> StormCloud { get; } = [];
    public Dictionary<int, int> Electricity { get; } = [];
    public Dictionary<int, int> Blizzard { get; } = [];
    public Dictionary<int, int> Inferno { get; } = [];
    public Dictionary<int, int> StenchGas { get; } = [];
    public Dictionary<int, int> ConfusionGas { get; } = [];
    public List<ReturningBoomerang> ReturningBoomerangs { get; } = [];
    public List<WandCountdown> Novas { get; } = [];
    public WandCountdown? Sinkhole { get; set; }
    // 只在本次结算内传递坠落结果，换层前清除。
    internal bool PitTriggered { get; set; }
    internal int? CurseReturnDepth { get; set; }
    public List<GroundItemState> FallingItems { get; } = [];
    private SewerGenerationState? _generation;
    public SewerGenerationState? Generation { get => _generation; init => _generation = value; }
    internal void RestoreLootHistory(SewerGenerationState history) => _generation = history;
    public float RespawnProgress { get; set; }
    public required long FloorSeed { get; init; }
    public required GridSize Size { get; init; }
    public required TerrainType[] Terrain { get; init; }
    public required byte[] TileVariance { get; init; }
    public required int EntranceCell { get; init; }
    public required int ExitCell { get; init; }
    public required FloorVisibilityState Visibility { get; init; }
    public bool IsBossFloor { get; set; }
    public bool IsLocked { get; set; }
    public bool BossDefeated { get; set; }
    public GooBattle? Battle { get; internal set; }
    public bool RegenOn => !IsLocked || Battle is { RegenTurns: >= 1 };
    // 战利品结算与存读共用同一份本层钥匙计数。
    public long WornKeyCount(HeroKeyRingState ring) => ring.GetCount(Depth, KeyKind.Worn)
        + Items.Where(i => i.DefinitionId == ItemDefinitionId.WornKey).Sum(i => (long)i.Quantity)
        + Heaps.Values.SelectMany(h => h.Items).Where(i => i.DefinitionId == ItemDefinitionId.WornKey).Sum(i => (long)i.Quantity);

    public bool AtSewerExit(int cell) => FloorId is { Depth: 5, Branch: 0 } && BossDefeated && !IsLocked
        && cell == ExitCell && Terrain[cell] == TerrainType.UnlockedExit;
    public Dictionary<int, TrapRuntimeState> Traps { get; } = [];
    public Dictionary<int, PlantRuntimeState> Plants { get; } = [];
    public Dictionary<int, GroundHeapState> Heaps { get; } = [];
    public Dictionary<int, WellKind> Wells { get; } = [];
    public Dictionary<ActorId, MobState> Mobs { get; } = [];
    // 同格散落物按堆底到堆顶排列，尾部优先拾取。
    public List<GroundItemState> Items { get; } = [];
    public int TerrainCacheVersion { get; private set; }

    /// <summary>
    /// 修改单格地形并维护 Trap/Plant 归属及派生标志/openSpace 缓存（对应原版 Level.set，GRID-03）。
    /// </summary>
    public void SetTerrain(int cell, TerrainType terrain)
    {
        if (!Size.ContainsCell(cell))
            throw new ArgumentOutOfRangeException(nameof(cell), cell, $"Cell index must be in [0, {Size.Length - 1}].");

        Terrain[cell] = terrain;
        if (terrain != TerrainType.Wall) KeyWalls.Remove(cell);
        if (!TerrainRules.IsTrapTerrain(terrain))
            Traps.Remove(cell);
        if (terrain == TerrainType.Chasm || (TerrainRules.GetBaseFlags(terrain) & TerrainFlags.Solid) != 0)
            Plants.Remove(cell);

        if (_discoverableCache is not null)
            TerrainRules.UpdateDiscoverable(Size, Terrain, _discoverableCache, cell);
        if (_flagsCache is not null)
        {
            TerrainRules.UpdateCellFlags(Size, Terrain, _flagsCache, cell);
            if (EternalFire.Contains(cell)) _flagsCache[cell] &= ~(TerrainFlags.Passable | TerrainFlags.Avoid);
            if (_openSpaceCache is not null)
                TerrainRules.UpdateOpenSpace(Size, _flagsCache, _openSpaceCache, cell);
        }
        TerrainCacheVersion++;
    }

    public ReadOnlySpan<TerrainFlags> GetCachedFlags()
    {
        if (_flagsCache is null)
        {
            _flagsCache = TerrainRules.BuildFlagMap(Size, Terrain);
            // 魔焰挡住步行和漂浮，不额外遮挡视线或改写地形。
            foreach (int cell in EternalFire)
                _flagsCache[cell] &= ~(TerrainFlags.Passable | TerrainFlags.Avoid);
        }
        return _flagsCache;
    }

    public ReadOnlySpan<bool> GetCachedOpenSpace()
    {
        _openSpaceCache ??= TerrainRules.BuildOpenSpaceMask(Size, GetCachedFlags());
        return _openSpaceCache;
    }

    public ReadOnlySpan<bool> GetCachedDiscoverable() =>
        _discoverableCache ??= TerrainRules.BuildDiscoverableMask(Size, Terrain);

    public void InvalidateTerrainCache()
    {
        _flagsCache = null;
        _openSpaceCache = null;
        _discoverableCache = null;
        TerrainCacheVersion++;
    }
}
