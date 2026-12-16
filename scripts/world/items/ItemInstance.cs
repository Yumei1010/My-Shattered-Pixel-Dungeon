namespace MyShatteredPixelDungeon.scripts.world.items;

/// <summary>
/// 业务物品实例（唯一 ItemId，支持堆叠、强化等级、鉴定/诅咒状态、耐久与法杖充能，无 Godot 依赖）。
/// </summary>
public sealed class ItemInstance
{
    public required int ItemId { get; init; }
    public required string DefinitionId { get; set; }
    public int Quantity { get; set; } = 1;
    public int Level { get; set; }
    public bool Identified { get; set; } = true;
    public bool Cursed { get; set; }
    public bool CursedKnown { get; set; }
    public float Durability { get; set; } = EquipmentRules.MaxMissileDurability;

    // 法杖充能与被动鉴定进度（戒指也复用 UsesLeftToId 记录升级经验鉴定进度）
    public int CurCharges { get; set; }
    public int MaxCharges { get; set; }
    public float PartialCharge { get; set; }
    public bool CurChargeKnown { get; set; }
    public SealLink? Seal { get; set; }
    public ArmorGlyph? Glyph { get; set; }
    public float AvailableUsesToId { get; set; }
    public float UsesLeftToId { get; set; }

    public bool CanUpgrade => Definition.Upgradable && (Definition.Category != ItemCategory.Seal || Level == 0);

    public ItemDefinition Definition => ItemCatalog.Get(DefinitionId);

    public static ItemInstance Create(int itemId, string definitionId, int quantity, int level,
        bool identified, bool cursed)
    {
        var item = new ItemInstance
        {
            ItemId = itemId, DefinitionId = definitionId, Quantity = quantity,
            Level = level, Identified = identified, Cursed = cursed
        };
        item.InitializeMagicState();
        return item;
    }

    public void InitializeMagicState()
    {
        var def = Definition;
        if (def.Category == ItemCategory.Wand)
        {
            MaxCharges = WandAndRingRules.ComputeWandMaxCharges(def, Level);
            if (CurCharges <= 0 || CurCharges > MaxCharges)
                CurCharges = MaxCharges;
            CurChargeKnown = Identified;
            CursedKnown = Identified;
            UsesLeftToId = Identified ? 0f : WandAndRingRules.WandUsesToIdentify;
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

    public bool CanStackWith(ItemInstance other)
    {
        ArgumentNullException.ThrowIfNull(other);
        var def = Definition;
        if (!def.Stackable || !string.Equals(DefinitionId, other.DefinitionId, StringComparison.Ordinal))
            return false;

        // 药剂/卷轴由单局识别表共享类型知识，同定义即可直接合并堆叠。
        if (def.UsesAppearanceTable)
            return true;

        return Level == other.Level
               && Identified == other.Identified
               && Cursed == other.Cursed;
    }

    public string FormatDisplayNameZh(bool typeIdentified = true) =>
        FormatDisplayNameZh(idTable: null, fallbackTypeIdentified: typeIdentified);

    public string FormatDisplayNameZh(RunIdentificationTable? idTable, bool fallbackTypeIdentified = true)
    {
        var def = Definition;
        var typeKnown = idTable is not null
            ? idTable.IsTypeIdentified(DefinitionId)
            : (!def.UsesAppearanceTable || fallbackTypeIdentified);

        var baseName = idTable is not null
            ? idTable.ResolveBaseNameZh(DefinitionId)
            : (typeKnown ? def.NameZh : def.UnidentifiedNameZh);

        if (def.Category == ItemCategory.Ring)
        {
            if (!typeKnown)
            {
                var cursePrefix = (CursedKnown && Cursed) ? "诅咒" : string.Empty;
                return $"{cursePrefix}{baseName}";
            }

            var prefix = !Identified
                ? ((CursedKnown && Cursed) ? "诅咒" : "未鉴定")
                : (Cursed ? "诅咒" : string.Empty);
            var levelTag = Identified && Level > 0 ? $" +{Level}" : string.Empty;
            return $"{prefix}{baseName}{levelTag}";
        }

        if (def.Upgradable)
        {
            var prefix = !Identified
                ? ((CursedKnown && Cursed) ? "诅咒" : "未鉴定")
                : (Cursed ? "诅咒" : string.Empty);
            var levelTag = Identified && Level > 0 ? $" +{Level}" : string.Empty;
            var qtyTag = def.Stackable && Quantity > 1 ? $" ×{Quantity}" : string.Empty;
            return $"{prefix}{baseName}{levelTag}{qtyTag}";
        }

        return Quantity > 1 ? $"{baseName} ×{Quantity}" : baseName;
    }

    public ItemInstance CloneWithNewId(int newItemId, int quantity) => new()
    {
        ItemId = newItemId,
        DefinitionId = DefinitionId,
        Quantity = quantity,
        Level = Level,
        Identified = Identified,
        Cursed = Cursed,
        CursedKnown = CursedKnown,
        Durability = Durability,
        CurCharges = CurCharges,
        MaxCharges = MaxCharges,
        PartialCharge = PartialCharge,
        CurChargeKnown = CurChargeKnown,
        Seal = Seal,
        Glyph = Glyph,
        AvailableUsesToId = AvailableUsesToId,
        UsesLeftToId = UsesLeftToId
    };
}
