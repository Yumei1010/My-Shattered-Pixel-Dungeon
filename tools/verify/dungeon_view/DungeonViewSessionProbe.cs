using System.Text;
using GFramework.Core.Abstractions.Events;
using Godot;
using MyShatteredPixelDungeon.global;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.events;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.events;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.cqrs.run.events;
using MyShatteredPixelDungeon.scripts.cqrs.run.query.result;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.ui.spd;

namespace MyShatteredPixelDungeon.tools.verify.dungeon_view;

/// <summary>
/// 仅供 tests/godot/dungeon_view_session_smoke.gd 动态加载的 FAST-001 事件捕获与注入宿主。
/// 不接入 autoload 或产品流程，不读取/修改任何业务 Model，也不直接调用业务 System；
/// 仅捕获本次真实运行产生的不可变事件/快照副本，并通过真实 GFramework 事件总线重放以检验 DungeonPage 生产订阅与主线程 deferred 路径。
/// </summary>
public partial class DungeonViewSessionProbe : Node
{
    private readonly object _sync = new();
    private readonly List<IUnRegister> _unregisters = [];
    private readonly List<RunSnapshotReadyEvent> _runSnapshots = [];
    private readonly List<RunStateChangedEvent> _runStateChanges = [];
    private readonly List<DungeonSnapshotReadyEvent> _dungeonSnapshots = [];
    private readonly List<DungeonStateUpdatedEvent> _dungeonUpdates = [];
    private readonly List<RunRequestResultEvent> _requestResults = [];
    private readonly List<RunSaveCompletedEvent> _saveResults = [];
    private readonly List<string> _injectionLog = [];
    private readonly Dictionary<int, TaskCompletionSource> _delayedInitGates = [];
    private int _nextGateId;
    private bool _capturing;
    private int _injectingDepth;

    public override void _ExitTree()
    {
        StopCapture();
        foreach (var gate in _delayedInitGates.Values)
            gate.TrySetCanceled();
        _delayedInitGates.Clear();
    }

    public bool StartCapture()
    {
        if (_capturing)
            return true;
        if (!GameEntryPoint.InitializationTask.IsCompletedSuccessfully || GameEntryPoint.Architecture is null)
            return false;

        var ctx = GameEntryPoint.Architecture.Context;
        _unregisters.Add(ctx.RegisterEvent<RunSnapshotReadyEvent>(e =>
        {
            if (Volatile.Read(ref _injectingDepth) > 0) return;
            lock (_sync) _runSnapshots.Add(e);
        }));
        _unregisters.Add(ctx.RegisterEvent<RunStateChangedEvent>(e =>
        {
            if (Volatile.Read(ref _injectingDepth) > 0) return;
            lock (_sync) _runStateChanges.Add(e);
        }));
        _unregisters.Add(ctx.RegisterEvent<DungeonSnapshotReadyEvent>(e =>
        {
            if (Volatile.Read(ref _injectingDepth) > 0) return;
            lock (_sync) _dungeonSnapshots.Add(e);
        }));
        _unregisters.Add(ctx.RegisterEvent<DungeonStateUpdatedEvent>(e =>
        {
            if (Volatile.Read(ref _injectingDepth) > 0) return;
            lock (_sync) _dungeonUpdates.Add(e);
        }));
        _unregisters.Add(ctx.RegisterEvent<RunRequestResultEvent>(e =>
        {
            if (Volatile.Read(ref _injectingDepth) > 0) return;
            lock (_sync) _requestResults.Add(e);
        }));
        _unregisters.Add(ctx.RegisterEvent<RunSaveCompletedEvent>(e =>
        {
            if (Volatile.Read(ref _injectingDepth) > 0) return;
            lock (_sync) _saveResults.Add(e);
        }));

        _capturing = true;
        return true;
    }

    public void StopCapture()
    {
        for (var i = 0; i < _unregisters.Count; i++)
            _unregisters[i].UnRegister();
        _unregisters.Clear();
        _capturing = false;
    }

    public int GetCapturedUpdateCountForRun(string runIdText)
    {
        if (!TryParseRunId(runIdText, out var runId))
            return 0;
        lock (_sync)
            return _dungeonUpdates.Count(e => e.RunId == runId);
    }

    public int GetCapturedRunStateChangeCountForRun(string runIdText)
    {
        if (!TryParseRunId(runIdText, out var runId))
            return 0;
        lock (_sync)
            return _runStateChanges.Count(e => e.RunId == runId);
    }

    public int GetCapturedDungeonSnapshotCountForRun(string runIdText)
    {
        if (!TryParseRunId(runIdText, out var runId))
            return 0;
        lock (_sync)
            return _dungeonSnapshots.Count(e => e.RunId == runId && e.Snapshot is not null);
    }

    public int GetCapturedRunSnapshotCountForRun(string runIdText)
    {
        if (!TryParseRunId(runIdText, out var runId))
            return 0;
        lock (_sync)
            return _runSnapshots.Count(e => e.Result.Header?.RunId == runId);
    }

    public Godot.Collections.Dictionary GetCapturedUpdateInfo(string runIdText, int index)
    {
        var dict = new Godot.Collections.Dictionary();
        if (!TryGetCapturedUpdate(runIdText, index, out var evt) || evt is null)
            return dict;

        dict["revision"] = evt.StateRevision;
        dict["turn"] = evt.Snapshot.TurnCount;
        dict["cell"] = evt.Snapshot.Hero.Cell;
        dict["depth"] = evt.Snapshot.Depth;
        dict["feedback_count"] = evt.Snapshot.Feedback.IsDefault ? 0 : evt.Snapshot.Feedback.Length;
        dict["request_id"] = evt.RequestId.Value.ToString("D");
        return dict;
    }

    public int FindCapturedUpdateWithFeedback(string runIdText, int occurrenceIndex)
    {
        if (!TryParseRunId(runIdText, out var runId))
            return -1;

        lock (_sync)
        {
            var matches = _dungeonUpdates.Where(e => e.RunId == runId).ToList();
            var found = 0;
            for (var i = 0; i < matches.Count; i++)
            {
                if (!matches[i].Snapshot.Feedback.IsDefaultOrEmpty)
                {
                    if (found == occurrenceIndex)
                        return i;
                    found++;
                }
            }
        }
        return -1;
    }

    public string InjectCapturedUpdateExact(string scenarioTag, string runIdText, int captureIndex, bool onBackgroundThread = false)
        => InjectCapturedUpdate(scenarioTag, runIdText, captureIndex, "exact", string.Empty, -1, onBackgroundThread);

    public string InjectCapturedUpdate(
        string scenarioTag,
        string runIdText,
        int captureIndex,
        string requestIdMode,
        string explicitRequestId,
        long revisionOverride,
        bool onBackgroundThread = false)
    {
        if (!TryGetCapturedUpdate(runIdText, captureIndex, out var captured) || captured is null)
            throw new InvalidOperationException($"Captured DungeonStateUpdatedEvent not found for run='{runIdText}' index={captureIndex}.");

        var reqId = ResolveRequestId(requestIdMode, explicitRequestId, captured.RequestId);
        var rev = revisionOverride >= 0 ? revisionOverride : captured.StateRevision;
        var evt = new DungeonStateUpdatedEvent(reqId, captured.RunId, rev, captured.Snapshot);

        RecordInjection(
            scenarioTag,
            "DungeonStateUpdatedEvent",
            evt.RunId.Value.ToString("D"),
            evt.RequestId.Value.ToString("D"),
            evt.StateRevision,
            evt.Snapshot.Feedback.IsDefault ? 0 : evt.Snapshot.Feedback.Length,
            $"turn={evt.Snapshot.TurnCount}, cell={evt.Snapshot.Hero.Cell}, bg={onBackgroundThread}");

        DispatchEvent(evt, onBackgroundThread);
        return reqId.Value.ToString("D");
    }

    public string InjectCapturedDungeonSnapshot(
        string scenarioTag,
        string runIdText,
        int updateCaptureIndex,
        string requestIdMode,
        string explicitRequestId,
        long revisionOverride,
        bool forceNullRunId,
        bool forceNullSnapshot)
    {
        if (!TryParseRunId(runIdText, out var parsedRunId))
            throw new InvalidOperationException($"Invalid runId '{runIdText}'.");

        DungeonViewSnapshot? snapshot = null;
        long baseRevision = 0;
        RequestId baseRequestId = RequestId.NewId();

        if (updateCaptureIndex >= 0)
        {
            if (!TryGetCapturedUpdate(runIdText, updateCaptureIndex, out var captured) || captured is null)
                throw new InvalidOperationException($"Captured update not found for run='{runIdText}' index={updateCaptureIndex}.");
            snapshot = captured.Snapshot;
            baseRevision = captured.StateRevision;
            baseRequestId = captured.RequestId;
        }
        else
        {
            lock (_sync)
            {
                var snapEvt = _dungeonSnapshots.LastOrDefault(e => e.RunId == parsedRunId && e.Snapshot is not null);
                if (snapEvt is null)
                    throw new InvalidOperationException($"No captured DungeonSnapshotReadyEvent found for run='{runIdText}'.");
                snapshot = snapEvt.Snapshot;
                baseRevision = snapEvt.StateRevision;
                baseRequestId = snapEvt.RequestId;
            }
        }

        var reqId = ResolveRequestId(requestIdMode, explicitRequestId, baseRequestId);
        var rev = revisionOverride >= 0 ? revisionOverride : baseRevision;
        RunId? eventRunId = forceNullRunId ? null : parsedRunId;
        var payload = forceNullSnapshot ? null : snapshot;

        var evt = new DungeonSnapshotReadyEvent(reqId, eventRunId, rev, payload);
        RecordInjection(
            scenarioTag,
            "DungeonSnapshotReadyEvent",
            eventRunId?.Value.ToString("D") ?? "null",
            evt.RequestId.Value.ToString("D"),
            evt.StateRevision,
            payload?.Feedback.IsDefault == false ? payload.Feedback.Length : 0,
            $"snapshot={(payload is null ? "null" : $"turn={payload.TurnCount}")}");

        DispatchEvent(evt, onBackgroundThread: false);
        return reqId.Value.ToString("D");
    }

    public string InjectCapturedRunSnapshot(
        string scenarioTag,
        string runIdText,
        int captureIndex,
        string requestIdMode,
        string explicitRequestId)
    {
        if (!TryParseRunId(runIdText, out var runId))
            throw new InvalidOperationException($"Invalid runId '{runIdText}'.");

        RunSnapshotReadyEvent? captured;
        lock (_sync)
        {
            var list = _runSnapshots.Where(e => e.Result.Header?.RunId == runId).ToList();
            if (captureIndex < 0 || captureIndex >= list.Count)
                throw new InvalidOperationException($"Captured RunSnapshotReadyEvent not found for run='{runIdText}' index={captureIndex}.");
            captured = list[captureIndex];
        }

        var reqId = ResolveRequestId(requestIdMode, explicitRequestId, captured.RequestId);
        var evt = new RunSnapshotReadyEvent
        {
            RequestId = reqId,
            Result = captured.Result
        };

        RecordInjection(
            scenarioTag,
            "RunSnapshotReadyEvent",
            captured.Result.Header?.RunId.Value.ToString("D") ?? "null",
            evt.RequestId.Value.ToString("D"),
            captured.Result.Header?.StateRevision ?? -1,
            0,
            $"lifecycle={captured.Result.Lifecycle}");

        DispatchEvent(evt, onBackgroundThread: false);
        return reqId.Value.ToString("D");
    }

    public void InjectCapturedRunStateChanged(
        string scenarioTag,
        string runIdText,
        long previousRevision,
        long stateRevision,
        bool onBackgroundThread = false)
    {
        if (!TryParseRunId(runIdText, out var runId))
            throw new InvalidOperationException($"Invalid runId '{runIdText}'.");

        RunSnapshotHeader? baseHeader;
        lock (_sync)
        {
            baseHeader = _runStateChanges.LastOrDefault(e => e.RunId == runId)?.Snapshot
                         ?? _runSnapshots.LastOrDefault(e => e.Result.Header?.RunId == runId)?.Result.Header;
        }
        if (baseHeader is null)
            throw new InvalidOperationException($"No captured RunSnapshotHeader found for run='{runIdText}'.");

        var header = new RunSnapshotHeader
        {
            RunId = baseHeader.RunId,
            StateRevision = stateRevision,
            Lifecycle = baseHeader.Lifecycle,
            CurrentFloorId = baseHeader.CurrentFloorId,
            VisitedFloors = baseHeader.VisitedFloors,
            RootSeed = baseHeader.RootSeed,
            EndReasonCode = baseHeader.EndReasonCode,
            FaultReasonCode = baseHeader.FaultReasonCode,
            FaultStage = baseHeader.FaultStage
        };
        var reqId = RequestId.NewId();
        var evt = new RunStateChangedEvent
        {
            RunId = runId,
            RequestId = reqId,
            PreviousRevision = previousRevision,
            StateRevision = stateRevision,
            Snapshot = header
        };

        RecordInjection(
            scenarioTag,
            "RunStateChangedEvent",
            evt.RunId.Value.ToString("D"),
            evt.RequestId.Value.ToString("D"),
            evt.StateRevision,
            0,
            $"prev={previousRevision}, bg={onBackgroundThread}");

        DispatchEvent(evt, onBackgroundThread);
    }

    public void InjectRunRequestResult(
        string scenarioTag,
        string runIdText,
        bool forceNullRunId,
        string requestIdText,
        bool accepted,
        long stateRevision,
        string reasonCode,
        bool onBackgroundThread = false)
    {
        RunId? runId = null;
        if (!forceNullRunId)
        {
            if (!TryParseRunId(runIdText, out var parsed))
                throw new InvalidOperationException($"Invalid runId '{runIdText}'.");
            runId = parsed;
        }

        if (!Guid.TryParse(requestIdText, out var reqGuid))
            throw new InvalidOperationException($"Invalid requestId '{requestIdText}'.");

        var reqId = RequestId.Create(reqGuid);
        var evt = new RunRequestResultEvent
        {
            RunId = runId,
            RequestId = reqId,
            Status = accepted ? RunRequestStatus.Accepted : RunRequestStatus.Rejected,
            ReasonCode = string.IsNullOrEmpty(reasonCode) ? (accepted ? "none" : "injected_reject") : reasonCode,
            StateRevision = stateRevision,
            DiagnosticMessage = accepted ? string.Empty : $"injected:{reasonCode}"
        };

        RecordInjection(
            scenarioTag,
            "RunRequestResultEvent",
            runId?.Value.ToString("D") ?? "null",
            reqId.Value.ToString("D"),
            stateRevision,
            0,
            $"status={evt.Status}, bg={onBackgroundThread}");

        DispatchEvent(evt, onBackgroundThread);
    }

    public string GetPendingRunSnapshotRequestId(Node page)
        => RequireDungeonPage(page).PendingRunSnapshotRequestIdForVerification?.Value.ToString("D") ?? string.Empty;

    public string GetPendingEnterDungeonRequestId(Node page)
        => RequireDungeonPage(page).PendingEnterDungeonRequestIdForVerification?.Value.ToString("D") ?? string.Empty;

    public string GetPendingDungeonSnapshotRequestId(Node page)
        => RequireDungeonPage(page).PendingDungeonSnapshotRequestIdForVerification?.Value.ToString("D") ?? string.Empty;

    public string GetPendingIntentRequestId(Node page)
        => RequireDungeonPage(page).PendingIntentRequestIdForVerification?.Value.ToString("D") ?? string.Empty;

    public string BeginRunSnapshotRequest(Node page)
        => RequireDungeonPage(page).BeginRunSnapshotRequestForVerification()?.Value.ToString("D") ?? string.Empty;

    public string BeginDungeonSnapshotRequest(Node page)
        => RequireDungeonPage(page).BeginDungeonSnapshotRequestForVerification()?.Value.ToString("D") ?? string.Empty;

    public string BeginIntentRequest(Node page)
        => RequireDungeonPage(page).BeginIntentRequestForVerification()?.Value.ToString("D") ?? string.Empty;

    public void SetPageAutoWalkAndAiming(Node page, int targetCell, int itemId)
    {
        var dp = RequireDungeonPage(page);
        dp.SetAutoWalkTargetForVerification(targetCell);
        dp.SetAimingForVerification(itemId);
    }

    public int AttachDelayedInitGate(Node page)
    {
        var dp = RequireDungeonPage(page);
        var gateId = ++_nextGateId;
        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _delayedInitGates[gateId] = tcs;
        dp.SetInitializationTaskProviderForVerification(() => tcs.Task);
        return gateId;
    }

    public void ClearDelayedInitGate(Node page)
        => RequireDungeonPage(page).SetInitializationTaskProviderForVerification(null);

    public bool CompleteDelayedInitGate(int gateId)
    {
        if (!_delayedInitGates.Remove(gateId, out var tcs))
            return false;
        return tcs.TrySetResult();
    }

    public int GetInjectionLogCount()
    {
        lock (_sync)
            return _injectionLog.Count;
    }

    public string GetInjectionLogJoined()
    {
        lock (_sync)
        {
            var sb = new StringBuilder();
            for (var i = 0; i < _injectionLog.Count; i++)
                sb.AppendLine(_injectionLog[i]);
            return sb.ToString();
        }
    }

    private void DispatchEvent<TEvent>(TEvent evt, bool onBackgroundThread) where TEvent : class
    {
        var ctx = GameEntryPoint.Architecture.Context;
        Interlocked.Increment(ref _injectingDepth);
        try
        {
            if (!onBackgroundThread)
            {
                ctx.SendEvent(evt);
                return;
            }

            // 在后台线程发布不可变事件，验证生产订阅通过主线程 deferred 路径安全接收。
            Task.Run(() => ctx.SendEvent(evt)).GetAwaiter().GetResult();
        }
        finally
        {
            Interlocked.Decrement(ref _injectingDepth);
        }
    }

    private void RecordInjection(
        string scenarioTag,
        string eventType,
        string runId,
        string requestId,
        long revision,
        int feedbackCount,
        string detail)
    {
        lock (_sync)
        {
            var seq = _injectionLog.Count + 1;
            _injectionLog.Add($"#{seq:D2} [{scenarioTag}] {eventType} run={ShortId(runId)} req={ShortId(requestId)} rev={revision} fb={feedbackCount} ({detail})");
        }
    }

    private static string ShortId(string id)
        => id.Length > 8 ? id[..8] : id;

    private bool TryGetCapturedUpdate(string runIdText, int index, out DungeonStateUpdatedEvent? evt)
    {
        evt = null;
        if (!TryParseRunId(runIdText, out var runId))
            return false;

        lock (_sync)
        {
            var matches = _dungeonUpdates.Where(e => e.RunId == runId).ToList();
            if (index < 0 || index >= matches.Count)
                return false;
            evt = matches[index];
            return true;
        }
    }

    private static bool TryParseRunId(string runIdText, out RunId runId)
    {
        if (Guid.TryParse(runIdText, out var guid) && guid != Guid.Empty)
        {
            runId = RunId.Create(guid);
            return true;
        }
        runId = default;
        return false;
    }

    private static RequestId ResolveRequestId(string mode, string explicitText, RequestId fallback) => mode switch
    {
        "exact" => fallback,
        "new" => RequestId.NewId(),
        "explicit" => Guid.TryParse(explicitText, out var g) && g != Guid.Empty
            ? RequestId.Create(g)
            : throw new InvalidOperationException($"Invalid explicit RequestId '{explicitText}'."),
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Supported modes: exact, new, explicit.")
    };

    private static DungeonPage RequireDungeonPage(Node page)
        => page as DungeonPage ?? throw new InvalidOperationException($"Expected DungeonPage node, got '{page?.GetType().FullName ?? "null"}'.");
}
