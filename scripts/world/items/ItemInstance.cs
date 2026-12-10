namespace MyShatteredPixelDungeon.scripts.world.items;

/// <summary>
/// 业务物品实例（唯一 ItemId，支持堆叠、强化等级、鉴定状态与诅咒标记，无 Godot 依赖）。
/// </summary>
public sealed class ItemInstance
{
    public required int ItemId { get; init; }
    public required string DefinitionId { get; init; }
    public int Quantity { get; set; } = 1;
    public int Level { get; set; }
    public bool Identified { get; set; } = true;
    public bool Cursed { get; set; }
    public float Durability { get; set; } = EquipmentRules.MaxMissileDurability;

    public ItemDefinition Definition => ItemCatalog.Get(DefinitionId);

    public bool CanStackWith(ItemInstance other)
    {
        ArgumentNullException.ThrowIfNull(other);
        var def = Definition;
        return def.Stackable
               && string.Equals(DefinitionId, other.DefinitionId, StringComparison.Ordinal)
               && Level == other.Level
               && Identified == other.Identified
               && Cursed == other.Cursed;
    }

    public string FormatDisplayNameZh(bool typeIdentified = true)
    {
        var def = Definition;
        var baseName = (Identified || typeIdentified) ? def.NameZh : def.UnidentifiedNameZh;

        if (def.Upgradable)
        {
            var prefix = !Identified ? "未鉴定" : (Cursed ? "诅咒" : string.Empty);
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
        Durability = Durability
    };
}
