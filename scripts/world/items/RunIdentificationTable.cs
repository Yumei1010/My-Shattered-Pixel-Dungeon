/*
 * Ported from Shattered Pixel Dungeon (fixed commit 0fbf411d7e785c4cd99e2459d5361e2c534d65f6):
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/ItemStatusHandler.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/potions/Potion.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/scrolls/Scroll.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/rings/Ring.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/actors/hero/HeroClass.java
 *
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * Licensed under GNU General Public License v3.0 or later (GPL-3.0-or-later).
 */

using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.world.items;

public readonly record struct AppearanceDescriptor(
    string LabelId,
    string UnidentifiedNameZh,
    ItemSpriteRect SpriteRect);

/// <summary>
/// 单局独立的药剂/卷轴/戒指随机外观与识别表（严格按原版 ItemStatusHandler 每局独立洗牌，不设静态全局状态）。
/// </summary>
public sealed class RunIdentificationTable
{
    public const string UnknownPotionDescZh = "瓶子里装着不断打旋的彩色液体。谁知道饮用或投掷它时会有什么效果呢？";
    public const string UnknownScrollDescZh = "这张羊皮纸上写着难以辨认的古老符文。谁知道大声诵读后会发生什么呢？";
    public const string UnknownRingDescZh = "这枚金属指环上镶嵌着光泽奇异的宝石，只有佩戴探索或鉴定才能揭示其力量。";

    public static IReadOnlyList<AppearanceDescriptor> PotionAppearances { get; } =
    [
        new("crimson",   "猩红药剂", new(0,   352, 12, 14)),
        new("amber",     "琥珀药剂", new(16,  352, 12, 14)),
        new("golden",    "金黄药剂", new(32,  352, 12, 14)),
        new("jade",      "碧绿药剂", new(48,  352, 12, 14)),
        new("turquoise", "青绿药剂", new(64,  352, 12, 14)),
        new("azure",     "湛蓝药剂", new(80,  352, 12, 14)),
        new("indigo",    "靛紫药剂", new(96,  352, 12, 14)),
        new("magenta",   "品红药剂", new(112, 352, 12, 14)),
        new("bistre",    "深褐药剂", new(128, 352, 12, 14)),
        new("charcoal",  "煤黑药剂", new(144, 352, 12, 14)),
        new("silver",    "银灰药剂", new(160, 352, 12, 14)),
        new("ivory",     "乳白药剂", new(176, 352, 12, 14))
    ];

    public static IReadOnlyList<AppearanceDescriptor> ScrollAppearances { get; } =
    [
        new("KAUNAN",   "KAUNAN卷轴",   new(0,   304, 15, 14)),
        new("SOWILO",   "SOWILO卷轴",   new(16,  304, 15, 14)),
        new("LAGUZ",    "LAGUZ卷轴",    new(32,  304, 15, 14)),
        new("YNGVI",    "YNGVI卷轴",    new(48,  304, 15, 14)),
        new("GYFU",     "GYFU卷轴",     new(64,  304, 15, 14)),
        new("RAIDO",    "RAIDO卷轴",    new(80,  304, 15, 14)),
        new("ISAZ",     "ISAZ卷轴",     new(96,  304, 15, 14)),
        new("MANNAZ",   "MANNAZ卷轴",   new(112, 304, 15, 14)),
        new("NAUDIZ",   "NAUDIZ卷轴",   new(128, 304, 15, 14)),
        new("BERKANAN", "BERKANAN卷轴", new(144, 304, 15, 14)),
        new("ODAL",     "ODAL卷轴",     new(160, 304, 15, 14)),
        new("TIWAZ",    "TIWAZ卷轴",    new(176, 304, 15, 14))
    ];

    public static IReadOnlyList<AppearanceDescriptor> RingAppearances { get; } =
    [
        new("garnet",     "石榴石戒指", new(0,   224, 8, 10)),
        new("ruby",       "红宝石戒指", new(16,  224, 8, 10)),
        new("topaz",      "黄玉戒指",   new(32,  224, 8, 10)),
        new("emerald",    "绿宝石戒指", new(48,  224, 8, 10)),
        new("onyx",       "黑曜石戒指", new(64,  224, 8, 10)),
        new("opal",       "蛋白石戒指", new(80,  224, 8, 10)),
        new("tourmaline", "碧玺戒指",   new(96,  224, 8, 10)),
        new("sapphire",   "蓝宝石戒指", new(112, 224, 8, 10)),
        new("amethyst",   "紫水晶戒指", new(128, 224, 8, 10)),
        new("quartz",     "石英戒指",   new(144, 224, 8, 10)),
        new("agate",      "玛瑙戒指",   new(160, 224, 8, 10)),
        new("diamond",    "钻石戒指",   new(176, 224, 8, 10))
    ];

    private static readonly Dictionary<string, AppearanceDescriptor> PotionAppearanceByLabel =
        PotionAppearances.ToDictionary(a => a.LabelId, StringComparer.Ordinal);
    private static readonly Dictionary<string, AppearanceDescriptor> ScrollAppearanceByLabel =
        ScrollAppearances.ToDictionary(a => a.LabelId, StringComparer.Ordinal);
    private static readonly Dictionary<string, AppearanceDescriptor> RingAppearanceByLabel =
        RingAppearances.ToDictionary(a => a.LabelId, StringComparer.Ordinal);

    private readonly Dictionary<string, string> _potionLabels = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _scrollLabels = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _ringLabels = new(StringComparer.Ordinal);
    private readonly HashSet<string> _knownTypes = new(StringComparer.Ordinal);

    public IReadOnlyDictionary<string, string> PotionLabels => _potionLabels;
    public IReadOnlyDictionary<string, string> ScrollLabels => _scrollLabels;
    public IReadOnlyDictionary<string, string> RingLabels => _ringLabels;
    public IReadOnlySet<string> KnownTypes => _knownTypes;

    public RunIdentificationTable()
    {
        AssignIdentityMapping();
    }

    public void InitializeDeterministic(IRandomStream? rng, string heroClassId)
    {
        _potionLabels.Clear();
        _scrollLabels.Clear();
        _ringLabels.Clear();
        _knownTypes.Clear();

        if (rng is null)
        {
            AssignIdentityMapping();
        }
        else
        {
            AssignShuffled(ItemCatalog.AllScrollIds, ScrollAppearances, _scrollLabels, rng);
            AssignShuffled(ItemCatalog.AllPotionIds, PotionAppearances, _potionLabels, rng);
            AssignShuffled(ItemCatalog.AllRingIds, RingAppearances, _ringLabels, rng);
        }

        // 所有职业基础已知：鉴定卷轴 + 固定非外观类型（与原版 HeroClass.initHero 一致）
        _knownTypes.Add(ItemDefinitionId.Waterskin);
        _knownTypes.Add(ItemDefinitionId.Ration);
        _knownTypes.Add(ItemDefinitionId.ScrollIdentify);

        // 按原版 HeroClass.java 为 6 个职业解锁各自开局已知的 1 种药剂与 1 种卷轴
        switch ((heroClassId ?? "warrior").ToLowerInvariant())
        {
            case "mage":
                _knownTypes.Add(ItemDefinitionId.ScrollUpgrade);
                _knownTypes.Add(ItemDefinitionId.PotionLiquidFlame);
                break;
            case "rogue":
                _knownTypes.Add(ItemDefinitionId.ScrollMagicMapping);
                _knownTypes.Add(ItemDefinitionId.PotionInvisibility);
                break;
            case "huntress":
                _knownTypes.Add(ItemDefinitionId.PotionMindVision);
                _knownTypes.Add(ItemDefinitionId.ScrollLullaby);
                break;
            case "duelist":
                _knownTypes.Add(ItemDefinitionId.PotionStrength);
                _knownTypes.Add(ItemDefinitionId.ScrollMirrorImage);
                break;
            case "cleric":
                _knownTypes.Add(ItemDefinitionId.PotionPurity);
                _knownTypes.Add(ItemDefinitionId.ScrollRemoveCurse);
                break;
            default:
                _knownTypes.Add(ItemDefinitionId.PotionHealing);
                _knownTypes.Add(ItemDefinitionId.ScrollRage);
                break;
        }
    }

    public void Restore(
        IReadOnlyDictionary<string, string> potionLabels,
        IReadOnlyDictionary<string, string> scrollLabels,
        IReadOnlyDictionary<string, string> ringLabels,
        IEnumerable<string> knownTypes)
    {
        _potionLabels.Clear();
        foreach (var (k, v) in potionLabels) _potionLabels[k] = v;
        _scrollLabels.Clear();
        foreach (var (k, v) in scrollLabels) _scrollLabels[k] = v;
        _ringLabels.Clear();
        foreach (var (k, v) in ringLabels) _ringLabels[k] = v;

        _knownTypes.Clear();
        foreach (var id in knownTypes)
            _knownTypes.Add(KnowledgeKey(id));
    }

    public static string KnowledgeKey(string id) => ScrollRules.KnowledgeKey(PotionRules.KnowledgeKey(id));

    public bool IsTypeIdentified(string definitionId) =>
        !string.IsNullOrWhiteSpace(definitionId) && _knownTypes.Contains(KnowledgeKey(definitionId));

    public bool MarkTypeIdentified(string definitionId)
    {
        if (string.IsNullOrWhiteSpace(definitionId))
            return false;
        return _knownTypes.Add(KnowledgeKey(definitionId));
    }

    public bool TryGetAppearance(string definitionId, out AppearanceDescriptor descriptor)
    {
        var key = KnowledgeKey(definitionId);
        if (_potionLabels.TryGetValue(key, out var pLabel) && PotionAppearanceByLabel.TryGetValue(pLabel, out descriptor))
        {
            if (key != definitionId)
                descriptor = descriptor with
                {
                    SpriteRect = descriptor.SpriteRect with { Y = descriptor.SpriteRect.Y + 16 },
                    UnidentifiedNameZh = descriptor.UnidentifiedNameZh.Replace("药剂", "合剂")
                };
            return true;
        }
        if (_scrollLabels.TryGetValue(key, out var sLabel) && ScrollAppearanceByLabel.TryGetValue(sLabel, out descriptor))
        {
            if (key != definitionId)
                descriptor = descriptor with
                {
                    SpriteRect = descriptor.SpriteRect with { Y = descriptor.SpriteRect.Y + 16 },
                    UnidentifiedNameZh = descriptor.UnidentifiedNameZh.Replace("卷轴", "秘卷")
                };
            return true;
        }
        if (_ringLabels.TryGetValue(definitionId, out var rLabel) && RingAppearanceByLabel.TryGetValue(rLabel, out descriptor))
            return true;

        descriptor = default;
        return false;
    }

    public ItemSpriteRect ResolveSpriteRect(ItemInstance item) => item.Artifact == null
        ? ResolveSpriteRect(item.DefinitionId) : ArtifactRules.Sprite(item);

    public ItemSpriteRect ResolveSpriteRect(string definitionId)
    {
        if (TryGetAppearance(definitionId, out var appearance))
            return appearance.SpriteRect;
        return ItemCatalog.TryGet(definitionId, out var def)
            ? def.SpriteRect
            : new ItemSpriteRect(32, 16, 15, 13);
    }

    public string ResolveBaseNameZh(string definitionId)
    {
        var def = ItemCatalog.Get(definitionId);
        if (!def.UsesAppearanceTable || IsTypeIdentified(definitionId))
            return def.NameZh;
        return TryGetAppearance(definitionId, out var appearance)
            ? appearance.UnidentifiedNameZh
            : def.UnidentifiedNameZh;
    }

    public string ResolveDescriptionZh(string definitionId)
    {
        var def = ItemCatalog.Get(definitionId);
        if (!def.UsesAppearanceTable || IsTypeIdentified(definitionId))
            return def.DescriptionZh;

        return def.Category switch
        {
            ItemCategory.Potion => UnknownPotionDescZh,
            ItemCategory.Scroll => UnknownScrollDescZh,
            ItemCategory.Ring => UnknownRingDescZh,
            _ => def.DescriptionZh
        };
    }

    public static bool IsValidPotionLabel(string? label) =>
        label is not null && PotionAppearanceByLabel.ContainsKey(label);

    public static bool IsValidScrollLabel(string? label) =>
        label is not null && ScrollAppearanceByLabel.ContainsKey(label);

    public static bool IsValidRingLabel(string? label) =>
        label is not null && RingAppearanceByLabel.ContainsKey(label);

    private void AssignIdentityMapping()
    {
        for (var i = 0; i < ItemCatalog.AllPotionIds.Count; i++)
            _potionLabels[ItemCatalog.AllPotionIds[i]] = PotionAppearances[i].LabelId;
        for (var i = 0; i < ItemCatalog.AllScrollIds.Count; i++)
            _scrollLabels[ItemCatalog.AllScrollIds[i]] = ScrollAppearances[i].LabelId;
        for (var i = 0; i < ItemCatalog.AllRingIds.Count; i++)
            _ringLabels[ItemCatalog.AllRingIds[i]] = RingAppearances[i].LabelId;
    }

    private static void AssignShuffled(
        IReadOnlyList<string> itemIds,
        IReadOnlyList<AppearanceDescriptor> appearances,
        Dictionary<string, string> target,
        IRandomStream rng)
    {
        var left = new List<string>(appearances.Count);
        foreach (var app in appearances)
            left.Add(app.LabelId);

        for (var i = 0; i < itemIds.Count; i++)
        {
            var idx = rng.NextInt(left.Count);
            target[itemIds[i]] = left[idx];
            left.RemoveAt(idx);
        }
    }
}
