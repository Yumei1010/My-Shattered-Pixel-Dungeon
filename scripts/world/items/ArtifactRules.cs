/*
 * Shattered Pixel Dungeon 4.0.3, items/artifacts, 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.world.items;

public static partial class ArtifactRules
{
    private static ItemDefinition Relic(string id, string name, string description, int index, int width, int height) =>
        new(id, name, name, description, ItemCategory.Artifact, false, false, id is HolyTome or CloakOfShadows, 0,
            new(index % 16 * 16, 240 + index / 16 * 16, width, height), InitialCharges: InitialCharge(id, 0), QuickSlottable: true);

    internal static IEnumerable<ItemDefinition> Definitions =>
    [
        Relic(AlchemistsToolkit, "炼金工具箱", "佩戴并预热后可随身炼金。消耗 6 点炼金能量可升一级。", 5, 15, 13),
        Relic(ChaliceOfBlood, "蓄血圣杯", "加快生命恢复。献祭可能致命，存活才能提升等级。", 13, 12, 15),
        Relic(CloakOfShadows, "暗影斗篷", "消耗充能进入隐身，再次使用可主动显形。", 0, 9, 15),
        Relic(DriedRose, "干枯玫瑰", "完成悲伤幽灵的任务后，可以召唤、指挥幽灵并为其配装。", 20, 14, 14),
        Relic(EtherealChains, "虚空锁链", "向探索过的格子伸出锁链，拉来目标或把自己拉向墙边。", 8, 16, 16),
        Relic(HolyTome, "神圣法典", "消耗充能施放神圣法术，在施法中成长。", 23, 14, 16),
        Relic(HornOfPlenty, "丰饶之角", "获取经验时积攒食物。存入食物可提升等级。", 9, 15, 15),
        Relic(MasterThievesArmband, "神偷袖章", "尝试从相邻敌人身上偷窃并使其短暂失明和残废。", 1, 16, 13),
        Relic(SandalsOfNature, "自然之履", "踩踏高草充能。喂食不同种子使其成长，扎根触发最后一颗种子的效果。", 16, 16, 6),
        Relic(SkeletonKey, "骷髅钥匙", "消耗充能开启门锁与宝箱，也可封门或制造临时墙。", 24, 8, 16),
        Relic(TalismanOfForesight, "先见护符", "预警隐藏陷阱。消耗充能探查前方区域，揭示秘密。", 3, 15, 13),
        Relic(TimekeepersHourglass, "时光沙漏", "停滞自身或冻结周围的时间，拾取魔力流沙可升级。", 4, 13, 16),
        Relic(UnstableSpellbook, "无序魔典", "随机施放卷轴。添加指定的已鉴定卷轴可升级并解锁异域效果。", 6, 13, 16),
        new(RosePetal, "干枯花瓣", "干枯花瓣", "拾取时修复干枯玫瑰。", ItemCategory.ArtifactMaterial, true, false, true, 0, new(96, 16, 8, 8)),
        new(HourglassSandBag, "一包魔力流沙", "一包魔力流沙", "拾取时为未受诅咒的时光沙漏补充沙子。", ItemCategory.ArtifactMaterial, false, false, true, 0, new(112, 16, 10, 10))
    ];

    internal static ItemSpriteRect Sprite(ItemInstance item)
    {
        var basis = item.Definition.SpriteRect;
        int offset = item.DefinitionId switch
        {
            ChaliceOfBlood => item.Level switch { >= 7 => 2, >= 3 => 1, _ => 0 },
            DriedRose => item.Level switch { >= 10 => 2, >= 5 => 1, _ => 0 },
            HornOfPlenty => item.CurCharges switch { >= 8 => 3, >= 5 => 2, >= 2 => 1, _ => 0 },
            SandalsOfNature => item.Level,
            _ => 0
        };
        int height = item.DefinitionId == SandalsOfNature
            ? item.Level switch { 3 => 14, 2 => 9, _ => 6 } : basis.Height;
        return basis with { X = basis.X + 16 * offset, Height = height };
    }

    public static int LevelCap(string id) => id switch
    {
        SandalsOfNature => 3,
        TimekeepersHourglass or EtherealChains => 5,
        _ => 10
    };

    public static int DisplayLevel(string id, int level) => (int)(level * 10f / LevelCap(id) + .5f);

    // 工具箱无容量上限，锁链允许通过经验超过自然回复上限。
    public static int Capacity(string id, int level) => id switch
    {
        MasterThievesArmband or HornOfPlenty => 5 + level / 2,
        CloakOfShadows or HolyTome => Math.Min(level + 3, 10),
        TimekeepersHourglass => 5 + level,
        SkeletonKey => 3 + level / 2,
        UnstableSpellbook => 2 + 3 * level / 5,
        DriedRose or TalismanOfForesight or SandalsOfNature => 100,
        EtherealChains => 5 + 2 * level,
        _ => 0
    };

    private static int InitialCharge(string id, int level) => id switch
    {
        EtherealChains => 5,
        CloakOfShadows or HolyTome or DriedRose or TimekeepersHourglass or SkeletonKey or UnstableSpellbook => Capacity(id, level),
        _ => 0
    };

    internal static void Initialize(ItemInstance item, random.IRandomStream? rng, string? pages = null)
    {
        item.Artifact = item.DefinitionId == UnstableSpellbook
            ? new(Pages: pages ?? SpellbookRules.Pages(rng ?? new random.JavaRandomStream(item.ItemId), item.Level)) : new();
        item.CurChargeKnown = true;
        item.MaxCharges = Capacity(item.DefinitionId, item.Level);
        item.CurCharges = InitialCharge(item.DefinitionId, item.Level);
    }

    public static void Upgrade(ItemInstance item)
    {
        if (item.Artifact == null || item.Level >= LevelCap(item.DefinitionId)) return;
        item.Level++;
        item.MaxCharges = Capacity(item.DefinitionId, item.Level);
        if (item.Artifact.Pages is { Length: > 0 } pages)
        {
            var list = pages.Split(',');
            item.Artifact = item.Artifact with { Pages = string.Join(',', list.TakeLast(10 - item.Level)) };
        }
    }

    public static void GainCastExperience(ItemInstance item, int heroLevel, float charges)
    {
        if (item.Level >= 10) return;
        int delta = heroLevel - 1 - 2 * item.Level - Math.Max(0, item.Level - 6);
        int gained = (int)(charges * 10 * Math.Pow(delta >= 0 ? 1.1f : .75f, Math.Abs(delta)) + .5);
        int exp = item.Artifact!.Exp + gained;
        int threshold = (item.Level + 1) * 50;
        if (exp >= threshold)
        {
            exp -= threshold;
            Upgrade(item);
        }
        item.Artifact = item.Artifact with { Exp = exp };
    }

    public static (int Min, int Max) PrickRange(int level) =>
        ((int)MathF.Ceiling(3 + 2.5f * level * level), (int)(7 + 3.5f * level * level));

    public static bool CanStore(string id) => ItemCatalog.TryGet(id, out var def) && def.Category == ItemCategory.Food && id != Blandfruit;

    internal static int FoodValue(string id) => FoodRules.Energy(id) + (id switch
    {
        Pasty or PhantomMeat or LunarFish or ChocolateAmulet or EasterEgg or RainbowPotion or ShatteredCake or
            PumpkinPie or VanillaCake or CandyCane or SparklingPotion => 150,
        MeatPie => 300,
        _ => 0
    });

    public static int RootCost(string? seed) => seed switch
    {
        SeedRotberry => 8,
        SeedMageroyal or SeedFadeleaf or SeedBlindweed => 12,
        SeedEarthroot or SeedStarflower => 40,
        SeedSungrass => 80,
        null => 0,
        _ => 20
    };

    public static int SeedBit(string id)
    {
        for (int i = 0; i < ItemCatalog.AllSeedIds.Count; i++)
            if (ItemCatalog.AllSeedIds[i] == id) return 1 << i;
        return 0;
    }

    public static bool CanFeed(ArtifactState state, int level, string id)
    {
        int bit = SeedBit(id);
        return bit != 0 && (level == 3 ? state.Seed != id : (state.FedSeeds & bit) == 0);
    }

    internal static string[] Available(IReadOnlySet<string> allocated) =>
        ItemCatalog.All.Where(def => def.Category == ItemCategory.Artifact &&
            ScrollRules.CanTransmute(def) && !allocated.Contains(def.Id)).Select(def => def.Id).Order(StringComparer.Ordinal).ToArray();

    internal static ItemInstance Transmute(ItemInstance source, int newId, HashSet<string> allocated, random.IRandomStream rng)
    {
        var pool = Available(allocated);
        int visible = source.Identified ? DisplayLevel(source.DefinitionId, source.Level) : 0;
        ItemInstance result;
        if (pool.Length == 0)
        {
            var rings = ItemCatalog.AllRingIds;
            int level = visible == 10 ? 2 : visible >= 5 ? 1 : 0;
            result = ItemInstance.Create(newId, rings[rng.NextInt(rings.Count)], 1, level, source.Identified, source.Cursed);
        }
        else
        {
            string id = pool[rng.NextInt(pool.Length)];
            result = ItemInstance.Create(newId, id, 1, 0, source.Identified, source.Cursed, rng);
            int level = (visible * LevelCap(id) + 5) / 10;
            while (result.Level < level) Upgrade(result);
        }
        result.CursedKnown = source.CursedKnown;
        return result;
    }
}
