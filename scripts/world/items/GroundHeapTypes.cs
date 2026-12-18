/*
 * Ported from Shattered Pixel Dungeon (fixed commit 0fbf411d7e785c4cd99e2459d5361e2c534d65f6):
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/Heap.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/sprites/ItemSpriteSheet.java
 *
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * Licensed under GNU General Public License v3.0 or later (GPL-3.0-or-later).
 */

namespace MyShatteredPixelDungeon.scripts.world.items;

/// <summary>
/// 地面封闭容器堆类型（对应原版 Heap.Type：普通宝箱、金锁宝箱、水晶宝箱、墓碑、遗骸、英雄遗物）。
/// </summary>
public enum GroundHeapKind
{
    Chest = 1,
    LockedChest = 2,
    CrystalChest = 3,
    Tomb = 4,
    Skeleton = 5,
    Remains = 6,
    LostBackpack = 7
}

public sealed class GroundHeapState
{
    public required int Cell { get; init; }
    public required GroundHeapKind Kind { get; set; }
    public List<ItemInstance> Items { get; } = [];
}

public static class GroundHeapCatalog
{
    public static string GetNameZh(GroundHeapKind kind) => kind switch
    {
        GroundHeapKind.Chest => "宝箱",
        GroundHeapKind.LockedChest => "上锁的金宝箱",
        GroundHeapKind.CrystalChest => "水晶宝箱",
        GroundHeapKind.Tomb => "古旧墓碑",
        GroundHeapKind.Skeleton => "骸骨堆",
        GroundHeapKind.LostBackpack => "遗失的背包",
        GroundHeapKind.Remains => "冒险者遗物",
        _ => kind.ToString()
    };

    /// <summary>
    /// 返回容器在原版 items.png 中的精确裁切坐标（CONTAINERS = xy(1, 3) -> y=32）。
    /// </summary>
    public static ItemSpriteRect GetSpriteRect(GroundHeapKind kind) => kind switch
    {
        GroundHeapKind.Skeleton => new(0, 32, 14, 11),
        GroundHeapKind.LostBackpack => new(16, 480, 16, 16),
        GroundHeapKind.Remains => new(16, 32, 14, 11),
        GroundHeapKind.Tomb => new(32, 32, 14, 15),
        GroundHeapKind.Chest => new(64, 32, 16, 14),
        GroundHeapKind.LockedChest => new(80, 32, 16, 14),
        GroundHeapKind.CrystalChest => new(96, 32, 16, 14),
        _ => new(64, 32, 16, 14)
    };

    public static string BuildHintZh(GroundHeapState heap)
    {
        if (heap.Kind != GroundHeapKind.CrystalChest || heap.Items.Count == 0)
            return string.Empty;

        var top = heap.Items[0].Definition.Category;
        return top switch
        {
            ItemCategory.Wand => "透出法杖的微光",
            ItemCategory.Ring => "透出戒指的微光",
            ItemCategory.Weapon => "透出武器的轮廓",
            ItemCategory.Armor => "透出护甲的轮廓",
            ItemCategory.Potion => "透出药剂瓶的微光",
            ItemCategory.Scroll => "透出卷轴的轮廓",
            _ => "透出神秘宝物的微光"
        };
    }

    public static string ToKindId(GroundHeapKind kind) => kind switch
    {
        GroundHeapKind.Chest => "chest",
        GroundHeapKind.LockedChest => "locked_chest",
        GroundHeapKind.CrystalChest => "crystal_chest",
        GroundHeapKind.Tomb => "tomb",
        GroundHeapKind.Skeleton => "skeleton",
        GroundHeapKind.LostBackpack => "lost_backpack",
        GroundHeapKind.Remains => "remains",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unsupported GroundHeapKind.")
    };

    public static bool TryParseKindId(string? id, out GroundHeapKind kind)
    {
        switch (id)
        {
            case "chest": kind = GroundHeapKind.Chest; return true;
            case "locked_chest": kind = GroundHeapKind.LockedChest; return true;
            case "crystal_chest": kind = GroundHeapKind.CrystalChest; return true;
            case "tomb": kind = GroundHeapKind.Tomb; return true;
            case "skeleton": kind = GroundHeapKind.Skeleton; return true;
            case "lost_backpack": kind = GroundHeapKind.LostBackpack; return true;
            case "remains": kind = GroundHeapKind.Remains; return true;
            default: kind = default; return false;
        }
    }
}
