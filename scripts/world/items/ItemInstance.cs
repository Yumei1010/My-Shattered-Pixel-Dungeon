namespace MyShatteredPixelDungeon.scripts.world.items;

/// <summary>
/// 业务物品实例（唯一 ItemId，支持堆叠、强化等级、鉴定/诅咒状态、耐久与法杖充能，无 Godot 依赖）。
/// </summary>
public sealed class ItemInstance
{
    // 0 表示未放入专用袋，装备与地面归属由所在集合决定。
    public int ContainerId { get; internal set; }
    // 只有脱离英雄背包的专用袋才持有内容物。携带时统一由 ContainerId 索引。
    internal ItemInstance[]? BagContents { get; set; }
    internal bool Retired { get; set; }
    public required int ItemId { get; init; }
    public required string DefinitionId { get; set; }
    // 新组沿用最初的实例 ID。拆分保留组号，0 表示旧档无组别或普通飞镖。
    public const int MissileSetSize = 3;
    private int? _missileSetId;
    public int MissileSetId
    {
        get => _missileSetId ?? (Definition is { Category: ItemCategory.MissileWeapon, Upgradable: true } ? ItemId : 0);
        internal set => _missileSetId = value;
    }
    public int Quantity { get; set; } = 1;
    private int _level;
    public int Level
    {
        get => _level;
        set { _level = value; SyncStaffCapacity(); }
    }
    public bool Identified { get; set; } = true;
    public bool Cursed { get; set; }
    public bool CursedKnown { get; set; }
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

    // 法杖充能与被动鉴定进度（戒指也复用 UsesLeftToId 记录升级经验鉴定进度）
    public int CurCharges { get; set; }
    public int MaxCharges { get; set; }
    public float PartialCharge { get; set; }
    public bool CurChargeKnown { get; set; }
    // 注入的法杖不再独立持有 ID，充能、升级和快捷槽都跟随武器。
    public string? ImbuedWandId { get; internal set; }
    public RegrowthUsage? Regrowth { get; internal set; }
    public int ResinBonus { get; internal set; }
    public string? CastWandId => ImbuedWandId ?? (Definition.Category == ItemCategory.Wand ? DefinitionId : null);
    public bool CursedZap => Cursed || ImbuedWandId != null && WeaponModifierRules.IsCurse(Modifier);

    internal void SetImbuement(string id, int charges, float partial = 0, RegrowthUsage? growth = null)
    {
        ImbuedWandId = id;
        Regrowth = growth;
        CurChargeKnown = true;
        CurCharges = charges;
        PartialCharge = partial;
        SyncStaffCapacity();
    }

    private void SyncStaffCapacity()
    {
        if (ImbuedWandId == null) return;
        MaxCharges = WandAndRingRules.StaffCapacity(ItemCatalog.Get(ImbuedWandId), EquipmentLevel);
        CurCharges = Math.Min(CurCharges, MaxCharges);
        if (CurCharges == MaxCharges) PartialCharge = 0;
    }

    public ArtifactState? Artifact { get; internal set; }
    public ItemInstance? GhostWeapon { get; internal set; }
    public ItemInstance? GhostArmor { get; internal set; }
    public ClassArmorState? ClassArmor { get; internal set; }
    public SealLink? Seal { get; set; }
    private EquipmentBonuses _bonuses;
    public EquipmentBonuses Bonuses
    {
        get => _bonuses;
        internal set { _bonuses = value; SyncStaffCapacity(); }
    }
    private WeaponModifier? _modifier;
    public WeaponModifier? Modifier
    {
        get => _modifier;
        set
        {
            if (Bonuses.CurseInfused && _modifier != null && !WeaponModifierRules.IsCurse(value))
                Bonuses = Bonuses with { CurseInfused = false };
            _modifier = value;
        }
    }
    public WeaponModifier? VisibleModifier => !CursedKnown && WeaponModifierRules.IsCurse(Modifier) ? null : Modifier;
    private ArmorGlyph? _glyph;
    public ArmorGlyph? Glyph
    {
        get => _glyph;
        set
        {
            if (Bonuses.CurseInfused && _glyph != null && value?.Grade != GlyphGrade.Curse)
                Bonuses = Bonuses with { CurseInfused = false };
            _glyph = value;
        }
    }
    public ArmorGlyph? VisibleGlyph => Glyph?.Grade == GlyphGrade.Curse && !CursedKnown ? null : Glyph;
    private bool _identificationReady;
    public bool IdentificationReady
    {
        get => _identificationReady && !Identified && UsesLeftToId == 0;
        set => _identificationReady = value;
    }
    public float AvailableUsesToId { get; set; }
    public float UsesLeftToId { get; set; }

    // 注入魔杖和分解只转移永久等级，估价与施法使用实际等级。
    internal int PermanentLevel => Level - ResinBonus;
    public int EquipmentLevel => Bonuses.ApplyLevel(PermanentLevel) + ResinBonus;

    // 树脂提供临时等级。正式升级先把一层临时等级转正，不能重复叠加。
    internal void UpgradeLevel()
    {
        if (ResinBonus > 0) ResinBonus--;
        else Level++;
    }

    internal void RefreshWandCapacity()
    {
        MaxCharges = WandAndRingRules.ComputeWandMaxCharges(Definition, EquipmentLevel);
        CurCharges = Math.Min(CurCharges, MaxCharges);
        if (CurCharges == MaxCharges) PartialCharge = 0;
    }
    public int EffectiveLevel(int heroLevel) =>
        DefinitionId == ItemDefinitionId.SpiritBow ? Bonuses.ApplyLevel(SpiritBowRules.Level(heroLevel)) : EquipmentLevel;

    public bool CanUpgrade => Definition.Upgradable && (Definition.Category != ItemCategory.Seal || Level == 0);

    // 精通作用于实例，目录与其他同种装备仍使用原始需求。
    private ItemDefinition? _masteredDefinition;
    public ItemDefinition Definition
    {
        get
        {
            var def = ClassArmor is { } armor
                ? ClassArmorRules.Definition(DefinitionId, armor.Tier) : ItemCatalog.Get(DefinitionId);
            if (!Bonuses.Mastered) return def;
            if (_masteredDefinition?.Id != def.Id || _masteredDefinition.Tier != def.Tier)
                _masteredDefinition = def with { StrengthOffset = def.StrengthOffset - 2 };
            return _masteredDefinition;
        }
    }

    public static ItemInstance Create(int itemId, string definitionId, int quantity, int level,
        bool identified, bool cursed, random.IRandomStream? artifactRandom = null, string? spellbookPages = null)
    {
        var item = new ItemInstance
        {
            ItemId = itemId, DefinitionId = definitionId, Quantity = quantity,
            Level = level, Identified = identified, Cursed = cursed
        };
        if (definitionId == ItemDefinitionId.CorpseDust) item.Cursed = item.CursedKnown = true;
        if (ClassArmorRules.IsClassArmor(definitionId)) item.ClassArmor = new(5, 0);
        if (spellbookPages != null)
        {
            if (definitionId != ItemDefinitionId.UnstableSpellbook || !SpellbookRules.ValidPages(spellbookPages, level))
                throw new ArgumentException("Invalid generated spellbook pages.", nameof(spellbookPages));
            ArtifactRules.Initialize(item, null, spellbookPages);
        }
        item.InitializeMagicState(artifactRandom);
        return item;
    }

    public void InitializeMagicState(random.IRandomStream? artifactRandom = null)
    {
        var def = Definition;
        if (def.Category == ItemCategory.Trinket && Level is < 0 or > TrinketRules.MaxLevel)
            throw new ArgumentOutOfRangeException(nameof(Level));
        if (def.Category == ItemCategory.Artifact)
        {
            if (Artifact == null) ArtifactRules.Initialize(this, artifactRandom);
            CursedKnown = Identified;
        }
        else if (def.Category == ItemCategory.Wand)
        {
            MaxCharges = WandAndRingRules.ComputeWandMaxCharges(def, EquipmentLevel);
            if (CurCharges <= 0 || CurCharges > MaxCharges)
                CurCharges = MaxCharges;
            CurChargeKnown = Identified;
            CursedKnown = Identified;
            UsesLeftToId = Identified ? 0f : WandAndRingRules.WandUsesToIdentify;
            AvailableUsesToId = UsesLeftToId / 2;
        }
        else if (def.Category == ItemCategory.Ring)
        {
            CursedKnown = Identified;
            UsesLeftToId = Identified ? 0f : WandAndRingRules.RingLevelsToIdentify;
        }
        else if (Identified)
        {
            CursedKnown = true;
        }
    }

    // 易爆额外损耗只作用于飞出的那枚，最低留 1。随后才按常规规则向母堆扣一次。
    internal void DamageFromExplosion(float wear) => Durability = Math.Max(1, Durability - 9 * wear);

    // 原版母堆仅受落点保护时可能扣至非正。存档要求严格正值，
    // 用远小于正常扣损精度的正数标识已用完的镖头，下一击即使完全保护也应脱落。
    private const float SpentTip = 1e-20f;
    internal float RemainingMissileDurability =>
        Durability == SpentTip && DartRules.IsTipped(DefinitionId) ? 0f : Durability;

    // 每堆只有一枚可以有损耗。拆分投出时消耗母堆的耐久，损坏时销毁飞出的那枚。
    public bool ApplyMissileWear(ItemInstance? parent, float wear, float? stackWear = null)
    {
        var owner = parent ?? this;
        if (owner.RemainingMissileDurability > wear)
        {
            owner.Durability -= parent != null ? stackWear ?? wear : wear;
            if (owner.Durability <= 0)
            {
                float spent = owner.Durability;
                owner.Durability = SpentTip;
                if (DartRules.IsTipped(owner.DefinitionId) && spent != FirstSpentTip)
                    owner.SpentTipDurability = spent;
            }
            return true;
        }
        Durability = 0;
        if (parent != null) parent.Durability = EquipmentRules.MaxMissileDurability;
        return false;
    }

    internal void MergeMissileKnowledge(ItemInstance source)
    {
        CursedKnown |= source.CursedKnown;
        Identified |= source.Identified;
        if (!Identified && (IdentificationReady || source.IdentificationReady))
        {
            UsesLeftToId = AvailableUsesToId = 0;
            IdentificationReady = true;
            return;
        }
        if (Identified)
            UsesLeftToId = AvailableUsesToId = 0;
        else if (source.UsesLeftToId > 0 && (UsesLeftToId == 0 || source.UsesLeftToId < UsesLeftToId))
        {
            // 同组拆出的副本不能重复累加命中数或补充可用次数。
            UsesLeftToId = source.UsesLeftToId;
            AvailableUsesToId = source.AvailableUsesToId;
        }
        else if (source.UsesLeftToId == UsesLeftToId)
            AvailableUsesToId = Math.Max(AvailableUsesToId, source.AvailableUsesToId);
    }

    // 旧档只有耗尽标记，按从满耐久扣一次还原。其他余量另存，合堆时才参与运算。
    private const float MaxTipWear = EquipmentRules.MaxMissileDurability + .001f;
    private const float FirstSpentTip = EquipmentRules.MaxMissileDurability - MaxTipWear;
    private float TipDurability => Durability == SpentTip ? SpentTipDurability ?? FirstSpentTip : Durability;

    internal static bool ValidSpentTip(string id, float durability, float? spent) =>
        spent == null || durability == SpentTip && DartRules.IsTipped(id) &&
        float.IsFinite(spent.Value) && spent.Value is >= -MaxTipWear and <= 0f;

    internal (int Plain, float Durability) MergeTips(ItemInstance source)
    {
        const float full = EquipmentRules.MaxMissileDurability;
        // 与 MissileWeapon.merge 一样先相加再减满耐久，返还数量不能超过两堆总数。
        float remaining = TipDurability + source.TipDurability - full;
        int plain = 0;
        while (remaining <= 0 && plain < Quantity + source.Quantity)
        {
            plain++;
            remaining += full;
        }
        return (plain, remaining);
    }

    internal int MergeStack(ItemInstance source)
    {
        int plain = 0;
        int total = checked(Quantity + source.Quantity);
        CursedKnown |= source.CursedKnown;
        if (Definition.Category == ItemCategory.MissileWeapon)
        {
            if (MissileSetId != 0) MergeMissileKnowledge(source);
            var previous = Modifier;
            if (source.ModifierPriority > ModifierPriority)
            {
                Modifier = source.Modifier;
                Cursed = source.Bonuses.CurseInfused ? Cursed || source.Cursed : source.Cursed;
            }
            Bonuses = new(Bonuses.Hardened || source.Bonuses.Hardened,
                Bonuses.CurseInfused || source.Bonuses.CurseInfused, Bonuses.Mastered || source.Bonuses.Mastered);
            if (previous?.Id == WeaponModifierRules.Explosive && source.Modifier?.Id == WeaponModifierRules.Explosive)
                Modifier = previous with { Durability = previous.Durability + source.Modifier.Durability - 100 };
            // 一堆只有首件记录剩余耐久，合并两件残损品时扣除重复的满耐久。
            if (DartRules.IsTipped(DefinitionId))
            {
                (plain, Durability) = MergeTips(source);
                total -= plain;
            }
            else
            {
                Durability -= EquipmentRules.MaxMissileDurability - source.Durability;
                if (Durability <= 0)
                {
                    total--;
                    Durability += EquipmentRules.MaxMissileDurability;
                }
            }
        }
        Quantity = total;
        source.Retired = true;
        return plain;
    }

    // 同组同真等级的散件可回收，优先保留注能，其次是正面附魔、空白、普通诅咒。
    private int ModifierPriority => Bonuses.CurseInfused ? 3 : Modifier == null ? 1 : WeaponModifierRules.IsCurse(Modifier) ? 0 : 2;

    public bool CanStackWith(ItemInstance other)
    {
        ArgumentNullException.ThrowIfNull(other);
        var def = Definition;
        if (!def.Stackable || !string.Equals(DefinitionId, other.DefinitionId, StringComparison.Ordinal))
            return false;

        if (MissileSetId != other.MissileSetId) return false;
        if (MissileSetId != 0 && def.Category == ItemCategory.MissileWeapon)
            return Level == other.Level;
        if (Modifier?.Id != other.Modifier?.Id) return false;

        // 药剂与卷轴共享类型知识，仍需保留不同的诅咒状态。
        if (def.UsesAppearanceTable)
            return Level == other.Level && Cursed == other.Cursed;

        return Level == other.Level
               && Identified == other.Identified
               && Cursed == other.Cursed;
    }

    public string FormatDisplayNameZh(bool typeIdentified = true) =>
        FormatDisplayNameZh(idTable: null, fallbackTypeIdentified: typeIdentified);

    public string FormatDisplayNameZh(RunIdentificationTable? idTable, bool fallbackTypeIdentified = true, int heroLevel = 0)
    {
        var def = Definition;
        var typeKnown = idTable is not null
            ? idTable.IsTypeIdentified(DefinitionId)
            : (!def.UsesAppearanceTable || fallbackTypeIdentified);

        var baseName = idTable is not null
            ? idTable.ResolveBaseNameZh(DefinitionId)
            : (typeKnown ? def.NameZh : def.UnidentifiedNameZh);

        if (ImbuedWandId is { } wand)
            baseName = ItemCatalog.Get(wand).NameZh.Replace("法杖", "魔杖", StringComparison.Ordinal);

        // 鉴定决定可见属性，未知类型沿用本局外观名。
        if (def.Category == ItemCategory.Ring)
        {
            bool known = typeKnown && Identified;
            var prefix = Cursed && (CursedKnown || known) ? "诅咒" : string.Empty;
            var levelTag = known && Level > 0 ? $" +{Level}" : string.Empty;
            return $"{prefix}{baseName}{levelTag}";
        }

        if (def.Category == ItemCategory.Trinket) return Level > 0 ? $"{baseName} +{Level}" : baseName;

        if (def.Category == ItemCategory.Artifact)
        {
            string prefix = CursedKnown && Cursed ? "诅咒" : string.Empty;
            string level = Identified && Level > 0 ? $" +{ArtifactRules.DisplayLevel(def.Id, Level)}" : string.Empty;
            return $"{prefix}{baseName}{level}";
        }

        if (def.Upgradable || def.Category == ItemCategory.SpiritBow)
        {
            var level = EffectiveLevel(heroLevel);
            var prefix = def.Category != ItemCategory.Wand && Cursed && (CursedKnown || Identified) ? "诅咒" : string.Empty;
            var levelTag = Identified && level > 0 ? $" +{level}" : string.Empty;
            var qtyTag = def.Stackable && Quantity > 1 ? $" ×{Quantity}" : string.Empty;
            var glyphPrefix = VisibleGlyph is { } glyph ? ArmorGlyphRules.Prefix(glyph) : string.Empty;
            if (VisibleModifier is { } mod) glyphPrefix = WeaponModifierRules.Prefix(mod);
            return $"{prefix}{glyphPrefix}{baseName}{levelTag}{qtyTag}";
        }

        return Quantity > 1 ? $"{baseName} ×{Quantity}" : baseName;
    }

    // 跨归属时保留逻辑 ID，旧持有者留下的对象不可再次入包。
    internal ItemInstance ReleaseOwnership()
    {
        var detached = CloneWithNewId(ItemId, Quantity);
        Retired = true;
        ContainerId = 0;
        return detached;
    }

    public ItemInstance CloneWithNewId(int newItemId, int quantity) => new()
    {
        ItemId = newItemId,
        MissileSetId = MissileSetId,
        DefinitionId = DefinitionId,
        Quantity = quantity,
        Level = Level,
        Identified = Identified,
        Cursed = Cursed,
        CursedKnown = CursedKnown,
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
}
