using System.Collections.Immutable;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using System.Text.Json;
using System.Text.Json.Serialization;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.world;
using MyShatteredPixelDungeon.scripts.simulation;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.plants;
using MyShatteredPixelDungeon.scripts.world.random;
using MyShatteredPixelDungeon.scripts.world.traps;
using MyShatteredPixelDungeon.scripts.world.visibility;

using MyShatteredPixelDungeon.scripts.simulation.combat;

namespace MyShatteredPixelDungeon.scripts.persistence;

/// <summary>
/// 经过完整结构、引用、版本、随机状态与身份唯一性校验的可接入存档候选（SAVE-03 / SAVE-04）。
/// 在接入任何权威 Model 之前完整构建，校验失败不修改任何运行中状态。
/// </summary>
public sealed record ValidatedRunSaveCandidate(
    RunId RunId,
    long StateRevision,
    FloorId CurrentFloorId,
    ImmutableArray<FloorId> VisitedFloors,
    long NextActionSequence,
    float SimulationNow,
    ActorId? CurrentActorId,
    RandomStackState RandomStackState,
    int NextActorIdValue,
    ImmutableArray<ActorScheduleEntry> ActorEntries,
    HeroState Hero,
    ImmutableArray<FloorRuntimeState> Floors,
    int TurnCount,
    bool IsGameOver,
    string? DeathCauseZh,
    int NextItemId,
    long NextRegistrationOrder,
    ImmutableArray<string> Logs,
    string SavedAtUtc,
    ImmutableArray<AdventureMessage?> LogMessages = default)
{
    public SaveSlotSummary ToSummary(string slotId) => new(
        slotId,
        RunId.Value,
        Hero.HeroClassId,
        Hero.NameZh,
        Hero.Level,
        CurrentFloorId.Depth,
        CurrentFloorId.Branch,
        TurnCount,
        Hero.Gold,
        Hero.Hp,
        Hero.MaxHp,
        StateRevision,
        SavedAtUtc,
        Hero.EffectiveStrength,
        Hero.Exp,
        CombatRules.MaxExpForLevel(Hero.Level),
        VisitedFloors.Max(f => f.Depth),
        Convert.ToInt64(RandomStackState.RootSeedHex, 16),
        Hero.Strength,
        HeroVitals.From(Hero.Hp, Hero.MaxHp, Hero.Warrior, Hero.BlockingShield).Shield,
        Hero.GoldCollected, Hero.IncompleteGoldHistory, Hero.CustomSeed);
}

/// <summary>
/// 无 Godot 依赖的存档序列化与严格反序列化校验器（SAVE-01..04）。
/// </summary>
public static partial class RunSaveCodec
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        Converters = { new TalentNameConverter() },
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        AllowDuplicateProperties = false,
        RespectNullableAnnotations = true,
        WriteIndented = true
    };

    // 天赋字典以单个枚举名持久化，拒绝数字别名和按位组合。
    private sealed class TalentNameConverter : JsonConverter<WarriorTalent>
    {
        public override WarriorTalent ReadAsPropertyName(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
        {
            string? name = reader.GetString();
            if (Enum.TryParse<WarriorTalent>(name, out var value) && Enum.GetName(value) == name)
                return value;
            throw new JsonException("Invalid warrior talent name.");
        }

        public override void WriteAsPropertyName(Utf8JsonWriter writer, WarriorTalent value, JsonSerializerOptions options) =>
            writer.WritePropertyName(Enum.GetName(value) ?? throw new JsonException("Unknown warrior talent."));

        public override WarriorTalent Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
            ReadAsPropertyName(ref reader, type, options);

        public override void Write(Utf8JsonWriter writer, WarriorTalent value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.ToString());
    }

    private static readonly HashSet<string> ValidHeroClassIds =
        ["warrior", "mage", "rogue", "huntress", "duelist", "cleric"];

    public static string Serialize(RunSaveDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return JsonSerializer.Serialize(document, SerializerOptions);
    }

    public static SaveReadResult<ValidatedRunSaveCandidate> DeserializeAndValidate(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return SaveReadResult<ValidatedRunSaveCandidate>.Fail(SaveErrorCode.CorruptedFormat, "Save file content is empty.");

        RunSaveDocument? doc;
        try
        {
            doc = JsonSerializer.Deserialize<RunSaveDocument>(json, SerializerOptions);
        }
        catch (JsonException ex)
        {
            return SaveReadResult<ValidatedRunSaveCandidate>.Fail(SaveErrorCode.CorruptedFormat, $"Malformed save JSON: {ex.Message}");
        }

        if (doc is null)
            return SaveReadResult<ValidatedRunSaveCandidate>.Fail(SaveErrorCode.CorruptedFormat, "Save JSON deserialized to null.");

        if (doc.SchemaVersion != SaveFormatConstants.CurrentSchemaVersion)
        {
            return SaveReadResult<ValidatedRunSaveCandidate>.Fail(
                SaveErrorCode.UnsupportedSchemaVersion,
                $"Unsupported save schemaVersion={doc.SchemaVersion}; expected {SaveFormatConstants.CurrentSchemaVersion}.");
        }

        if (!string.Equals(doc.RuleVersion, SaveFormatConstants.RuleVersion, StringComparison.Ordinal))
        {
            return SaveReadResult<ValidatedRunSaveCandidate>.Fail(
                SaveErrorCode.UnsupportedRuleVersion,
                $"Unsupported save ruleVersion='{doc.RuleVersion}'; expected '{SaveFormatConstants.RuleVersion}'.");
        }

        if (doc.Run is null || doc.Actors is null || doc.Dungeon is null || doc.Dungeon.Hero is null)
        {
            return SaveReadResult<ValidatedRunSaveCandidate>.Fail(
                SaveErrorCode.ValidationFailed,
                "Save document is missing required run, actors, dungeon, or hero sections.");
        }

        // System.Text.Json 不会按可空注解校验集合元素。先拒绝空引用，再解析身份。
        if (doc.Run.VisitedFloors.Contains(null!) || doc.Dungeon.Floors.Contains(null!) || doc.Dungeon.Logs.Contains(null!))
            return FailValidation("Run contains a null floor or log entry.");

        if (doc.Dungeon.LogMessages is { } descriptions &&
            (descriptions.Length != doc.Dungeon.Logs.Count || descriptions.Any(m => m != null &&
                (!Enum.IsDefined(m.Action) || m.Subject?.Length > 512 || m.Amount < 0 || m.Extra < 0))))
            return FailValidation("Run contains inconsistent adventure messages.");

        // 1. 校验 Run 头部身份、版本余量与模拟时钟
        if (!Guid.TryParse(doc.Run.RunId, out var parsedGuid) || parsedGuid == Guid.Empty)
            return FailValidation("RunId in save document is missing or empty.");
        var runId = new RunId(parsedGuid);

        if (doc.Run.StateRevision < 1 || doc.Run.StateRevision > RunModel.MaxRestorableRevision)
            return FailValidation($"StateRevision {doc.Run.StateRevision} is outside restorable range [1, {RunModel.MaxRestorableRevision}].");
        if (doc.Dungeon.IsGameOver || doc.Dungeon.DeathCauseZh != null)
            return FailValidation("A terminal run cannot be resumed at an input boundary.");
        if (doc.Run.NextActionSequence is < 1 or long.MaxValue ||
            doc.Dungeon.NextRegistrationOrder == long.MaxValue ||
            doc.Dungeon.NextItemId == int.MaxValue || doc.Actors.NextActorIdValue == int.MaxValue)
            return FailValidation("Run identity counters must allow the next allocation without overflow.");
        if (!CanAdvanceClock(doc.Run.SimulationNow))
            return FailValidation($"Invalid or exhausted simulation clock '{doc.Run.SimulationNow}'.");

        if (doc.Run.CurrentFloor is null || doc.Dungeon.CurrentFloor is null)
            return FailValidation("CurrentFloor is missing in save document.");

        FloorId currentFloorId;
        try
        {
            currentFloorId = FloorId.Create(doc.Run.CurrentFloor.Depth, doc.Run.CurrentFloor.Branch);
            var dungeonFloorId = FloorId.Create(doc.Dungeon.CurrentFloor.Depth, doc.Dungeon.CurrentFloor.Branch);
            if (currentFloorId != dungeonFloorId)
                return FailValidation($"Run.CurrentFloor ({currentFloorId}) does not match Dungeon.CurrentFloor ({dungeonFloorId}).");
        }
        catch (ArgumentOutOfRangeException ex)
        {
            return FailValidation($"Invalid CurrentFloor: {ex.Message}");
        }

        var visitedFloorsBuilder = ImmutableArray.CreateBuilder<FloorId>();
        var visitedFloorSet = new HashSet<FloorId>();
        foreach (var vf in doc.Run.VisitedFloors)
        {
            FloorId floorId;
            try
            {
                floorId = FloorId.Create(vf.Depth, vf.Branch);
            }
            catch (ArgumentOutOfRangeException ex)
            {
                return FailValidation($"Invalid VisitedFloor entry: {ex.Message}");
            }

            if (!visitedFloorSet.Add(floorId))
                return FailValidation($"Duplicate visit record for {floorId}.");
            visitedFloorsBuilder.Add(floorId);
        }

        if (!visitedFloorSet.Contains(currentFloorId))
            return FailValidation($"Current floor {currentFloorId} has no visit record.");

        ActorId? currentActorId = null;
        if (doc.Run.CurrentActorId is { } rawCurrentActor)
        {
            if (rawCurrentActor <= 0)
                return FailValidation($"CurrentActorId {rawCurrentActor} must be positive.");
            currentActorId = ActorId.Create(rawCurrentActor);
        }

        // 2. 校验规则随机状态（必须为安全点深度 1，委托给 M1-02A RandomStateCodec）
        if (doc.Random.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
            return FailValidation("Random state section is missing in save document.");

        RandomStackState randomState;
        try
        {
            randomState = RandomStateCodec.Deserialize(doc.Random.GetRawText());
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException or InvalidOperationException)
        {
            return FailValidation($"Invalid random state payload: {ex.Message}");
        }

        // 3. 校验英雄实体
        var heroDto = doc.Dungeon.Hero;
        if (heroDto.Backpack.Contains(null!) || heroDto.Buffs.Contains(null!) || heroDto.Keys.Contains(null!)
            || heroDto.QuickSlots.Contains(null!) || heroDto.MissileUpgrades is null)
            return FailValidation("Hero contains a null item, buff, key or quick slot.");
        if (heroDto.RootArmor < 0 || heroDto.DeferredDamage < 0 || !float.IsFinite(heroDto.DeferredAt)
            || (heroDto.DeferredDamage == 0 ? heroDto.DeferredAt != 0f
                : heroDto.DeferredAt < doc.Run.SimulationNow || heroDto.DeferredAt > doc.Run.SimulationNow + 1f
                    || heroDto.DeferredAt == doc.Run.SimulationNow && heroDto.NextBuffTickTime != doc.Run.SimulationNow))
            return FailValidation("Invalid root armor or deferred damage.");
        if (!float.IsFinite(heroDto.FlowUntil) || heroDto.FlowUntil < 0f)
            return FailValidation("Invalid flow expiry.");
        if (heroDto.ActorId <= 0)
            return FailValidation($"Hero ActorId {heroDto.ActorId} must be positive.");
        var heroActorId = ActorId.Create(heroDto.ActorId);

        if (string.IsNullOrWhiteSpace(heroDto.HeroClassId) || !ValidHeroClassIds.Contains(heroDto.HeroClassId.ToLowerInvariant()))
            return FailValidation($"Unknown HeroClassId definition '{heroDto.HeroClassId}'.");
        if (heroDto.MaxHp < 1 || heroDto.Hp < 0 || heroDto.Hp > heroDto.MaxHp)
            return FailValidation($"Hero HP ({heroDto.Hp}/{heroDto.MaxHp}) is invalid.");
        if (heroDto.Hp <= 0)
            return FailValidation("Alive save cannot have Hero HP <= 0.");
        if (heroDto.Level < 1 || heroDto.Level > 30 || heroDto.Exp < 0)
            return FailValidation($"Hero level/exp ({heroDto.Level}/{heroDto.Exp}) is invalid.");
        if (heroDto.GoldCollected is < 0 ||
            !DungeonSeed.Matches(heroDto.CustomSeed, Convert.ToInt64(randomState.RootSeedHex, 16)))
            return FailValidation("Invalid collected gold or custom seed.");
        if (heroDto.DroppedWaterskinId < 0 || heroDto.DroppedWaterskinId >= doc.Dungeon.NextItemId)
            return FailValidation("Invalid dropped waterskin ID.");
        if (heroDto.Gold < 0 || heroDto.DewCharges < 0 || heroDto.MaxDewCharges < 1 || heroDto.DewCharges > heroDto.MaxDewCharges)
            return FailValidation("Hero gold or waterskin charges are out of range.");

        if (doc.Dungeon.TurnCount is < 0 or int.MaxValue)
            return FailValidation($"TurnCount {doc.Dungeon.TurnCount} is outside the playable range.");

        var seenItemIds = new HashSet<int>();
        var maxItemId = 0;

        ItemInstance? equippedWeapon = null;
        if (heroDto.EquippedWeapon is { } ewDto)
        {
            if (!TryValidateItemInstance(ewDto, seenItemIds, ref maxItemId, out equippedWeapon, out var err))
                return FailValidation($"Invalid EquippedWeapon: {err}");
            if (equippedWeapon!.Definition.Category != ItemCategory.Weapon || equippedWeapon.Quantity != 1)
                return FailValidation($"EquippedWeapon '{equippedWeapon.DefinitionId}' must be a single Weapon item.");
        }

        ItemInstance? equippedArmor = null;
        if (heroDto.EquippedArmor is { } eaDto)
        {
            if (!TryValidateItemInstance(eaDto, seenItemIds, ref maxItemId, out equippedArmor, out var err))
                return FailValidation($"Invalid EquippedArmor: {err}");
            if (equippedArmor!.Definition.Category != ItemCategory.Armor || equippedArmor.Quantity != 1)
                return FailValidation($"EquippedArmor '{equippedArmor.DefinitionId}' must be a single Armor item.");
        }

        ItemInstance? equippedRing1 = null;
        if (heroDto.EquippedRing1 is { } er1Dto)
        {
            if (!TryValidateItemInstance(er1Dto, seenItemIds, ref maxItemId, out equippedRing1, out var err))
                return FailValidation($"Invalid EquippedRing1: {err}");
            if (equippedRing1!.Definition.Category != ItemCategory.Ring || equippedRing1.Quantity != 1)
                return FailValidation($"EquippedRing1 '{equippedRing1.DefinitionId}' must be a single Ring item.");
        }

        ItemInstance? equippedRing2 = null;
        if (heroDto.EquippedRing2 is { } er2Dto)
        {
            if (!TryValidateItemInstance(er2Dto, seenItemIds, ref maxItemId, out equippedRing2, out var err))
                return FailValidation($"Invalid EquippedRing2: {err}");
            if (equippedRing2!.Definition.Category != ItemCategory.Ring || equippedRing2.Quantity != 1)
                return FailValidation($"EquippedRing2 '{equippedRing2.DefinitionId}' must be a single Ring item.");
        }

        ItemInstance? artifact1 = null, artifact2 = null;
        if (heroDto.EquippedArtifact1 is { } a1 && !TryValidateItemInstance(a1, seenItemIds, ref maxItemId, out artifact1, out var firstError))
            return FailValidation($"Invalid artifact slot: {firstError}");
        if (heroDto.EquippedArtifact2 is { } a2 && !TryValidateItemInstance(a2, seenItemIds, ref maxItemId, out artifact2, out var secondError))
            return FailValidation($"Invalid shared slot: {secondError}");
        if (artifact2 != null && (artifact1 == null || equippedRing2 != null))
            return FailValidation("Invalid shared artifact slot.");
        var backpackItems = new List<ItemInstance>(heroDto.Backpack.Count);
        var slotCandidates = new Dictionary<int, ItemInstance>(heroDto.Backpack.Count);
        foreach (var bpDto in heroDto.Backpack)
        {
            if (!TryValidateItemInstance(bpDto, seenItemIds, ref maxItemId, out var bpItem, out var err, inBackpack: true))
                return FailValidation($"Invalid Backpack item: {err}");
            backpackItems.Add(bpItem!);
            slotCandidates[bpItem!.ItemId] = bpItem;
        }

        if (!HeroBelongingsState.ValidLayout(backpackItems))
            return FailValidation("Invalid backpack container or capacity.");

        if (heroDto.Identification is null)
            return FailValidation("Hero Identification table is required in save schema v5.");

        if (!TryValidateLabelBijection(
                heroDto.Identification.PotionLabels,
                ItemCatalog.AllPotionIds,
                RunIdentificationTable.IsValidPotionLabel,
                "Potion",
                out var potionLabels,
                out var idErr))
            return FailValidation(idErr);

        if (!TryValidateLabelBijection(
                heroDto.Identification.ScrollLabels,
                ItemCatalog.AllScrollIds,
                RunIdentificationTable.IsValidScrollLabel,
                "Scroll",
                out var scrollLabels,
                out idErr))
            return FailValidation(idErr);

        if (!TryValidateLabelBijection(
                heroDto.Identification.RingLabels,
                ItemCatalog.AllRingIds,
                RunIdentificationTable.IsValidRingLabel,
                "Ring",
                out var ringLabels,
                out idErr))
            return FailValidation(idErr);

        var knownTypesSource = heroDto.Identification.KnownTypes.Count > 0
            ? heroDto.Identification.KnownTypes
            : heroDto.IdentifiedTypes;
        var identifiedTypes = new List<string>(knownTypesSource.Count);
        foreach (var typeId in knownTypesSource)
        {
            if (!ItemCatalog.TryGet(typeId, out _))
                return FailValidation($"Unknown IdentifiedTypes definition id '{typeId}'.");
            identifiedTypes.Add(typeId);
        }

        foreach (var worn in new[] { artifact1, artifact2 })
        {
            if (worn == null) continue;
            if (worn.Artifact == null || !worn.Identified || !worn.CursedKnown)
                return FailValidation("Expected an identified artifact.");
            slotCandidates.Add(worn.ItemId, worn);
        }
        if (equippedWeapon != null)
            slotCandidates.Add(equippedWeapon.ItemId, equippedWeapon);
        if (!TryValidateQuickSlots(heroDto.QuickSlots, slotCandidates, heroDto.HeroClassId.ToLowerInvariant(), equippedWeapon, out var restoredQuickSlots, out var qsErr))
            return FailValidation(qsErr);

        if (heroDto.Wealth is { Tries: < 1 or > 20 } or { UntilEquipment: < 0 or > 10 })
            return FailValidation("Invalid wealth drop counters.");

        if (!float.IsFinite(heroDto.HungerLevel) || heroDto.HungerLevel < 0f || heroDto.HungerLevel > HeroHungerState.StarvingThreshold + 0.01f)
            return FailValidation($"Hero HungerLevel '{heroDto.HungerLevel}' is out of valid range.");
        // 饥饿伤害严格大于 1 才结算，回血达到 1 就结算。
        if (heroDto.HungerPartialDamage is not (>= 0 and <= 1)
            || heroDto.HungerPartialRegen is not (>= 0 and < 1)
            || !CanAdvanceClock(heroDto.NextBuffTickTime) || heroDto.NextBuffTickTime > doc.Run.SimulationNow + 1f)
            return FailValidation("Hero hunger partial counters or NextBuffTickTime are invalid.");

        var heroBuffs = new List<ActorBuffState>(heroDto.Buffs.Count);
        foreach (var bDto in heroDto.Buffs)
        {
            if (!TryValidateBuff(bDto, out var buff, out var bErr))
                return FailValidation($"Invalid Hero buff: {bErr}");
            if (buff!.Kind is BuffKind.Barrier or BuffKind.Hex or BuffKind.Vulnerable or BuffKind.Doom or BuffKind.SheepLife or BuffKind.Corruption or BuffKind.Adrenaline or BuffKind.Enthralled or BuffKind.Dread or BuffKind.Amok
                || (buff.Kind is >= BuffKind.FeatherFall and <= BuffKind.ToxicImbue or BuffKind.HolyWeapon or BuffKind.HolyWard or BuffKind.GravityChaos or BuffKind.HeroDisguise or BuffKind.TimeStasis or BuffKind.RockArmor or BuffKind.ConservedDamage or BuffKind.Blocking or BuffKind.Wayward
                    && heroBuffs.Any(b => b.Kind == buff.Kind)))
                return FailValidation("Invalid hero weapon effect.");
            if (buff.Kind is BuffKind.Shadows or BuffKind.Awareness or BuffKind.WellFed or BuffKind.Barkskin or BuffKind.Roots or BuffKind.Slow or BuffKind.Vertigo
                or BuffKind.TimeBubble or BuffKind.Sungrass or BuffKind.Cleanse or BuffKind.Stamina
                or BuffKind.MagicalSight or BuffKind.EarthenArmor or >= BuffKind.MagicImmune and <= BuffKind.Invulnerability
                && heroBuffs.Any(b => b.Kind == buff.Kind))
                return FailValidation("Duplicate hero consumable effect.");
            heroBuffs.Add(buff);
        }

        if (heroDto.Quests == null || !heroDto.Quests.Valid(heroDto.HeroClassId.ToLowerInvariant(), heroDto.Level)
            || heroDto.Quests.Amulet == AmuletStage.Choosing
                && !heroDto.Backpack.Any(i => i.DefinitionId == ItemDefinitionId.Amulet)
            || heroDto.Quests.Amulet == AmuletStage.Won)
            return FailValidation("Invalid hero quest progress.");
        if (heroDto.ArmorAbility is { } ability &&
            !ClassArmorRules.Choices(heroDto.HeroClassId.ToLowerInvariant()).Any(o => o.Ability == ability))
            return FailValidation("Armor ability does not match the hero class.");
        if (heroDto.Warrior is null || !heroDto.Warrior.Valid(heroDto.Level)
            || !heroDto.HeroClassId.Equals("warrior", StringComparison.OrdinalIgnoreCase)
                && (heroDto.Warrior with { InspiredTiers = 0, EmpowerDamage = 0, EmpowerHits = 0 }) != (heroDto.Warrior.ExternalBarrier
                    ? new WarriorState { Barrier = heroDto.Warrior.Barrier, Decay = heroDto.Warrior.Decay, ExternalBarrier = true }
                    : new WarriorState()))
            return FailValidation("Invalid warrior state.");
        var timers = heroDto.Trinkets?.Restore();
        if (timers == null || !timers.Valid(currentFloorId.Depth)) return FailValidation("Invalid trinket timers.");
        var legacy = heroDto.Trinkets!;
        if (legacy.SpawnProgress is < 0 or >= 1 || (legacy.SpawnDepth == 0 ? legacy.SpawnProgress != 0 :
            legacy.SpawnDepth is < 2 or > 4 || legacy.SpawnDepth != currentFloorId.Depth))
            return FailValidation("Invalid legacy respawn timer.");
        var heroState = new HeroState
        {
            Quests = heroDto.Quests,
            ArmorAbility = heroDto.ArmorAbility,
            Warrior = heroDto.Warrior,
            Trinkets = timers,
            Wealth = heroDto.Wealth,
            PendingPotion = heroDto.PendingPotion,
            PendingScroll = heroDto.PendingScroll,
            ItemNotes = heroDto.ItemNotes?.ToImmutableArray() ?? [],
            JournalNotes = heroDto.JournalNotes?.ToImmutableArray() ?? [],
            AlchemyEnergy = heroDto.AlchemyEnergy,
            Alchemy = heroDto.Alchemy,
            ToolkitId = heroDto.ToolkitId,
            GhostQuestCompleted = heroDto.GhostQuestCompleted,
            IntuitionUsed = heroDto.IntuitionUsed,
            ActorId = heroActorId,
            HeroClassId = heroDto.HeroClassId.ToLowerInvariant(),
            NameZh = string.IsNullOrWhiteSpace(heroDto.NameZh) ? HeroClassProfiles.GetOrDefault(heroDto.HeroClassId).NameZh : heroDto.NameZh,
            Cell = heroDto.Cell,
            FacingLeft = heroDto.FacingLeft,
            FlowUntil = heroDto.FlowUntil,
            RootArmor = heroDto.RootArmor,
            DeferredDamage = heroDto.DeferredDamage,
            DeferredAt = heroDto.DeferredAt,
            JustMovedThroughDoor = heroDto.JustMovedThroughDoor,
            Hp = heroDto.Hp,
            PendingResurrection = heroDto.PendingResurrection,
            MaxHp = heroDto.MaxHp,
            Level = heroDto.Level,
            Exp = heroDto.Exp,
            Strength = heroDto.Strength > 0 ? heroDto.Strength : 10,
            AttackSkill = heroDto.AttackSkill > 0 ? heroDto.AttackSkill : 10,
            DefenseSkill = heroDto.DefenseSkill >= 0 ? heroDto.DefenseSkill : 5,
            Gold = heroDto.Gold,
            // 旧档没有历史账本，余额仅是已收集量的下界。
            GoldCollected = heroDto.GoldCollected ?? heroDto.Gold,
            IncompleteGoldHistory = heroDto.GoldCollected == null || heroDto.IncompleteGoldHistory,
            CustomSeed = heroDto.CustomSeed,
            Milestones = heroDto.Milestones,
            DroppedWaterskinId = heroDto.DroppedWaterskinId,
            DewCharges = heroDto.DewCharges,
            MaxDewCharges = heroDto.MaxDewCharges,
            RegenCounter = Math.Max(0, heroDto.RegenCounter),
            NextBuffTickTime = heroDto.NextBuffTickTime
        };
        heroState.Hunger.Level = Math.Clamp(heroDto.HungerLevel, 0f, HeroHungerState.StarvingThreshold);
        heroState.Hunger.PartialDamage = heroDto.HungerPartialDamage;
        heroState.Hunger.PartialRegen = heroDto.HungerPartialRegen;
        heroState.Hunger.BerrySeedPending = heroDto.BerrySeedPending;
        heroState.Buffs.AddRange(heroBuffs);
        heroState.Belongings.Restore(
            equippedWeapon,
            equippedArmor,
            backpackItems,
            identifiedTypes,
            equippedRing1,
            equippedRing2,
            potionLabels,
            scrollLabels,
            ringLabels,
            restoredQuickSlots, heroDto.MissileUpgrades, artifact1, artifact2, heroDto.ArtifactIds);

        if (heroDto.Deposit is { } deposit)
        {
            if (currentFloorId is not { Branch: 1, Depth: >= 16 and <= 19 } || heroState.Quests.VaultScore != null ||
                deposit.Gold < 0 || deposit.Energy < 0 || deposit.Equipped is not { Length: 6 } || deposit.Pack == null ||
                deposit.Slots == null || deposit.Slots.Contains(null!) || deposit.MissileUpgrades == null || deposit.ArtifactIds == null)
                return FailValidation("Invalid vault deposit.");
            ItemCategory[] slots = [ItemCategory.Weapon, ItemCategory.Armor, ItemCategory.Ring, ItemCategory.Ring,
                ItemCategory.Artifact, ItemCategory.Artifact];
            var gear = new ItemInstance?[slots.Length];
            var pack = new List<ItemInstance>();
            var live = new Dictionary<int, ItemInstance>();
            for (int i = 0; i < gear.Length; i++)
            {
                if (deposit.Equipped[i] is not { } equipment) continue;
                if (!TryValidateItemInstance(equipment, seenItemIds, ref maxItemId, out var it, out _) ||
                    it!.Definition.Category != slots[i] || it.Quantity != 1 ||
                    slots[i] == ItemCategory.Artifact && (it.Artifact == null || !it.Identified || !it.CursedKnown))
                    return FailValidation("Invalid equipment in vault deposit.");
                gear[i] = it;
                if (it.Artifact != null || slots[i] == ItemCategory.Weapon) live.Add(it.ItemId, it);
            }
            foreach (var entry in deposit.Pack)
            {
                if (entry == null || !TryValidateItemInstance(entry, seenItemIds, ref maxItemId, out var it, out _, inBackpack: true))
                    return FailValidation("Invalid pack in vault deposit.");
                pack.Add(it!);
                live.Add(it!.ItemId, it);
            }
            if (gear[5] != null && (gear[4] == null || gear[3] != null) || !HeroBelongingsState.ValidLayout(pack) ||
                !TryValidateQuickSlots(deposit.Slots, live, heroState.HeroClassId, gear[0], out var bindings, out _))
                return FailValidation("Invalid vault slot layout.");
            var stored = new HeroBelongingsState();
            stored.Restore(gear[0], gear[1], pack, identifiedTypes, gear[2], gear[3], potionLabels, scrollLabels, ringLabels,
                bindings, deposit.MissileUpgrades, gear[4], gear[5], deposit.ArtifactIds);
            if (stored.CountByDefinition(ItemDefinitionId.EscapeCrystal) != 0 ||
                stored.ArtifactIds.Values.Intersect(heroState.Belongings.ArtifactIds.Values).Any())
                return FailValidation("Invalid reserved equipment.");
            heroState.Deposit = new(stored, deposit.Gold, deposit.Energy);
        }

        var restoredKeys = new List<(int Depth, KeyKind Kind, int Count)>(heroDto.Keys.Count);
        var keyEntries = new HashSet<(int Depth, KeyKind Kind)>();
        foreach (var kDto in heroDto.Keys)
        {
            if (kDto.Depth < 1 || kDto.Count <= 0 || !HeroKeyRingState.TryParseKeyKindId(kDto.KindId, out var keyKind))
                return FailValidation($"Hero key entry (depth={kDto.Depth}, kind='{kDto.KindId}', count={kDto.Count}) is invalid.");
            if (!keyEntries.Add((kDto.Depth, keyKind)))
                return FailValidation("Duplicate key entry for the same floor and key type.");
            restoredKeys.Add((kDto.Depth, keyKind, kDto.Count));
        }
        heroState.KeyRing.Restore(restoredKeys);

        // 4. 校验楼层列表（按 (Depth, Branch) 唯一分离，SAVE-02 / SAVE-04）
        if (doc.Dungeon.Floors.Count == 0)
            return FailValidation("Save document contains no floors.");

        var seenFloors = new HashSet<FloorId>();
        var seenActorIds = new HashSet<ActorId> { heroActorId };
        var maxActorId = heroActorId.Value;
        var floorsBuilder = ImmutableArray.CreateBuilder<FloorRuntimeState>(doc.Dungeon.Floors.Count);
        FloorRuntimeState? currentFloorRuntime = null;

        foreach (var floorDto in doc.Dungeon.Floors)
        {
            if (floorDto.Traps.Contains(null!) || floorDto.Plants.Contains(null!) || floorDto.Wells.Contains(null!)
                || floorDto.Items.Contains(null!) || floorDto.Heaps.Any(h => h is null || h.Items.Contains(null!))
                || floorDto.Mobs.Any(m => m is null || m.Buffs.Contains(null!) || m.StuckMissiles.Contains(null!)
                    || m.LootItems.Contains(null!)))
                return FailValidation("Floor contains a null entity, item or buff.");
            FloorId floorId;
            try
            {
                floorId = FloorId.Create(floorDto.Depth, floorDto.Branch);
            }
            catch (ArgumentOutOfRangeException ex)
            {
                return FailValidation($"Floor has invalid (depth={floorDto.Depth}, branch={floorDto.Branch}): {ex.Message}");
            }

            if (!floorDto.Drops.IsValid() || floorDto.SacrificeRemaining < 0 ||
                floorDto.HeroMarkedForSacrifice && (floorId != currentFloorId || floorDto.SacrificeRemaining <= 0) ||
                floorDto.FireExtinguished && floorId is not { Branch: 0, Depth: <= 4 } ||
                floorDto.SacrificeRemaining > 0 && (floorDto.Generation == null || floorId.Depth >= 5))
                return FailValidation($"Invalid sewer reward data on {floorId}.");
            // 每次有效献祭至少消耗 2 点火焰，且仅在火焰未熄灭时增加一次补怪机会。
            if (floorDto.SacrificeBonusSpawns is { } bonus &&
                (floorId.Branch != 0 || floorDto.SacrificeRemaining == 0 || bonus < 0 ||
                 bonus > FloorRuntimeState.InitialSacrificeSpawns + (6 + 4 * floorId.Depth - floorDto.SacrificeRemaining) / 2))
                return FailValidation($"Invalid sacrifice spawn allowance on {floorId}.");
            if (!seenFloors.Add(floorId))
                return FailValidation($"Duplicate floor entry detected for {floorId}.");

            if (floorId.Branch == 0 && floorId.Depth <= 5)
            {
                if (floorDto.Generation?.IsValid(floorId.Depth) != true ||
                    floorDto.FloorSeed != FloorSeedRules.ForFloor(Convert.ToInt64(randomState.RootSeedHex, 16), floorId))
                    return FailValidation($"Floor {floorId} has invalid generation state or seed.");
            }
            else if (floorDto.Generation is not null)
                return FailValidation($"Unexpected sewer generation state for floor {floorId}.");

            if (!float.IsFinite(floorDto.RespawnProgress) || floorDto.RespawnProgress is < 0 or > 1 ||
                floorDto.RespawnProgress != 0 && (floorId.Branch != 0 || floorId.Depth is < 2 or > 4 || legacy.SpawnDepth != 0))
                return FailValidation("Invalid floor respawn timer.");

            if (floorDto.Width is <= 0 or > 256 || floorDto.Height is <= 0 or > 256)
                return FailValidation($"Floor {floorId} has invalid GridSize ({floorDto.Width}x{floorDto.Height}).");

            var size = new GridSize(floorDto.Width, floorDto.Height);

            var expectedLen = size.Length;
            if (floorDto.Terrain?.Count != expectedLen
                || floorDto.TileVariance?.Count != expectedLen
                || floorDto.Visible?.Count != expectedLen
                || floorDto.Visited?.Count != expectedLen
                || floorDto.Mapped?.Count != expectedLen)
            {
                return FailValidation($"Floor {floorId} array lengths do not match grid length {expectedLen}.");
            }

            if (!size.ContainsCell(floorDto.EntranceCell) || !size.ContainsCell(floorDto.ExitCell))
                return FailValidation($"Floor {floorId} entrance/exit cells are outside grid bounds.");

            bool sewerBoss = floorId.Branch == 0 && floorId.Depth == 5;
            var terrain = new TerrainType[expectedLen];
            for (var i = 0; i < expectedLen; i++)
            {
                var rawT = floorDto.Terrain[i];
                if (!Enum.IsDefined(typeof(TerrainType), rawT))
                    return FailValidation($"Floor {floorId} contains unknown TerrainType value {rawT} at cell {i}.");
                terrain[i] = (TerrainType)rawT;
                // 换行宽度错误仍可能保留数组长度。第五层外圈固定为墙，内部允许探索后发生变化。
                if (sewerBoss && !size.IsInteriorCell(i) && terrain[i] != TerrainType.Wall)
                    return FailValidation($"Floor {floorId} has a broken outer wall at cell {i}.");
            }

            if (floorId.Branch == 0 && floorId.Depth <= 5 && floorDto.IsBossFloor != (floorId.Depth == 5))
                return FailValidation($"Floor {floorId} has an inconsistent boss marker.");

            if (!floorDto.IsBossFloor && (floorDto.IsLocked || floorDto.BossDefeated))
                return FailValidation($"Unexpected boss state on {floorId}.");

            GooBattle? battle = floorDto.Battle is { } saved
                ? new GooBattle(saved.RegenTurns, saved.SlamsAtHero, saved.Qualified) : null;
            if (battle is { } fight && (!sewerBoss || !floorDto.IsLocked && !floorDto.BossDefeated
                || !float.IsFinite(fight.RegenTurns) || fight.RegenTurns > 50 || fight.RegenTurns % .5f != 0
                || fight.SlamsAtHero < 0 || fight.SlamsAtHero > int.MaxValue / 100 || fight.Qualified && fight.SlamsAtHero != 0))
                return FailValidation($"Invalid Goo battle on {floorId}.");

            if (floorId is { Branch: 0, Depth: <= 4 } &&
                (!size.IsInteriorCell(floorDto.EntranceCell) || !size.IsInteriorCell(floorDto.ExitCell)
                 || terrain[floorDto.EntranceCell] is not (TerrainType.Entrance or TerrainType.EntranceSp)
                 || terrain[floorDto.ExitCell] != TerrainType.Exit
                 || terrain.Count(t => t is TerrainType.Entrance or TerrainType.EntranceSp) != 1
                 || terrain.Count(t => t == TerrainType.Exit) != 1))
                return FailValidation($"Invalid stairs on sewer floor {floorId}.");

            if (sewerBoss)
            {
                if (floorDto.IsLocked && floorId != currentFloorId)
                    return FailValidation($"Cannot leave sealed floor {floorId}.");
                // 旧档未记录剩余恢复时间与挑战过程，不补授资格。
                if (floorDto.IsLocked || floorDto.BossDefeated)
                    battle ??= new GooBattle(0, 0, false);
                var entrance = floorDto.IsLocked ? TerrainType.Water : TerrainType.Entrance;
                // 击杀先恢复入口，之后消耗磨损钥匙才开出口。旧档可已开启。
                bool ValidExit(TerrainType tile) => tile == TerrainType.LockedExit ||
                    floorDto.BossDefeated && tile == TerrainType.UnlockedExit;
                if ((floorDto.IsLocked && floorDto.BossDefeated)
                    || !size.IsInteriorCell(floorDto.EntranceCell) || !size.IsInteriorCell(floorDto.ExitCell)
                    || terrain[floorDto.EntranceCell] != entrance || !ValidExit(terrain[floorDto.ExitCell])
                    || terrain.Count(t => t is TerrainType.Entrance or TerrainType.EntranceSp) != (floorDto.IsLocked ? 0 : 1)
                    || terrain.Count(t => t is TerrainType.Exit or TerrainType.LockedExit or TerrainType.UnlockedExit) != 1
                    || floorDto.TileVariance.Any(value => value >= 100))
                    return FailValidation($"Floor {floorId} has invalid boss stairs, lock state or tile variance.");
            }

            var visibility = new FloorVisibilityState(size);
            visibility.RestoreState(
                floorDto.Visible.ToArray(),
                floorDto.Visited.ToArray(),
                floorDto.Mapped.ToArray());

            var floorState = new FloorRuntimeState
            {
                FloorId = floorId,
                Depth = floorId.Depth,
                FloorSeed = floorDto.FloorSeed,
                Generation = floorDto.Generation, Drops = floorDto.Drops,
                SacrificeMarks = floorDto.HeroMarkedForSacrifice ? [heroActorId] : null,
                SacrificeRemaining = floorDto.SacrificeRemaining, FireExtinguished = floorDto.FireExtinguished,
                SacrificeBonusSpawns = floorDto.SacrificeBonusSpawns ?? FloorRuntimeState.InitialSacrificeSpawns,
                RespawnProgress = legacy.SpawnDepth == floorId.Depth ? legacy.SpawnProgress : floorDto.RespawnProgress,
                Size = size,
                Terrain = terrain,
                TileVariance = [.. floorDto.TileVariance],
                EntranceCell = floorDto.EntranceCell,
                ExitCell = floorDto.ExitCell,
                Visibility = visibility,
                IsBossFloor = floorDto.IsBossFloor,
                IsLocked = floorDto.IsLocked,
                Battle = battle,
                BossDefeated = floorDto.BossDefeated
            };

            if (floorDto.Wandmaker?.Valid(floorId, size) == false || floorDto.Smith?.Valid(floorId, size) == false ||
                floorDto.Vault?.Valid(floorId, size) == false)
                return FailValidation("Invalid quest location.");
            floorState.Wandmaker = floorDto.Wandmaker;
            floorState.Smith = floorDto.Smith;
            if (floorDto.SmithPickaxe is { } tool)
            {
                if (floorState.Smith == null || heroState.Quests.SmithFavor == null || tool.DefinitionId != ItemDefinitionId.Pickaxe ||
                    !TryValidateItemInstance(tool, seenItemIds, ref maxItemId, out var pick, out _))
                    return FailValidation("Invalid blacksmith deposit.");
                floorState.SmithPickaxe = pick;
            }
            floorState.Vault = floorDto.Vault;
            floorState.KeysReplaced = floorDto.KeysReplaced;
            if (floorDto.KeyWalls != null)
                foreach (var (cell, wall) in floorDto.KeyWalls)
                {
                    if (wall == null || !size.IsInteriorCell(cell) || cell == floorState.EntranceCell || cell == floorState.ExitCell
                        || terrain[cell] != TerrainType.Wall || wall.Turns is < 1 or > 10 || !SkeletonKeyRules.CanCover(wall.Original))
                        return FailValidation("Invalid temporary key wall.");
                    floorState.KeyWalls.Add(cell, wall);
                }

            var seenTrapCells = new HashSet<int>();
            foreach (var trapDto in floorDto.Traps)
            {
                if (!size.ContainsCell(trapDto.Cell))
                    return FailValidation($"Trap cell {trapDto.Cell} is outside {floorId} bounds.");
                if (!seenTrapCells.Add(trapDto.Cell))
                    return FailValidation($"Duplicate trap cell {trapDto.Cell} on {floorId}.");
                if (!TrapCatalog.TryParseKindId(trapDto.KindId, out var trapKind))
                    return FailValidation($"Unknown trap kind '{trapDto.KindId}' on {floorId}.");

                floorState.Traps[trapDto.Cell] = new TrapRuntimeState
                {
                    Cell = trapDto.Cell,
                    Kind = trapKind,
                    Visible = trapDto.Visible,
                    Active = trapDto.Active
                };
            }

            var seenPlantCells = new HashSet<int>();
            foreach (var plantDto in floorDto.Plants)
            {
                if (!size.IsInteriorCell(plantDto.Cell) || floorState.Terrain[plantDto.Cell] is TerrainType.Chasm or TerrainType.Alchemy
                    || floorState.Traps.ContainsKey(plantDto.Cell))
                    return FailValidation($"Invalid plant placement at {plantDto.Cell} on {floorId}.");
                if (!seenPlantCells.Add(plantDto.Cell))
                    return FailValidation($"Duplicate plant cell {plantDto.Cell} on {floorId}.");
                if (!PlantCatalog.TryParseKindId(plantDto.KindId, out var plantKind))
                    return FailValidation($"Unknown plant kind '{plantDto.KindId}' on {floorId}.");

                floorState.Plants[plantDto.Cell] = new PlantRuntimeState
                {
                    Cell = plantDto.Cell,
                    Kind = plantKind
                };
            }

            var seenHeapCells = new HashSet<int>();
            foreach (var heapDto in floorDto.Heaps)
            {
                if (!size.ContainsCell(heapDto.Cell))
                    return FailValidation($"Heap cell {heapDto.Cell} is outside {floorId} bounds.");
                if (!seenHeapCells.Add(heapDto.Cell))
                    return FailValidation($"Duplicate heap cell {heapDto.Cell} on {floorId}.");
                if (!GroundHeapCatalog.TryParseKindId(heapDto.KindId, out var heapKind))
                    return FailValidation($"Unknown heap kind '{heapDto.KindId}' on {floorId}.");

                var heapRuntime = new GroundHeapState { Cell = heapDto.Cell, Kind = heapKind };
                if (heapDto.HoldsWaterskin)
                {
                    if (heapKind != GroundHeapKind.LostBackpack || !heroState.HasWaterskin)
                        return FailValidation("Waterskin must belong to a single lost backpack.");
                    heroState.WaterskinBag = heapRuntime;
                }
                foreach (var hItemDto in heapDto.Items)
                {
                    if (!TryValidateItemInstance(hItemDto, seenItemIds, ref maxItemId, out var hItem, out var hErr))
                        return FailValidation($"Heap at {heapDto.Cell} on {floorId} has invalid item: {hErr}");
                    heapRuntime.Items.Add(hItem!);
                }
                floorState.Heaps[heapDto.Cell] = heapRuntime;
            }

            var seenWellCells = new HashSet<int>();
            foreach (var wellDto in floorDto.Wells)
            {
                if (!size.ContainsCell(wellDto.Cell))
                    return FailValidation($"Well cell {wellDto.Cell} is outside {floorId} bounds.");
                if (!seenWellCells.Add(wellDto.Cell))
                    return FailValidation($"Duplicate well cell {wellDto.Cell} on {floorId}.");
                if (!HeroKeyRingState.TryParseWellKindId(wellDto.KindId, out var wellKind))
                    return FailValidation($"Unknown well kind '{wellDto.KindId}' on {floorId}.");
                floorState.Wells[wellDto.Cell] = wellKind;
            }

            foreach (var mobDto in floorDto.Mobs)
            {
                if (mobDto.ActorId <= 0)
                    return FailValidation($"Mob on {floorId} has invalid ActorId {mobDto.ActorId}.");
                var mobId = ActorId.Create(mobDto.ActorId);
                if (!seenActorIds.Add(mobId))
                    return FailValidation($"Duplicate ActorId {mobId} detected across Hero/Mobs.");
                if (!TryParseMobKind(mobDto.KindId, out var mobKind))
                    return FailValidation($"Unknown Mob definition id '{mobDto.KindId}' on {floorId}.");
                if (mobDto.IsPrismatic && (mobKind != MobKind.MirrorImage || floorId != currentFloorId
                    || BuffRules.HasBuff(heroBuffs, BuffKind.PrismaticGuard)
                    || floorDto.Mobs.Count(m => m is { IsPrismatic: true }) > 1))
                    return FailValidation("Invalid prismatic guard identity.");
                if (mobDto.TricksterCombo is < 0 or > 1000000 || mobDto.TricksterCombo != 0 && mobKind != MobKind.GnollTrickster ||
                    mobDto.CrabSteps is < 0 or > 2 || mobDto.CrabSteps != 0 && mobKind != MobKind.GreatCrab ||
                    !float.IsFinite(mobDto.SentryCharge) || mobDto.SentryCharge < 0 || mobDto.SentryCharge > 0 && mobKind != MobKind.Sentry)
                    return FailValidation($"Invalid sewer action state on {mobId}.");
                if (mobDto.ThiefArtifact && mobKind != MobKind.Thief ||
                    mobKind is MobKind.Sentry or MobKind.SadGhost && (!mobDto.IsPassiveNpc ||
                        mobDto.IsBoss || mobDto.IsHiddenMimic || mobDto.Flying != (mobKind == MobKind.SadGhost) ||
                        mobDto.LootItems.Count != (mobKind == MobKind.SadGhost ? 2 : 0)))
                    return FailValidation($"Invalid sewer mob data on {mobId}.");
                if (!MobState.VariantMatches(mobKind, mobDto.Variant)) return FailValidation("Invalid mob variant.");
                if (mobKind == MobKind.MirrorImage && (!mobDto.IsPassiveNpc || mobDto.IsBoss || mobDto.IsHiddenMimic
                    || (mobDto.IsPrismatic ? mobDto.MaxHp is < 12 or > 85 : mobDto.MaxHp != 1) || mobDto.ExpReward != 0 || mobDto.LootItems is not { Count: 0 }))
                    return FailValidation($"Invalid mirror image {mobId}.");
                if (!TryParseMobAiState(mobDto.AiStateId, out var aiState))
                    return FailValidation($"Unknown Mob AI state '{mobDto.AiStateId}' on {floorId}.");
                if (!size.IsInteriorCell(mobDto.Cell))
                    return FailValidation($"Mob {mobId} cell {mobDto.Cell} is outside the interior of {floorId}.");
                if (mobDto.RootArmor < 0 || mobDto.RootArmor > mobDto.MaxHp)
                    return FailValidation($"Invalid mob root armor on {mobId}.");
                if (mobDto.MaxHp < 1 || mobDto.Hp < 0 || mobDto.Hp > mobDto.MaxHp)
                    return FailValidation($"Mob {mobId} HP ({mobDto.Hp}/{mobDto.MaxHp}) is invalid.");
                if (mobDto.TargetCell != -1 && !size.ContainsCell(mobDto.TargetCell))
                    return FailValidation($"Mob {mobId} TargetCell {mobDto.TargetCell} is outside {floorId} bounds.");

                if (!CanAdvanceClock(mobDto.OffFloorDelay) || !CanAdvanceClock(doc.Run.SimulationNow + mobDto.OffFloorDelay)
                    || floorId == currentFloorId && mobDto.OffFloorDelay != 0)
                    return FailValidation($"Mob {mobId} has invalid off-floor delay {mobDto.OffFloorDelay}.");
                if (!CanAdvanceClock(mobDto.NextBuffTickTime))
                    return FailValidation($"Mob {mobId} NextBuffTickTime '{mobDto.NextBuffTickTime}' is invalid.");
                if (!float.IsFinite(mobDto.MoveSpeed) || mobDto.MoveSpeed <= 0f)
                    return FailValidation($"Mob {mobId} MoveSpeed '{mobDto.MoveSpeed}' is invalid.");
                if (mobDto.IsBoss != (mobKind == MobKind.Goo) || mobKind == MobKind.Goo &&
                    (!sewerBoss || mobDto.IsPassiveNpc || mobDto.IsHiddenMimic || mobDto.MaxHp != 100 || mobDto.ExpReward != 10))
                    return FailValidation($"Invalid Goo identity on {floorId}.");
                if (mobDto.PumpedUp is < 0 or > 2 || mobDto.PumpedUp != 0 &&
                    (mobKind != MobKind.Goo || !sewerBoss || !floorDto.IsLocked || mobDto.Hp == 0))
                    return FailValidation($"Mob {mobId} PumpedUp '{mobDto.PumpedUp}' is invalid.");
                if (mobDto.SplitGeneration < 0)
                    return FailValidation($"Mob {mobId} SplitGeneration '{mobDto.SplitGeneration}' is invalid.");

                var mobBuffs = new List<ActorBuffState>(mobDto.Buffs.Count);
                foreach (var bDto in mobDto.Buffs)
                {
                    if (!TryValidateBuff(bDto, out var buff, out var bErr, onMob: true))
                        return FailValidation($"Mob {mobId} invalid buff: {bErr}");
                    if (buff!.Kind is BuffKind.GravityChaos or BuffKind.HeroDisguise or BuffKind.TimeStasis or BuffKind.RockArmor or BuffKind.ConservedDamage or BuffKind.Blocking or BuffKind.Wayward
                        || (buff.Kind == BuffKind.Corruption && (mobDto.IsBoss || mobDto.IsPassiveNpc
                            || mobDto.ExpReward != 0 || mobBuffs.Any(b => b.Kind == buff.Kind))))
                        return FailValidation("Invalid mob weapon effect.");
                    if (buff.Kind is BuffKind.WellFed or BuffKind.Barkskin or BuffKind.Stamina
                        or BuffKind.MagicalSight or BuffKind.EarthenArmor)
                        return FailValidation("Unexpected hero food effect on mob.");
                    if (buff.Kind is BuffKind.Barrier or BuffKind.Hex or BuffKind.Vulnerable or BuffKind.Doom or BuffKind.Slow
                        && (mobBuffs.Any(b => b.Kind == buff.Kind) || buff.Kind == BuffKind.Doom && !mobDto.IsBoss))
                        return FailValidation("Invalid wand effect on mob.");
                    if (buff.Kind == BuffKind.Illuminated && mobBuffs.Any(b => b.Kind == buff.Kind) || buff.Kind is >= BuffKind.MagicImmune and <= BuffKind.Invulnerability &&
                        (buff.Kind is not (BuffKind.Invulnerability or BuffKind.Weakness or BuffKind.Enthralled or BuffKind.Dread or BuffKind.Amok or BuffKind.Drowsy or BuffKind.MagicalSleep or BuffKind.Aggression or BuffKind.SheepLife)
                         || mobBuffs.Any(b => b.Kind == buff.Kind)
                         || buff.Kind is BuffKind.Dread or BuffKind.Drowsy or BuffKind.Aggression && mobDto.IsBoss
                         || buff.Kind == BuffKind.Enthralled && (mobDto.IsBoss || mobDto.IsPassiveNpc || mobDto.ExpReward != 0)))
                        return FailValidation("Invalid scroll effect on mob.");
                    if (buff.DelayedPresses != null || (buff.Kind is BuffKind.Roots or BuffKind.Cleanse or BuffKind.Vertigo or BuffKind.TimeBubble or BuffKind.Sungrass
                        && mobBuffs.Any(b => b.Kind == buff.Kind)))
                        return FailValidation("Invalid mob plant effect.");
                    mobBuffs.Add(buff);
                }

                var stuckMissiles = new List<ItemInstance>(mobDto.StuckMissiles.Count);
                foreach (var smDto in mobDto.StuckMissiles)
                {
                    if (!TryValidateItemInstance(smDto, seenItemIds, ref maxItemId, out var smItem, out var smErr))
                        return FailValidation($"Mob {mobId} invalid stuck missile: {smErr}");
                    stuckMissiles.Add(smItem!);
                }

                var lootItems = new List<ItemInstance>(mobDto.LootItems.Count);
                foreach (var lootDto in mobDto.LootItems)
                {
                    if (!TryValidateItemInstance(lootDto, seenItemIds, ref maxItemId, out var lootItem, out var lootErr))
                        return FailValidation($"Mob {mobId} invalid carried loot item: {lootErr}");
                    lootItems.Add(lootItem!);
                }

                if (mobDto.ExileAlerted && (aiState != MobAiState.Passive || mobDto.TargetCell < 0 || mobDto.Hp <= 0) ||
                    aiState == MobAiState.Passive && mobDto.Variant != MobVariant.GnollExile ||
                    aiState == MobAiState.Fleeing && (mobKind != MobKind.Thief || lootItems.Count != 1) ||
                    mobKind == MobKind.Thief && (lootItems.Count > 1 || lootItems.Any(item =>
                        mobDto.Hp <= 0 || item.Quantity != 1 || !SewerTheft.CanSteal(item))))
                    return FailValidation($"Invalid patrol or stolen item on mob {mobId}.");

                maxActorId = Math.Max(maxActorId, mobId.Value);
                var mobRuntime = new MobState
                {
                    ActorId = mobId,
                    TricksterCombo = mobDto.TricksterCombo,
                    CrabSteps = mobDto.CrabSteps,
                    SentryCharge = mobDto.SentryCharge,
                    DustAttacks = mobDto.DustAttacks,
                    PotCell = mobDto.PotCell,
                    PotHolder = mobDto.PotHolderId is int holder ? new ActorId(holder) : null,
                    Theft = mobDto.Theft,
                    Detected = mobDto.Detected,
                    Summon = mobDto.Summon,
                    Kind = mobKind,
                    NameZh = string.IsNullOrWhiteSpace(mobDto.NameZh) ? MobState.Create(mobId, mobKind, mobDto.Cell, floorId.Depth).NameZh : mobDto.NameZh,
                    Cell = mobDto.Cell,
                    RootArmor = mobDto.RootArmor,
                    FacingLeft = mobDto.FacingLeft,
                    Hp = mobDto.Hp,
                    MaxHp = mobDto.MaxHp,
                    AttackSkill = mobDto.AttackSkill,
                    DefenseSkill = mobDto.DefenseSkill,
                    DamageMin = mobDto.DamageMin,
                    DamageMax = mobDto.DamageMax,
                    DrMax = mobDto.DrMax,
                    ExpReward = mobDto.ExpReward,
                    MaxExpLevel = mobDto.MaxExpLevel,
                    MoveSpeed = mobDto.MoveSpeed,
                    Flying = mobDto.Flying,
                    IsBoss = mobDto.IsBoss,
                    PumpedUp = mobDto.PumpedUp,
                    SplitGeneration = mobDto.SplitGeneration,
                    ElementalSpell = mobDto.ElementalSpell, Variant = mobDto.Variant, ThiefArtifact = mobDto.ThiefArtifact, IsHiddenMimic = mobDto.IsHiddenMimic,
                    IsPrismatic = mobDto.IsPrismatic,
                    IsPassiveNpc = mobDto.IsPassiveNpc,
                    AiState = aiState,
                    ExileAlerted = mobDto.ExileAlerted,
                    TargetCell = mobDto.TargetCell,
                    SawHeroLastTurn = mobDto.SawHeroLastTurn,
                    OffFloorDelay = mobDto.OffFloorDelay,
                    NextBuffTickTime = mobDto.NextBuffTickTime
                };
                mobRuntime.Buffs.AddRange(mobBuffs);
                if (mobDto.Theft is < 0 or > 2 ||
                    mobKind == MobKind.GhostHero && (!heroState.GhostQuestCompleted || !mobDto.Flying || !mobDto.IsPassiveNpc ||
                        mobDto.IsBoss || mobDto.IsHiddenMimic || mobDto.ExpReward != 0 || lootItems.Count != 0 ||
                        mobDto.MaxHp is < 40 or > 140 || mobDto.MaxHp % 10 != 0))
                    return FailValidation("Invalid artifact mob state.");
                if (mobDto.DustAttacks is int attacks && (mobKind != MobKind.Wraith || attacks is < 0 or > 3)
                    || mobDto.ElementalSpell != null && (mobKind != MobKind.NewbornFireElemental ||
                        !AlchemyItems.Elemental(mobDto.ElementalSpell) || mobDto.ExpReward != 0 || !mobDto.Flying ||
                        mobDto.IsBoss || mobDto.IsPassiveNpc || lootItems.Count != 0)
                    || mobKind == MobKind.NewbornFireElemental && mobDto.ElementalSpell == null && floorState.Wandmaker is not { Summoned: true })
                    return FailValidation("Invalid quest creature.");
                if (mobDto.PotCell is { } pot && (mobKind != MobKind.Bee || pot != -1 && !size.IsInteriorCell(pot))
                    || mobKind == MobKind.Bee && (!mobDto.Flying || mobDto.IsBoss || mobDto.IsPassiveNpc || mobDto.IsHiddenMimic
                       || mobDto.ExpReward != 0 || mobDto.MaxHp != 4 * (floorId.Depth + 2) || lootItems.Count != 0))
                    return FailValidation("Invalid bee or honeypot anchor.");
                if (BuffRules.HasBuff(mobBuffs, BuffKind.SheepLife) != (mobKind == MobKind.Sheep)
                    || mobKind == MobKind.Sheep && (!mobDto.IsPassiveNpc || mobDto.IsBoss || mobDto.IsHiddenMimic
                        || mobDto.MaxHp != 1 || mobDto.Hp != 1 || mobDto.ExpReward != 0 || lootItems.Count != 0
                        || mobBuffs.Count != 1 || mobDto.AttackSkill != 0 || mobDto.Flying))
                    return FailValidation("Invalid summoned sheep.");
                if ((mobKind is MobKind.Ward or MobKind.Lotus or MobKind.EarthGuardian) != (mobDto.Summon != null)
                    || mobDto.Summon is { } summon && (!summon.ValidFor(mobKind, mobDto.MaxHp, mobRuntime.IsAlive)
                        || mobDto.Flying != (mobKind == MobKind.Ward) || !mobDto.IsPassiveNpc || mobDto.IsHiddenMimic
                        || mobDto.IsBoss || mobDto.ExpReward != 0 || lootItems.Count != 0
                        || mobKind == MobKind.EarthGuardian && (mobDto.DrMax != WandSummon.GuardianDrMax(summon.Level)
                            || mobDto.DamageMin != 2 || mobDto.DamageMax != WandSummon.GuardianDamageMax(floorId.Depth)
                            || mobRuntime.IsAlive && floorState.Mobs.Values.Any(m => m.IsAlive && m.Kind == mobKind))))
                    return FailValidation("Invalid summoned wand actor.");
                mobRuntime.StuckMissiles.AddRange(stuckMissiles);
                // Earlier saves created passive exiles as sleeping scouts with only the bonus DR.
                if (mobRuntime.Variant == MobVariant.GnollExile && mobRuntime.DrMax == 1)
                {
                    mobRuntime.DrMax = 2;
                    if (aiState == MobAiState.Sleeping && !BuffRules.HasBuff(mobBuffs, BuffKind.MagicalSleep))
                        mobRuntime.AiState = MobAiState.Passive;
                }
                mobRuntime.LootItems.AddRange(lootItems);
                floorState.Mobs[mobId] = mobRuntime;
            }

            // 所有同层角色恢复后再校验，持罐者可以排在蜜蜂之后。
            var guardedThieves = new HashSet<ActorId>();
            foreach (var bee in floorState.Mobs.Values)
            {
                if (bee.PotHolder is not { } carrier) continue;
                if (bee.Kind != MobKind.Bee || !bee.IsAlive || bee.IsHeroAlly || bee.PotCell != null || !guardedThieves.Add(carrier)
                    || floorState.Mobs.GetValueOrDefault(carrier) is not { Kind: MobKind.Thief, IsAlive: true,
                        LootItems: [{ DefinitionId: ItemDefinitionId.ShatteredPot }] })
                    return FailValidation($"Invalid stolen honeypot holder on {floorId}.");
            }

            if (sewerBoss)
            {
                var mobs = floorState.Mobs.Values;
                if (mobs.Count(m => m.IsBoss) != 1
                    || mobs.Single(m => m.IsBoss).IsAlive == floorDto.BossDefeated)
                    return FailValidation($"Floor {floorId} has inconsistent Goo and exit states.");
            }

            bool RestoreGas(Dictionary<int, int>? source, Dictionary<int, int> target)
            {
                if (source == null) return true;
                foreach (var (cell, volume) in source)
                {
                    if (!size.IsInteriorCell(cell) || volume <= 0) return false;
                    target.Add(cell, volume);
                }
                return true;
            }

            if (!RestoreGas(floorDto.ToxicGas, floorState.ToxicGas)
                || !RestoreGas(floorDto.ParalyticGas, floorState.ParalyticGas)
                || !RestoreGas(floorDto.CorrosiveGas, floorState.CorrosiveGas)
                || !RestoreGas(floorDto.SmokeScreen, floorState.SmokeScreen)
                || !RestoreGas(floorDto.LiquidFire, floorState.LiquidFire)
                || !RestoreGas(floorDto.Regrowth, floorState.Regrowth)
                || !RestoreGas(floorDto.Freezing, floorState.Freezing)
                || !RestoreGas(floorDto.StormCloud, floorState.StormCloud)
                || !RestoreGas(floorDto.Electricity, floorState.Electricity) || floorState.Electricity.Values.Any(t => t > 20)
                || !RestoreGas(floorDto.Blizzard, floorState.Blizzard)
                || !RestoreGas(floorDto.Inferno, floorState.Inferno)
                || !RestoreGas(floorDto.StenchGas, floorState.StenchGas)
                || !RestoreGas(floorDto.ConfusionGas, floorState.ConfusionGas))
                return FailValidation($"Invalid gas cell or volume on {floorId}.");
            if (floorDto.CorrosiveGasStrength is { } strength &&
                (strength is < 2 or > (int.MaxValue - 20) / 2 || floorState.CorrosiveGas.Count == 0))
                return FailValidation($"Invalid corrosive gas strength on {floorId}.");
            if (floorState.CorrosiveGas.Count > 0)
                floorState.CorrosiveGasStrength = floorDto.CorrosiveGasStrength ?? floorState.PotionCorrosionStrength;
            if (floorDto.Novas != null)
            {
                foreach (var nova in floorDto.Novas)
                {
                    if (nova is not { Remaining: >= 1 and <= 11 } || !size.IsInteriorCell(nova.Cell))
                        return FailValidation("Invalid supernova countdown.");
                    floorState.Novas.Add(nova);
                }
            }
            if (floorDto.Sinkhole is { } pit)
            {
                if (floorId.Depth >= 5 || pit.Remaining is < 1 or > 2 || !size.IsInteriorCell(pit.Cell))
                    return FailValidation("Invalid sinkhole countdown.");
                floorState.Sinkhole = pit;
            }
            if (floorDto.ReturningBoomerangs is null)
                return FailValidation($"Missing boomerang list on {floorId}.");
            foreach (var flight in floorDto.ReturningBoomerangs)
            {
                if (flight?.Item is not { DefinitionId: ItemDefinitionId.HeavyBoomerang, Quantity: 1 }
                    || flight.Remaining is < 1 or > ReturningBoomerang.FlightTicks
                    || !size.ContainsCell(flight.From) || !size.ContainsCell(flight.Destination))
                    return FailValidation($"Invalid boomerang flight on {floorId}.");
                if (!TryValidateItemInstance(flight.Item, seenItemIds, ref maxItemId, out var returning, out var error))
                    return FailValidation($"Invalid returning boomerang on {floorId}: {error}");
                floorState.ReturningBoomerangs.Add(new(returning!, flight.From, flight.Destination, flight.Remaining));
            }
            foreach (var itemDto in floorDto.Items)
            {
                if (itemDto.ItemId <= 0)
                    return FailValidation($"Ground item on {floorId} has invalid ItemId {itemDto.ItemId}.");
                if (itemDto.ItemId <= 0 || !seenItemIds.Add(itemDto.ItemId))
                    return FailValidation($"Duplicate ItemId {itemDto.ItemId} detected across Hero belongings and floor ground items.");
                if (!ItemCatalog.TryGet(itemDto.DefinitionId, out var def))
                    return FailValidation($"Unknown ground item definition id '{itemDto.DefinitionId}' on {floorId}.");
                if (!JournalPages.Valid(def.Id, itemDto.Page) || itemDto.Aflame &&
                    (def.Id != ItemDefinitionId.CeremonialCandle || floorState.Wandmaker?.IsCandleCell(size, itemDto.Cell) != true)
                    || def.Id == ItemDefinitionId.CorpseDust && (!itemDto.Cursed || !itemDto.CursedKnown))
                    return FailValidation("Invalid ground quest item.");
                if (itemDto.FuseTurns is < 0 or > 2 || itemDto.NoiseCountdown is < 0 or > 6
                    || itemDto.NoiseCountdown != null && (def.Id != ItemDefinitionId.Noisemaker || itemDto.FuseTurns != 0)
                    || (itemDto.FuseTurns > 0 || itemDto.NoiseCountdown.HasValue) &&
                       (itemDto.Falling || def.Category != ItemCategory.Bomb || def.Id == ItemDefinitionId.DoubleBomb
                        || itemDto.Quantity != 1 || !size.IsInteriorCell(itemDto.Cell) || floorState.Terrain[itemDto.Cell] == TerrainType.Chasm))
                    return FailValidation($"Invalid bomb fuse for item {itemDto.ItemId}.");
                if (itemDto.Quantity <= 0 || (!def.Stackable && itemDto.Quantity != 1) || itemDto.Level < 0 ||
                    def.Category == ItemCategory.Trinket && itemDto.Level > TrinketRules.MaxLevel ||
                    def.Category == ItemCategory.Catalyst && itemDto.Level != 0 ||
                    (def.Category == ItemCategory.SpiritBow && itemDto.Level != 0) || !size.ContainsCell(itemDto.Cell))
                    return FailValidation($"Ground item {itemDto.ItemId} has invalid quantity, level, or cell on {floorId}.");
                if (!ClassArmorRules.Valid(def.Id, itemDto.ClassArmor))
                    return FailValidation($"Invalid class armor state for ground item {itemDto.ItemId}.");
                if (!EquipmentRules.ValidAugment(def, itemDto.Augment))
                    return FailValidation($"Invalid augment for ground item {itemDto.ItemId} on {floorId}.");
                if (!ItemInstance.ValidSpentTip(def.Id, itemDto.Durability, itemDto.SpentTipDurability))
                    return FailValidation($"Invalid spent tip for ground item {itemDto.ItemId} on {floorId}.");
                if (!float.IsFinite(itemDto.Durability) || itemDto.Durability <= 0f || itemDto.Durability > EquipmentRules.MaxMissileDurability + 0.01f)
                    return FailValidation($"Ground item {itemDto.ItemId} has invalid durability '{itemDto.Durability}' on {floorId}.");
                if (!WeaponModifierRules.Valid(def, itemDto.Modifier))
                    return FailValidation($"Invalid ground weapon modifier on {floorId}.");
                var glyph = RestoreGlyph(itemDto.Glyph);
                if (def.Category == ItemCategory.Wand && itemDto.Bonuses.CurseInfused && !itemDto.Cursed
                    || !itemDto.Bonuses.IsValid(def, itemDto.Level, itemDto.Modifier, glyph))
                    return FailValidation($"Invalid equipment bonuses on ground item {itemDto.ItemId}.");
                if (itemDto.IdentificationReady && (itemDto.Identified || itemDto.UsesLeftToId != 0 || !def.Upgradable)
                    || !ValidIdentification(def, itemDto.AvailableUsesToId) || !ValidateSeal(def, itemDto.Level, itemDto.Seal, glyph, seenItemIds, ref maxItemId))
                    return FailValidation("Invalid ground armor or seal identity.");
                if (!TryValidateMagicFields(def, itemDto.Level, itemDto.CurCharges, itemDto.MaxCharges, itemDto.PartialCharge, itemDto.UsesLeftToId,
                    itemDto.ImbuedWandId, itemDto.Regrowth, itemDto.Bonuses, itemDto.ResinBonus, itemDto.CurChargeKnown, out var magicErr))
                    return FailValidation($"Ground item {itemDto.ItemId} on {floorId} invalid magic state: {magicErr}");

                if (!ValidateArtifact(def, itemDto.Level, itemDto.CurCharges, itemDto.MaxCharges, itemDto.PartialCharge,
                        itemDto.Artifact, itemDto.GhostWeapon, itemDto.GhostArmor, seenItemIds, ref maxItemId,
                        out var ghostWeapon, out var ghostArmor))
                    return FailValidation("Invalid ground artifact.");
                maxItemId = Math.Max(maxItemId, itemDto.ItemId);
                if (itemDto.FellThroughPit && (!itemDto.Falling || !size.IsInteriorCell(itemDto.Cell))
                    || itemDto.Falling && (floorId.Depth >= 5 || !itemDto.FellThroughPit && terrain[itemDto.Cell] != TerrainType.Chasm))
                    return FailValidation($"Invalid falling item {itemDto.ItemId} on {floorId}.");
                ItemInstance[]? contents = null;
                if (itemDto.BagContents is { } storedItems)
                {
                    if (def.Category != ItemCategory.Bag || storedItems.Count is < 1 or > HeroBelongingsState.BagCapacity)
                        return FailValidation("Invalid dropped bag capacity.");
                    contents = new ItemInstance[storedItems.Count];
                    for (int index = 0; index < storedItems.Count; index++)
                    {
                        var stored = storedItems[index];
                        if (stored == null || stored.ContainerId != itemDto.ItemId ||
                            !TryValidateItemInstance(stored, seenItemIds, ref maxItemId, out var child, out _, inBackpack: true) ||
                            child == null || !HeroBelongingsState.Fits(def.Id, child.Definition))
                            return FailValidation("Invalid item inside dropped bag.");
                        contents[index] = child;
                    }
                }
                (itemDto.Falling ? floorState.FallingItems : floorState.Items).Add(new GroundItemState
                {
                    BagContents = contents,
                    ItemId = itemDto.ItemId,
                    Hidden = itemDto.Hidden, FellThroughPit = itemDto.FellThroughPit,
                    Page = itemDto.Page, Aflame = itemDto.Aflame,
                    FuseTurns = itemDto.FuseTurns, NoiseCountdown = itemDto.NoiseCountdown,
                    Kind = GroundItemState.InferGroundKind(itemDto.DefinitionId),
                    DefinitionId = itemDto.DefinitionId,
                    Quantity = itemDto.Quantity,
                    Level = itemDto.Level,
                    Identified = itemDto.Identified,
                    Cursed = itemDto.Cursed,
                    CursedKnown = itemDto.CursedKnown,
                    MissileSetId = itemDto.MissileSetId,
                    Modifier = itemDto.Modifier,
                    Augment = itemDto.Augment,
                    Durability = itemDto.Durability,
                    SpentTipDurability = itemDto.SpentTipDurability,
                    CurCharges = itemDto.CurCharges,
                    MaxCharges = itemDto.MaxCharges,
                    PartialCharge = itemDto.PartialCharge,
                    CurChargeKnown = itemDto.CurChargeKnown,
                    ImbuedWandId = itemDto.ImbuedWandId,
                    Regrowth = itemDto.Regrowth,
                    ResinBonus = itemDto.ResinBonus,
                    Artifact = itemDto.Artifact,
                    GhostWeapon = ghostWeapon,
                    GhostArmor = ghostArmor,
                    ClassArmor = itemDto.ClassArmor,
                    Bonuses = itemDto.Bonuses,
                    Seal = itemDto.Seal,
                    Glyph = glyph,
                    IdentificationReady = itemDto.IdentificationReady,
                    AvailableUsesToId = RestoreIdentificationBudget(def, itemDto.UsesLeftToId, itemDto.AvailableUsesToId),
                    UsesLeftToId = itemDto.UsesLeftToId,
                    Cell = itemDto.Cell
                });
            }

            if (floorId == currentFloorId)
            {
                var arena = BuffRules.GetBuff(heroBuffs, BuffKind.ChallengeArena)?.ArenaCells;
                if (arena != null && (arena.Length is 0 or > 49 || !arena.Contains(heroDto.Cell)
                    || arena.Distinct().Count() != arena.Length || arena.Any(x => !size.IsInteriorCell(x))))
                    return FailValidation("Invalid challenge arena.");
                var presses = BuffRules.GetBuff(heroBuffs, BuffKind.TimeBubble)?.DelayedPresses;
                if (presses != null && (presses.Count > size.Length || presses.Distinct().Count() != presses.Count
                    || presses.Any(cell => !size.IsInteriorCell(cell))))
                    return FailValidation("Invalid time bubble pressure cells.");
                currentFloorRuntime = floorState;
            }

            floorsBuilder.Add(floorState);
        }

        // 允许预建未访问的分支。一次性金库结算后销毁楼层，保留访问记录。
        foreach (var visited in visitedFloorSet)
            if (!seenFloors.Contains(visited) &&
                !(visited is { Branch: 1, Depth: >= 16 and <= 19 } && heroState.Quests.VaultScore != null))
                return FailValidation($"Visited floor {visited} is missing from the dungeon.");

        // 从种子重放成功候选，不能用待验证存档的牌组作为下一层的真值。
        var sewers = floorsBuilder.Where(f => f.FloorId.Branch == 0 && f.Depth <= 5)
            .OrderBy(f => f.Depth).ToArray();
        // 下水道首次进入时才创建。返层不会删层，也不会改写首次访问顺序。
        if (!visitedFloorsBuilder.Where(id => id is { Branch: 0, Depth: <= 5 })
            .SequenceEqual(sewers.Select(f => f.FloorId)))
            return FailValidation("Sewer visit history does not match the generated floors in order.");
        long rootSeed = Convert.ToInt64(randomState.RootSeedHex, 16);
        SewerGenerationState? prior = null;
        var context = new RuleRandomContext(rootSeed);
        for (int index = 0; index < sewers.Length; index++)
        {
            var saved = sewers[index];
            if (saved.Depth != index + 1 || saved.Generation is null)
                return FailValidation($"Non-contiguous sewer history at {saved.FloorId}.");
            if (saved.Generation.LaboratoryPage is int page && Enumerable.Range(0, page)
                .Any(i => (heroState.Quests.Pages & JournalPages.Unlock(ItemDefinitionId.AlchemyPage, i)) == 0))
                return FailValidation($"Invalid laboratory page history on {saved.FloorId}.");
            var layout = SewerFloorGenerator.GenerateNext(rootSeed, saved.Depth, prior, saved.Generation.Loot?.AdditionalArtifacts ?? 0, context,
                trinkets: saved.Generation.Trinkets, laboratoryPage: saved.Generation.LaboratoryPage);
            var expected = layout.Generation!;
            if (!saved.Generation.Matches(expected))
                return FailValidation($"Floor {saved.FloorId} does not match generation history at depth {expected.Depth}.");
            if (saved.Generation.Loot is { } persisted &&
                (layout.Generation?.Loot is not { } replayed || !persisted.Matches(replayed)))
                return FailValidation($"Invalid loot history on {saved.FloorId}.");
            // 第五层封锁和解锁只改变楼梯地形，尺寸与两个楼梯的位置始终沿用初生布局。
            if (saved.Depth == 5 && (layout.Size != saved.Size || layout.EntranceCell != saved.EntranceCell
                || layout.ExitCell != saved.ExitCell))
                return FailValidation($"Invalid sewer boss layout on {saved.FloorId}.");
            if (layout.Size != saved.Size && (expected.Deck.PitNeededDepth == expected.Depth + 1 ||
                prior?.Deck.PitNeededDepth == expected.Depth))
                return FailValidation($"Invalid room layout on {saved.FloorId}.");
            if (saved.SacrificeRemaining > 0)
            {
                if (layout.SacrificePrize is not { } prize || layout.Size != saved.Size ||
                    saved.SacrificeRemaining > 6 + 4 * expected.Depth)
                    return FailValidation($"Invalid sacrifice on {saved.FloorId}.");
                saved.SacrificePrize = prize;
            }
            saved.BindRooms(layout, restoring: true);
            if (saved.FireExtinguished && !saved.Rooms.Any(r => r.Spec.Style == SewerRoomStyle.MagicalFire))
                return FailValidation($"Invalid fire barrier on {saved.FloorId}.");
            var sentries = saved.Mobs.Values.Where(m => m.Kind == MobKind.Sentry).ToArray();
            if (sentries.Length != layout.MobSpawns.Count(m => m.Kind == MobKind.Sentry))
                return FailValidation($"Missing or duplicate sentry on {saved.FloorId}.");
            foreach (var sentry in sentries)
                if (!sentry.IsAlive || saved.SentryZone(sentry.Cell) is not { } zone ||
                    sentry.SentryCharge > Math.Max(1, zone.Delay) ||
                    !layout.MobSpawns.Any(m => m.Kind == MobKind.Sentry && m.Cell == sentry.Cell))
                    return FailValidation($"Invalid sentry on {saved.FloorId}.");
            if (!ValidGhostHunt(saved, layout, heroState))
                return FailValidation($"Invalid sad ghost or quest target on {saved.FloorId}.");
            saved.WeakFloor = layout.WeakFloor;
            saved.PitRoom = layout.PitRoom;
            if (saved.Generation.Loot?.UsedArtifacts == null) saved.RestoreLootHistory(expected);
            prior = layout.Generation;
        }

        if (heroState.Quests.Hunt is { } mission && mission.Depth > sewers.Length ||
            floorsBuilder.Any(f => (f.FloorId.Branch != 0 || f.Depth > 5) &&
                f.Mobs.Values.Any(m => m.IsGhostTarget || m.Kind is MobKind.SadGhost or MobKind.Sentry)))
            return FailValidation("Invalid ghost quest floor.");
        if (currentFloorRuntime is null)
            return FailValidation($"CurrentFloor {currentFloorId} was not found in Floors list.");
        // 复活后物品可暂存在遗包，取回时满包则按既有规则落在遗包所在格。
        int RecoverableCount(FloorRuntimeState floor, string id) =>
            floor.Heaps.Values.Where(h => h.Kind == GroundHeapKind.LostBackpack)
                .Sum(h => h.Items.Count(i => i.DefinitionId == id)) +
            floor.Items.Count(i => !i.Hidden && i.DefinitionId == id);
        // 战前允许一把可找回的样本钥匙，击杀后至开门前必须恰有一把。
        foreach (var boss in floorsBuilder.Where(f => f.FloorId is { Depth: 5, Branch: 0 }))
        {
            long keys = boss.WornKeyCount(heroState.KeyRing);
            bool open = boss.Terrain[boss.ExitCell] == TerrainType.UnlockedExit;
            if (keys > 1 || open && keys != 0 || boss.BossDefeated && !open && keys == 0
                || keys == 1 && heroState.KeyRing.GetCount(5, KeyKind.Worn) == 0
                && RecoverableCount(boss, ItemDefinitionId.WornKey) != 1)
                return FailValidation("Inconsistent sewer exit and worn key count.");
        }
        if (heroState.Quests.Amulet == AmuletStage.Ascending &&
            heroState.Belongings.CountByDefinition(ItemDefinitionId.Amulet) +
                floorsBuilder.Sum(f => RecoverableCount(f, ItemDefinitionId.Amulet)) != 1)
            return FailValidation("Missing or duplicate ascension amulet.");
        if (heroState.Quests.WandDelivered && !floorsBuilder.Any(f => f.Wandmaker != null) ||
            floorsBuilder.Count(f => f.SmithPickaxe != null) != (heroState.Quests.SmithFavor == null ? 0 : 1))
            return FailValidation("Missing or inconsistent quest completion evidence.");
        if (heroState.Quests.MirrorUsed && heroState.Quests.VaultScore == null &&
            (heroState.Deposit == null || currentFloorRuntime.Vault?.Mirror == null))
            return FailValidation("Missing active vault mirror.");
        if (heroState.Deposit != null && (currentFloorRuntime.Vault is not { } vault ||
            heroState.Belongings.CountByDefinition(ItemDefinitionId.EscapeCrystal) +
                RecoverableCount(currentFloorRuntime, ItemDefinitionId.EscapeCrystal) != 1 ||
            !floorsBuilder.Any(f => f.Depth == currentFloorId.Depth && vault.CanReturnTo(f))))
            return FailValidation("Missing vault return point.");
        if (heroState.Trinkets.Pending is { } shot && !currentFloorRuntime.Size.IsInteriorCell(shot.Cell))
            return FailValidation("Invalid censer target.");
        if (!heroState.Milestones.Valid(heroState.Quests.Pages, currentFloorRuntime) ||
            heroState.Milestones.TutorialDoors != null && heroState.CustomSeed != null)
            return FailValidation("Invalid journal progress, tutorial doors or class unlock statistics.");
        if (!currentFloorRuntime.Size.IsInteriorCell(heroState.Cell))
            return FailValidation($"Hero cell {heroState.Cell} is outside the interior of {currentFloorId}.");
        if (doc.Dungeon.NextItemId <= maxItemId)
            return FailValidation($"NextItemId ({doc.Dungeon.NextItemId}) must exceed maximum existing ItemId ({maxItemId}).");
        if (!ItemNote.Valid(heroState.ItemNotes, doc.Dungeon.NextItemId))
            return FailValidation("Invalid or duplicate item note.");
        if (!JournalNote.Valid(heroState.JournalNotes, heroState.ItemNotes, doc.Run.VisitedFloors.Max(f => f.Depth)))
            return FailValidation("Invalid or duplicate journal note.");

        if (heroState.PendingResurrection && (heroState.Hp != 1
            || heroState.PendingScroll != null || heroState.PendingPotion != null
            || heroState.Belongings.FindFirstInBackpackByDefinition(ItemDefinitionId.Ankh) == null
            || heroState.Belongings.FindFirstInBackpackByDefinition(ItemDefinitionId.BlessedAnkh) != null))
            return FailValidation("Invalid pending resurrection.");
        if (heroState.PendingScroll is { } scroll &&
            (heroState.PendingPotion != null || scroll.ItemId <= 0 || scroll.ItemId >= doc.Dungeon.NextItemId
             || !scroll.FromResin && (
                 !scroll.FromBook && seenItemIds.Contains(scroll.ItemId) && heroState.Belongings.FindInBackpack(scroll.ItemId)?.DefinitionId != (scroll.FromSpell ? ItemDefinitionId.UnstableSpell : scroll.DefinitionId)
                 || BuffRules.IsParalyzed(heroBuffs) || BuffRules.HasBuff(heroBuffs, BuffKind.Blindness)
                 || BuffRules.HasBuff(heroBuffs, BuffKind.MagicImmune))
             || !ScrollSelection.Valid(heroState, scroll)))
            return FailValidation("Invalid pending scroll choice.");

        if (heroState.PendingPotion is { } pending &&
            (pending.ItemId <= 0 || pending.ItemId >= doc.Dungeon.NextItemId
             || !PotionRules.NeedsChoice(pending.DefinitionId) || !heroState.Belongings.IsTypeIdentified(pending.DefinitionId)
             || seenItemIds.Contains(pending.ItemId) && heroState.Belongings.FindInBackpack(pending.ItemId)?.DefinitionId != pending.DefinitionId
             || pending.DefinitionId == ItemDefinitionId.PotionDivineInspiration && heroState.Warrior.InspiredTiers == 15
             || BuffRules.IsParalyzed(heroBuffs)))
            return FailValidation("Invalid pending potion choice.");

        if (!heroState.Alchemy.Valid(heroState.Belongings) ||
            heroState.Alchemy.Beacon is { } beacon && !floorsBuilder.Any(f => f.Depth == beacon.Depth &&
                f.FloorId.Branch == beacon.Branch && f.Size.IsInteriorCell(beacon.Cell)) ||
            heroState.Alchemy.Choice != null && (heroState.PendingPotion != null || heroState.PendingScroll != null ||
                heroState.PendingResurrection || BuffRules.IsParalyzed(heroBuffs) || heroState.Quests.Amulet == AmuletStage.Choosing))
            return FailValidation("Invalid alchemy state.");
        if (heroState.AlchemyEnergy < 0 || heroState.ToolkitId != 0 && (heroState.PendingPotion != null || heroState.PendingScroll != null ||
            heroState.PendingResurrection || heroState.MagicImmune ||
            heroState.Belongings.Artifact(ItemDefinitionId.AlchemistsToolkit) is not { Cursed: false, Artifact.Timer: 0 } toolkit ||
            heroState.ToolkitId != toolkit.ItemId))
            return FailValidation("Invalid alchemy energy or toolkit action.");

        // 金库内外可各有同种神器，但所有实例和保留编号仍受全局唯一性约束。
        bool ValidGear(HeroBelongingsState bag, IEnumerable<FloorRuntimeState> floors, FloorRuntimeState active) =>
            ValidArtifacts(bag, floors, active, doc.Dungeon.NextItemId, seenItemIds) &&
            ValidMissileSets(bag, floors, doc.Dungeon.NextItemId, seenItemIds);
        if (heroState.Deposit is { } reserved)
        {
            var city = floorsBuilder.Single(f => f.Depth == currentFloorId.Depth && f.FloorId.Branch == 0);
            if (!ValidGear(reserved.Gear, floorsBuilder.Where(f => f != currentFloorRuntime), city) ||
                !ValidGear(heroState.Belongings, [currentFloorRuntime], currentFloorRuntime))
                return FailValidation("Invalid gear ownership in vault or deposit.");
        }
        else if (!ValidGear(heroState.Belongings, floorsBuilder, currentFloorRuntime))
            return FailValidation("Invalid artifact or missile ownership, references or upgrade history.");

        // 5. 校验 ActorModel 调度队列与身份一致性（SAVE-04）
        if (doc.Actors.NextActorIdValue <= maxActorId)
            return FailValidation($"NextActorIdValue ({doc.Actors.NextActorIdValue}) must exceed maximum existing ActorId ({maxActorId}).");

        var scheduledIds = new HashSet<ActorId>();
        var scheduleBuilder = ImmutableArray.CreateBuilder<ActorScheduleEntry>(doc.Actors.Entries.Count);
        var heroScheduled = false;
        long maxRegOrder = 0;

        var orders = new HashSet<long>();
        foreach (var entryDto in doc.Actors.Entries)
        {
            if (entryDto is null)
                return FailValidation("Actor schedule contains a null entry.");
            if (!orders.Add(entryDto.RegistrationOrder))
                return FailValidation($"Duplicate registration order {entryDto.RegistrationOrder}.");
            if (entryDto.ActorId <= 0)
                return FailValidation($"Scheduled ActorId {entryDto.ActorId} must be positive.");
            var id = ActorId.Create(entryDto.ActorId);
            if (!scheduledIds.Add(id))
                return FailValidation($"Duplicate scheduled ActorId {id} in actor schedule.");
            if (!entryDto.Active || !CanAdvanceClock(entryDto.Time) || entryDto.Time < doc.Run.SimulationNow)
                return FailValidation($"Inactive actor or invalid scheduled time {entryDto.Time} for actor {id} at {doc.Run.SimulationNow}.");
            if (entryDto.RegistrationOrder <= 0)
                return FailValidation($"Scheduled actor {id} has non-positive RegistrationOrder {entryDto.RegistrationOrder}.");

            if (id == heroActorId)
            {
                if (entryDto.Priority != ActorPriorities.Hero || entryDto.Time != doc.Run.SimulationNow || currentActorId != id)
                    return FailValidation("AwaitingInput requires the hero at the current time with hero priority.");
                heroScheduled = true;
            }
            else if (!currentFloorRuntime.Mobs.TryGetValue(id, out var mob) || !mob.IsAlive)
            {
                return FailValidation($"Scheduled ActorId {id} does not reference an alive mob on CurrentFloor {currentFloorId}.");
            }
            else if (entryDto.Priority != ActorPriorities.Mob &&
                !(entryDto.Priority == ActorPriorities.Mob + 1 && mob.Kind is MobKind.MirrorImage or MobKind.EarthGuardian))
            {
                return FailValidation($"Invalid scheduling priority {entryDto.Priority} for {mob.Kind} {id}.");
            }

            maxRegOrder = Math.Max(maxRegOrder, entryDto.RegistrationOrder);
            scheduleBuilder.Add(new ActorScheduleEntry(id, entryDto.Time, entryDto.Priority, entryDto.RegistrationOrder, entryDto.Active));
        }

        if (!heroScheduled)
            return FailValidation($"Hero ActorId {heroActorId} is missing from the actor schedule.");
        if (doc.Dungeon.NextRegistrationOrder <= maxRegOrder)
            return FailValidation($"NextRegistrationOrder ({doc.Dungeon.NextRegistrationOrder}) must exceed maximum RegistrationOrder ({maxRegOrder}).");
        // 反向检查，防止存档保留活体却漏掉它的行动。
        foreach (var mob in currentFloorRuntime.Mobs.Values)
        {
            if (mob.IsAlive && !scheduledIds.Contains(mob.ActorId))
                return FailValidation($"Living mob {mob.ActorId} is missing from the current floor schedule.");
        }

        return SaveReadResult<ValidatedRunSaveCandidate>.Ok(new ValidatedRunSaveCandidate(
            runId,
            doc.Run.StateRevision,
            currentFloorId,
            visitedFloorsBuilder.ToImmutable(),
            doc.Run.NextActionSequence,
            doc.Run.SimulationNow,
            currentActorId,
            randomState,
            doc.Actors.NextActorIdValue,
            scheduleBuilder.ToImmutable(),
            heroState,
            floorsBuilder.ToImmutable(),
            doc.Dungeon.TurnCount,
            doc.Dungeon.IsGameOver,
            doc.Dungeon.DeathCauseZh,
            doc.Dungeon.NextItemId,
            doc.Dungeon.NextRegistrationOrder,
            [.. doc.Dungeon.Logs],
            doc.SavedAtUtc,
            doc.Dungeon.LogMessages == null ? default : [.. doc.Dungeon.LogMessages]));
    }

    private static bool ValidGhostHunt(FloorRuntimeState floor, SewerFloorData layout, HeroState hero)
    {
        var ghosts = floor.Mobs.Values.Where(m => m.Kind == MobKind.SadGhost).ToArray();
        var targets = floor.Mobs.Values.Where(m => m.IsGhostTarget).ToArray();
        var mission = hero.Quests.Hunt;
        var original = layout.MobSpawns.FirstOrDefault(m => m.Kind == MobKind.SadGhost);
        if (original.Kind != MobKind.SadGhost)
            return ghosts.Length == 0 && targets.Length == 0 && mission?.Depth != floor.Depth;

        if (floor.Size != layout.Size) return false;
        if (mission == null)
        {
            if (targets.Length != 0 || hero.GhostQuestCompleted) return false;
        }
        else
        {
            if (mission.Depth != floor.Depth || targets.Length != 1 || hero.GhostQuestCompleted && !mission.Processed)
                return false;
            var target = targets[0];
            if (target.ActorId.Value != mission.ActorId || target.Kind != GhostPlacement.KindForDepth(floor.Depth)
                || target.IsAlive == mission.Processed || target.IsPassiveNpc || target.IsHiddenMimic || target.IsBoss
                || target.IsHeroAlly || target.LootItems.Count != 0 || target.NaturallyFlying)
                return false;
            if (hero.GhostQuestCompleted) return ghosts.Length == 0;
        }

        if (ghosts.Length != 1 || !ghosts[0].IsAlive) return false;
        for (int i = 0; i < 2; i++)
        {
            var actual = ghosts[0].LootItems[i];
            // 交付前保持初生装备的全部持久字段，实例编号由本局分配。
            var expected = original.CarriedLoot[i].CreateInstance(actual.ItemId);
            if (ItemInstanceSaveDto.FromItem(actual) != ItemInstanceSaveDto.FromItem(expected))
                return false;
        }
        return true;
    }

    public static string ToMobKindId(MobKind kind) => kind switch
    {
        MobKind.Rat => "rat",
        MobKind.Snake => "snake",
        MobKind.Gnoll => "gnoll",
        MobKind.Crab => "crab",
        MobKind.Swarm => "swarm",
        MobKind.Slime => "slime",
        MobKind.Thief => "thief",
        MobKind.Sentry => "sentry",
        MobKind.FetidRat => "fetid_rat",
        MobKind.GnollTrickster => "gnoll_trickster",
        MobKind.GreatCrab => "great_crab",
        MobKind.SadGhost => "sad_ghost",
        MobKind.Goo => "goo",
        MobKind.Piranha => "piranha",
        MobKind.Mimic => "mimic",
        MobKind.GoldenMimic => "golden_mimic",
        MobKind.NewbornFireElemental => "newborn_fire",
        MobKind.Wraith => "wraith",
        MobKind.Statue => "statue",
        MobKind.RatKing => "rat_king",
        MobKind.GhostHero => "ghost_hero",
        MobKind.MirrorImage => "mirror_image",
        MobKind.Ward => "ward",
        MobKind.Lotus => "lotus",
        MobKind.EarthGuardian => "earth_guardian",
        MobKind.Bee => "bee",
        MobKind.Sheep => "sheep",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unsupported MobKind.")
    };

    public static bool TryParseMobKind(string? id, out MobKind kind)
    {
        switch (id)
        {
            case "rat": kind = MobKind.Rat; return true;
            case "snake": kind = MobKind.Snake; return true;
            case "gnoll": kind = MobKind.Gnoll; return true;
            case "crab": kind = MobKind.Crab; return true;
            case "slime": kind = MobKind.Slime; return true;
            case "thief": kind = MobKind.Thief; return true;
            case "sentry": kind = MobKind.Sentry; return true;
            case "fetid_rat": kind = MobKind.FetidRat; return true;
            case "gnoll_trickster": kind = MobKind.GnollTrickster; return true;
            case "great_crab": kind = MobKind.GreatCrab; return true;
            case "sad_ghost": kind = MobKind.SadGhost; return true;
            case "swarm": kind = MobKind.Swarm; return true;
            case "goo": kind = MobKind.Goo; return true;
            case "piranha": kind = MobKind.Piranha; return true;
            case "mimic": kind = MobKind.Mimic; return true;
            case "golden_mimic": kind = MobKind.GoldenMimic; return true;
            case "newborn_fire": kind = MobKind.NewbornFireElemental; return true;
            case "wraith": kind = MobKind.Wraith; return true;
            case "statue": kind = MobKind.Statue; return true;
            case "rat_king": kind = MobKind.RatKing; return true;
            case "ward": kind = MobKind.Ward; return true;
            case "lotus": kind = MobKind.Lotus; return true;
            case "earth_guardian": kind = MobKind.EarthGuardian; return true;
            case "bee": kind = MobKind.Bee; return true;
            case "sheep": kind = MobKind.Sheep; return true;
            case "ghost_hero": kind = MobKind.GhostHero; return true;
            case "mirror_image": kind = MobKind.MirrorImage; return true;
            default: kind = default; return false;
        }
    }

    public static string ToMobAiStateId(MobAiState state) => state switch
    {
        MobAiState.Sleeping => "sleeping",
        MobAiState.Wandering => "wandering",
        MobAiState.Hunting => "hunting",
        MobAiState.Passive => "passive",
        MobAiState.Fleeing => "fleeing",
        _ => throw new ArgumentOutOfRangeException(nameof(state), state, "Unsupported MobAiState.")
    };

    public static bool TryParseMobAiState(string? id, out MobAiState state)
    {
        switch (id)
        {
            case "sleeping": state = MobAiState.Sleeping; return true;
            case "wandering": state = MobAiState.Wandering; return true;
            case "hunting": state = MobAiState.Hunting; return true;
            case "passive": state = MobAiState.Passive; return true;
            case "fleeing": state = MobAiState.Fleeing; return true;
            default: state = default; return false;
        }
    }

    public static string ToGroundItemKindId(GroundItemKind kind) => kind switch
    {
        GroundItemKind.Gold => "gold",
        GroundItemKind.Dewdrop => "dewdrop",
        GroundItemKind.HealingPotion => "healing_potion",
        GroundItemKind.Ration => "ration",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unsupported GroundItemKind.")
    };

    public static bool TryParseGroundItemKind(string? id, out GroundItemKind kind)
    {
        switch (id)
        {
            case "gold": kind = GroundItemKind.Gold; return true;
            case "dewdrop": kind = GroundItemKind.Dewdrop; return true;
            case "healing_potion": kind = GroundItemKind.HealingPotion; return true;
            case "ration": kind = GroundItemKind.Ration; return true;
            default: kind = default; return false;
        }
    }

    public static string ToQuickSlotKindId(QuickSlotBindingKind kind) => kind switch
    {
        QuickSlotBindingKind.Empty => "empty",
        QuickSlotBindingKind.Waterskin => "waterskin",
        QuickSlotBindingKind.Item => "item",
        QuickSlotBindingKind.Placeholder => "placeholder",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unsupported QuickSlotBindingKind.")
    };

    public static bool TryParseQuickSlotKind(string? id, out QuickSlotBindingKind kind)
    {
        switch (id)
        {
            case "empty": kind = QuickSlotBindingKind.Empty; return true;
            case "waterskin": kind = QuickSlotBindingKind.Waterskin; return true;
            case "item": kind = QuickSlotBindingKind.Item; return true;
            case "placeholder": kind = QuickSlotBindingKind.Placeholder; return true;
            default: kind = default; return false;
        }
    }

    private static bool TryValidateLabelBijection(
        Dictionary<string, string>? rawMap,
        IReadOnlyList<string> expectedIds,
        Func<string?, bool> isValidLabel,
        string categoryName,
        out Dictionary<string, string> validated,
        out string error)
    {
        validated = new Dictionary<string, string>(StringComparer.Ordinal);
        error = string.Empty;
        if (rawMap is null || rawMap.Count != expectedIds.Count)
        {
            error = $"{categoryName} identification table must contain exactly {expectedIds.Count} entries.";
            return false;
        }

        var usedLabels = new HashSet<string>(StringComparer.Ordinal);
        foreach (var expectedId in expectedIds)
        {
            if (!rawMap.TryGetValue(expectedId, out var label) || !isValidLabel(label))
            {
                error = $"{categoryName} identification table has missing or invalid label for '{expectedId}'.";
                return false;
            }
            if (!usedLabels.Add(label))
            {
                error = $"{categoryName} identification table assigns duplicate label '{label}'.";
                return false;
            }
            validated[expectedId] = label;
        }

        return true;
    }

    private static bool TryValidateQuickSlots(
        List<QuickSlotSaveDto> rawSlots,
        Dictionary<int, ItemInstance> slotCandidates,
        string heroClassId,
        ItemInstance? weapon,
        out QuickSlotBinding[] bindings,
        out string error)
    {
        bindings = [];
        error = string.Empty;

        if (rawSlots.Count is not (HeroQuickSlotsState.SlotCount or 7))
        {
            error = $"QuickSlots must contain {HeroQuickSlotsState.SlotCount} slots (legacy: 7); found {rawSlots.Count}.";
            return false;
        }

        // 先逐项校验旧档，包括即将移除的第七格。
        bindings = new QuickSlotBinding[rawSlots.Count];
        var seenSlotIndices = new HashSet<int>();
        var seenItemIds = new HashSet<int>();
        var seenWaterskin = false;

        foreach (var dto in rawSlots)
        {
            if (dto.SlotIndex < 0 || dto.SlotIndex >= bindings.Length)
            {
                error = $"QuickSlot SlotIndex {dto.SlotIndex} is out of range.";
                return false;
            }
            if (!seenSlotIndices.Add(dto.SlotIndex))
            {
                error = $"Duplicate QuickSlot SlotIndex {dto.SlotIndex}.";
                return false;
            }
            if (!TryParseQuickSlotKind(dto.KindId, out var kind))
            {
                error = $"Unknown QuickSlot KindId '{dto.KindId}' at slot {dto.SlotIndex}.";
                return false;
            }

            if (dto.MissileSetId != 0 && kind != QuickSlotBindingKind.Placeholder)
            {
                error = "Only quick slot placeholders may refer to a missile set.";
                return false;
            }
            switch (kind)
            {
                case QuickSlotBindingKind.Empty:
                    bindings[dto.SlotIndex] = QuickSlotBinding.Empty;
                    break;
                case QuickSlotBindingKind.Waterskin:
                    if (seenWaterskin)
                    {
                        error = "Waterskin cannot be bound to multiple quickslots.";
                        return false;
                    }
                    seenWaterskin = true;
                    bindings[dto.SlotIndex] = QuickSlotBinding.Waterskin;
                    break;
                case QuickSlotBindingKind.Item:
                    if (dto.ItemId <= 0 || !slotCandidates.TryGetValue(dto.ItemId, out var bpItem))
                    {
                        error = $"QuickSlot {dto.SlotIndex} references missing ItemId {dto.ItemId}.";
                        return false;
                    }
                    if (!HeroQuickSlotsState.IsBindable(bpItem, heroClassId))
                    {
                        error = $"QuickSlot {dto.SlotIndex} references a non-bindable item.";
                        return false;
                    }
                    if (!seenItemIds.Add(dto.ItemId))
                    {
                        error = $"QuickSlot ItemId {dto.ItemId} is bound to multiple slots.";
                        return false;
                    }
                    if (!string.Equals(dto.DefinitionId, bpItem.DefinitionId, StringComparison.Ordinal))
                    {
                        error = $"QuickSlot {dto.SlotIndex} DefinitionId '{dto.DefinitionId}' does not match item '{bpItem.DefinitionId}'.";
                        return false;
                    }
                    bindings[dto.SlotIndex] = QuickSlotBinding.LiveItem(dto.ItemId, bpItem.DefinitionId);
                    break;
                case QuickSlotBindingKind.Placeholder:
                    if (!ItemCatalog.TryGet(dto.DefinitionId, out var pDef) || !pDef.Stackable || !pDef.QuickSlottable)
                    {
                        error = $"QuickSlot {dto.SlotIndex} placeholder definition '{dto.DefinitionId}' must be a stackable quickslottable item.";
                        return false;
                    }
                    bindings[dto.SlotIndex] = QuickSlotBinding.Placeholder(dto.DefinitionId, dto.MissileSetId);
                    break;
            }
        }

        if (bindings.Length > HeroQuickSlotsState.SlotCount)
            bindings = MigrateLegacyQuickSlots(bindings, heroClassId, weapon);
        return true;
    }

    private static QuickSlotBinding[] MigrateLegacyQuickSlots(QuickSlotBinding[] old, string hero, ItemInstance? weapon)
    {
        static QuickSlotBinding[] Preset(QuickSlotBinding first, QuickSlotBinding second, QuickSlotBinding? third = null)
        {
            var empty = QuickSlotBinding.Empty;
            return [first, second, third ?? empty, empty, empty, empty];
        }

        var slots = old[..HeroQuickSlotsState.SlotCount];
        var extra = old[^1];
        // 仅识别旧版完整的默认排列。保留背包里的药水和口粮，以及自动放水袋的选择。
        if (old[1] is { Kind: QuickSlotBindingKind.Item, DefinitionId: ItemDefinitionId.PotionHealing }
            && old[2] is { Kind: QuickSlotBindingKind.Item, DefinitionId: ItemDefinitionId.Ration }
            && old[4].Kind == QuickSlotBindingKind.Empty && old[5].Kind == QuickSlotBindingKind.Empty)
        {
            var first = old[0];
            if (old[3].Kind is QuickSlotBindingKind.Waterskin or QuickSlotBindingKind.Empty)
            {
                if (hero == "rogue" && first.DefinitionId == ItemDefinitionId.CloakOfShadows && extra.DefinitionId == ItemDefinitionId.ThrowingKnife)
                    return Preset(first, extra, old[3]);
                if (extra.Kind == QuickSlotBindingKind.Empty &&
                    (hero == "huntress" && first.DefinitionId == ItemDefinitionId.SpiritBow ||
                     hero == "cleric" && first.DefinitionId == ItemDefinitionId.HolyTome))
                    return Preset(first, old[3]);
            }
            if (first.Kind is QuickSlotBindingKind.Waterskin or QuickSlotBindingKind.Empty && old[3].Kind == QuickSlotBindingKind.Empty)
            {
                if (hero == "mage" && extra.DefinitionId == ItemDefinitionId.MagesStaff)
                    return Preset(extra, first);
                if (hero == "duelist" && extra.DefinitionId == ItemDefinitionId.ThrowingSpike && weapon?.DefinitionId == ItemDefinitionId.Rapier)
                    return Preset(QuickSlotBinding.LiveItem(weapon.ItemId, weapon.DefinitionId), extra, first);
            }
        }

        // 自定义排列只补空格。六格全满时保留前六格，物品归属不变。
        int empty = Array.FindIndex(slots, s => s.Kind == QuickSlotBindingKind.Empty);
        if (empty >= 0) slots[empty] = extra;
        return slots;
    }

    private static bool TryValidateMagicFields(
        ItemDefinition def,
        int level,
        int curCharges,
        int maxCharges,
        float partialCharge,
        float usesLeftToId,
        string? imbuedWandId,
        RegrowthUsage? regrowth,
        EquipmentBonuses bonuses,
        int resinBonus,
        bool curChargeKnown,
        out string error)
    {
        error = string.Empty;
        if (!float.IsFinite(partialCharge) || partialCharge < 0f || partialCharge > (def.Id == ItemDefinitionId.EtherealChains ? 1000000f : 2f))
        {
            error = $"Invalid PartialCharge '{partialCharge}' for '{def.Id}'.";
            return false;
        }
        if (!float.IsFinite(usesLeftToId) || usesLeftToId < 0f || usesLeftToId > 100f
            || def.Category == ItemCategory.MissileWeapon && usesLeftToId > EquipmentRules.UsesToIdentify(def)
            || def.Category == ItemCategory.Ring && usesLeftToId > WandAndRingRules.RingLevelsToIdentify
            || def.Category == ItemCategory.Wand && usesLeftToId > WandAndRingRules.WandUsesToIdentify)
        {
            error = $"Invalid UsesLeftToId '{usesLeftToId}' for '{def.Id}'.";
            return false;
        }
        if (resinBonus != 0 && (def.Category != ItemCategory.Wand || resinBonus is < 0 or > 3 || resinBonus > level))
        {
            error = "Invalid arcane resin bonus.";
            return false;
        }
        if (regrowth != null && ((imbuedWandId ?? def.Id) != ItemDefinitionId.WandRegrowth ||
            regrowth.Used < 0 || regrowth.Excess < 0 || regrowth.Used < 22 && regrowth.Excess != 0))
        {
            error = "Invalid regrowth charge counters.";
            return false;
        }
        if (def.Category == ItemCategory.Artifact && (!curChargeKnown || usesLeftToId != 0))
        {
            error = $"Invalid artifact charge knowledge for '{def.Id}'.";
            return false;
        }
        bool validCharge = curCharges >= 0 && curCharges <= maxCharges && partialCharge < 1f
            && (curCharges < maxCharges || partialCharge == 0);
        if (imbuedWandId != null)
        {
            if (def.Id != ItemDefinitionId.MagesStaff || !ItemCatalog.TryGet(imbuedWandId, out var wand)
                || wand.Category != ItemCategory.Wand || !curChargeKnown
                || maxCharges != WandAndRingRules.StaffCapacity(wand, bonuses.ApplyLevel(level))
                || !validCharge)
            {
                error = $"Invalid staff imbuement or charges for '{def.Id}'.";
                return false;
            }
        }
        else if (def.Id == ItemDefinitionId.MagesStaff && (curCharges != 0 || maxCharges != 0 || partialCharge != 0 || curChargeKnown))
        {
            error = "An unimbued staff cannot store charges.";
            return false;
        }
        else if (def.Category == ItemCategory.Wand)
        {
            if (maxCharges != WandAndRingRules.ComputeWandMaxCharges(def, bonuses.ApplyLevel(level - resinBonus) + resinBonus) || !validCharge)
            {
                error = $"Invalid wand charges ({curCharges}/{maxCharges}) for '{def.Id}'.";
                return false;
            }
        }
        else if (curCharges < 0 || maxCharges < 0)
        {
            error = $"Negative charges ({curCharges}/{maxCharges}) for non-wand '{def.Id}'.";
            return false;
        }
        return true;
    }

    private static bool ValidIdentification(ItemDefinition def, float available) =>
        float.IsFinite(available) && available >= 0 && available <= (def.Category == ItemCategory.Wand
            ? WandAndRingRules.WandIdentificationLimit : EquipmentRules.UsesToIdentify(def) / 2f);

    // 旧档只扣总次数，额度恒为零。新规则下消耗完首批额度时，剩余次数必定不超过五次。
    private static float RestoreIdentificationBudget(ItemDefinition def, float left, float available) =>
        def.Category == ItemCategory.Wand && available == 0
            ? Math.Max(0, left - WandAndRingRules.WandIdentificationLimit) : available;

    // 早期纹章用例使用短名 flow，按原版品级恢复。
    private static ArmorGlyph? RestoreGlyph(ArmorGlyph? glyph) =>
        glyph is { Id: "flow", Grade: GlyphGrade.Common or GlyphGrade.Uncommon }
            ? new ArmorGlyph(ArmorGlyphRules.Flow, GlyphGrade.Uncommon) : glyph;

    private static bool ValidateSeal(ItemDefinition def, int level, SealLink? seal, ArmorGlyph? glyph,
        HashSet<int> ids, ref int maximum)
    {
        if (glyph != null && (!ArmorGlyphRules.IsValid(glyph)
            || def.Category is not (ItemCategory.Armor or ItemCategory.Seal))) return false;
        if (def.Category == ItemCategory.Seal && level is < 0 or > 1) return false;
        if (seal == null) return true;
        maximum = Math.Max(maximum, seal.ItemId);
        return def.Category == ItemCategory.Armor && seal.Level is 0 or 1 && seal.Level <= level
            && seal.ItemId > 0 && ids.Add(seal.ItemId);
    }

    private static bool ValidMissileSets(HeroBelongingsState gear, IEnumerable<FloorRuntimeState> floors,
        int nextId, HashSet<int> seen)
    {
        var upgrades = gear.MissileUpgrades;
        if (upgrades.Any(p => p.Key <= 0 || p.Key >= nextId || p.Value <= 0)) return false;
        var definitions = new Dictionary<int, string>();
        var roots = new HashSet<int>();
        var counts = new Dictionary<(int Set, int Level), long>();
        bool Check(int id, int set, string definition, int level, int quantity, bool owned)
        {
            if (set == 0) return true; // 无组别旧档和飞镖
            if (set < 0 || set >= nextId ||
                ItemCatalog.Get(definition) is not { Category: ItemCategory.MissileWeapon, Upgradable: true })
                return false;
            if (definitions.TryGetValue(set, out var prior) && prior != definition) return false;
            definitions[set] = definition;
            if (id == set || upgrades.GetValueOrDefault(id) == int.MaxValue) roots.Add(id);
            if (upgrades.TryGetValue(set, out var current) && (level > current || owned && level != current))
                return false;
            var key = (set, level);
            counts[key] = counts.GetValueOrDefault(key) + quantity;
            return counts[key] <= ItemInstance.MissileSetSize;
        }

        foreach (var item in gear.EnumerateAllOwned())
            if (!Check(item.ItemId, item.MissileSetId, item.DefinitionId, item.Level, item.Quantity, true))
                return false;
        foreach (var floor in floors)
        {
            foreach (var item in floor.Items.Concat(floor.FallingItems))
                if (!Check(item.ItemId, item.MissileSetId, item.DefinitionId, item.Level, item.Quantity, false))
                    return false;
            foreach (var item in floor.ReturningBoomerangs.Select(b => b.Item)
                         .Concat(floor.Items.Concat(floor.FallingItems).SelectMany(i => i.BagContents ?? []))
                         .Concat(floor.Heaps.Values.SelectMany(h => h.Items))
                         .Concat(floor.Mobs.Values.SelectMany(m => m.StuckMissiles.Concat(m.LootItems))))
                if (!Check(item.ItemId, item.MissileSetId, item.DefinitionId, item.Level, item.Quantity, false))
                    return false;
        }
        foreach (var slot in gear.QuickSlots.Slots)
        {
            if (slot.MissileSetId == 0) continue;
            if (slot.MissileSetId < 0 || slot.MissileSetId >= nextId ||
                ItemCatalog.Get(slot.DefinitionId) is not { Category: ItemCategory.MissileWeapon, Upgradable: true } ||
                definitions.TryGetValue(slot.MissileSetId, out var type) && type != slot.DefinitionId)
                return false;
            definitions[slot.MissileSetId] = slot.DefinitionId;
        }
        // 已耗尽的原堆无需存在。嬗变保留实例 ID，原组永久失效。
        if (counts.Keys.GroupBy(k => k.Set).Any(g => !upgrades.ContainsKey(g.Key) && g.Count() > 1)) return false;
        return definitions.Keys.Concat(upgrades.Keys).All(id => !seen.Contains(id) || roots.Contains(id));
    }

    private static bool TryValidateItemInstance(
        ItemInstanceSaveDto dto,
        HashSet<int> seenItemIds,
        ref int maxItemId,
        out ItemInstance? instance,
        out string error,
        bool inBackpack = false)
    {
        instance = null;
        if (!inBackpack && dto.ContainerId != 0)
        {
            error = "Only backpack items may reference a bag.";
            return false;
        }
        error = string.Empty;

        if (dto.ItemId <= 0)
        {
            error = $"ItemId {dto.ItemId} must be positive.";
            return false;
        }
        if (!seenItemIds.Add(dto.ItemId))
        {
            error = $"Duplicate ItemId {dto.ItemId} detected across containers.";
            return false;
        }
        if (!ItemCatalog.TryGet(dto.DefinitionId, out var def))
        {
            error = $"Unknown item definition id '{dto.DefinitionId}'.";
            return false;
        }
        if (dto.Quantity <= 0 || (!def.Stackable && dto.Quantity != 1))
        {
            error = $"Invalid quantity {dto.Quantity} for '{dto.DefinitionId}'.";
            return false;
        }
        if (inBackpack && def.Category == ItemCategory.Document ||
            def.Id == ItemDefinitionId.CorpseDust && (!dto.Cursed || !dto.CursedKnown))
        {
            error = "Invalid quest inventory item.";
            return false;
        }
        if (dto.Level < 0 || (def.Category == ItemCategory.Trinket ? dto.Level > TrinketRules.MaxLevel :
            !def.Upgradable && def.Category != ItemCategory.Artifact && dto.Level != 0))
        {
            error = $"Invalid level {dto.Level} for '{dto.DefinitionId}'.";
            return false;
        }
        if (!ClassArmorRules.Valid(def.Id, dto.ClassArmor))
        {
            error = $"Invalid class armor state for item {dto.ItemId}.";
            return false;
        }
        if (!EquipmentRules.ValidAugment(def, dto.Augment))
        {
            error = $"Invalid augment for item {dto.ItemId}.";
            return false;
        }
        if (!ItemInstance.ValidSpentTip(def.Id, dto.Durability, dto.SpentTipDurability))
        {
            error = $"Invalid spent tip for item {dto.ItemId}.";
            return false;
        }
        if (!float.IsFinite(dto.Durability) || dto.Durability <= 0f || dto.Durability > EquipmentRules.MaxMissileDurability + 0.01f)
        {
            error = $"Invalid durability {dto.Durability} for '{dto.DefinitionId}'.";
            return false;
        }
        if (!WeaponModifierRules.Valid(def, dto.Modifier))
        {
            error = $"Invalid weapon modifier for item {dto.ItemId}.";
            return false;
        }
        var glyph = RestoreGlyph(dto.Glyph);
        if (def.Category == ItemCategory.Wand && dto.Bonuses.CurseInfused && !dto.Cursed
            || !dto.Bonuses.IsValid(def, dto.Level, dto.Modifier, glyph))
        {
            error = $"Invalid equipment bonuses on item {dto.ItemId}.";
            return false;
        }
        if (dto.IdentificationReady && (dto.Identified || dto.UsesLeftToId != 0 || !def.Upgradable)
            || !ValidIdentification(def, dto.AvailableUsesToId) || !ValidateSeal(def, dto.Level, dto.Seal, glyph, seenItemIds, ref maxItemId))
        {
            error = "Invalid armor or seal identity.";
            return false;
        }
        if (!TryValidateMagicFields(def, dto.Level, dto.CurCharges, dto.MaxCharges, dto.PartialCharge, dto.UsesLeftToId,
            dto.ImbuedWandId, dto.Regrowth, dto.Bonuses, dto.ResinBonus, dto.CurChargeKnown, out error))
        {
            return false;
        }

        if (!ValidateArtifact(def, dto.Level, dto.CurCharges, dto.MaxCharges, dto.PartialCharge,
                dto.Artifact, dto.GhostWeapon, dto.GhostArmor, seenItemIds, ref maxItemId, out var ghostWeapon, out var ghostArmor))
        {
            error = "Invalid artifact or ghost outfit.";
            return false;
        }
        maxItemId = Math.Max(maxItemId, dto.ItemId);
        instance = new ItemInstance
        {
            ItemId = dto.ItemId,
            DefinitionId = dto.DefinitionId,
            Quantity = dto.Quantity,
            Level = dto.Level,
            Identified = dto.Identified,
            Cursed = dto.Cursed,
            CursedKnown = dto.CursedKnown,
            ContainerId = dto.ContainerId,
            MissileSetId = dto.MissileSetId,
            Modifier = dto.Modifier,
            Augment = dto.Augment,
            Durability = dto.Durability,
            SpentTipDurability = dto.SpentTipDurability,
            CurCharges = dto.CurCharges,
            MaxCharges = dto.MaxCharges,
            PartialCharge = dto.PartialCharge,
            CurChargeKnown = dto.CurChargeKnown,
            ImbuedWandId = dto.ImbuedWandId,
            Regrowth = dto.Regrowth,
            ResinBonus = dto.ResinBonus,
            Artifact = dto.Artifact,
            GhostWeapon = ghostWeapon,
            GhostArmor = ghostArmor,
            ClassArmor = dto.ClassArmor,
            Bonuses = dto.Bonuses,
            Seal = dto.Seal,
            Glyph = glyph,
            IdentificationReady = dto.IdentificationReady,
            AvailableUsesToId = RestoreIdentificationBudget(def, dto.UsesLeftToId, dto.AvailableUsesToId),
            UsesLeftToId = dto.UsesLeftToId
        };
        return true;
    }

    private static bool TryValidateBuff(
        ActorBuffSaveDto dto,
        out ActorBuffState? buff,
        out string error, bool onMob = false)
    {
        buff = null;
        error = string.Empty;

        if (!BuffRules.TryParseBuffKind(dto.KindId, out var kind))
        {
            error = $"Unknown buff kind '{dto.KindId}'.";
            return false;
        }
        if (dto.SpareAllies && kind != BuffKind.GravityChaos || dto.VialRank is < 0 or > 4 || dto.VialRank != 0 && (kind != BuffKind.Healing || onMob)
            || !float.IsFinite(dto.PartialHeal) || dto.PartialHeal is < 0 or > 1
            || kind != BuffKind.Sungrass && dto.PartialHeal != 0
            || (kind == BuffKind.ChallengeArena) != (dto.ArenaCells != null)
            || kind != BuffKind.TimeBubble && dto.DelayedPresses != null
            || kind is BuffKind.Sungrass or BuffKind.TimeBubble && (dto.Acted || dto.FlatPerTick != 0 || dto.PercentPerTick != 0)
            || kind == BuffKind.Sungrass && (dto.Remaining != MathF.Truncate(dto.Remaining) || dto.Remaining > int.MaxValue / 2)
            || kind == BuffKind.TimeBubble && dto.Remaining > 7)
        {
            error = "Invalid plant effect payload.";
            return false;
        }
        if (!float.IsFinite(dto.Remaining) || dto.Remaining < 0 || dto.Remaining == 0 && kind != BuffKind.TimeBubble)
        {
            error = $"Buff '{dto.KindId}' remaining '{dto.Remaining}' must be positive and finite.";
            return false;
        }
        if (!float.IsFinite(dto.PercentPerTick) || dto.PercentPerTick < 0f || dto.PercentPerTick > 1f || dto.FlatPerTick < 0)
        {
            error = $"Buff '{dto.KindId}' tick parameters are invalid.";
            return false;
        }

        if (kind is BuffKind.HeroDisguise or BuffKind.GravityChaos &&
            (dto.Remaining != MathF.Truncate(dto.Remaining) || dto.Acted || dto.PercentPerTick != 0 ||
             (kind == BuffKind.HeroDisguise ? dto.Remaining > 1000 || dto.FlatPerTick > 5 :
                 dto.Remaining > 3 || dto.FlatPerTick is < 1 or > 70)))
        {
            error = "Invalid wild magic duration or payload.";
            return false;
        }

        if (kind is >= BuffKind.FeatherFall and <= BuffKind.ToxicImbue &&
            (onMob || dto.FlatPerTick != 0 || dto.PercentPerTick != 0 || dto.Acted ||
             dto.Remaining != MathF.Truncate(dto.Remaining) || dto.Remaining > (kind switch
             {
                 BuffKind.ArcaneArmor => 1600, BuffKind.AquaHealing => 1000000, _ => 50
             })))
        {
            error = "Invalid elixir effect.";
            return false;
        }
        if (kind is BuffKind.HolyWeapon or BuffKind.HolyWard or BuffKind.Illuminated &&
            (onMob != (kind == BuffKind.Illuminated) || dto.FlatPerTick != 0 || dto.PercentPerTick != 0 ||
             dto.Acted || dto.Remaining > 1000000 || dto.Remaining != MathF.Truncate(dto.Remaining)))
        {
            error = "Invalid holy tome effect.";
            return false;
        }
        if (kind is BuffKind.Shadows or BuffKind.Awareness or BuffKind.TimeStasis or BuffKind.WellFed or BuffKind.Barkskin or BuffKind.Roots or BuffKind.Slow or BuffKind.Vertigo
            or BuffKind.Cleanse or BuffKind.MagicalSight or BuffKind.EarthenArmor or BuffKind.Stamina
            or >= BuffKind.MagicImmune and <= BuffKind.Invulnerability
            && (onMob && kind is (BuffKind.Awareness or BuffKind.Shadows)
                || kind != BuffKind.SheepLife && dto.Remaining != MathF.Truncate(dto.Remaining) || dto.FlatPerTick != 0 || dto.PercentPerTick != 0 || dto.Acted
                || dto.Remaining > (kind switch
                {
                    BuffKind.Shadows => 2,
                    BuffKind.Roots => 12,
                    BuffKind.WellFed => HeroHungerState.StarvingThreshold,
                    BuffKind.Barkskin => int.MaxValue / 4,
                    BuffKind.MagicImmune => 20,
                    BuffKind.Foresight => 400,
                    BuffKind.ArtifactRecharge => 30,
                    BuffKind.TimeStasis or BuffKind.ChallengeArena => 100,
                    BuffKind.Weakness => onMob ? 6 + 3 * 1_000_000 : 100,
                    BuffKind.Dread => 20,
                    BuffKind.Enthralled => 1,
                    BuffKind.PrismaticGuard => 85,
                    BuffKind.Awareness or BuffKind.Amok or BuffKind.Slow => int.MaxValue / 4,
                    BuffKind.Drowsy => 5,
                    BuffKind.MagicalSleep => 1,
                    BuffKind.Aggression => 20,
                    BuffKind.Light => int.MaxValue / 4,
                    BuffKind.Invulnerability => 10,
                    BuffKind.SheepLife => 202,
                    BuffKind.Stamina => 100,
                    BuffKind.MagicalSight => 50,
                    BuffKind.Cleanse => 5,
                    BuffKind.EarthenArmor => 600,
                    BuffKind.Vertigo => int.MaxValue / 2,
                    _ => 10
                })))
        {
            error = "Invalid consumable effect duration or payload.";
            return false;
        }

        if (kind == BuffKind.RockArmor && (dto.FlatPerTick > 1000000 || dto.Remaining != MathF.Truncate(dto.Remaining)
            || dto.Remaining > 2 * WandSummon.GuardianThreshold(dto.FlatPerTick) || dto.PercentPerTick != 0 || dto.Acted))
        {
            error = "Invalid rock armor.";
            return false;
        }
        if (kind is BuffKind.Vulnerable or BuffKind.Hex or BuffKind.Doom or BuffKind.Barrier &&
            (dto.Remaining != MathF.Truncate(dto.Remaining) || dto.Remaining > int.MaxValue / 4 ||
             kind == BuffKind.Doom && dto.Remaining != 1 || dto.FlatPerTick != 0 || dto.Acted ||
             (kind == BuffKind.Barrier ? dto.PercentPerTick >= 1 : dto.PercentPerTick != 0)))
        {
            error = "Invalid wand effect payload.";
            return false;
        }
        if (kind == BuffKind.Blocking && (dto.Remaining > 5 || dto.FlatPerTick == 0)
            || kind == BuffKind.Wayward && dto.Remaining > 10
            || kind == BuffKind.Poison && dto.FlatPerTick > 3
            || kind == BuffKind.Corruption && (dto.Remaining > 100 || dto.Remaining != MathF.Truncate(dto.Remaining)))
        {
            error = "Invalid weapon effect duration or payload.";
            return false;
        }

        // 酸雾能连续续期，伤害可超过单枚腐蚀飞镖的上限。
        if (kind == BuffKind.Corrosion && (dto.Remaining > 10 || dto.FlatPerTick is < 2 or > int.MaxValue - 20
            || dto.Acted || dto.PercentPerTick != 0))
        {
            error = "Invalid corrosion duration or damage.";
            return false;
        }

        buff = new ActorBuffState
        {
            Kind = kind,
            Remaining = dto.Remaining,
            PercentPerTick = dto.PercentPerTick,
            SpareAllies = dto.SpareAllies,
            VialRank = dto.VialRank,
            FlatPerTick = dto.FlatPerTick,
            PartialHeal = dto.PartialHeal,
            ArenaCells = dto.ArenaCells,
            DelayedPresses = dto.DelayedPresses?.ToList(),
            Acted = dto.Acted
        };
        return true;
    }

    // 单精度时钟达到 2^24 后无法逐拍加一。
    private static bool CanAdvanceClock(float time) => time is >= 0 and < (1 << 24);

    private static SaveReadResult<ValidatedRunSaveCandidate> FailValidation(string message) =>
        SaveReadResult<ValidatedRunSaveCandidate>.Fail(SaveErrorCode.ValidationFailed, message);
}
