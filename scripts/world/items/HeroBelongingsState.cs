using System.Collections.Immutable;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.world.items;

public sealed record StarterOptions(bool QuickWaterskin = true, bool AllowArmor = true);

/// <summary>
/// 英雄随身装备栏（武器/护甲/双戒指）、20 格背包、单局药水/卷轴/戒指识别表与 7 格快捷槽绑定权威状态。
/// </summary>
public sealed class HeroBelongingsState
{
    public const int BackpackCapacity = 20;

    private readonly List<ItemInstance> _backpack = [];

    public ItemInstance? EquippedWeapon { get; private set; }
    public ItemInstance? EquippedArmor { get; private set; }
    public ItemInstance? EquippedRing1 { get; private set; }
    public ItemInstance? EquippedRing2 { get; private set; }
    public RunIdentificationTable Identification { get; } = new();
    public HeroQuickSlotsState QuickSlots { get; } = new();
    public IReadOnlyList<ItemInstance> Backpack => _backpack;
    public IReadOnlySet<string> IdentifiedTypes => Identification.KnownTypes;
    public int UsedSlots => _backpack.Count;
    public bool IsBackpackFull => _backpack.Count >= BackpackCapacity;

    public void InitializeStarterLoadout(
        string heroClassId,
        Func<int> allocateItemId,
        IRandomStream? rng = null, StarterOptions? options = null)
    {
        Identification.InitializeDeterministic(rng, heroClassId);
        InitializeStarterEquipment(heroClassId, allocateItemId, options);
    }

    internal void InitializeStarterEquipment(string heroClassId, Func<int> allocateItemId, StarterOptions? options = null)
    {
        _backpack.Clear();
        EquippedRing1 = null;
        EquippedRing2 = null;
        QuickSlots.Reset();

        var starterWeaponId = ItemCatalog.GetStarterWeaponId(heroClassId);
        EquippedWeapon = new ItemInstance
        {
            ItemId = allocateItemId(),
            DefinitionId = starterWeaponId,
            Quantity = 1,
            Level = 0,
            Identified = true,
            Cursed = false,
            CursedKnown = true
        };

        options ??= new StarterOptions();
        EquippedArmor = !options.AllowArmor ? null : new ItemInstance
        {
            ItemId = allocateItemId(),
            DefinitionId = ItemDefinitionId.ArmorCloth,
            Quantity = 1,
            Level = 0,
            Identified = true,
            Cursed = false,
            CursedKnown = true
        };

        bool warrior = heroClassId == "warrior";
        if (warrior)
        {
            if (EquippedArmor != null) EquippedArmor.Seal = new SealLink(allocateItemId(), 0);
            _backpack.Add(new ItemInstance { ItemId = allocateItemId(), DefinitionId = ItemDefinitionId.VelvetPouch });
            if (options.QuickWaterskin) QuickSlots.BindWaterskin(1);
        }
        else
        {
            // 快捷槽 1 默认绑定水袋
            if (options.QuickWaterskin) QuickSlots.BindWaterskin(0);

            var starterPotion = new ItemInstance
            {
                ItemId = allocateItemId(),
                DefinitionId = ItemDefinitionId.PotionHealing,
                Quantity = 1,
                Identified = Identification.IsTypeIdentified(ItemDefinitionId.PotionHealing)
            };
            _backpack.Add(starterPotion);
            QuickSlots.BindItem(1, starterPotion);
        }

        var starterRation = new ItemInstance
        {
            ItemId = allocateItemId(),
            DefinitionId = ItemDefinitionId.Ration,
            Quantity = 1,
            Identified = true
        };
        _backpack.Add(starterRation);
        if (!warrior) QuickSlots.BindItem(2, starterRation);

        if (ItemCatalog.GetStarterWandId(heroClassId) is { } starterWandId)
        {
            var wand = new ItemInstance
            {
                ItemId = allocateItemId(),
                DefinitionId = starterWandId,
                Quantity = 1,
                Level = 0,
                Identified = true,
                Cursed = false,
                CursedKnown = true
            };
            wand.InitializeMagicState();
            _backpack.Add(wand);
            QuickSlots.BindItem(6, wand);
        }

        if (ItemCatalog.GetStarterMissile(heroClassId) is { } starterMissile)
        {
            var missile = new ItemInstance
            {
                ItemId = allocateItemId(),
                DefinitionId = starterMissile.DefinitionId,
                Quantity = starterMissile.Quantity,
                Identified = true,
                CursedKnown = true,
                Durability = EquipmentRules.MaxMissileDurability
            };
            _backpack.Add(missile);
            QuickSlots.BindItem(warrior ? 0 : 6, missile);
        }
    }

    public void Restore(
        ItemInstance? equippedWeapon,
        ItemInstance? equippedArmor,
        IEnumerable<ItemInstance> backpackItems,
        IEnumerable<string> identifiedTypes,
        ItemInstance? equippedRing1 = null,
        ItemInstance? equippedRing2 = null,
        IReadOnlyDictionary<string, string>? potionLabels = null,
        IReadOnlyDictionary<string, string>? scrollLabels = null,
        IReadOnlyDictionary<string, string>? ringLabels = null,
        IReadOnlyList<QuickSlotBinding>? quickSlots = null)
    {
        EquippedWeapon = equippedWeapon;
        EquippedArmor = equippedArmor;
        EquippedRing1 = equippedRing1;
        EquippedRing2 = equippedRing2;
        _backpack.Clear();
        _backpack.AddRange(backpackItems);

        if (potionLabels is not null && scrollLabels is not null && ringLabels is not null)
        {
            Identification.Restore(potionLabels, scrollLabels, ringLabels, identifiedTypes);
        }
        else
        {
            Identification.InitializeDeterministic(null, "warrior");
            foreach (var id in identifiedTypes)
                Identification.MarkTypeIdentified(id);
        }

        if (quickSlots is not null)
            QuickSlots.RestoreSlots(quickSlots);
        else
            QuickSlots.Reset();
    }

    public bool IsTypeIdentified(string definitionId) => Identification.IsTypeIdentified(definitionId);

    public bool MarkTypeIdentified(string definitionId)
    {
        var newlyLearned = Identification.MarkTypeIdentified(definitionId);

        foreach (var item in _backpack)
        {
            if (string.Equals(item.DefinitionId, definitionId, StringComparison.Ordinal) && !item.Definition.Upgradable)
                item.Identified = true;
        }
        return newlyLearned;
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

        if (item.Definition.Category == ItemCategory.Wand && item.MaxCharges <= 0)
            item.InitializeMagicState();

        if (!item.Definition.Upgradable && IsTypeIdentified(item.DefinitionId))
            item.Identified = true;

        if (item.Definition.Stackable)
        {
            var match = _backpack.FirstOrDefault(existing => existing.CanStackWith(item));
            if (match is not null)
            {
                match.Quantity += item.Quantity;
                QuickSlots.OnItemCollected(match);
                return true;
            }
        }

        if (_backpack.Count >= BackpackCapacity)
            return false;

        _backpack.Add(item);
        QuickSlots.OnItemCollected(item);
        return true;
    }

    public ItemInstance? FindInBackpack(int itemId) =>
        _backpack.FirstOrDefault(i => i.ItemId == itemId);

    public ItemInstance? FindOwnedAnywhere(int itemId)
    {
        if (EquippedWeapon?.ItemId == itemId) return EquippedWeapon;
        if (EquippedArmor?.ItemId == itemId) return EquippedArmor;
        if (EquippedRing1?.ItemId == itemId) return EquippedRing1;
        if (EquippedRing2?.ItemId == itemId) return EquippedRing2;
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
        out ItemInstance? detached,
        bool convertToPlaceholderOnEmpty = false)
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
            QuickSlots.OnItemRemoved(existing, convertToPlaceholderOnEmpty);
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
        {
            item.Quantity--;
        }
        else
        {
            _backpack.RemoveAt(index);
            QuickSlots.OnItemRemoved(item, convertStackableToPlaceholder: true);
        }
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
        if (category is not (ItemCategory.Weapon or ItemCategory.Armor or ItemCategory.Ring))
        {
            errorZh = $"{candidate.FormatDisplayNameZh(Identification)} 无法装备。";
            return false;
        }

        if (category == ItemCategory.Weapon)
        {
            if (EquippedWeapon is { Cursed: true })
            {
                errorZh = $"当前装备的 _{EquippedWeapon.FormatDisplayNameZh(Identification)}_ 带有诅咒，无法卸下！";
                return false;
            }

            var previous = EquippedWeapon;
            _backpack.RemoveAt(index);
            candidate.CursedKnown = true;
            EquippedWeapon = candidate;
            if (previous is not null)
                _backpack.Insert(index, previous);
            equipped = candidate;
            return true;
        }

        if (category == ItemCategory.Armor)
        {
            if (EquippedArmor is { Cursed: true })
            {
                errorZh = $"当前穿戴的 _{EquippedArmor.FormatDisplayNameZh(Identification)}_ 带有诅咒，无法脱下！";
                return false;
            }

            var previous = EquippedArmor;
            _backpack.RemoveAt(index);
            candidate.CursedKnown = true;
            EquippedArmor = candidate;
            if (previous is not null)
                _backpack.Insert(index, previous);
            equipped = candidate;
            return true;
        }

        // 双戒指槽逻辑：优先填入空槽 1 / 空槽 2；若两槽均满，优先替换未诅咒的槽 1，其次槽 2。
        if (EquippedRing1 is null)
        {
            _backpack.RemoveAt(index);
            candidate.CursedKnown = true;
            EquippedRing1 = candidate;
            equipped = candidate;
            return true;
        }

        if (EquippedRing2 is null)
        {
            _backpack.RemoveAt(index);
            candidate.CursedKnown = true;
            EquippedRing2 = candidate;
            equipped = candidate;
            return true;
        }

        if (!EquippedRing1.Cursed)
        {
            var prev = EquippedRing1;
            _backpack.RemoveAt(index);
            candidate.CursedKnown = true;
            EquippedRing1 = candidate;
            _backpack.Insert(index, prev);
            equipped = candidate;
            return true;
        }

        if (!EquippedRing2.Cursed)
        {
            var prev = EquippedRing2;
            _backpack.RemoveAt(index);
            candidate.CursedKnown = true;
            EquippedRing2 = candidate;
            _backpack.Insert(index, prev);
            equipped = candidate;
            return true;
        }

        errorZh = "两枚已佩戴的戒指均带有诅咒，无法替换！";
        return false;
    }

    // 放下和扔出直接转移所有权，背包满时也不需要中间槽位。
    public bool TryDetachForGround(int itemId, int quantity, Func<int> allocateItemId,
        out ItemInstance? detached, bool keepPlaceholder = false)
    {
        detached = null;
        if (FindInBackpack(itemId)?.Definition.Category == ItemCategory.Bag) return false;
        if (FindInBackpack(itemId) != null)
            return TrySplitOrRemoveFromBackpack(itemId, quantity, allocateItemId, out detached, keepPlaceholder);

        if (quantity != 1 || FindOwnedAnywhere(itemId) is not { Cursed: false, Quantity: 1 } equipped)
            return false;

        if (EquippedWeapon == equipped) EquippedWeapon = null;
        else if (EquippedArmor == equipped) EquippedArmor = null;
        else if (EquippedRing1 == equipped) EquippedRing1 = null;
        else if (EquippedRing2 == equipped) EquippedRing2 = null;
        else return false;
        detached = equipped;
        return true;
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
            errorZh = $"_{EquippedWeapon.FormatDisplayNameZh(Identification)}_ 带有诅咒，无法卸下！";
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
            errorZh = $"_{EquippedArmor.FormatDisplayNameZh(Identification)}_ 带有诅咒，无法脱下！";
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

    public bool TryUnequipRing(int slotIndex, out ItemInstance? unequipped, out string errorZh)
    {
        unequipped = null;
        errorZh = string.Empty;
        if (slotIndex is not (0 or 1))
        {
            errorZh = "无效的戒指槽位。";
            return false;
        }

        var current = slotIndex == 0 ? EquippedRing1 : EquippedRing2;
        if (current is null)
        {
            errorZh = $"戒指槽 {slotIndex + 1} 当前为空。";
            return false;
        }
        if (current.Cursed)
        {
            errorZh = $"_{current.FormatDisplayNameZh(Identification)}_ 带有诅咒，无法摘下！";
            return false;
        }
        if (_backpack.Count >= BackpackCapacity)
        {
            errorZh = "背包已满，无法摘下当前戒指。";
            return false;
        }

        unequipped = current;
        if (slotIndex == 0) EquippedRing1 = null;
        else EquippedRing2 = null;
        _backpack.Add(unequipped);
        return true;
    }

    public IEnumerable<ItemInstance> EnumerateAllOwned()
    {
        if (EquippedWeapon is not null) yield return EquippedWeapon;
        if (EquippedArmor is not null) yield return EquippedArmor;
        if (EquippedRing1 is not null) yield return EquippedRing1;
        if (EquippedRing2 is not null) yield return EquippedRing2;
        foreach (var item in _backpack)
            yield return item;
    }

    public ImmutableArray<string> CaptureIdentifiedTypes() => [.. Identification.KnownTypes];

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
