/*
 * Ported from Shattered Pixel Dungeon (fixed commit 0fbf411d7e785c4cd99e2459d5361e2c534d65f6):
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/QuickSlot.java
 *
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * Licensed under GNU General Public License v3.0 or later (GPL-3.0-or-later).
 */

namespace MyShatteredPixelDungeon.scripts.world.items;

public enum QuickSlotBindingKind
{
    Empty = 0,
    Waterskin = 1,
    Item = 2,
    Placeholder = 3
}

public readonly record struct QuickSlotBinding(
    QuickSlotBindingKind Kind,
    int ItemId = 0,
    string DefinitionId = "",
    int MissileSetId = 0)
{
    public static QuickSlotBinding Empty => new(QuickSlotBindingKind.Empty);
    public static QuickSlotBinding Waterskin => new(QuickSlotBindingKind.Waterskin, 0, ItemDefinitionId.Waterskin);
    public static QuickSlotBinding LiveItem(int itemId, string definitionId) => new(QuickSlotBindingKind.Item, itemId, definitionId);
    public static QuickSlotBinding Placeholder(string definitionId, int setId = 0) =>
        new(QuickSlotBindingKind.Placeholder, 0, definitionId, setId);

    public bool MatchesPlaceholder(ItemInstance item) =>
        Kind == QuickSlotBindingKind.Placeholder && DefinitionId == item.DefinitionId
        && (MissileSetId == 0 || MissileSetId == item.MissileSetId);
}

/// <summary>
/// 英雄 6 格快捷栏权威绑定状态（支持物品绑定、唯一归属去重、耗尽变占位与拾取同类自动回填，无 Godot 依赖）。
/// </summary>
public sealed class HeroQuickSlotsState
{
    public const int SlotCount = 6;

    public HeroQuickSlotsState() => Reset();

    private readonly QuickSlotBinding[] _slots = new QuickSlotBinding[SlotCount];

    public IReadOnlyList<QuickSlotBinding> Slots => _slots;

    public QuickSlotBinding GetSlot(int index)
    {
        ValidateIndex(index);
        return _slots[index];
    }

    public void Reset()
    {
        for (var i = 0; i < SlotCount; i++)
            _slots[i] = QuickSlotBinding.Empty;
    }

    public void ClearSlot(int index)
    {
        ValidateIndex(index);
        _slots[index] = QuickSlotBinding.Empty;
    }

    public void BindWaterskin(int index)
    {
        ValidateIndex(index);
        for (var i = 0; i < SlotCount; i++)
        {
            if (_slots[i].Kind == QuickSlotBindingKind.Waterskin)
                _slots[i] = QuickSlotBinding.Empty;
        }
        _slots[index] = QuickSlotBinding.Waterskin;
    }

    public void BindItem(int index, ItemInstance item)
    {
        ValidateIndex(index);
        ArgumentNullException.ThrowIfNull(item);

        // 原版 QuickSlot.setSlot：同一物品不可重复占用多个快捷槽，同时清理匹配的占位符。
        for (var i = 0; i < SlotCount; i++)
        {
            if (_slots[i].Kind == QuickSlotBindingKind.Item && _slots[i].ItemId == item.ItemId)
                _slots[i] = QuickSlotBinding.Empty;
            else if (_slots[i].MatchesPlaceholder(item))
                _slots[i] = QuickSlotBinding.Empty;
        }

        _slots[index] = QuickSlotBinding.LiveItem(item.ItemId, item.DefinitionId);
    }

    public void RestoreSlots(IReadOnlyList<QuickSlotBinding> bindings)
    {
        ArgumentNullException.ThrowIfNull(bindings);
        Reset();
        var count = Math.Min(SlotCount, bindings.Count);
        for (var i = 0; i < count; i++)
            _slots[i] = bindings[i];
    }

    public int FindSlotForItem(int itemId)
    {
        if (itemId <= 0)
            return -1;
        for (var i = 0; i < SlotCount; i++)
        {
            if (_slots[i].Kind == QuickSlotBindingKind.Item && _slots[i].ItemId == itemId)
                return i;
        }
        return -1;
    }

    /// <summary>
    /// 当快捷槽绑定的物品耗尽或被移出背包时：可堆叠物品耗尽转为 Placeholder，不可堆叠或整堆丢弃则清空槽位。
    /// </summary>
    public void OnItemRemoved(ItemInstance item, bool convertStackableToPlaceholder)
    {
        ArgumentNullException.ThrowIfNull(item);
        for (var i = 0; i < SlotCount; i++)
        {
            if (_slots[i].Kind == QuickSlotBindingKind.Item && _slots[i].ItemId == item.ItemId)
            {
                _slots[i] = convertStackableToPlaceholder && item.Definition.Stackable
                    ? QuickSlotBinding.Placeholder(item.DefinitionId, item.MissileSetId)
                    : QuickSlotBinding.Empty;
            }
        }
    }

    /// <summary>
    /// 拾取或入包可堆叠物品时，若存在同定义且组号匹配的占位符，自动重新绑定为实时 ItemId（对应 QuickSlot.replacePlaceholder）。
    /// </summary>
    public void OnItemCollected(ItemInstance item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (!item.Definition.Stackable || FindSlotForItem(item.ItemId) >= 0)
            return;

        for (var i = 0; i < SlotCount; i++)
        {
            if (_slots[i].MatchesPlaceholder(item))
            {
                _slots[i] = QuickSlotBinding.LiveItem(item.ItemId, item.DefinitionId);
                return;
            }
        }
    }

    /// <summary>
    /// 物品被嬗变等改变定义后刷新槽位定义记录。
    /// </summary>
    public void OnItemDefinitionChanged(int itemId, string newDefinitionId)
    {
        for (var i = 0; i < SlotCount; i++)
        {
            if (_slots[i].Kind == QuickSlotBindingKind.Item && _slots[i].ItemId == itemId)
                _slots[i] = QuickSlotBinding.LiveItem(itemId, newDefinitionId);
        }
    }

    public static bool IsBindable(ItemInstance item, string heroClassId) =>
        item.ImbuedWandId != null || item.Definition.QuickSlottable ||
        // 决斗家的细剑嬗变后仍占用原槽，其他职业不获得普通近战武器的快捷操作。
        heroClassId == "duelist" && item.Definition.Category == ItemCategory.Weapon && item.DefinitionId != ItemDefinitionId.MagesStaff;

    private static void ValidateIndex(int index)
    {
        if (index < 0 || index >= SlotCount)
            throw new ArgumentOutOfRangeException(nameof(index), index, $"QuickSlot index must be in [0, {SlotCount - 1}].");
    }
}
