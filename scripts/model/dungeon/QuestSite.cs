/*
 * Shattered Pixel Dungeon 4.0.3, items/remains, items/quest, items/journal, items/TengusMask,
 * items/Amulet, journal/Document, sprites/ItemSpriteSheet, 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.model.world;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.model.dungeon;

// 交互目标、奖励和仪式位置由楼层持有。输入只能选择已有目标与奖励。
public sealed record WandmakerSite(int Cell, string Request, string FirstWand, string SecondWand,
    int? Ritual = null, bool Summoned = false, int FirstLevel = 1, int SecondLevel = 1)
{
    public bool IsCandleCell(GridSize size, int cell) => !Summoned && Ritual is int center &&
        size.IsInteriorCell(cell) && (Math.Abs(center - cell) == 1 || Math.Abs(center - cell) == size.Width);

    public bool Valid(FloorId floor, GridSize size) => floor is { Branch: 0, Depth: >= 7 and <= 9 } &&
        size.IsInteriorCell(Cell) && Request is CorpseDust or Embers or SeedRotberry &&
        FirstWand != SecondWand && FirstLevel is >= 1 and <= 4 && SecondLevel is >= 1 and <= 4 &&
        FirstWand != null && SecondWand != null &&
        ItemCatalog.TryGet(FirstWand, out var a) && a.Category == ItemCategory.Wand &&
        ItemCatalog.TryGet(SecondWand, out var b) && b.Category == ItemCategory.Wand &&
        (Request == Embers ? Ritual is int r && size.IsInteriorCell(r) : Ritual == null && !Summoned);
}

public sealed record SmithSite(int Cell, bool BossBeaten)
{
    public bool Valid(FloorId floor, GridSize size) => floor is { Branch: 0, Depth: >= 12 and <= 14 } &&
        size.IsInteriorCell(Cell);
}

public sealed record VaultSite(int Door, bool Open, float Exploration, float? ElementalHealth, int ReturnCell, int? Mirror = null)
{
    public bool Valid(FloorId floor, GridSize size) => floor is { Branch: 1, Depth: >= 16 and <= 19 }
        && size.IsInteriorCell(Door) && (Mirror == null || size.IsInteriorCell(Mirror.Value) && Mirror != Door) && Exploration is >= 0 and <= 1 &&
        (ElementalHealth == null || ElementalHealth is >= 0 and <= 1) && ReturnCell >= 0;

    public bool CanReturnTo(FloorRuntimeState city) => city.FloorId.Branch == 0 && city.Size.IsInteriorCell(ReturnCell) &&
        (city.GetCachedFlags()[ReturnCell] & TerrainFlags.Passable) != 0 &&
        !city.Mobs.Values.Any(m => m.IsAlive && m.Cell == ReturnCell);

    public static bool CanKeep(int score, ItemInstance item)
    {
        if (score < 250) return false;
        var def = item.Definition;
        if (def.Id == MagesStaff) return score >= 500 && item.ImbuedWandId != null && item.Level <= Limit(score) + 1;
        if (def.IsUniqueWeapon || def.Category is ItemCategory.Crown or ItemCategory.Bag or ItemCategory.Key
            or ItemCategory.Seal or ItemCategory.SpiritBow or ItemCategory.Trinket or ItemCategory.Catalyst
            || def.Category == ItemCategory.Quest && def.Id is not (GooBlob or MetalShard)
            || def.Id is CloakOfShadows or HolyTome or SeedRotberry or Waterskin
                or ScrollUpgrade or ScrollEnchantment or StoneOfEnchantment || PotionRules.Unique(def.Id)) return false;
        if (score < 500) return def.Category is not (ItemCategory.Weapon or ItemCategory.Armor or ItemCategory.Wand
            or ItemCategory.MissileWeapon or ItemCategory.Ring or ItemCategory.Artifact);
        return item.Level <= Limit(score) + (item.Seal == null ? 0 : 1);

        static int Limit(int value) => value >= 4000 ? int.MaxValue - 1 : value >= 2000 ? 2 : value >= 1000 ? 1 : 0;
    }

    public int Score(HeroBelongingsState bag)
    {
        if (bag.CountByDefinition(ImpStatue) > 0) return 4000;
        int tokens = Open ? 1250 : Math.Min(10, bag.CountByDefinition(DwarfToken)) * 100;
        // 4.0.3 的存活元素按剩余生命比例计分，死亡固定给满分。
        int boss = ElementalHealth switch { null => 0, 0 => 750, float ratio => (int)(750 * ratio) };
        return ((int)(1000 * Exploration) + tokens + boss) / 50 * 50;
    }
}
