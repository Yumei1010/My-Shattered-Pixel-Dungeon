using System.Collections.Immutable;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.events;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.events;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.cqrs.run.events;
using MyShatteredPixelDungeon.scripts.cqrs.run.query.result;
using MyShatteredPixelDungeon.scripts.model.run;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>
/// 页面会话内一次性反馈事实的稳定去重键（无独立 feedback ID 时按契约采用四元组）。
/// </summary>
public readonly record struct DungeonFeedbackKey(
    RunId RunId,
    RequestId RequestId,
    long StateRevision,
    int FeedbackIndex);

public enum RunSnapshotReceptionKind
{
    Ignored = 0,
    NoRun = 1,
    StartEnterDungeon = 2,
    RequestDungeonSnapshot = 3,
    NonPlayableLifecycle = 4
}

public sealed record RunSnapshotDecision(
    RunSnapshotReceptionKind Kind,
    RunSnapshotHeader? Header = null,
    RequestId? FollowUpRequestId = null,
    bool SwitchedRun = false);

public sealed record RunStateChangeDecision(
    bool Accepted,
    long? HeaderRevision = null);

public enum DungeonSnapshotReceptionKind
{
    Ignored = 0,
    ApplyProjection = 1,
    CompletedStaleContent = 2,
    MissingSnapshotDiagnostic = 3
}

public sealed record DungeonSnapshotDecision(
    DungeonSnapshotReceptionKind Kind,
    DungeonViewSnapshot? PreviousSnapshot = null,
    DungeonViewSnapshot? Snapshot = null,
    bool ClearedEnterRequest = false,
    bool ClearedSnapshotRequest = false);

public enum DungeonStateUpdateReceptionKind
{
    Ignored = 0,
    ApplyProjection = 1,
    ConsumeFeedbackOnly = 2,
    CompletedOrNoOp = 3
}

public sealed record DungeonStateUpdateDecision(
    DungeonStateUpdateReceptionKind Kind,
    DungeonViewSnapshot? PreviousSnapshot = null,
    DungeonViewSnapshot? Snapshot = null,
    ImmutableArray<DungeonFeedbackEvent> UnconsumedFeedback = default,
    bool ClearedInFlightIntent = false);

public enum RunSaveReceptionKind
{
    Ignored = 0,
    SuspendAfterSaveSucceeded = 1,
    SuspendAfterSaveFailed = 2,
    ManualSaveCompleted = 3
}

public sealed record RunSaveDecision(
    RunSaveReceptionKind Kind,
    RequestId? SuspendRequestId = null,
    RunId? RunId = null);

public enum RunRequestResultReceptionKind
{
    Ignored = 0,
    RunSnapshotFailed = 1,
    SuspendAccepted = 2,
    SuspendRejected = 3,
    EndRunAccepted = 4,
    EndRunRejected = 5,
    IntentRejected = 6,
    EnterDungeonFailed = 7,
    DungeonSnapshotFailed = 8
}

public sealed record RunRequestResultDecision(
    RunRequestResultReceptionKind Kind,
    string ReasonCode = "",
    string DiagnosticMessage = "");

/// <summary>
/// 地牢页面视图接收、会话令牌、状态头/内容分离计版与一次性反馈去重的纯 C# 状态机（无 Godot 依赖）。
/// 仅维护视图侧投影接收边界，不读写权威 Model，也不调用业务 System。
/// </summary>
public sealed class DungeonViewSessionState
{
    private readonly HashSet<DungeonFeedbackKey> _consumedFeedbackKeys = [];

    public long SessionToken { get; private set; }
    public bool IsSessionActive { get; private set; }
    public bool IsInitialized { get; private set; }

    public RunId? ActiveRunId { get; private set; }
    public long? LastHeaderRevision { get; private set; }
    public long? LastProjectedContentRevision { get; private set; }
    public bool HasProjectedContent => LastProjectedContentRevision.HasValue && CurrentSnapshot is not null;
    public DungeonViewSnapshot? CurrentSnapshot { get; private set; }

    public RequestId? PendingRunSnapshotRequestId { get; private set; }
    public RequestId? PendingEnterDungeonRequestId { get; private set; }
    public RequestId? PendingDungeonSnapshotRequestId { get; private set; }
    public RequestId? PendingIntentRequestId { get; private set; }
    public RequestId? PendingSaveRequestId { get; private set; }
    public RequestId? PendingSuspendAfterSaveRequestId { get; private set; }
    public RequestId? PendingSuspendRunRequestId { get; private set; }
    public RequestId? PendingEndRunRequestId { get; private set; }

    public int ConsumedFeedbackKeyCount => _consumedFeedbackKeys.Count;

    public long BeginSession()
    {
        SessionToken++;
        IsSessionActive = true;
        ResetSessionScopedState();
        return SessionToken;
    }

    public void InvalidateSession()
    {
        IsSessionActive = false;
        ResetSessionScopedState();
    }

    public bool IsCurrentActiveSession(long sessionToken)
        => IsSessionActive && sessionToken == SessionToken;

    public bool TryCompleteInitialization(long sessionToken, RequestId initialRunSnapshotRequestId)
    {
        if (!IsCurrentActiveSession(sessionToken) || !initialRunSnapshotRequestId.IsValid)
            return false;

        IsInitialized = true;
        PendingRunSnapshotRequestId = initialRunSnapshotRequestId;
        return true;
    }

    public bool TryBeginRunSnapshotRequest(RequestId requestId)
    {
        if (!IsSessionActive || !IsInitialized || !requestId.IsValid || PendingRunSnapshotRequestId.HasValue)
            return false;

        PendingRunSnapshotRequestId = requestId;
        return true;
    }

    public bool TryBeginDungeonSnapshotRequest(RequestId requestId)
    {
        if (!IsSessionActive || !IsInitialized || ActiveRunId is null || !requestId.IsValid || PendingDungeonSnapshotRequestId.HasValue)
            return false;

        PendingDungeonSnapshotRequestId = requestId;
        return true;
    }

    public bool TryBeginIntentRequest(RequestId requestId)
    {
        if (!IsSessionActive || !IsInitialized || ActiveRunId is null || PendingIntentRequestId.HasValue || PendingEndRunRequestId.HasValue || !requestId.IsValid)
            return false;
        if (CurrentSnapshot is { IsGameOver: true })
            return false;

        PendingIntentRequestId = requestId;
        return true;
    }

    public bool TryBeginSaveRequest(RequestId requestId, bool suspendAfterSave, bool silent)
    {
        if (!IsSessionActive || !IsInitialized || ActiveRunId is null || CurrentSnapshot is null or { IsGameOver: true } || !requestId.IsValid)
            return false;

        if (suspendAfterSave)
            PendingSuspendAfterSaveRequestId = requestId;
        else if (!silent)
            PendingSaveRequestId = requestId;

        return true;
    }

    public bool TryBeginEndRunRequest(RequestId requestId)
    {
        if (!IsSessionActive || !IsInitialized || ActiveRunId is null || PendingEndRunRequestId.HasValue || !requestId.IsValid)
            return false;

        PendingEndRunRequestId = requestId;
        return true;
    }

    public RunSnapshotDecision ProcessRunSnapshotReady(
        long sessionToken,
        RunSnapshotReadyEvent? message,
        Func<RequestId>? requestIdFactory = null)
    {
        if (!IsCurrentActiveSession(sessionToken) || message is null)
            return new RunSnapshotDecision(RunSnapshotReceptionKind.Ignored);

        // 首次与后续 RunSnapshot 均只认本会话当前待处理 RequestId，不以“无 pending”放行旧响应。
        if (PendingRunSnapshotRequestId is not { } expected || !message.RequestId.IsValid || message.RequestId != expected)
            return new RunSnapshotDecision(RunSnapshotReceptionKind.Ignored);

        PendingRunSnapshotRequestId = null;

        if (!message.Result.HasRun || message.Result.Header is not { } header || !header.RunId.IsValid)
        {
            ResetRunScopedState(clearActiveRunId: true);
            return new RunSnapshotDecision(RunSnapshotReceptionKind.NoRun);
        }

        if (header.Lifecycle is not (RunLifecycle.Starting or RunLifecycle.Active))
        {
            ResetRunScopedState(clearActiveRunId: true);
            return new RunSnapshotDecision(RunSnapshotReceptionKind.NonPlayableLifecycle, header);
        }

        var switchedRun = ActiveRunId is { } previousRun && previousRun != header.RunId;
        if (switchedRun)
            ResetRunScopedState(clearActiveRunId: true);

        ActiveRunId = header.RunId;
        // 状态头版本与地牢内容版本分开跟踪；状态头到达 revision N 不阻塞首次内容 N。
        LastHeaderRevision = LastHeaderRevision is { } prevHeader
            ? Math.Max(prevHeader, header.StateRevision)
            : header.StateRevision;

        if (header.Lifecycle == RunLifecycle.Starting)
        {
            var followUp = (requestIdFactory ?? RequestId.NewId)();
            PendingEnterDungeonRequestId = followUp;
            return new RunSnapshotDecision(RunSnapshotReceptionKind.StartEnterDungeon, header, followUp, switchedRun);
        }

        var snapshotFollowUp = (requestIdFactory ?? RequestId.NewId)();
        PendingDungeonSnapshotRequestId = snapshotFollowUp;
        return new RunSnapshotDecision(RunSnapshotReceptionKind.RequestDungeonSnapshot, header, snapshotFollowUp, switchedRun);
    }

    public RunStateChangeDecision ProcessRunStateChanged(long sessionToken, RunStateChangedEvent? message)
    {
        if (!IsCurrentActiveSession(sessionToken) || message is null)
            return new RunStateChangeDecision(false);

        if (ActiveRunId is not { } activeRunId || !message.RunId.IsValid || message.RunId != activeRunId)
            return new RunStateChangeDecision(false);

        if (message.Snapshot is not null && message.Snapshot.RunId != activeRunId)
            return new RunStateChangeDecision(false);

        if (message.StateRevision < 0)
            return new RunStateChangeDecision(false);

        if (LastHeaderRevision is { } prev && message.StateRevision <= prev)
            return new RunStateChangeDecision(false);

        LastHeaderRevision = message.StateRevision;
        return new RunStateChangeDecision(true, message.StateRevision);
    }

    public DungeonSnapshotDecision ProcessDungeonSnapshotReady(long sessionToken, DungeonSnapshotReadyEvent? message)
    {
        if (!IsCurrentActiveSession(sessionToken) || message is null || !message.RequestId.IsValid)
            return new DungeonSnapshotDecision(DungeonSnapshotReceptionKind.Ignored);

        if (ActiveRunId is not { } activeRunId)
            return new DungeonSnapshotDecision(DungeonSnapshotReceptionKind.Ignored);

        if (message.Snapshot is { } nonNullSnap)
        {
            // 非空快照必须具备明确且匹配的 RunId，禁止以 null RunId 绕过单局隔离。
            if (message.RunId is not { } eventRunId || !eventRunId.IsValid || eventRunId != activeRunId || nonNullSnap.RunId != activeRunId)
                return new DungeonSnapshotDecision(DungeonSnapshotReceptionKind.Ignored);
            if (message.StateRevision < 0)
                return new DungeonSnapshotDecision(DungeonSnapshotReceptionKind.Ignored);
        }
        else if (message.RunId is { } eventRunId && (!eventRunId.IsValid || eventRunId != activeRunId))
        {
            return new DungeonSnapshotDecision(DungeonSnapshotReceptionKind.Ignored);
        }

        var matchedEnter = PendingEnterDungeonRequestId is { } enterReq && message.RequestId == enterReq;
        var matchedSnapshot = PendingDungeonSnapshotRequestId is { } snapReq && message.RequestId == snapReq;
        if (!matchedEnter && !matchedSnapshot)
            return new DungeonSnapshotDecision(DungeonSnapshotReceptionKind.Ignored);

        if (matchedEnter)
            PendingEnterDungeonRequestId = null;
        if (matchedSnapshot)
            PendingDungeonSnapshotRequestId = null;

        if (message.Snapshot is null)
        {
            // 匹配 null Snapshot 只能结束对应请求并提示诊断，不能清空现有有效投影或推进内容版本。
            return new DungeonSnapshotDecision(
                DungeonSnapshotReceptionKind.MissingSnapshotDiagnostic,
                PreviousSnapshot: CurrentSnapshot,
                Snapshot: null,
                ClearedEnterRequest: matchedEnter,
                ClearedSnapshotRequest: matchedSnapshot);
        }

        var isNewerContent = !HasProjectedContent || message.StateRevision > LastProjectedContentRevision!.Value;
        if (!isNewerContent)
        {
            return new DungeonSnapshotDecision(
                DungeonSnapshotReceptionKind.CompletedStaleContent,
                PreviousSnapshot: CurrentSnapshot,
                Snapshot: message.Snapshot,
                ClearedEnterRequest: matchedEnter,
                ClearedSnapshotRequest: matchedSnapshot);
        }

        var previous = CurrentSnapshot;
        LastProjectedContentRevision = message.StateRevision;
        CurrentSnapshot = message.Snapshot;
        return new DungeonSnapshotDecision(
            DungeonSnapshotReceptionKind.ApplyProjection,
            PreviousSnapshot: previous,
            Snapshot: message.Snapshot,
            ClearedEnterRequest: matchedEnter,
            ClearedSnapshotRequest: matchedSnapshot);
    }

    public DungeonStateUpdateDecision ProcessDungeonStateUpdated(long sessionToken, DungeonStateUpdatedEvent? message)
    {
        if (!IsCurrentActiveSession(sessionToken) || message is null)
            return new DungeonStateUpdateDecision(DungeonStateUpdateReceptionKind.Ignored);

        if (ActiveRunId is not { } activeRunId)
            return new DungeonStateUpdateDecision(DungeonStateUpdateReceptionKind.Ignored);

        if (!message.RunId.IsValid || message.RunId != activeRunId)
            return new DungeonStateUpdateDecision(DungeonStateUpdateReceptionKind.Ignored);

        if (message.Snapshot is null || message.Snapshot.RunId != activeRunId)
            return new DungeonStateUpdateDecision(DungeonStateUpdateReceptionKind.Ignored);

        if (!message.RequestId.IsValid || message.StateRevision < 0)
            return new DungeonStateUpdateDecision(DungeonStateUpdateReceptionKind.Ignored);

        // 匹配请求的结束处理与“是否应用内容”解耦：旧版本响应仍可结束自身请求，且不误清其他 in-flight 请求。
        var clearedIntent = PendingIntentRequestId is { } intentReq && message.RequestId == intentReq;
        if (clearedIntent)
            PendingIntentRequestId = null;

        var unconsumedFeedback = ExtractUnconsumedFeedback(
            message.RunId,
            message.RequestId,
            message.StateRevision,
            message.Snapshot.Feedback);

        var isNewerContent = !HasProjectedContent || message.StateRevision > LastProjectedContentRevision!.Value;
        if (isNewerContent)
        {
            var previous = CurrentSnapshot;
            LastProjectedContentRevision = message.StateRevision;
            CurrentSnapshot = message.Snapshot;
            return new DungeonStateUpdateDecision(
                DungeonStateUpdateReceptionKind.ApplyProjection,
                PreviousSnapshot: previous,
                Snapshot: message.Snapshot,
                UnconsumedFeedback: unconsumedFeedback,
                ClearedInFlightIntent: clearedIntent);
        }

        if (!unconsumedFeedback.IsDefaultOrEmpty)
        {
            return new DungeonStateUpdateDecision(
                DungeonStateUpdateReceptionKind.ConsumeFeedbackOnly,
                PreviousSnapshot: CurrentSnapshot,
                Snapshot: message.Snapshot,
                UnconsumedFeedback: unconsumedFeedback,
                ClearedInFlightIntent: clearedIntent);
        }

        return new DungeonStateUpdateDecision(
            DungeonStateUpdateReceptionKind.CompletedOrNoOp,
            PreviousSnapshot: CurrentSnapshot,
            Snapshot: message.Snapshot,
            UnconsumedFeedback: ImmutableArray<DungeonFeedbackEvent>.Empty,
            ClearedInFlightIntent: clearedIntent);
    }

    public RunSaveDecision ProcessRunSaveCompleted(
        long sessionToken,
        RunSaveCompletedEvent? message,
        Func<RequestId>? requestIdFactory = null)
    {
        if (!IsCurrentActiveSession(sessionToken) || message is null || !message.RequestId.IsValid)
            return new RunSaveDecision(RunSaveReceptionKind.Ignored);

        if (ActiveRunId is not { } activeRunId)
            return new RunSaveDecision(RunSaveReceptionKind.Ignored);

        if (message.RunId is { } eventRunId && (!eventRunId.IsValid || eventRunId != activeRunId))
            return new RunSaveDecision(RunSaveReceptionKind.Ignored);

        if (message.Success && message.RunId != activeRunId)
            return new RunSaveDecision(RunSaveReceptionKind.Ignored);

        if (PendingSuspendAfterSaveRequestId is { } suspendSaveReq && message.RequestId == suspendSaveReq)
        {
            PendingSuspendAfterSaveRequestId = null;
            if (message.Success)
            {
                var suspendReq = (requestIdFactory ?? RequestId.NewId)();
                PendingSuspendRunRequestId = suspendReq;
                return new RunSaveDecision(RunSaveReceptionKind.SuspendAfterSaveSucceeded, suspendReq, activeRunId);
            }

            return new RunSaveDecision(RunSaveReceptionKind.SuspendAfterSaveFailed, RunId: activeRunId);
        }

        if (PendingSaveRequestId is { } manualSaveReq && message.RequestId == manualSaveReq)
        {
            PendingSaveRequestId = null;
            return new RunSaveDecision(RunSaveReceptionKind.ManualSaveCompleted, RunId: activeRunId);
        }

        return new RunSaveDecision(RunSaveReceptionKind.Ignored);
    }

    public RunRequestResultDecision ProcessRunRequestResult(long sessionToken, RunRequestResultEvent? message)
    {
        if (!IsCurrentActiveSession(sessionToken) || message is null || !message.RequestId.IsValid)
            return new RunRequestResultDecision(RunRequestResultReceptionKind.Ignored);

        if (PendingRunSnapshotRequestId is { } runSnapReq && message.RequestId == runSnapReq)
        {
            if (message.Status != RunRequestStatus.Accepted)
            {
                PendingRunSnapshotRequestId = null;
                return new RunRequestResultDecision(
                    RunRequestResultReceptionKind.RunSnapshotFailed,
                    message.ReasonCode,
                    message.DiagnosticMessage);
            }

            return new RunRequestResultDecision(RunRequestResultReceptionKind.Ignored);
        }

        if (ActiveRunId is not { } activeRunId)
            return new RunRequestResultDecision(RunRequestResultReceptionKind.Ignored);

        if (message.RunId is { } eventRunId && (!eventRunId.IsValid || eventRunId != activeRunId))
            return new RunRequestResultDecision(RunRequestResultReceptionKind.Ignored);

        if (PendingSuspendRunRequestId is { } suspendReq && message.RequestId == suspendReq)
        {
            // SuspendRunToMenu 成功时将 RunModel 重置回 NoRun，生产事件携带 RunId=null，严格凭本会话待处理 RequestId 匹配。
            PendingSuspendRunRequestId = null;
            return new RunRequestResultDecision(
                message.Status == RunRequestStatus.Accepted
                    ? RunRequestResultReceptionKind.SuspendAccepted
                    : RunRequestResultReceptionKind.SuspendRejected,
                message.ReasonCode,
                message.DiagnosticMessage);
        }

        if (message.Status == RunRequestStatus.Accepted && message.RunId != activeRunId)
            return new RunRequestResultDecision(RunRequestResultReceptionKind.Ignored);

        if (PendingEndRunRequestId is { } endReq && message.RequestId == endReq)
        {
            PendingEndRunRequestId = null;
            return new RunRequestResultDecision(
                message.Status == RunRequestStatus.Accepted
                    ? RunRequestResultReceptionKind.EndRunAccepted
                    : RunRequestResultReceptionKind.EndRunRejected,
                message.ReasonCode,
                message.DiagnosticMessage);
        }

        if (PendingIntentRequestId is { } intentReq && message.RequestId == intentReq)
        {
            if (message.Status != RunRequestStatus.Accepted)
            {
                PendingIntentRequestId = null;
                return new RunRequestResultDecision(
                    RunRequestResultReceptionKind.IntentRejected,
                    message.ReasonCode,
                    message.DiagnosticMessage);
            }

            return new RunRequestResultDecision(RunRequestResultReceptionKind.Ignored);
        }

        if (PendingEnterDungeonRequestId is { } enterReq && message.RequestId == enterReq)
        {
            if (message.Status != RunRequestStatus.Accepted)
            {
                PendingEnterDungeonRequestId = null;
                return new RunRequestResultDecision(
                    RunRequestResultReceptionKind.EnterDungeonFailed,
                    message.ReasonCode,
                    message.DiagnosticMessage);
            }

            return new RunRequestResultDecision(RunRequestResultReceptionKind.Ignored);
        }

        if (PendingDungeonSnapshotRequestId is { } snapReq && message.RequestId == snapReq)
        {
            if (message.Status != RunRequestStatus.Accepted)
            {
                PendingDungeonSnapshotRequestId = null;
                return new RunRequestResultDecision(
                    RunRequestResultReceptionKind.DungeonSnapshotFailed,
                    message.ReasonCode,
                    message.DiagnosticMessage);
            }

            return new RunRequestResultDecision(RunRequestResultReceptionKind.Ignored);
        }

        return new RunRequestResultDecision(RunRequestResultReceptionKind.Ignored);
    }

    private ImmutableArray<DungeonFeedbackEvent> ExtractUnconsumedFeedback(
        RunId runId,
        RequestId requestId,
        long stateRevision,
        ImmutableArray<DungeonFeedbackEvent> feedback)
    {
        if (feedback.IsDefaultOrEmpty)
            return ImmutableArray<DungeonFeedbackEvent>.Empty;

        ImmutableArray<DungeonFeedbackEvent>.Builder? builder = null;
        for (var i = 0; i < feedback.Length; i++)
        {
            var key = new DungeonFeedbackKey(runId, requestId, stateRevision, i);
            if (_consumedFeedbackKeys.Add(key))
            {
                builder ??= ImmutableArray.CreateBuilder<DungeonFeedbackEvent>(feedback.Length);
                builder.Add(feedback[i]);
            }
        }

        return builder is null ? ImmutableArray<DungeonFeedbackEvent>.Empty : builder.ToImmutable();
    }

    private void ResetSessionScopedState()
    {
        IsInitialized = false;
        PendingRunSnapshotRequestId = null;
        ResetRunScopedState(clearActiveRunId: true);
    }

    private void ResetRunScopedState(bool clearActiveRunId)
    {
        if (clearActiveRunId)
            ActiveRunId = null;

        LastHeaderRevision = null;
        LastProjectedContentRevision = null;
        CurrentSnapshot = null;
        PendingEnterDungeonRequestId = null;
        PendingDungeonSnapshotRequestId = null;
        PendingIntentRequestId = null;
        PendingSaveRequestId = null;
        PendingSuspendAfterSaveRequestId = null;
        PendingSuspendRunRequestId = null;
        PendingEndRunRequestId = null;
        _consumedFeedbackKeys.Clear();
    }
}
