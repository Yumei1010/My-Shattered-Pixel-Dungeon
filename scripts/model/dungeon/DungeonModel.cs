using System.Collections.Immutable;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.world;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.simulation.combat;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.mechanics;
using MyShatteredPixelDungeon.scripts.world.plants;
using MyShatteredPixelDungeon.scripts.world.traps;

namespace MyShatteredPixelDungeon.scripts.model.dungeon;

/// <summary>
/// 单局实时地牢探索、按 (Depth, Branch) 分离的楼层缓存、英雄属性、怪物与地面物品的唯一权威 Model（无 Godot 依赖）。
/// </summary>
public sealed class DungeonModel
{
    private const int MaxLogHistory = 40;

    private readonly Dictionary<FloorId, FloorRuntimeState> _floors = [];
    private readonly List<(string Text, AdventureMessage? Message)> _logs = [];
    // 只计本次载入后的追加数。即使 40 条记录全是相同文字，也能分清新消息与历史。
    private long _logSequence;

    internal ulong MutationVersion { get; private set; }
    public RunId? BoundRunId { get; private set; }
    public HeroState? Hero { get; private set; }
    public FloorId? CurrentFloorId { get; private set; }
    public int CurrentDepth => CurrentFloorId?.Depth ?? 0;
    public int CurrentBranch => CurrentFloorId?.Branch ?? 0;
    public int TurnCount { get; private set; }
    public bool IsGameOver { get; private set; }
    public string? DeathCauseZh { get; private set; }
    public int NextItemId { get; private set; } = 1;
    public long NextRegistrationOrder { get; private set; } = 1;

    public bool HasActiveDungeon => BoundRunId.HasValue && Hero is not null && CurrentFloorId is { } fid && _floors.ContainsKey(fid);

    public FloorRuntimeState CurrentFloor =>
        CurrentFloorId is { } fid && _floors.TryGetValue(fid, out var floor)
            ? floor
            : throw new InvalidOperationException($"Current floor '{CurrentFloorId}' is not loaded in DungeonModel.");

    public void InitializeForRun(RunId runId, HeroState hero, FloorRuntimeState firstFloor)
    {
        if (!runId.IsValid)
            throw new ArgumentException("A valid RunId is required.", nameof(runId));
        ArgumentNullException.ThrowIfNull(hero);
        ArgumentNullException.ThrowIfNull(firstFloor);

        BoundRunId = runId;
        Hero = hero;
        _floors.Clear();
        _floors[firstFloor.FloorId] = firstFloor;
        CurrentFloorId = firstFloor.FloorId;
        TurnCount = 0;
        IsGameOver = false;
        DeathCauseZh = null;
        _logs.Clear();
        _logSequence = 0;
        var maxItemId = 0;
        foreach (var flight in firstFloor.ReturningBoomerangs)
            maxItemId = Math.Max(maxItemId, flight.Item.ItemId);
        foreach (var item in firstFloor.Items)
            maxItemId = Math.Max(maxItemId, Math.Max(item.ItemId, item.Seal?.ItemId ?? 0));
        foreach (var heap in firstFloor.Heaps.Values)
            foreach (var hItem in heap.Items)
                maxItemId = Math.Max(maxItemId, Math.Max(hItem.ItemId, hItem.Seal?.ItemId ?? 0));
        foreach (var mob in firstFloor.Mobs.Values)
        {
            foreach (var stuck in mob.StuckMissiles)
                maxItemId = Math.Max(maxItemId, Math.Max(stuck.ItemId, stuck.Seal?.ItemId ?? 0));
            foreach (var loot in mob.LootItems)
                maxItemId = Math.Max(maxItemId, Math.Max(loot.ItemId, loot.Seal?.ItemId ?? 0));
        }
        foreach (var item in hero.Belongings.EnumerateAllOwned())
            maxItemId = Math.Max(maxItemId, Math.Max(item.ItemId, item.Seal?.ItemId ?? 0));
        NextItemId = maxItemId + 1;
        NextRegistrationOrder = 1;
        RecordMutation();
    }

    public void RestoreFromSave(
        RunId runId,
        HeroState hero,
        IReadOnlyList<FloorRuntimeState> floors,
        FloorId currentFloorId,
        int turnCount,
        bool isGameOver,
        string? deathCauseZh,
        int nextItemId,
        long nextRegistrationOrder,
        IReadOnlyList<string> logs, ImmutableArray<AdventureMessage?> messages = default)
    {
        if (!runId.IsValid)
            throw new ArgumentException("A valid RunId is required.", nameof(runId));
        ArgumentNullException.ThrowIfNull(hero);
        ArgumentNullException.ThrowIfNull(floors);
        if (!currentFloorId.IsValid)
            throw new ArgumentException("A valid current FloorId is required.", nameof(currentFloorId));

        var floorMap = new Dictionary<FloorId, FloorRuntimeState>(floors.Count);
        foreach (var floor in floors)
            floorMap.Add(floor.FloorId, floor);
        if (!floorMap.ContainsKey(currentFloorId))
            throw new InvalidOperationException($"CurrentFloor '{currentFloorId}' is missing from restored floors.");

        // 早期存档只在显示时叠加灵视。恢复当前层时补入仍有效的感知，避免等下一步才亮起。
        var current = floorMap[currentFloorId];
        var saved = current.Visibility.CaptureVisible();
        var perceived = HeroPerception.Combine(current, hero, hero.Cell, saved);
        if (perceived != saved) current.Visibility.ApplyCurrentFov(perceived.AsSpan());

        BoundRunId = runId;
        Hero = hero;
        _floors.Clear();
        foreach (var (fid, floor) in floorMap)
            _floors[fid] = floor;

        CurrentFloorId = currentFloorId;
        TurnCount = turnCount;
        IsGameOver = isGameOver;
        DeathCauseZh = deathCauseZh;
        NextItemId = nextItemId;
        NextRegistrationOrder = nextRegistrationOrder;
        _logs.Clear();
        _logSequence = 0;
        var start = Math.Max(0, logs.Count - MaxLogHistory);
        for (var i = start; i < logs.Count; i++)
            _logs.Add((logs[i], messages.IsDefault ? null : messages[i]));

        RecordMutation();
    }

    public bool TryGetFloor(int depth, out FloorRuntimeState floor) =>
        TryGetFloor(FloorId.Create(depth, branch: 0), out floor);

    public bool TryGetFloor(FloorId floorId, out FloorRuntimeState floor) =>
        _floors.TryGetValue(floorId, out floor!);

    public ImmutableArray<FloorRuntimeState> CaptureFloors() => [.. _floors.Values];
    public ImmutableArray<string> CaptureLogs() => [.. _logs.Select(log => log.Text)];
    public ImmutableArray<AdventureMessage?> CaptureMessages() =>
        _logs.Any(entry => entry.Message != null) ? [.. _logs.Select(log => log.Message)] : default;

    internal void StoreGeneratedFloor(RunId runId, FloorRuntimeState floor, int nextItemId)
    {
        if (nextItemId < NextItemId || _floors.ContainsKey(floor.FloorId))
            throw new InvalidOperationException("Cannot commit a stale floor candidate.");
        StoreFloor(runId, floor);
        NextItemId = nextItemId;
    }

    public void StoreFloor(RunId runId, FloorRuntimeState floor)
    {
        RequireBoundRun(runId);
        ArgumentNullException.ThrowIfNull(floor);
        _floors[floor.FloorId] = floor;
        RecordMutation();
    }

    public void SetCurrentDepth(RunId runId, int depth, int branch = 0) =>
        SetCurrentFloor(runId, FloorId.Create(depth, branch));

    public void SetCurrentFloor(RunId runId, FloorId floorId)
    {
        RequireBoundRun(runId);
        if (!_floors.ContainsKey(floorId))
            throw new InvalidOperationException($"Floor '{floorId}' has not been generated yet.");

        CurrentFloorId = floorId;
        RecordMutation();
    }

    // 结算后的金库不再开放。移除临时楼层，防止镜中奖励与寄存的原件共存。
    internal void FinishVault(RunId runId, FloorId city)
    {
        var vault = CurrentFloor;
        if (vault.Vault == null || city.Branch != 0 || city.Depth != vault.Depth)
            throw new InvalidOperationException("Invalid vault return floor.");
        SetCurrentFloor(runId, city);
        // 一次性楼层被移除时同步失效其锚点，主线返回位置仍然有效。
        if (Hero?.Alchemy.Beacon is { } mark && mark.Depth == vault.Depth && mark.Branch == vault.FloorId.Branch)
            Hero.Alchemy = Hero.Alchemy with { Beacon = null };
        _floors.Remove(vault.FloorId);
    }

    public int AllocateItemId(RunId runId)
    {
        RequireBoundRun(runId);
        var id = NextItemId++;
        RecordMutation();
        return id;
    }

    public long AllocateRegistrationOrder(RunId runId)
    {
        RequireBoundRun(runId);
        var order = NextRegistrationOrder++;
        RecordMutation();
        return order;
    }

    public void IncrementTurn(RunId runId)
    {
        RequireBoundRun(runId);
        TurnCount++;
        RecordMutation();
    }

    public void MarkGameOver(RunId runId, string deathCauseZh)
    {
        RequireBoundRun(runId);
        IsGameOver = true;
        DeathCauseZh = deathCauseZh;
        RecordMutation();
    }

    public void AppendLog(RunId runId, string message, AdventureMessage? detail = null,
        AdventureAction? before = null)
    {
        RequireBoundRun(runId);
        if (string.IsNullOrWhiteSpace(message))
            return;

        int index = before.HasValue ? _logs.FindLastIndex(l => l.Message?.Action == before) : -1;
        if (index < 0) _logs.Add((message, detail));
        else _logs.Insert(index, (message, detail));
        _logSequence++;
        if (_logs.Count > MaxLogHistory)
            _logs.RemoveAt(0);
        RecordMutation();
    }

    public void TouchMutation(RunId runId)
    {
        RequireBoundRun(runId);
        RecordMutation();
    }

    public void ClearForRunTermination(RunId runId)
    {
        if (BoundRunId != runId)
            return;

        BoundRunId = null;
        Hero = null;
        _floors.Clear();
        CurrentFloorId = null;
        TurnCount = 0;
        IsGameOver = false;
        DeathCauseZh = null;
        _logs.Clear();
        _logSequence = 0;
        NextItemId = 1;
        NextRegistrationOrder = 1;
        RecordMutation();
    }

    public DungeonViewSnapshot BuildViewSnapshot(IReadOnlyList<DungeonFeedbackEvent>? feedback = null, float simulationNow = 0)
    {
        if (!HasActiveDungeon || BoundRunId is not { } runId || Hero is null)
            throw new InvalidOperationException("DungeonModel does not have an active dungeon loaded.");

        var floor = CurrentFloor;
        var visible = floor.Visibility.CaptureVisible();
        bool stealthyMimics = Hero.Belongings.Rank(ItemDefinitionId.MimicTooth) > 0;
        var rawVisited = floor.Visibility.CaptureVisited();
        var mapped = floor.Visibility.CaptureMapped();
        // Visited 保留既有可寻路范围，迷雾单独区分尚未踏勘的映射格。
        var visitedBuilder = ImmutableArray.CreateBuilder<bool>(rawVisited.Length);
        bool[]? mappedOnly = null;
        for (var i = 0; i < rawVisited.Length; i++)
        {
            visitedBuilder.Add(rawVisited[i] || mapped[i]);
            if (mapped[i] && !rawVisited[i]) (mappedOnly ??= new bool[rawVisited.Length])[i] = true;
        }
        var visited = visitedBuilder.MoveToImmutable();

        var visibleMobs = ImmutableArray.CreateBuilder<MobSnapshot>();
        BossSnapshot? activeBoss = null;
        foreach (var mob in floor.Mobs.Values)
        {
            if (!mob.IsAlive)
                continue;

            if (mob.IsBoss && floor.IsLocked)
            {
                activeBoss = new BossSnapshot(
                    mob.ActorId,
                    mob.NameZh,
                    mob.Hp,
                    mob.MaxHp,
                    mob.IsEnraged,
                    mob.PumpedUp);
            }

            if (!visible[mob.Cell] && !BuffRules.HasBuff(mob.Buffs, BuffKind.DartAwareness))
                continue;

            ItemCategory? crystalHint = null;
            if (mob.IsHiddenMimic && mob.Variant == MobVariant.CrystalMimic)
                crystalHint = mob.LootItems.FirstOrDefault(i =>
                    i.Definition.Category is ItemCategory.Artifact or ItemCategory.Wand or ItemCategory.Ring)?.Definition.Category;

            StatueGear? statue = null;
            if (mob.Kind == MobKind.Statue && mob.LootItems is [{ Definition.Category: ItemCategory.Weapon } weapon, ..])
            {
                var armor = mob.StatueArmor;
                statue = new(weapon.DefinitionId, weapon.VisibleModifier?.Id, armor?.DefinitionId, armor?.VisibleGlyph?.Id);
            }

            visibleMobs.Add(new MobSnapshot(
                mob.ActorId,
                mob.Kind,
                mob.IsHiddenMimic ? "宝箱" : mob.NameZh,
                mob.Cell,
                mob.FacingLeft,
                mob.Hp,
                mob.MaxHp,
                mob.AiState == MobAiState.Sleeping,
                BuildBuffSnapshots(mob.Buffs, mob, floor.Depth,
                    visible[mob.Cell] && floor.Terrain[mob.Cell] == TerrainType.Water && !mob.Flying),
                mob.IsBoss,
                mob.IsEnraged,
                mob.PumpedUp,
                mob.IsHiddenMimic,
                mob.IsPassiveNpc || mob.IsHeroAlly, mob.Summon?.Tier ?? 0, mob.Variant,
                mob.IsHiddenMimic && (mob.Variant == MobVariant.EbonyMimic || stealthyMimics), crystalHint)
            {
                Statue = statue,
                Flying = mob.Flying,
                WardLevel = mob.Kind == MobKind.Ward ? mob.Summon?.Level ?? 0 : 0,
                SentryCharging = mob.Kind == MobKind.Sentry && mob.SentryCharge > 0 && visible[mob.Cell],
                Emote = !visible[mob.Cell] || mob.IsHiddenMimic || mob.IsHeroAlly ||
                    mob.IsPassiveNpc && mob.Kind != MobKind.RatKing ? MobEmote.None :
                    mob.AiState == MobAiState.Sleeping ? MobEmote.Sleep : mob.Emote
            });
        }

        var knownTraps = ImmutableArray.CreateBuilder<TrapSnapshot>();
        foreach (var trap in floor.Traps.Values)
        {
            if (!trap.Visible)
                continue;
            if (!visited[trap.Cell] && !visible[trap.Cell] && !mapped[trap.Cell])
                continue;

            var def = TrapCatalog.Get(trap.Kind);
            knownTraps.Add(new TrapSnapshot(trap.Cell, trap.Kind, def.NameZh, trap.Active));
        }

        var knownPlants = ImmutableArray.CreateBuilder<PlantSnapshot>();
        foreach (var plant in floor.Plants.Values)
        {
            if (!visited[plant.Cell] && !visible[plant.Cell] && !mapped[plant.Cell])
                continue;

            knownPlants.Add(new PlantSnapshot(plant.Cell, plant.Kind, PlantCatalog.GetNameZh(plant.Kind)));
        }

        var knownHeaps = ImmutableArray.CreateBuilder<GroundHeapSnapshot>();
        foreach (var heap in floor.Heaps.Values)
        {
            if (!visited[heap.Cell] && !visible[heap.Cell] && !mapped[heap.Cell])
                continue;

            knownHeaps.Add(new GroundHeapSnapshot(
                heap.Cell,
                heap.Kind,
                GroundHeapCatalog.GetNameZh(heap.Kind),
                GroundHeapCatalog.CrystalHint(heap)));
        }

        var knownWells = ImmutableArray.CreateBuilder<WellSnapshot>();
        foreach (var (wellCell, wellKind) in floor.Wells)
        {
            if (!floor.Size.ContainsCell(wellCell) || floor.Terrain[wellCell] != TerrainType.Well)
                continue;
            if (!visited[wellCell] && !visible[wellCell] && !mapped[wellCell])
                continue;

            knownWells.Add(new WellSnapshot(
                wellCell,
                wellKind,
                wellKind == WellKind.Health ? "生命之泉" : "觉察之泉"));
        }

        var idTable = Hero.Belongings.Identification;
        var knownItems = ImmutableArray.CreateBuilder<GroundItemSnapshot>();
        foreach (var item in floor.Items)
        {
            if (!visited[item.Cell] && !visible[item.Cell] && !mapped[item.Cell])
                continue;

            var tempInstance = item.ToItemInstance();
            var displayName = tempInstance.FormatDisplayNameZh(idTable, heroLevel: Hero.Level);
            if (item.Aflame) displayName += "（已点燃）";
            if (tempInstance.Definition.Category == ItemCategory.Document && item.DefinitionId != ItemDefinitionId.Guidebook)
                displayName += $"（第 {item.Page + 1} 页）";
            if (item.IsLit) displayName += item.NoiseCountdown.HasValue ? "（已启动）" : $"（引信 {item.FuseTurns}）";
            var spriteRect = idTable.ResolveSpriteRect(tempInstance);
            bool canInspect = !item.Hidden && visible[item.Cell];
            // 只有当前可见的散落物品共享背包详情。记忆、地图及未打开容器不附带新信息。
            var details = canInspect ? BuildItemSnapshot(tempInstance, Hero, isEquipped: false) : null;
            var missile = details is { Identified: true, Category: ItemCategory.MissileWeapon } ? details : null;
            knownItems.Add(new GroundItemSnapshot(
                item.ItemId,
                item.Kind,
                item.Quantity,
                item.Cell,
                item.DefinitionId,
                displayName,
                item.Identified || tempInstance.Definition.Category == ItemCategory.Trinket ? tempInstance.EffectiveLevel(Hero.Level) : 0,
                item.Identified,
                spriteRect, item.IsLit, item.Hidden, missile)
            {
                Details = details,
                Modifier = item.Hidden ? null : tempInstance.VisibleModifier,
                Glyph = item.Hidden ? null : tempInstance.VisibleGlyph
            });
        }

        var equippedWeaponSnap = Hero.EquippedWeapon is { } ew ? BuildItemSnapshot(ew, Hero, isEquipped: true) : null;
        var equippedArmorSnap = Hero.EquippedArmor is { } ea ? BuildItemSnapshot(ea, Hero, isEquipped: true) : null;
        var equippedRing1Snap = Hero.EquippedRing1 is { } er1 ? BuildItemSnapshot(er1, Hero, isEquipped: true) : null;
        var equippedRing2Snap = Hero.EquippedRing2 is { } er2 ? BuildItemSnapshot(er2, Hero, isEquipped: true) : null;
        var backpackBuilder = ImmutableArray.CreateBuilder<ItemSnapshot>(Hero.Belongings.Backpack.Count);
        foreach (var item in Hero.Belongings.Backpack)
            backpackBuilder.Add(BuildItemSnapshot(item, Hero, isEquipped: false));

        var quickSlotsSnap = BuildQuickSlotSnapshots(Hero);
        var idCatalogSnap = BuildIdentificationCatalog(idTable);

        var journalKeys = Hero.KeyRing.EnumerateAll().Select(k => new JournalKey(k.Depth, k.Kind, k.Count)).ToImmutableArray();
        var heroSnap = new HeroSnapshot(
            Hero.ActorId,
            Hero.HeroClassId,
            Hero.NameZh,
            Hero.Cell,
            Hero.FacingLeft,
            Hero.Hp,
            Hero.MaxHp,
            Hero.Level,
            Hero.Exp,
            CombatRules.MaxExpForLevel(Hero.Level),
            Hero.Strength,
            Hero.Gold,
            Hero.ArmorTier,
            Hero.WeaponNameZh,
            EquipmentRules.AugmentedDamage(Hero.WeaponMin, Hero.EquippedWeapon?.Augment ?? EquipmentAugment.None),
            EquipmentRules.AugmentedDamage(Hero.WeaponMax, Hero.EquippedWeapon?.Augment ?? EquipmentAugment.None),
            Hero.DewCharges,
            Hero.MaxDewCharges,
            Hero.HealingPotions,
            Hero.Rations,
            Hero.IsAlive,
            Hero.StrengthPotions,
            Hero.UpgradeScrolls,
            Hero.IdentifyScrolls,
            Hero.WeaponStrReq,
            Hero.WeaponReach,
            Hero.ArmorNameZh,
            Hero.ArmorDrMin,
            Hero.ArmorDrMax,
            Hero.ArmorStrReq,
            equippedWeaponSnap,
            equippedArmorSnap,
            backpackBuilder.MoveToImmutable(),
            HeroBelongingsState.BackpackCapacity,
            Hero.Hunger.Status,
            Hero.Hunger.DisplayLevel,
            (int)HeroHungerState.StarvingThreshold,
            BuildBuffSnapshots(Hero.Buffs, depth: floor.Depth, hero: Hero),
            Hero.MissileCount,
            Hero.PrimaryMissileDefinitionId,
            Hero.EffectiveStrength,
            equippedRing1Snap,
            equippedRing2Snap,
            quickSlotsSnap,
            Hero.KeyRing.GetCount(floor.Depth, KeyKind.Iron),
            Hero.KeyRing.GetCount(floor.Depth, KeyKind.Golden),
            Hero.KeyRing.GetCount(floor.Depth, KeyKind.Crystal), Hero.Warrior, Hero.ShieldLimit,
            Hero.RootArmor, Hero.DeferredDamage, Hero.DeferredAt, Hero.ArmorAbility, Hero.PendingPotion, Hero.PendingScroll, Hero.PendingResurrection,
            Hero.Belongings.EquippedArtifact1 is { } first ? BuildItemSnapshot(first, Hero, true) : null,
            Hero.Belongings.EquippedArtifact2 is { } second ? BuildItemSnapshot(second, Hero, true) : null,
            Hero.AlchemyEnergy, Hero.ToolkitId, Hero.GhostQuestCompleted, Hero.Quests,
            Hero.KeyRing.GetCount(floor.Depth, KeyKind.Worn), Hero.Alchemy, Hero.BlockingShield,
            Hero.ItemNotes.IsEmpty ? default : Hero.ItemNotes,
            Hero.GoldCollected, Hero.IncompleteGoldHistory, Hero.CustomSeed,
            Hero.Milestones.ReadPages, Hero.Milestones.TutorialDoors.HasValue, !Hero.HasWaterskin,
            Hero.Milestones.Badges, Hero.JournalNotes.IsEmpty ? default : Hero.JournalNotes,
            journalKeys.IsEmpty ? default : journalKeys);

        return new DungeonViewSnapshot(
            runId,
            floor.FloorId,
            floor.Depth,
            floor.FloorSeed,
            floor.Size,
            floor.EntranceCell,
            floor.ExitCell,
            TurnCount,
            IsGameOver,
            DeathCauseZh,
            heroSnap,
            [.. floor.Terrain],
            [.. floor.TileVariance],
            visible,
            visited,
            visibleMobs.ToImmutable(),
            knownItems.ToImmutable(),
            CaptureLogs(),
            feedback is null ? [] : [.. feedback],
            knownTraps.ToImmutable(),
            floor.IsLocked,
            floor.BossDefeated,
            activeBoss,
            idCatalogSnap,
            knownPlants.ToImmutable(),
            knownHeaps.ToImmutable(),
            knownWells.ToImmutable(),
            VisibleGas(floor.ToxicGas), VisibleGas(floor.ParalyticGas), VisibleGas(floor.ConfusionGas),
            VisibleGas(floor.CorrosiveGas), VisibleGas(floor.SmokeScreen), VisibleGas(floor.LiquidFire),
            VisibleGas(floor.Freezing), VisibleGas(floor.StormCloud), QuestOptions.Capture(Hero, floor, prize => BuildItemSnapshot(prize, Hero, false)),
            VisibleGas(floor.Electricity), VisibleGas(floor.Blizzard), VisibleGas(floor.Inferno),
            floor.Battle, floor.AtSewerExit(Hero.Cell),
            mappedOnly == null ? default : [.. mappedOnly],
            floor.EternalFire.IsEmpty ? default : [.. floor.EternalFire.Where(c => visible[c]).Order()],
            VisibleGas(floor.StenchGas), LogMessages: CaptureMessages(), LogSequence: _logSequence)
        {
            SimulationNow = simulationNow,
            FloorFeelings = [.. _floors.Values
                .Where(f => f.FloorId.Branch == 0 && f.Generation is { Feeling: not SewerFeeling.Normal })
                .Select(f => (f.Depth, f.Generation!.Feeling))],
            RoomLandmarks = [.. _floors.Values.Where(f => f.FloorId.Branch == 0).SelectMany(Landmarks)],
            KnownAlchemyPots = floor.AlchemyPots.IsEmpty ? default :
                [.. floor.AlchemyPots.Where(c => (Known(c) || mapped[c]) && floor.Terrain[c] == TerrainType.Alchemy)],
            VisibleSacrificialFire = floor.SacrificePrize is { } altar && floor.SacrificeRemaining > 0 && visible[altar.Cell]
                ? (altar.Cell, floor.SacrificeRemaining) : null,
            VisibleFoliage = floor.Foliage.IsEmpty ? default : [.. floor.Foliage.Where(c => visible[c])],
            DistantWellCell = floor.DistantWellCell is { } well && Known(well) && floor.Terrain[well] == TerrainType.Chasm
                ? well : null,
            KnownRoomFeatures = floor.FloorId is { Depth: 5, Branch: 0 } ? SewerFeatures() : default
        };

        bool Known(int cell) => floor.Size.ContainsCell(cell) && (visited[cell] || visible[cell]);

        // 已进入下一层对应的坑房时，指引该处的远井笔记不再保留。
        bool VisitedPit(int depth)
        {
            if (!TryGetFloor(depth, out var below) || below.PitRoom is not { } room) return false;
            for (int y = room.InnerTop; y <= room.InnerBottom; y++)
                for (int x = room.InnerLeft; x <= room.InnerRight; x++)
                    if (below.Visibility.IsVisited(below.Size.PointToCell(x, y))) return true;
            return false;
        }

        // 只登记亲眼见到的地标。魔法地图能显示炼金釜和井的粒子，但不会单独添加笔记。
        IEnumerable<(int, RoomLandmark)> Landmarks(FloorRuntimeState f)
        {
            bool Seen(int cell) => f.Visibility.IsVisited(cell);
            if (f.AlchemyPots.Any(c => Seen(c) && f.Terrain[c] == TerrainType.Alchemy))
                yield return (f.Depth, RoomLandmark.Alchemy);
            if (!f.Foliage.IsEmpty && f.Foliage.Any(Seen)) yield return (f.Depth, RoomLandmark.Garden);
            if (f.DistantWellCell is { } well && Seen(well) && f.Terrain[well] == TerrainType.Chasm && !VisitedPit(f.Depth + 1))
                yield return (f.Depth, RoomLandmark.DistantWell);
            if (f.Wells.Count > 0)
                foreach (var kind in f.Wells.Where(p => Seen(p.Key) && f.Terrain[p.Key] == TerrainType.Well)
                    .Select(p => p.Value).Distinct().Order())
                    yield return (f.Depth, kind == WellKind.Health ? RoomLandmark.HealthWell : RoomLandmark.AwarenessWell);
            if (f.SacrificePrize is { } altar && f.SacrificeRemaining > 0 && Seen(altar.Cell))
                yield return (f.Depth, RoomLandmark.SacrificialFire);
            if (f.Mobs.Values.Any(m => m.Kind == MobKind.Statue && m.IsAlive && m.LootItems.Count != 0 && Seen(m.Cell)))
                yield return (f.Depth, RoomLandmark.Statue);
        }

        // 只投影已知格。位置来自建层时的房间，不跟随鼠王或粘咕移动，也不依赖它们是否存活。
        ImmutableArray<RoomFeatureSnapshot> SewerFeatures()
        {
            var features = ImmutableArray.CreateBuilder<RoomFeatureSnapshot>();
            foreach (var room in floor.Rooms)
            {
                var r = room.Bounds;
                var style = room.Spec.Style;
                switch (style)
                {
                    case SewerRoomStyle.RatKing:
                        Include(r.InnerLeft, r.InnerTop, 5, 5);
                        break;
                    case SewerRoomStyle.SewerBossExit when floor.Size.ContainsCell(floor.ExitCell):
                        var gate = floor.Size.CellToPoint(floor.ExitCell);
                        Include(gate.X - 1, gate.Y - 2, 3, 5);
                        break;
                    case SewerRoomStyle.DiamondGoo or SewerRoomStyle.WalledGoo
                        or SewerRoomStyle.ThinPillarsGoo or SewerRoomStyle.ThickPillarsGoo:
                        Include(r.Left + r.Width / 2 - 2, r.Top + r.Height / 2 - 2, 4 + r.Width % 2, 4 + r.Height % 2);
                        break;
                }

                void Include(int left, int top, int width, int height)
                {
                    for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++)
                    {
                        if (!floor.Size.ContainsPoint(left + x, top + y)) continue;
                        int cell = floor.Size.PointToCell(left + x, top + y);
                        if (Known(cell)) features.Add(new(cell, style, x, y, width, height));
                    }
                }
            }
            return features.ToImmutable();
        }

        ImmutableArray<int> VisibleGas(Dictionary<int, int> gas) => gas.Count == 0
            ? default : [.. gas.Keys.Where(cell => visible[cell]).Order()];
    }

    private static bool RequiresItemTarget(ItemDefinition def, bool typeKnown) =>
        def.Id is ItemDefinitionId.Alchemize or ItemDefinitionId.CurseInfusion or ItemDefinitionId.ArcaneResin
            or ItemDefinitionId.LiquidMetal or ItemDefinitionId.Recycle or ItemDefinitionId.MagicalInfusion or ItemDefinitionId.Stylus
        || RunestoneRules.Inventory(def.Id)
        || def.Category == ItemCategory.Scroll && typeKnown && def.ScrollRequiresItemTarget;

    private ItemSnapshot BuildItemSnapshot(ItemInstance item, HeroState hero, bool isEquipped)
    {
        var belongings = hero.Belongings;
        var idTable = belongings.Identification;
        var def = item.Definition;
        var typeKnown = !def.UsesAppearanceTable || idTable.IsTypeIdentified(item.DefinitionId);
        var effectiveLevel = item.Identified || def.Category == ItemCategory.Trinket ? item.EffectiveLevel(hero.Level) : 0;
        var knownCursed = item.Cursed && (item.CursedKnown || isEquipped || item.Identified && def.Category != ItemCategory.Wand);
        var spriteRect = idTable.ResolveSpriteRect(item);
        var descriptionZh = idTable.ResolveDescriptionZh(item.DefinitionId);
        if (def.Category == ItemCategory.Trinket)
            descriptionZh += TrinketRules.UpgradeCost(item) is { } cost ? $" 炼金升级需要 {cost} 点能量。" : " 已达到最高等级。";
        if (def.Id == ItemDefinitionId.BeaconOfReturning && hero.Alchemy.Beacon is { } mark)
            descriptionZh += $" 信标位于第 {mark.Depth} 层，格号 {mark.Cell}。";
        if (def.Id == ItemDefinitionId.ReclaimTrap && hero.Alchemy.Trap is { } trap)
            descriptionZh += $" 已回收{TrapCatalog.Get(trap).NameZh}。";
        if (def.Id == ItemDefinitionId.StoneOfIntuition)
            descriptionZh += hero.IntuitionUsed ? " 下一次猜测将消耗符石。" : " 下一次猜测保留符石。";
        var strReq = def.Category switch
        {
            ItemCategory.Weapon or ItemCategory.SpiritBow or ItemCategory.Armor => EquipmentRules.ComputeStrReq(def, effectiveLevel),
            ItemCategory.MissileWeapon => EquipmentRules.ComputeMissileStrReq(def, effectiveLevel),
            _ => 0
        };

        bool lastThrow = false;
        EquipmentStatsSnapshot? stats = null;
        string statSummary;
        if (def.Category == ItemCategory.Weapon)
        {
            var shownAugment = item.Identified ? item.Augment : EquipmentAugment.None;
            var min = EquipmentRules.AugmentedDamage(EquipmentRules.ComputeWeaponMin(def, effectiveLevel), shownAugment);
            var max = EquipmentRules.AugmentedDamage(EquipmentRules.ComputeWeaponMax(def, effectiveLevel), shownAugment);
            stats = new(def.Tier, min, max);
            var reach = def.Reach + (item.Modifier?.Id == WeaponModifierRules.Projecting
                ? (int)MathF.Floor(WandAndRingRules.ComputeArcanaPowerMultiplier(belongings) + 0.5f) : 0);
            var extra = reach > 1 ? $" · 射程 {reach}" : (def.DelayFactor < 1f ? " · 极速" : (def.DefenseBonus > 0 ? $" · 防御 +{EquipmentRules.ComputeWeaponDefense(def, effectiveLevel)}" : string.Empty));
            statSummary = item.Identified
                ? $"伤害 {min}–{max} · 力量需求 {strReq}{extra}"
                : $"未鉴定（基础伤害 {min}–{max} · 力量需求 {strReq}）";
        }
        else if (def.Category == ItemCategory.Armor)
        {
            var drMin = EquipmentRules.ComputeArmorDrMin(def, effectiveLevel, item.Augment);
            var drMax = EquipmentRules.ComputeArmorDrMax(def, effectiveLevel, item.Augment);
            stats = new(def.Tier, drMin, drMax);
            statSummary = item.Identified
                ? $"护甲减伤 {drMin}–{drMax} · 力量需求 {strReq}"
                : $"未鉴定（基础减伤 {drMin}–{drMax} · 力量需求 {strReq}）";
        }
        else if (def.Category == ItemCategory.SpiritBow)
        {
            var (min, max) = SpiritBowRules.Damage(hero.Level, WandAndRingRules.ComputeSharpshootingLevelBonus(belongings), item.Bonuses.CurseInfused);
            min = EquipmentRules.AugmentedDamage(min, item.Augment);
            max = EquipmentRules.AugmentedDamage(max, item.Augment);
            stats = new(def.Tier, min, max,
                EquipmentRules.ComputeWeaponExcessStrBonusMax(def, effectiveLevel, hero.EffectiveStrength));
            statSummary = $"远程伤害 {min}–{max} · 力量需求 {strReq} · 无限箭矢";
        }
        else if (def.Category == ItemCategory.MissileWeapon)
        {
            var sharpBonus = WandAndRingRules.ComputeSharpshootingLevelBonus(belongings);
            var missileLevel = item.Identified ? Math.Max(0, effectiveLevel + sharpBonus) : 0;
            // Dart.info 对未鉴定的弩按普通 +0 弩预览，不能通过飞镖反推出弩的等级。
            var bow = hero.EquippedWeapon;
            if (DartRules.IsDart(def.Id) && bow is { DefinitionId: ItemDefinitionId.Crossbow, Identified: false })
                bow = new ItemInstance { ItemId = bow.ItemId, DefinitionId = bow.DefinitionId };
            var (min, max) = EquipmentRules.MissileDamage(def, missileLevel, bow);
            if (item.Identified)
            {
                min = EquipmentRules.AugmentedDamage(min, item.Augment);
                max = EquipmentRules.AugmentedDamage(max, item.Augment);
            }
            float preservation = DartRules.IsTipped(def.Id) && def.Id != ItemDefinitionId.RotDart
                ? CurrentFloor.LotusPreservation(hero.Cell) : 0;
            float wear = EquipmentRules.MissileWear(def, effectiveLevel, belongings, item.ContainerId != 0,
                item.Augment, item.Modifier, preservation);
            lastThrow = item.Durability <= 50f && item.Durability <= wear && wear > 0;
            int Uses(float durability) => wear > 0 ? (int)MathF.Ceiling(durability / wear) : 0;
            stats = new(def.Tier, min, max,
                EquipmentRules.ComputeMissileExcessStrBonusMax(def, effectiveLevel, hero.EffectiveStrength),
                Uses(item.RemainingMissileDurability), Uses(EquipmentRules.MaxMissileDurability));
            var durPct = (int)MathF.Round(Math.Clamp(item.Durability, 0f, 100f));
            var durText = wear <= 0f ? "无限耐久" : $"耐久 {durPct}%";
            statSummary = $"远程伤害 {min}–{max} · 力量需求 {strReq} · {durText}";
        }
        else if (def.Category == ItemCategory.Ring)
        {
            statSummary = WandAndRingRules.FormatRingStatSummaryZh(item, typeKnown, hero.EffectiveStrength, isEquipped ? belongings : null);
            if (knownCursed)
                statSummary += "（诅咒减益！）";
        }
        else
        {
            statSummary = descriptionZh;
        }

        WandInfoSnapshot? wandInfo = null;
        if (item.CastWandId is { } wandId)
        {
            // 未鉴定只展示基础值。魔力强化影响本次施法，但不提升维持哨卫的能量上限。
            int power = item.Identified && wandId != ItemDefinitionId.WandWarding
                ? Math.Max(effectiveLevel, BuffRules.GetBuff(hero.Buffs, BuffKind.MagicCharge)?.FlatPerTick ?? 0)
                : effectiveLevel;
            int? remaining = null;
            if (wandId == ItemDefinitionId.WandRegrowth && item.Identified && item.CurChargeKnown && item.CursedKnown)
            {
                int limit = RegrowthUsage.Limit(hero.Level, effectiveLevel);
                if (limit < 10000) remaining = Math.Max(0, limit - (item.Regrowth?.Used ?? 0));
            }
            // 原版会预告下一次施法的耗能，即使当前充能与等级仍不可见。
            int cost = WandAndRingRules.ComputeWandChargesPerCast(wandId, item.CurCharges, item.CursedZap);
            wandInfo = new(wandId, power, item.ResinBonus, remaining, cost,
                item.Identified ? item.PermanentLevel : 0);
            var status = WandAndRingRules.WandStatus(item.Identified, item.CurChargeKnown, item.CurCharges, item.MaxCharges);
            var effect = knownCursed || WeaponModifierRules.IsCurse(item.VisibleModifier) ? "诅咒失控" :
                WandAndRingRules.EffectSummaryZh(wandId, power, cost);
            statSummary = (item.ImbuedWandId != null ? "近战" + statSummary + "\n" : "")
                + (status.Length == 0 ? "" : $"充能 {status} · ") + effect;
        }
        if (item.Artifact is { } artifact && item.Identified && !item.Cursed)
        {
            statSummary = item.MaxCharges > 0 ? $"充能 {item.CurCharges}/{item.MaxCharges}" :
                def.Id == ItemDefinitionId.AlchemistsToolkit ? $"储能 {item.CurCharges}" : string.Empty;
            if (artifact.Timer > 0 && def.Id == ItemDefinitionId.AlchemistsToolkit)
                statSummary += $" · 预热 {Math.Max(0, 100 - (int)artifact.Timer)}%";
        }
        if (item.ClassArmor is { } armor)
        {
            var option = ClassArmorRules.Choices(hero.HeroClassId).FirstOrDefault(o => o.Ability == hero.ArmorAbility);
            statSummary += $" · 充能 {(int)armor.Charge}% · {option?.NameZh ?? "尚未选择能力"}";
            if (option?.BaseChargeCost is { } cost) statSummary += $"（基础消耗 {cost}%）";
        }
        var bonuses = item.CursedKnown ? item.Bonuses : item.Bonuses with { CurseInfused = false };
        if (bonuses.Hardened) statSummary += " · 已硬化";
        if (bonuses.Mastered) statSummary += " · 精通";
        if (bonuses.CurseInfused) statSummary += " · 诅咒注能";
        statSummary += item.Augment switch
        {
            EquipmentAugment.Speed => " · 速度强化",
            EquipmentAugment.Damage => " · 伤害强化",
            EquipmentAugment.Evasion => " · 闪避强化",
            EquipmentAugment.Defense => " · 防御强化",
            _ => string.Empty
        };
        var defaultThrow = def.Category == ItemCategory.Brew && def.Id != ItemDefinitionId.UnstableBrew || def.Id == ItemDefinitionId.CeremonialCandle || ConsumableRules.Aim(def) && def.Id != ItemDefinitionId.ShatteredPot || RunestoneRules.Thrown(def) || def.Category is ItemCategory.MissileWeapon or ItemCategory.Seed || FoodRules.DefaultThrow(def.Id)
                           || (def.Category == ItemCategory.Potion && typeKnown && def.HarmfulPotion);
        var throwable = def.Category is ItemCategory.Brew or ItemCategory.Elixir or ItemCategory.Remains or ItemCategory.Crown
                        || def.Category == ItemCategory.Quest && def.Id is not (ItemDefinitionId.CorpseDust or ItemDefinitionId.EscapeCrystal)
                            && !(def.Id == ItemDefinitionId.Amulet && hero.Quests.Amulet == AmuletStage.Ascending)
                        || ConsumableRules.Aim(def) || def.Category == ItemCategory.Runestone || def.Category is ItemCategory.MissileWeapon or ItemCategory.Potion or ItemCategory.SpiritBow or ItemCategory.Seed
                        || def.Category is ItemCategory.Artifact or ItemCategory.ArtifactMaterial || FoodRules.Shatters(def.Id);
        var aimFlags = item.CastWandId != null
            ? WandAndRingRules.GetWandCollisionFlags(item.CastWandId!, knownCursed || WeaponModifierRules.IsCurse(item.VisibleModifier))
            : BallisticaFlags.Projectile;
        // 范围与详情中已公开的耗能一致，不公开隐藏等级与剩余充能。
        WandAim aim = default;
        if (aimFlags == BallisticaFlags.WontStop && wandInfo != null)
        {
            int cost = wandInfo.ChargesPerCast;
            int level = Math.Max(effectiveLevel, BuffRules.GetBuff(hero.Buffs, BuffKind.MagicCharge)?.FlatPerTick ?? 0);
            aim = wandInfo.DefinitionId switch
            {
                ItemDefinitionId.WandFireblast => WandAim.Fireblast(cost),
                ItemDefinitionId.WandRegrowth => WandAim.Regrowth(cost),
                ItemDefinitionId.WandDisintegration => new(WandAndRingRules.ComputeDisintegrationRange(level)),
                _ => default
            };
        }
        var boundSlot = belongings.QuickSlots.FindSlotForItem(item.ItemId);

        return new ItemSnapshot(
            item.ItemId,
            item.DefinitionId,
            item.FormatDisplayNameZh(idTable, heroLevel: hero.Level),
            descriptionZh,
            def.Category,
            item.Quantity,
            effectiveLevel,
            item.Identified,
            knownCursed,
            strReq,
            statSummary,
            item.CanUpgrade,
            def.Category is ItemCategory.Weapon or ItemCategory.Armor or ItemCategory.Ring or ItemCategory.Artifact,
            RequiresItemTarget(def, typeKnown),
            throwable,
            spriteRect,
            typeKnown,
            item.CurChargeKnown ? item.CurCharges : 0,
            (wandInfo != null ? item.Identified : item.CurChargeKnown) ? item.MaxCharges : 0,
            item.CurChargeKnown,
            // 圣杯没有默认动作。选择器不接受新绑定，但旧档已有的快捷槽仍保留。
            def.Id != ItemDefinitionId.ChaliceOfBlood && HeroQuickSlotsState.IsBindable(item, hero.HeroClassId),
            boundSlot,
            item.CastWandId != null,
            defaultThrow,
            aimFlags,
            stats, item.Seal, item.VisibleGlyph, item.ContainerId, item.Augment, item.VisibleModifier, item.ClassArmor,
            def.Category is ItemCategory.SpiritBow or ItemCategory.MissileWeapon
                ? WeaponModifierRules.ProjectingRange(WeaponEffects.Source(hero, item), belongings) : 0, bonuses,
            RunestoneRules.CanDetectMagic(def, item.Identified, item.CursedKnown), aim, item.Artifact,
            item.GhostWeapon?.FormatDisplayNameZh(idTable), item.GhostArmor?.FormatDisplayNameZh(idTable),
            item.DefinitionId == ItemDefinitionId.DriedRose && CurrentFloor.Mobs.Values.Any(m => m.Kind == MobKind.GhostHero && m.IsAlive),
            (belongings.Artifact(ItemDefinitionId.DriedRose) ?? belongings.FindFirstInBackpackByDefinition(ItemDefinitionId.DriedRose))
                is { Identified: true, Cursed: false } rose && GhostEquipmentRules.CanWear(item, rose.Level))
        {
            CanBrew = !isEquipped && AlchemyRecipes.Usable(item),
            IntuitionUsed = def.Id == ItemDefinitionId.StoneOfIntuition && hero.IntuitionUsed,
            CursedKnown = item.CursedKnown || isEquipped,
            GhostWeaponInfo = item.GhostWeapon is { } weapon ? BuildItemSnapshot(weapon, hero, false) : null,
            GhostArmorInfo = item.GhostArmor is { } ghostArmor ? BuildItemSnapshot(ghostArmor, hero, false) : null,
            WandInfo = wandInfo,
            LastThrow = lastThrow
        };
    }

    private static ImmutableArray<QuickSlotSnapshot> BuildQuickSlotSnapshots(HeroState hero)
    {
        var belongings = hero.Belongings;
        var idTable = belongings.Identification;
        var builder = ImmutableArray.CreateBuilder<QuickSlotSnapshot>(HeroQuickSlotsState.SlotCount);

        for (var i = 0; i < HeroQuickSlotsState.SlotCount; i++)
        {
            var binding = belongings.QuickSlots.GetSlot(i);
            switch (binding.Kind)
            {
                case QuickSlotBindingKind.Waterskin:
                    builder.Add(new QuickSlotSnapshot(
                        i,
                        QuickSlotBindingKind.Waterskin,
                        HeroIntent.WaterskinQuickSlotItemId,
                        ItemDefinitionId.Waterskin,
                        $"水袋（{hero.DewCharges}/{hero.MaxDewCharges}）",
                        hero.DewCharges.ToString(),
                        Available: hero.HasWaterskin && hero.DewCharges > 0,
                        ItemCatalog.Get(ItemDefinitionId.Waterskin).SpriteRect,
                        RequiresAim: false,
                        RequiresItemTarget: false,
                        IsWand: false,
                        AimCollisionFlags: BallisticaFlags.Projectile));
                    break;

                case QuickSlotBindingKind.Item:
                {
                    var item = belongings.FindOwnedAnywhere(binding.ItemId);
                    if (item is null)
                    {
                        builder.Add(new QuickSlotSnapshot(i, QuickSlotBindingKind.Empty, 0, string.Empty, "空快捷槽", string.Empty, false, default, false, false, false, BallisticaFlags.Projectile));
                        break;
                    }

                    var def = item.Definition;
                    var typeKnown = idTable.IsTypeIdentified(def.Id);
                    var knownCursed = item.Cursed && (item.CursedKnown || item.Identified && def.Category != ItemCategory.Wand);
                    var isWand = item.CastWandId != null;
                    var badge = isWand ? WandAndRingRules.WandStatus(item.Identified, item.CurChargeKnown, item.CurCharges, item.MaxCharges)
                        : item.Artifact != null && item.MaxCharges > 0
                        ? (item.CurChargeKnown ? $"{item.CurCharges}/{item.MaxCharges}" : "?/?")
                        : (def.Stackable ? item.Quantity.ToString() : string.Empty);
                    var available = isWand ? (!item.CurChargeKnown || item.CurCharges > 0) : item.Quantity > 0;
                    var requiresAim = isWand || def.Id == ItemDefinitionId.CeremonialCandle || ConsumableRules.Aim(def) && def.Id != ItemDefinitionId.ShatteredPot || RunestoneRules.Thrown(def) || FoodRules.DefaultThrow(def.Id)
                                      || def.Category is ItemCategory.MissileWeapon or ItemCategory.SpiritBow or ItemCategory.Seed
                                      || (def.Category == ItemCategory.Potion && typeKnown && def.HarmfulPotion);
                    var aimFlags = isWand
                        ? WandAndRingRules.GetWandCollisionFlags(item.CastWandId!, knownCursed || WeaponModifierRules.IsCurse(item.VisibleModifier))
                        : BallisticaFlags.Projectile;

                    builder.Add(new QuickSlotSnapshot(
                        i,
                        QuickSlotBindingKind.Item,
                        item.ItemId,
                        item.DefinitionId,
                        item.FormatDisplayNameZh(idTable, heroLevel: hero.Level),
                        badge,
                        available,
                        idTable.ResolveSpriteRect(item),
                        requiresAim,
                        RequiresItemTarget(def, typeKnown),
                        isWand,
                        aimFlags));
                    break;
                }

                case QuickSlotBindingKind.Placeholder:
                {
                    var defId = binding.DefinitionId;
                    var displayName = idTable.ResolveBaseNameZh(defId);
                    builder.Add(new QuickSlotSnapshot(
                        i,
                        QuickSlotBindingKind.Placeholder,
                        0,
                        defId,
                        $"{displayName}（已用完）",
                        "0",
                        Available: false,
                        idTable.ResolveSpriteRect(defId),
                        RequiresAim: false,
                        RequiresItemTarget: false,
                        IsWand: false,
                        AimCollisionFlags: BallisticaFlags.Projectile));
                    break;
                }

                default:
                    builder.Add(new QuickSlotSnapshot(i, QuickSlotBindingKind.Empty, 0, string.Empty, "空快捷槽（点击绑定）", string.Empty, false, default, false, false, false, BallisticaFlags.Projectile));
                    break;
            }
        }

        return builder.MoveToImmutable();
    }

    private static ImmutableArray<IdentificationEntrySnapshot> BuildIdentificationCatalog(RunIdentificationTable idTable)
    {
        var builder = ImmutableArray.CreateBuilder<IdentificationEntrySnapshot>(36);

        void AppendGroup(IReadOnlyList<string> ids)
        {
            foreach (var id in ids)
            {
                var def = ItemCatalog.Get(id);
                idTable.TryGetAppearance(id, out var appearance);
                builder.Add(new IdentificationEntrySnapshot(
                    def.Category,
                    id,
                    appearance.LabelId ?? string.Empty,
                    appearance.UnidentifiedNameZh ?? def.UnidentifiedNameZh,
                    def.NameZh,
                    idTable.IsTypeIdentified(id),
                    idTable.ResolveSpriteRect(id)));
            }
        }

        AppendGroup(ItemCatalog.AllPotionIds);
        AppendGroup(ItemCatalog.AllScrollIds);
        AppendGroup(ItemCatalog.AllRingIds);
        return builder.MoveToImmutable();
    }

    private static ImmutableArray<BuffSnapshot> BuildBuffSnapshots(IReadOnlyList<ActorBuffState> buffs,
        MobState? mob = null, int depth = 0, bool onWater = false, HeroState? hero = null)
    {
        if (buffs.Count == 0)
            return [];

        var builder = ImmutableArray.CreateBuilder<BuffSnapshot>(buffs.Count);
        foreach (var b in buffs)
        {
            var turns = (int)MathF.Ceiling(b.Remaining);
            var desc = b.Kind switch
            {
                BuffKind.Sungrass => $"停留在原地时持续治疗，还能恢复 {turns} 点生命。",
                BuffKind.MagicImmune => $"压制魔法物品，剩余 {turns} 回合。",
                BuffKind.Foresight => $"自动揭示周围 8 格，剩余 {turns} 回合。",
                BuffKind.ArtifactRecharge => $"为神器充能，剩余 {turns} 回合。",
                BuffKind.ChallengeArena => $"减伤 33% 并暂停饥饿，离开区域失效，剩余 {turns} 回合。",
                BuffKind.PrismaticGuard => $"附近出现敌人时守卫现身，生命 {turns}。",
                BuffKind.Weakness => $"物理伤害降低 33%，剩余 {turns} 回合。",
                BuffKind.Cleanse => $"免疫负面状态，剩余 {turns} 回合。",
                BuffKind.Stamina => $"移动速度提高 50%，剩余 {turns} 回合。",
                BuffKind.MagicalSight => $"透视周围 12 格并免疫失明，剩余 {turns} 回合。",
                BuffKind.EarthenArmor => $"额外抵挡 0 到 {MathF.Ceiling(b.Remaining / 50)} 点物理伤害，每 50 回合衰减一层。",
                BuffKind.TimeBubble => $"时间暂停，剩余 {b.Remaining:0.##} 回合，已延迟 {b.DelayedPresses?.Count ?? 0} 次踩踏。",
                BuffKind.WellFed => $"饥饿暂停，每 18 回合额外恢复 1 点生命，剩余 {turns} 回合。",
                BuffKind.Barkskin => $"额外抵挡 0 到 {turns} 点物理伤害，每回合上限减少 1。",
                BuffKind.Roots => $"无法移动，仍可攻击和使用物品，剩余 {turns} 回合。",
                BuffKind.Vertigo => $"移动时会随机转向相邻格，剩余 {turns} 回合。",
                BuffKind.Slow => $"行动耗时加倍，剩余 {turns} 回合。",
                BuffKind.Blocking => $"可抵挡 {b.FlatPerTick} 点伤害，剩余 {turns} 回合。",
                BuffKind.Wayward => $"妄为武器命中率降至五分之一，命中后解除，剩余 {turns} 回合。",
                BuffKind.ConservedDamage => $"下次恒动或紊乱攻击额外造成 {turns} 点伤害。",
                BuffKind.Corruption => "为英雄而战，每回合损失最大生命的 1%。",
                BuffKind.Adrenaline => $"攻击速度提高，剩余 {turns} 回合。",
                BuffKind.Healing => $"持续治疗中，剩余约 {turns} 点生命回复。",
                BuffKind.Bleeding => $"流血不止（当前强度 {BuffRules.BleedDamage(b.Remaining)}），每回合持续掉血。",
                BuffKind.Burning => $"正在燃烧（剩余 {turns} 回合），踩入积水可立即熄灭。",
                BuffKind.Poison => $"身中剧毒（剩余 {turns} 回合），可用治疗/净化药剂解除。",
                BuffKind.Ooze => $"被苛性淤泥腐蚀（剩余 {turns} 回合），踩入积水可洗去。",
                BuffKind.Haste => $"极速移动（剩余 {turns} 回合），移动速度提升至 3 倍。",
                BuffKind.Shadows => "你与花园的阴影融为一体，隐身且饥饿增长减缓。离开阴影或与敌人相邻时解除。",
                BuffKind.Invisibility => $"隐形潜行（剩余 {turns} 回合），攻击将打破隐身并触发必中突袭。",
                BuffKind.Levitation => $"浮空飞行（剩余 {turns} 回合），不会触发地面陷阱。",
                BuffKind.MindVision => $"灵视感应（剩余 {turns} 回合），穿透迷雾透视本层所有敌人。",
                BuffKind.BlobImmunity => $"净化免疫（剩余 {turns} 回合），免疫毒气、火焰、淤泥、寒霜与麻痹。",
                BuffKind.Recharging => $"魔力涌流（剩余 {turns} 回合），每回合为所有法杖额外充能 +0.25。",
                BuffKind.Chill => $"寒气侵体（剩余 {turns} 回合），行动速度显著减慢。",
                BuffKind.Frost => $"深度冰冻（剩余 {turns} 回合），无法行动直至受击或解冻。",
                BuffKind.Paralysis => $"全身麻痹（剩余 {turns} 回合），暂时失去行动能力。",
                BuffKind.Blindness => $"双目失明（剩余 {turns} 回合），视野缩减至周身 1 格。",
                BuffKind.Terror => $"极度恐惧（剩余 {turns} 回合），被迫远离威胁源。",
                BuffKind.MagicCharge => $"魔力强化（剩余 {turns} 回合），低级法杖可共享 +{b.FlatPerTick} 施法等级。",
                BuffKind.ShurikenCooldown => $"手里剑按正常攻速投掷（剩余 {turns} 回合）。",
                BuffKind.Bless => $"神圣祝福（剩余 {turns} 回合），命中率与闪避率提升 25%。",
                _ => b.NameZh
            };
            builder.Add(new BuffSnapshot(b.Kind, b.NameZh, b.Remaining, desc,
                b.Kind == BuffKind.HeroDisguise ? CursedWandRules.Disguise(b.FlatPerTick) : null)
            {
                EstimatedDamage = mob is null ? MobDamageForecast.EstimateHero(b, depth)
                    : MobDamageForecast.Estimate(mob, b, depth, onWater),
                SpareAllies = b.Kind == BuffKind.GravityChaos && b.SpareAllies,
                DetailValue = hero == null ? 0 : b.Kind switch
                {
                    BuffKind.Healing => BuffRules.NextHealingAmount(b, hero.MaxHp),
                    BuffKind.Chill => (int)MathF.Round(100 * (1 - BuffRules.ComputeChillSpeedMultiplier(buffs))),
                    BuffKind.Corrosion => BuffRules.CorrosionTick(b.FlatPerTick, depth).Damage,
                    BuffKind.RockArmor => WandSummon.GuardianThreshold(b.FlatPerTick),
                    BuffKind.PrismaticGuard => hero.PrismaticMaxHp,
                    BuffKind.MagicCharge or BuffKind.Blocking => b.FlatPerTick,
                    BuffKind.TimeBubble => b.DelayedPresses?.Count ?? 0,
                    _ => 0
                }
            });
        }
        return builder.MoveToImmutable();
    }

    private void RequireBoundRun(RunId runId)
    {
        if (!runId.IsValid)
            throw new ArgumentException("A valid RunId is required.", nameof(runId));
        if (BoundRunId is not { } bound)
            throw new InvalidOperationException("DungeonModel is not bound to a run.");
        if (bound != runId)
            throw new InvalidOperationException($"RunId '{runId}' does not match DungeonModel-bound run '{bound}'.");
    }

    private void RecordMutation() => MutationVersion = unchecked(MutationVersion + 1);
}
