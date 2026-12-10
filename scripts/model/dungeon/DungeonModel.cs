using System.Collections.Immutable;
using GFramework.Core.Model;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.simulation.combat;

namespace MyShatteredPixelDungeon.scripts.model.dungeon;

/// <summary>
/// 单局实时地牢探索、楼层缓存、英雄属性、怪物与地面物品的唯一权威 Model（无 Godot 依赖）。
/// </summary>
public sealed class DungeonModel : AbstractModel
{
    private const int MaxLogHistory = 40;

    private readonly Dictionary<int, FloorRuntimeState> _floors = [];
    private readonly List<string> _logs = [];

    internal ulong MutationVersion { get; private set; }
    public RunId? BoundRunId { get; private set; }
    public HeroState? Hero { get; private set; }
    public int CurrentDepth { get; private set; }
    public int TurnCount { get; private set; }
    public bool IsGameOver { get; private set; }
    public string? DeathCauseZh { get; private set; }
    public int NextItemId { get; private set; } = 1;
    public long NextRegistrationOrder { get; private set; } = 1;

    public bool HasActiveDungeon => BoundRunId.HasValue && Hero is not null && _floors.ContainsKey(CurrentDepth);

    public FloorRuntimeState CurrentFloor =>
        _floors.TryGetValue(CurrentDepth, out var floor)
            ? floor
            : throw new InvalidOperationException($"Current depth {CurrentDepth} is not loaded in DungeonModel.");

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
        _floors[firstFloor.Depth] = firstFloor;
        CurrentDepth = firstFloor.Depth;
        TurnCount = 0;
        IsGameOver = false;
        DeathCauseZh = null;
        _logs.Clear();
        NextItemId = firstFloor.Items.Count + 1;
        NextRegistrationOrder = 1;
        RecordMutation();
    }

    public bool TryGetFloor(int depth, out FloorRuntimeState floor) => _floors.TryGetValue(depth, out floor!);

    public void StoreFloor(RunId runId, FloorRuntimeState floor)
    {
        RequireBoundRun(runId);
        ArgumentNullException.ThrowIfNull(floor);
        _floors[floor.Depth] = floor;
        RecordMutation();
    }

    public void SetCurrentDepth(RunId runId, int depth)
    {
        RequireBoundRun(runId);
        if (!_floors.ContainsKey(depth))
            throw new InvalidOperationException($"Floor depth {depth} has not been generated yet.");

        CurrentDepth = depth;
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
        CurrentDepth = 0;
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
        foreach (var mob in floor.Mobs.Values)
        {
            if (!mob.IsAlive)
                continue;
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
                mob.AiState == MobAiState.Sleeping));
        }

        var knownItems = ImmutableArray.CreateBuilder<GroundItemSnapshot>();
        foreach (var item in floor.Items)
        {
            if (!visited[item.Cell] && !visible[item.Cell])
                continue;

            knownItems.Add(new GroundItemSnapshot(item.ItemId, item.Kind, item.Quantity, item.Cell));
        }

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
            Hero.IsAlive);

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
            feedback is null ? [] : [.. feedback]);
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
