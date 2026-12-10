using System.Collections.Immutable;
using GFramework.Core.Model;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.world;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.simulation.combat;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.traps;

namespace MyShatteredPixelDungeon.scripts.model.dungeon;

/// <summary>
/// 单局实时地牢探索、按 (Depth, Branch) 分离的楼层缓存、英雄属性、怪物与地面物品的唯一权威 Model（无 Godot 依赖）。
/// </summary>
public sealed class DungeonModel : AbstractModel
{
    private const int MaxLogHistory = 40;

    private readonly Dictionary<FloorId, FloorRuntimeState> _floors = [];
    private readonly List<string> _logs = [];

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

    protected override void OnInit()
    {
    }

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
        var maxItemId = 0;
        foreach (var item in firstFloor.Items)
            maxItemId = Math.Max(maxItemId, item.ItemId);
        foreach (var mob in firstFloor.Mobs.Values)
            foreach (var stuck in mob.StuckMissiles)
                maxItemId = Math.Max(maxItemId, stuck.ItemId);
        foreach (var item in hero.Belongings.EnumerateAllOwned())
            maxItemId = Math.Max(maxItemId, item.ItemId);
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
        IReadOnlyList<string> logs)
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
        var start = Math.Max(0, logs.Count - MaxLogHistory);
        for (var i = start; i < logs.Count; i++)
            _logs.Add(logs[i]);

        RecordMutation();
    }

    public bool TryGetFloor(int depth, out FloorRuntimeState floor) =>
        TryGetFloor(FloorId.Create(depth, branch: 0), out floor);

    public bool TryGetFloor(FloorId floorId, out FloorRuntimeState floor) =>
        _floors.TryGetValue(floorId, out floor!);

    public ImmutableArray<FloorRuntimeState> CaptureFloors() => [.. _floors.Values];
    public ImmutableArray<string> CaptureLogs() => [.. _logs];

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

    public void AppendLog(RunId runId, string message)
    {
        RequireBoundRun(runId);
        if (string.IsNullOrWhiteSpace(message))
            return;

        _logs.Add(message);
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
        NextItemId = 1;
        NextRegistrationOrder = 1;
        RecordMutation();
    }

    public DungeonViewSnapshot BuildViewSnapshot(IReadOnlyList<DungeonFeedbackEvent>? feedback = null)
    {
        if (!HasActiveDungeon || BoundRunId is not { } runId || Hero is null)
            throw new InvalidOperationException("DungeonModel does not have an active dungeon loaded.");

        var floor = CurrentFloor;
        var visible = floor.Visibility.CaptureVisible();
        var visited = floor.Visibility.CaptureVisited();

        var visibleMobs = ImmutableArray.CreateBuilder<MobSnapshot>();
        BossSnapshot? activeBoss = null;
        foreach (var mob in floor.Mobs.Values)
        {
            if (!mob.IsAlive)
                continue;

            if (mob.IsBoss && (floor.IsLocked || visible[mob.Cell]))
            {
                activeBoss = new BossSnapshot(
                    mob.ActorId,
                    mob.NameZh,
                    mob.Hp,
                    mob.MaxHp,
                    mob.IsEnraged,
                    mob.PumpedUp);
            }

            if (!visible[mob.Cell])
                continue;

            visibleMobs.Add(new MobSnapshot(
                mob.ActorId,
                mob.Kind,
                mob.NameZh,
                mob.Cell,
                mob.FacingLeft,
                mob.Hp,
                mob.MaxHp,
                mob.AiState == MobAiState.Sleeping,
                BuildBuffSnapshots(mob.Buffs),
                mob.IsBoss,
                mob.IsEnraged,
                mob.PumpedUp));
        }

        var knownTraps = ImmutableArray.CreateBuilder<TrapSnapshot>();
        foreach (var trap in floor.Traps.Values)
        {
            if (!trap.Visible)
                continue;
            if (!visited[trap.Cell] && !visible[trap.Cell])
                continue;

            var def = TrapCatalog.Get(trap.Kind);
            knownTraps.Add(new TrapSnapshot(trap.Cell, trap.Kind, def.NameZh, trap.Active));
        }

        var knownItems = ImmutableArray.CreateBuilder<GroundItemSnapshot>();
        foreach (var item in floor.Items)
        {
            if (!visited[item.Cell] && !visible[item.Cell])
                continue;

            var tempInstance = item.ToItemInstance();
            var displayName = tempInstance.FormatDisplayNameZh(Hero.Belongings.IsTypeIdentified(item.DefinitionId));
            knownItems.Add(new GroundItemSnapshot(
                item.ItemId,
                item.Kind,
                item.Quantity,
                item.Cell,
                item.DefinitionId,
                displayName,
                item.Identified ? item.Level : 0,
                item.Identified));
        }

        var equippedWeaponSnap = Hero.EquippedWeapon is { } ew ? BuildItemSnapshot(ew, Hero.Belongings, isEquipped: true) : null;
        var equippedArmorSnap = Hero.EquippedArmor is { } ea ? BuildItemSnapshot(ea, Hero.Belongings, isEquipped: true) : null;
        var backpackBuilder = ImmutableArray.CreateBuilder<ItemSnapshot>(Hero.Belongings.Backpack.Count);
        foreach (var item in Hero.Belongings.Backpack)
            backpackBuilder.Add(BuildItemSnapshot(item, Hero.Belongings, isEquipped: false));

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
            Hero.WeaponMin,
            Hero.WeaponMax,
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
            BuildBuffSnapshots(Hero.Buffs),
            Hero.MissileCount,
            Hero.PrimaryMissileDefinitionId);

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
            [.. _logs],
            feedback is null ? [] : [.. feedback],
            knownTraps.ToImmutable(),
            floor.IsLocked,
            floor.BossDefeated,
            activeBoss);
    }

    private static ItemSnapshot BuildItemSnapshot(ItemInstance item, HeroBelongingsState belongings, bool isEquipped)
    {
        var def = item.Definition;
        var typeKnown = belongings.IsTypeIdentified(item.DefinitionId);
        var effectiveLevel = item.Identified ? item.Level : 0;
        var knownCursed = (item.Identified || isEquipped) && item.Cursed;
        var strReq = def.Category switch
        {
            ItemCategory.Weapon or ItemCategory.Armor => EquipmentRules.ComputeStrReq(def, effectiveLevel),
            ItemCategory.MissileWeapon => EquipmentRules.ComputeMissileStrReq(def, effectiveLevel),
            _ => 0
        };

        string statSummary;
        if (def.Category == ItemCategory.Weapon)
        {
            var min = EquipmentRules.ComputeWeaponMin(def, effectiveLevel);
            var max = EquipmentRules.ComputeWeaponMax(def, effectiveLevel);
            var extra = def.Reach > 1 ? $" · 射程 {def.Reach}" : (def.DelayFactor < 1f ? " · 极速" : (def.DefenseBonus > 0 ? $" · 防御 +{def.DefenseBonus}" : string.Empty));
            statSummary = item.Identified
                ? $"伤害 {min}–{max} · 力量需求 {strReq}{extra}"
                : $"未鉴定（基础伤害 {min}–{max} · 力量需求 {strReq}）";
        }
        else if (def.Category == ItemCategory.Armor)
        {
            var drMin = EquipmentRules.ComputeArmorDrMin(def, effectiveLevel);
            var drMax = EquipmentRules.ComputeArmorDrMax(def, effectiveLevel);
            statSummary = item.Identified
                ? $"护甲减伤 {drMin}–{drMax} · 力量需求 {strReq}"
                : $"未鉴定（基础减伤 {drMin}–{drMax} · 力量需求 {strReq}）";
        }
        else if (def.Category == ItemCategory.MissileWeapon)
        {
            var min = EquipmentRules.ComputeMissileMin(def, effectiveLevel);
            var max = EquipmentRules.ComputeMissileMax(def, effectiveLevel);
            var durPct = (int)MathF.Round(Math.Clamp(item.Durability, 0f, 100f));
            var durText = EquipmentRules.ComputeMissileDurabilityPerUse(def, effectiveLevel) <= 0f ? "无限耐久" : $"耐久 {durPct}%";
            statSummary = $"远程伤害 {min}–{max} · 力量需求 {strReq} · {durText}";
        }
        else
        {
            statSummary = def.DescriptionZh;
        }

        var requiresTarget = item.DefinitionId is ItemDefinitionId.ScrollUpgrade or ItemDefinitionId.ScrollIdentify;
        return new ItemSnapshot(
            item.ItemId,
            item.DefinitionId,
            item.FormatDisplayNameZh(typeKnown),
            def.DescriptionZh,
            def.Category,
            item.Quantity,
            effectiveLevel,
            item.Identified,
            knownCursed,
            strReq,
            statSummary,
            def.Upgradable,
            def.Category is ItemCategory.Weapon or ItemCategory.Armor,
            requiresTarget,
            def.Category == ItemCategory.MissileWeapon);
    }

    private static ImmutableArray<BuffSnapshot> BuildBuffSnapshots(IReadOnlyList<ActorBuffState> buffs)
    {
        if (buffs.Count == 0)
            return [];

        var builder = ImmutableArray.CreateBuilder<BuffSnapshot>(buffs.Count);
        foreach (var b in buffs)
        {
            var desc = b.Kind switch
            {
                BuffKind.Healing => $"持续治疗中，剩余约 {(int)MathF.Ceiling(b.Remaining)} 点生命回复。",
                BuffKind.Bleeding => $"流血不止（当前强度 {(int)MathF.Round(b.Remaining)}），每回合持续掉血。",
                BuffKind.Burning => $"正在燃烧（剩余 {(int)MathF.Ceiling(b.Remaining)} 回合），踩入积水可立即熄灭。",
                BuffKind.Poison => $"身中剧毒（剩余 {(int)MathF.Ceiling(b.Remaining)} 回合），可用治疗药水净化。",
                BuffKind.Ooze => $"被苛性淤泥腐蚀（剩余 {(int)MathF.Ceiling(b.Remaining)} 回合），踩入积水可洗去。",
                _ => b.NameZh
            };
            builder.Add(new BuffSnapshot(b.Kind, b.NameZh, b.Remaining, desc));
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
