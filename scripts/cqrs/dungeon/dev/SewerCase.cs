using System.Text.Json;
using System.Text.Json.Serialization;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.cqrs.dungeon.dev;

public sealed record SewerCase(long Seed, int Depth, string Holder = "warrior", int HeroLevel = 1,
    string? Id = null, string Placement = "backpack", int Quantity = 1, int Level = 0,
    bool? Identified = null, bool Cursed = false, int? Charges = null,
    int? Target = null, TerrainType? Terrain = null, string Action = "wait", int? TargetItem = null,
    EquipmentBonuses Bonuses = default, int Page = 0)
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Strict)
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Converters = { new TerrainNameConverter() }
    };

    // 通用枚举转换器会把逗号分隔的名称按位合并，地形只能指定单值。
    private sealed class TerrainNameConverter : JsonConverter<TerrainType>
    {
        public override TerrainType Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.String &&
                Enum.TryParse<TerrainType>(reader.GetString(), out var value) &&
                Enum.GetName(value) == reader.GetString())
                return value;
            throw new JsonException("Expected a single terrain name.");
        }

        public override void Write(Utf8JsonWriter writer, TerrainType value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.ToString());
    }

    public static SewerCase Parse(string json) =>
        JsonSerializer.Deserialize<SewerCase>(json, Options) ?? throw new JsonException("Missing case.");

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    private static readonly Lazy<HashSet<string>> Catalog = new(() =>
    {
        using var stream = typeof(SewerCase).Assembly.GetManifestResourceStream("SewerLab.Catalog")
            ?? throw new InvalidOperationException("Missing P1-02 catalog.");
        using var catalog = JsonDocument.Parse(stream);
        return catalog.RootElement.GetProperty("playable_entries").EnumerateArray()
            .Select(row => row.GetProperty("id").GetString()!).ToHashSet(StringComparer.Ordinal);
    });

    private bool Imbued => Id == "mages_staff__imbued";
    internal string RuntimeId => Id switch
    {
        "mages_staff__imbued" => ItemDefinitionId.MagesStaff,
        "broken_seal__glyph" => ItemDefinitionId.BrokenSeal,
        ItemDefinitionId.BeaconOfReturningSet => ItemDefinitionId.BeaconOfReturning,
        ItemDefinitionId.ReclaimTrapStored => ItemDefinitionId.ReclaimTrap,
        _ => Id!
    };

    internal void Validate()
    {
        if (Page != 0 && (Placement != "ground" || Id == null || !JournalPages.Valid(Id, Page))) throw new ArgumentException("Invalid document page.");
        if (Depth is < 1 or > 5 || HeroLevel is < 1 or > 30 || Holder != HeroClassProfiles.GetOrDefault(Holder).Id)
            throw new ArgumentException("Invalid sewer depth, hero level or holder.");
        if (Placement is not ("before" or "equipped" or "backpack" or "ground" or "vault_reward") ||
            Action is not ("wait" or "equip" or "use" or "throw" or "shoot" or "zap" or "move" or "drop" or "none") ||
            Target is < 0 || TargetItem is <= 0 || TargetItem.HasValue && Action != "use" ||
            Terrain is not (null or TerrainType.Empty or TerrainType.Grass or TerrainType.Water))
            throw new ArgumentException("Invalid placement, action, target or terrain.");
        if (Id is null)
        {
            if (Bonuses != default || Placement != "backpack" || Quantity != 1 || Level != 0 || Identified.HasValue || Cursed ||
                Charges.HasValue || Action is not ("wait" or "move" or "none"))
                throw new ArgumentException("Missing item ID.");
            return;
        }
        if (!Catalog.Value.Contains(Id))
            throw new ArgumentException($"Unknown catalog ID: {Id}.");
        if (Id is "backpack" or "lost_backpack")
        {
            if (Placement != (Id == "backpack" ? "backpack" : "ground") ||
                Action is not ("none" or "wait" or "move") || Quantity != 1 || Level != 0 ||
                Bonuses != default || Identified.HasValue || Cursed || Charges.HasValue || TargetItem.HasValue)
                throw new ArgumentException("Invalid container setup.");
            return;
        }
        if (Id is ItemDefinitionId.BeaconOfReturningSet or ItemDefinitionId.ReclaimTrapStored &&
            Placement is not ("ground" or "backpack"))
            throw new ArgumentException("Stored spells need a current floor.");
        if (!ItemCatalog.TryGet(RuntimeId, out var def))
            throw new NotSupportedException($"Unimplemented catalog ID: {Id}.");
        if (def.Category == ItemCategory.Document && Placement != "ground" || Placement == "vault_reward" && (VaultMirrorRules.WeaponReward(Holder) != Id || Bonuses != default ||
                Level != 0 || Cursed || Identified.HasValue || Charges.HasValue) ||
            Action == "shoot" && Id != ItemDefinitionId.SpiritBow ||
            Placement == "equipped" && def.Category is not (ItemCategory.Weapon or ItemCategory.Armor or ItemCategory.Ring or ItemCategory.Artifact) ||
            Quantity is < 1 or > 999 || Quantity > 1 && !def.Stackable ||
            def is { Category: ItemCategory.MissileWeapon, Upgradable: true } && Quantity > ItemInstance.MissileSetSize ||
            Level is < 0 or > 30 || Level != 0 && !def.Upgradable && def.Category is not (ItemCategory.Artifact or ItemCategory.Trinket) ||
            def.Category == ItemCategory.Trinket && Level > TrinketRules.MaxLevel ||
            def.Category == ItemCategory.Artifact && Level > ArtifactRules.LevelCap(def.Id) ||
            def.Category == ItemCategory.Seal && Level > 1 ||
            Charges is { } count && (count < 0 || def.Category != ItemCategory.Artifact && !Imbued && (def.Category != ItemCategory.Wand ||
                count > WandAndRingRules.ComputeWandMaxCharges(def, Level))) ||
            Placement == "ground" && Action is not ("wait" or "move" or "none"))
            throw new ArgumentException($"Invalid item state or action for {Id}.");
    }

    internal ItemInstance Create(int instanceId)
    {
        var item = ItemInstance.Create(instanceId, RuntimeId, Quantity, Level,
            Identified ?? ItemCatalog.Get(RuntimeId).DefaultIdentified, Cursed, new JavaRandomStream(Seed));
        // 只在测试准备阶段触发装备规则，不向正式动作增加无消耗的强化入口。
        if (Bonuses.Hardened && !EquipmentBonuses.TryHarden(item) ||
            Bonuses.Mastered && !EquipmentBonuses.TryApplyMastery(item) ||
            Bonuses.CurseInfused && !EquipmentBonuses.TryInfuse(item, new JavaRandomStream(Seed)))
            throw new ArgumentException($"Invalid equipment bonuses for {Id}.");
        if (Id == "broken_seal__glyph")
            item.Glyph = ArmorGlyphRules.RollInscription(new JavaRandomStream(Seed), null);
        if (Imbued)
        {
            var wand = ItemCatalog.Get(ItemDefinitionId.WandMagicMissile);
            item.SetImbuement(wand.Id, WandAndRingRules.StaffCapacity(wand, item.EquipmentLevel));
        }
        if (Charges > item.MaxCharges && (Charges > 1000000 ||
            RuntimeId is not (ItemDefinitionId.AlchemistsToolkit or ItemDefinitionId.EtherealChains)))
            throw new ArgumentException($"Too many charges for {Id}.");
        if (Charges.HasValue) item.CurCharges = Charges.Value;
        return item;
    }
}
