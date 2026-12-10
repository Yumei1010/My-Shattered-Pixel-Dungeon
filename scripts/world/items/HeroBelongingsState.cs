using System.Collections.Immutable;

namespace MyShatteredPixelDungeon.scripts.world.items;

/// <summary>
/// 英雄随身装备栏与 20 格背包容器状态（满足 ITEM-01 满包堆叠/拒收、ITEM-02 拆堆与唯一归属、ITEM-03 单局类型鉴定共享）。
/// </summary>
public sealed class HeroBelongingsState
{
    public const int BackpackCapacity = 20;

    private readonly List<ItemInstance> _backpack = [];
    private readonly HashSet<string> _identifiedTypes = new(StringComparer.Ordinal);

    public ItemInstance? EquippedWeapon { get; private set; }
    public ItemInstance? EquippedArmor { get; private set; }
    public IReadOnlyList<ItemInstance> Backpack => _backpack;
    public IReadOnlySet<string> IdentifiedTypes => _identifiedTypes;
    public int UsedSlots => _backpack.Count;
    public bool IsBackpackFull => _backpack.Count >= BackpackCapacity;

    public void InitializeStarterLoadout(
        string heroClassId,
        Func<int> allocateItemId)
    {
        _backpack.Clear();
        _identifiedTypes.Clear();

        // 开局默认鉴定的消耗品类型（单局独立，重开不串表，满足 ITEM-03）。
        _identifiedTypes.Add(ItemDefinitionId.Waterskin);
        _identifiedTypes.Add(ItemDefinitionId.PotionHealing);
        _identifiedTypes.Add(ItemDefinitionId.PotionStrength);
        _identifiedTypes.Add(ItemDefinitionId.ScrollUpgrade);
        _identifiedTypes.Add(ItemDefinitionId.ScrollIdentify);
        _identifiedTypes.Add(ItemDefinitionId.Ration);

        var starterWeaponId = ItemCatalog.GetStarterWeaponId(heroClassId);
        EquippedWeapon = new ItemInstance
        {
            ItemId = allocateItemId(),
            DefinitionId = starterWeaponId,
            Quantity = 1,
            Level = 0,
            Identified = true,
            Cursed = false
        };

        EquippedArmor = new ItemInstance
        {
            ItemId = allocateItemId(),
            DefinitionId = ItemDefinitionId.ArmorCloth,
            Quantity = 1,
            Level = 0,
            Identified = true,
            Cursed = false
        };

        _backpack.Add(new ItemInstance
        {
            ItemId = allocateItemId(),
            DefinitionId = ItemDefinitionId.PotionHealing,
            Quantity = 1,
            Identified = true
        });

        _backpack.Add(new ItemInstance
        {
            ItemId = allocateItemId(),
            DefinitionId = ItemDefinitionId.Ration,
            Quantity = 1,
            Identified = true
        });

        if (ItemCatalog.GetStarterMissile(heroClassId) is { } starterMissile)
        {
            _backpack.Add(new ItemInstance
            {
                ItemId = allocateItemId(),
                DefinitionId = starterMissile.DefinitionId,
                Quantity = starterMissile.Quantity,
                Identified = true,
                Durability = EquipmentRules.MaxMissileDurability
            });
        }
    }

    public void Restore(
        ItemInstance? equippedWeapon,
        ItemInstance? equippedArmor,
        IEnumerable<ItemInstance> backpackItems,
        IEnumerable<string> identifiedTypes)
    {
        EquippedWeapon = equippedWeapon;
        EquippedArmor = equippedArmor;
        _backpack.Clear();
        _backpack.AddRange(backpackItems);
        _identifiedTypes.Clear();
        foreach (var id in identifiedTypes)
            _identifiedTypes.Add(id);
    }

    public bool IsTypeIdentified(string definitionId) => _identifiedTypes.Contains(definitionId);

    public void MarkTypeIdentified(string definitionId)
    {
        if (!string.IsNullOrWhiteSpace(definitionId))
            _identifiedTypes.Add(definitionId);

        foreach (var item in _backpack)
        {
            if (string.Equals(item.DefinitionId, definitionId, StringComparison.Ordinal) && !item.Definition.Upgradable)
                item.Identified = true;
        }
    }

    public bool CanCollect(ItemInstance candidate)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        if (candidate.Quantity <= 0)
            return false;

        if (candidate.Definition.Stackable)
        {
            var effective = ApplyTypeKnowledgeView(candidate);
            if (_backpack.Any(existing => existing.CanStackWith(effective)))
                return true;
        }

        return _backpack.Count < BackpackCapacity;
    }

    /// <summary>
    /// 尝试收入背包：可堆叠同类优先合并（满包仍允许合法合并，ITEM-01）；不可堆叠且满包时返回 false 且不修改容器。
    /// </summary>
    public bool TryCollect(ItemInstance item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.Quantity <= 0)
            return false;

        if (!item.Definition.Upgradable && IsTypeIdentified(item.DefinitionId))
            item.Identified = true;

        if (item.Definition.Stackable)
        {
            var match = _backpack.FirstOrDefault(existing => existing.CanStackWith(item));
            if (match is not null)
            {
                match.Quantity += item.Quantity;
                return true;
            }
        }

        if (_backpack.Count >= BackpackCapacity)
            return false;

        _backpack.Add(item);
        return true;
    }

    public ItemInstance? FindInBackpack(int itemId) =>
        _backpack.FirstOrDefault(i => i.ItemId == itemId);

    public ItemInstance? FindOwnedAnywhere(int itemId)
    {
        if (EquippedWeapon?.ItemId == itemId) return EquippedWeapon;
        if (EquippedArmor?.ItemId == itemId) return EquippedArmor;
        return FindInBackpack(itemId);
    }

    public ItemInstance? FindFirstInBackpackByDefinition(string definitionId) =>
        _backpack.FirstOrDefault(i => string.Equals(i.DefinitionId, definitionId, StringComparison.Ordinal));

    public ItemInstance? FindFirstInBackpackByCategory(ItemCategory category) =>
        _backpack.FirstOrDefault(i => i.Definition.Category == category);

    public int CountByCategory(ItemCategory category)
    {
        var total = 0;
        foreach (var item in _backpack)
        {
            if (item.Definition.Category == category)
                total += item.Quantity;
        }
        return total;
    }

    public int CountByDefinition(string definitionId)
    {
        var total = 0;
        foreach (var item in _backpack)
        {
            if (string.Equals(item.DefinitionId, definitionId, StringComparison.Ordinal))
                total += item.Quantity;
        }
        return total;
    }

    /// <summary>
    /// 按数量拆分或整组移出（满足 ITEM-02 拆 1、拆部分、移除全部数量守恒与唯一归属）。
    /// </summary>
    public bool TrySplitOrRemoveFromBackpack(
        int itemId,
        int quantity,
        Func<int> allocateItemId,
        out ItemInstance? detached)
    {
        detached = null;
        if (quantity <= 0)
            return false;

        var index = _backpack.FindIndex(i => i.ItemId == itemId);
        if (index < 0)
            return false;

        var existing = _backpack[index];
        if (quantity > existing.Quantity)
            return false;

        if (quantity == existing.Quantity)
        {
            _backpack.RemoveAt(index);
            detached = existing;
            return true;
        }

        if (!existing.Definition.Stackable)
            return false;

        existing.Quantity -= quantity;
        detached = existing.CloneWithNewId(allocateItemId(), quantity);
        return true;
    }

    public bool TryConsumeOneFromBackpack(int itemId, out ItemInstance? consumedDefinition)
    {
        consumedDefinition = null;
        var index = _backpack.FindIndex(i => i.ItemId == itemId);
        if (index < 0)
            return false;

        var item = _backpack[index];
        consumedDefinition = item;
        if (item.Quantity > 1)
            item.Quantity--;
        else
            _backpack.RemoveAt(index);
        return true;
    }

    public bool TryEquipFromBackpack(int itemId, out ItemInstance? equipped, out string errorZh)
    {
        equipped = null;
        errorZh = string.Empty;

        var index = _backpack.FindIndex(i => i.ItemId == itemId);
        if (index < 0)
        {
            errorZh = "背包中未找到该物品。";
            return false;
        }

        var candidate = _backpack[index];
        var category = candidate.Definition.Category;
        if (category is not (ItemCategory.Weapon or ItemCategory.Armor))
        {
            errorZh = $"{candidate.FormatDisplayNameZh()} 无法装备。";
            return false;
        }

        if (category == ItemCategory.Weapon)
        {
            if (EquippedWeapon is { Cursed: true })
            {
                errorZh = $"当前装备的 _{EquippedWeapon.FormatDisplayNameZh()}_ 带有诅咒，无法卸下！";
                return false;
            }

            var previous = EquippedWeapon;
            _backpack.RemoveAt(index);
            EquippedWeapon = candidate;
            if (previous is not null)
                _backpack.Insert(index, previous);
            equipped = candidate;
            return true;
        }
        else
        {
            if (EquippedArmor is { Cursed: true })
            {
                errorZh = $"当前穿戴的 _{EquippedArmor.FormatDisplayNameZh()}_ 带有诅咒，无法脱下！";
                return false;
            }

            var previous = EquippedArmor;
            _backpack.RemoveAt(index);
            EquippedArmor = candidate;
            if (previous is not null)
                _backpack.Insert(index, previous);
            equipped = candidate;
            return true;
        }
    }

    public bool TryUnequipWeapon(out ItemInstance? unequipped, out string errorZh)
    {
        unequipped = null;
        errorZh = string.Empty;
        if (EquippedWeapon is null)
        {
            errorZh = "当前未装备武器。";
            return false;
        }
        if (EquippedWeapon.Cursed)
        {
            errorZh = $"_{EquippedWeapon.FormatDisplayNameZh()}_ 带有诅咒，无法卸下！";
            return false;
        }
        if (_backpack.Count >= BackpackCapacity)
        {
            errorZh = "背包已满，无法卸下当前武器。";
            return false;
        }

        unequipped = EquippedWeapon;
        EquippedWeapon = null;
        _backpack.Add(unequipped);
        return true;
    }

    public bool TryUnequipArmor(out ItemInstance? unequipped, out string errorZh)
    {
        unequipped = null;
        errorZh = string.Empty;
        if (EquippedArmor is null)
        {
            errorZh = "当前未穿戴护甲。";
            return false;
        }
        if (EquippedArmor.Cursed)
        {
            errorZh = $"_{EquippedArmor.FormatDisplayNameZh()}_ 带有诅咒，无法脱下！";
            return false;
        }
        if (_backpack.Count >= BackpackCapacity)
        {
            errorZh = "背包已满，无法脱下当前护甲。";
            return false;
        }

        unequipped = EquippedArmor;
        EquippedArmor = null;
        _backpack.Add(unequipped);
        return true;
    }

    public IEnumerable<ItemInstance> EnumerateAllOwned()
    {
        if (EquippedWeapon is not null) yield return EquippedWeapon;
        if (EquippedArmor is not null) yield return EquippedArmor;
        foreach (var item in _backpack)
            yield return item;
    }

    public ImmutableArray<string> CaptureIdentifiedTypes() => [.. _identifiedTypes];

    private ItemInstance ApplyTypeKnowledgeView(ItemInstance item) =>
        !item.Definition.Upgradable && IsTypeIdentified(item.DefinitionId) && !item.Identified
            ? new ItemInstance
            {
                ItemId = item.ItemId,
                DefinitionId = item.DefinitionId,
                Quantity = item.Quantity,
                Level = item.Level,
                Identified = true,
                Cursed = item.Cursed
            }
            : item;
}
