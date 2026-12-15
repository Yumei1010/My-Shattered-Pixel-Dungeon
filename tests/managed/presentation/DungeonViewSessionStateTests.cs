using System.Collections.Immutable;
using System.Reflection;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.events;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.events;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.cqrs.run.events;
using MyShatteredPixelDungeon.scripts.cqrs.run.query.result;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.world;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.ui.spd;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.mechanics;
using Xunit;

namespace MyShatteredPixelDungeon.Tests.presentation;

public sealed class DungeonViewSessionStateTests
{
    [Fact]
    public void FV01_OutOfOrderAndDuplicateUpdates_KeepHighestRevisionAndNeverReplayFeedback()
    {
        var state = new DungeonViewSessionState();
        var runId = RunId.NewId();
        var token = InitializeActiveRun(state, runId, headerRevision: 3, out var initialSnapReq);

        var snap3 = CreateSnapshot(runId, turnCount: 1, heroCell: 10, feedback: []);
        var initDecision = state.ProcessDungeonSnapshotReady(
            token,
            new DungeonSnapshotReadyEvent(initialSnapReq, runId, 3, snap3));
        Assert.Equal(DungeonSnapshotReceptionKind.ApplyProjection, initDecision.Kind);
        Assert.Equal(3, state.LastProjectedContentRevision);

        // 先收版本 5（N），再收版本 4（N-1，且已被测试验证仅消费反馈一次），再重放版本 4 与版本 5。
        var req4 = RequestId.NewId();
        var req5 = RequestId.NewId();
        var fb4 = new DungeonFeedbackEvent(DungeonFeedbackKind.HeroAttackHit, 10, 11, Amount: 4, Label: "-4");
        var fb5 = new DungeonFeedbackEvent(DungeonFeedbackKind.HeroMoved, 10, 11);
        var snap4 = CreateSnapshot(runId, turnCount: 2, heroCell: 10, feedback: [fb4]);
        var snap5 = CreateSnapshot(runId, turnCount: 3, heroCell: 11, feedback: [fb5]);

        var d5 = state.ProcessDungeonStateUpdated(token, new DungeonStateUpdatedEvent(req5, runId, 5, snap5));
        Assert.Equal(DungeonStateUpdateReceptionKind.ApplyProjection, d5.Kind);
        Assert.Equal(5, state.LastProjectedContentRevision);
        Assert.Equal(3, state.CurrentSnapshot!.TurnCount);
        Assert.Equal(fb5, Assert.Single(d5.UnconsumedFeedback));

        // 到达更旧版本 4：不能覆盖内容 5，但未消费的有效反馈只消费一次。
        var d4First = state.ProcessDungeonStateUpdated(token, new DungeonStateUpdatedEvent(req4, runId, 4, snap4));
        Assert.Equal(DungeonStateUpdateReceptionKind.ConsumeFeedbackOnly, d4First.Kind);
        Assert.Equal(5, state.LastProjectedContentRevision);
        Assert.Equal(3, state.CurrentSnapshot!.TurnCount);
        Assert.Equal(11, state.CurrentSnapshot.Hero.Cell);
        Assert.Equal(fb4, Assert.Single(d4First.UnconsumedFeedback));

        // 重复到达旧版本 4：既不回退投影也不重复反馈。
        var d4Dup = state.ProcessDungeonStateUpdated(token, new DungeonStateUpdatedEvent(req4, runId, 4, snap4));
        Assert.Equal(DungeonStateUpdateReceptionKind.CompletedOrNoOp, d4Dup.Kind);
        Assert.Empty(d4Dup.UnconsumedFeedback);
        Assert.Equal(5, state.LastProjectedContentRevision);

        // 重复到达当前版本 5（N→N-1→N）：不重复应用投影，不重复播放反馈。
        var d5Dup = state.ProcessDungeonStateUpdated(token, new DungeonStateUpdatedEvent(req5, runId, 5, snap5));
        Assert.Equal(DungeonStateUpdateReceptionKind.CompletedOrNoOp, d5Dup.Kind);
        Assert.Empty(d5Dup.UnconsumedFeedback);
        Assert.Equal(5, state.LastProjectedContentRevision);
        Assert.Equal(3, state.CurrentSnapshot!.TurnCount);
    }

    [Fact]
    public void FV02_HeaderRevisionN_ArrivingBeforeFirstContentN_StillDisplaysInitialFrame()
    {
        var state = new DungeonViewSessionState();
        var runId = RunId.NewId();
        var token = InitializeActiveRun(state, runId, headerRevision: 7, out var dungeonSnapReq);

        // RunSnapshot 已使状态头版本到达 7，RunStateChanged 甚至继续推高状态头到 8，内容版本仍未建立。
        Assert.Equal(7, state.LastHeaderRevision);
        Assert.Null(state.LastProjectedContentRevision);
        Assert.False(state.HasProjectedContent);

        var headerChange = state.ProcessRunStateChanged(token, CreateRunStateChanged(runId, previousRevision: 7, stateRevision: 8));
        Assert.True(headerChange.Accepted);
        Assert.Equal(8, state.LastHeaderRevision);
        Assert.Null(state.LastProjectedContentRevision);

        // 首次地牢内容以 revision 7 到达，不能因状态头已 >= 7 而丢首帧。
        var snap7 = CreateSnapshot(runId, turnCount: 4, heroCell: 15, feedback: [new DungeonFeedbackEvent(DungeonFeedbackKind.HeroHealed, 15, 15, Amount: 5)]);
        var contentDecision = state.ProcessDungeonSnapshotReady(
            token,
            new DungeonSnapshotReadyEvent(dungeonSnapReq, runId, 7, snap7));

        Assert.Equal(DungeonSnapshotReceptionKind.ApplyProjection, contentDecision.Kind);
        Assert.Null(contentDecision.PreviousSnapshot);
        Assert.Same(snap7, contentDecision.Snapshot);
        Assert.Equal(8, state.LastHeaderRevision);
        Assert.Equal(7, state.LastProjectedContentRevision);
        Assert.True(state.HasProjectedContent);
        Assert.Equal(0, state.ConsumedFeedbackKeyCount);
    }

    [Fact]
    public void FV02_RunStateChangedAtRevisionN_BeforeMatchingDungeonStateUpdateN_DoesNotBlockUpdate()
    {
        var state = new DungeonViewSessionState();
        var runId = RunId.NewId();
        var token = InitializeActiveRun(state, runId, headerRevision: 2, out var snapReq);

        var snap2 = CreateSnapshot(runId, turnCount: 0, heroCell: 5, feedback: []);
        Assert.Equal(
            DungeonSnapshotReceptionKind.ApplyProjection,
            state.ProcessDungeonSnapshotReady(token, new DungeonSnapshotReadyEvent(snapReq, runId, 2, snap2)).Kind);

        // 模拟生产顺序：RunStateChanged(rev=3) 先到，随后 DungeonStateUpdated(rev=3) 到。
        var headerResult = state.ProcessRunStateChanged(token, CreateRunStateChanged(runId, previousRevision: 2, stateRevision: 3));
        Assert.True(headerResult.Accepted);
        Assert.Equal(3, state.LastHeaderRevision);
        Assert.Equal(2, state.LastProjectedContentRevision);

        var snap3 = CreateSnapshot(runId, turnCount: 1, heroCell: 6, feedback: [new DungeonFeedbackEvent(DungeonFeedbackKind.HeroMoved, 5, 6)]);
        var updateResult = state.ProcessDungeonStateUpdated(token, new DungeonStateUpdatedEvent(RequestId.NewId(), runId, 3, snap3));
        Assert.Equal(DungeonStateUpdateReceptionKind.ApplyProjection, updateResult.Kind);
        Assert.Equal(3, state.LastProjectedContentRevision);
        Assert.Single(updateResult.UnconsumedFeedback);
    }

    [Fact]
    public void FV03_MismatchedRequestId_IsIgnoredWithoutClearingPending_AndNoPendingIgnoresStaleResponses()
    {
        var state = new DungeonViewSessionState();
        var token = state.BeginSession();
        var runSnapReqA = RequestId.NewId();
        Assert.True(state.TryCompleteInitialization(token, runSnapReqA));

        var runId = RunId.NewId();
        var mismatchedRunReqB = RequestId.NewId();

        // 1. 当前待处理 RunSnapshot 请求为 A，响应 B 必须忽略且不清 A。
        var ignoredRunB = state.ProcessRunSnapshotReady(
            token,
            CreateRunSnapshotReady(mismatchedRunReqB, runId, RunLifecycle.Active, revision: 2));
        Assert.Equal(RunSnapshotReceptionKind.Ignored, ignoredRunB.Kind);
        Assert.Equal(runSnapReqA, state.PendingRunSnapshotRequestId);
        Assert.Null(state.ActiveRunId);

        // 无 active RunId 时拒绝无请求的地牢推送与状态头推送。
        var unsolicitedBeforeActive = state.ProcessDungeonStateUpdated(
            token,
            new DungeonStateUpdatedEvent(RequestId.NewId(), runId, 2, CreateSnapshot(runId, 1, 5, [])));
        Assert.Equal(DungeonStateUpdateReceptionKind.Ignored, unsolicitedBeforeActive.Kind);
        Assert.False(state.ProcessRunStateChanged(token, CreateRunStateChanged(runId, 1, 2)).Accepted);

        // 有效 A 正常完成并创建待处理地牢快照请求 D_A。
        var dungeonSnapReqA = RequestId.NewId();
        var acceptedRunA = state.ProcessRunSnapshotReady(
            token,
            CreateRunSnapshotReady(runSnapReqA, runId, RunLifecycle.Active, revision: 2),
            () => dungeonSnapReqA);
        Assert.Equal(RunSnapshotReceptionKind.RequestDungeonSnapshot, acceptedRunA.Kind);
        Assert.Null(state.PendingRunSnapshotRequestId);
        Assert.Equal(dungeonSnapReqA, state.PendingDungeonSnapshotRequestId);

        // 无 pending RunSnapshot 时，旧 RunSnapshot 响应不重新生效。
        var staleRunAfterClear = state.ProcessRunSnapshotReady(
            token,
            CreateRunSnapshotReady(runSnapReqA, RunId.NewId(), RunLifecycle.Starting, revision: 99));
        Assert.Equal(RunSnapshotReceptionKind.Ignored, staleRunAfterClear.Kind);
        Assert.Equal(runId, state.ActiveRunId);

        // 2. 当前待处理地牢快照请求为 D_A，响应 D_B 忽略且不清 D_A。
        var snap2 = CreateSnapshot(runId, turnCount: 1, heroCell: 9, feedback: []);
        var ignoredSnapB = state.ProcessDungeonSnapshotReady(
            token,
            new DungeonSnapshotReadyEvent(RequestId.NewId(), runId, 2, snap2));
        Assert.Equal(DungeonSnapshotReceptionKind.Ignored, ignoredSnapB.Kind);
        Assert.Equal(dungeonSnapReqA, state.PendingDungeonSnapshotRequestId);
        Assert.False(state.HasProjectedContent);

        // 非空快照使用 null RunId 不能绕过单局隔离，且不清 D_A。
        var nullRunBypass = state.ProcessDungeonSnapshotReady(
            token,
            new DungeonSnapshotReadyEvent(dungeonSnapReqA, null, 2, snap2));
        Assert.Equal(DungeonSnapshotReceptionKind.Ignored, nullRunBypass.Kind);
        Assert.Equal(dungeonSnapReqA, state.PendingDungeonSnapshotRequestId);

        // 有效 D_A 正常完成。
        var acceptedSnapA = state.ProcessDungeonSnapshotReady(
            token,
            new DungeonSnapshotReadyEvent(dungeonSnapReqA, runId, 2, snap2));
        Assert.Equal(DungeonSnapshotReceptionKind.ApplyProjection, acceptedSnapA.Kind);
        Assert.Null(state.PendingDungeonSnapshotRequestId);
        Assert.Equal(2, state.LastProjectedContentRevision);

        // 无 pending 地牢快照请求时，更高版本的旧响应也不得重新生效。
        var snap9 = CreateSnapshot(runId, turnCount: 9, heroCell: 12, feedback: []);
        var staleSnapAfterClear = state.ProcessDungeonSnapshotReady(
            token,
            new DungeonSnapshotReadyEvent(dungeonSnapReqA, runId, 9, snap9));
        Assert.Equal(DungeonSnapshotReceptionKind.Ignored, staleSnapAfterClear.Kind);
        Assert.Equal(2, state.LastProjectedContentRevision);
        Assert.Same(snap2, state.CurrentSnapshot);
    }

    [Fact]
    public void FV03_NullSnapshotMatchingRequest_ClearsOnlyMatchedRequestWithoutWipingProjectionOrAdvancingRevision()
    {
        var state = new DungeonViewSessionState();
        var runId = RunId.NewId();
        var token = InitializeActiveRun(state, runId, headerRevision: 4, out var snapReq1);

        var snap4 = CreateSnapshot(runId, turnCount: 2, heroCell: 8, feedback: []);
        Assert.Equal(
            DungeonSnapshotReceptionKind.ApplyProjection,
            state.ProcessDungeonSnapshotReady(token, new DungeonSnapshotReadyEvent(snapReq1, runId, 4, snap4)).Kind);

        var intentReq = RequestId.NewId();
        Assert.True(state.TryBeginIntentRequest(intentReq));

        var refreshSnapReq = RequestId.NewId();
        Assert.True(state.TryBeginDungeonSnapshotRequest(refreshSnapReq));

        // 匹配 refreshSnapReq 但 Snapshot=null、且携带更高版本号 99：只能结束 refreshSnapReq 并提示诊断，不能清空现有投影或推进版本，也不能误清 intentReq。
        var nullSnapDecision = state.ProcessDungeonSnapshotReady(
            token,
            new DungeonSnapshotReadyEvent(refreshSnapReq, runId, 99, null));

        Assert.Equal(DungeonSnapshotReceptionKind.MissingSnapshotDiagnostic, nullSnapDecision.Kind);
        Assert.True(nullSnapDecision.ClearedSnapshotRequest);
        Assert.Null(state.PendingDungeonSnapshotRequestId);
        Assert.Equal(intentReq, state.PendingIntentRequestId);
        Assert.Same(snap4, state.CurrentSnapshot);
        Assert.Equal(4, state.LastProjectedContentRevision);
        Assert.Equal(4, state.LastHeaderRevision);
    }

    [Fact]
    public void FV04_SessionExitReentryAndDelayedInitialization_RejectStaleTokenCallbacks()
    {
        var state = new DungeonViewSessionState();

        // 会话 1：发起异步初始化（尚未完成 TryCompleteInitialization）。
        var token1 = state.BeginSession();
        Assert.Equal(1, token1);
        Assert.True(state.IsSessionActive);
        Assert.False(state.IsInitialized);

        // 退出并重入产生会话 2。
        state.InvalidateSession();
        Assert.False(state.IsSessionActive);
        Assert.False(state.TryCompleteInitialization(token1, RequestId.NewId()));

        var token2 = state.BeginSession();
        Assert.Equal(2, token2);

        // 会话 1 的延迟初始化在会话 2 活跃期间醒来，必须被令牌拒绝。
        var staleInitReq = RequestId.NewId();
        Assert.False(state.TryCompleteInitialization(token1, staleInitReq));
        Assert.False(state.IsInitialized);
        Assert.Null(state.PendingRunSnapshotRequestId);

        // 会话 2 正常初始化并激活单局。
        var runId = RunId.NewId();
        var runSnapReq2 = RequestId.NewId();
        Assert.True(state.TryCompleteInitialization(token2, runSnapReq2));
        var snapReq2 = RequestId.NewId();
        var runDecision = state.ProcessRunSnapshotReady(
            token2,
            CreateRunSnapshotReady(runSnapReq2, runId, RunLifecycle.Active, revision: 2),
            () => snapReq2);
        Assert.Equal(RunSnapshotReceptionKind.RequestDungeonSnapshot, runDecision.Kind);

        var snap2 = CreateSnapshot(runId, turnCount: 1, heroCell: 7, feedback: []);
        Assert.Equal(
            DungeonSnapshotReceptionKind.ApplyProjection,
            state.ProcessDungeonSnapshotReady(token2, new DungeonSnapshotReadyEvent(snapReq2, runId, 2, snap2)).Kind);

        var intentReq2 = RequestId.NewId();
        Assert.True(state.TryBeginIntentRequest(intentReq2));

        // 携带旧令牌 token1 的所有回调均不得更新会话 2、不得清会话 2 请求、不得消费反馈。
        var snap3 = CreateSnapshot(runId, turnCount: 2, heroCell: 8, feedback: [new DungeonFeedbackEvent(DungeonFeedbackKind.HeroMoved, 7, 8)]);
        Assert.Equal(
            DungeonStateUpdateReceptionKind.Ignored,
            state.ProcessDungeonStateUpdated(token1, new DungeonStateUpdatedEvent(intentReq2, runId, 3, snap3)).Kind);
        Assert.Equal(
            RunRequestResultReceptionKind.Ignored,
            state.ProcessRunRequestResult(token1, CreateRequestResult(runId, intentReq2, RunRequestStatus.Rejected, 3)).Kind);
        Assert.False(state.ProcessRunStateChanged(token1, CreateRunStateChanged(runId, 2, 10)).Accepted);

        Assert.Equal(intentReq2, state.PendingIntentRequestId);
        Assert.Equal(2, state.LastProjectedContentRevision);
        Assert.Equal(2, state.LastHeaderRevision);
        Assert.Equal(0, state.ConsumedFeedbackKeyCount);

        // 页面退出后清除所有 pending 与去重状态。
        state.InvalidateSession();
        Assert.Null(state.ActiveRunId);
        Assert.Null(state.PendingIntentRequestId);
        Assert.Null(state.CurrentSnapshot);
        Assert.Null(state.LastHeaderRevision);
        Assert.Null(state.LastProjectedContentRevision);
        Assert.Equal(0, state.ConsumedFeedbackKeyCount);
    }

    [Fact]
    public void FV04_NewRunIdActivation_ResetsMaxRevisionAndIsolatesPreviousRunEvents()
    {
        var state = new DungeonViewSessionState();
        var run1 = RunId.NewId();
        var token = InitializeActiveRun(state, run1, headerRevision: 20, out var snapReq1);

        var snapRun1 = CreateSnapshot(run1, turnCount: 15, heroCell: 12, feedback: []);
        Assert.Equal(
            DungeonSnapshotReceptionKind.ApplyProjection,
            state.ProcessDungeonSnapshotReady(token, new DungeonSnapshotReadyEvent(snapReq1, run1, 20, snapRun1)).Kind);
        Assert.Equal(20, state.LastProjectedContentRevision);

        // 同一页面会话重新请求 RunSnapshot 并切换到新单局 run2（低版本号 2）。
        var reqSwitch = RequestId.NewId();
        Assert.True(state.TryBeginRunSnapshotRequest(reqSwitch));
        var run2 = RunId.NewId();
        var snapReq2 = RequestId.NewId();
        var switchDecision = state.ProcessRunSnapshotReady(
            token,
            CreateRunSnapshotReady(reqSwitch, run2, RunLifecycle.Active, revision: 2),
            () => snapReq2);
        Assert.Equal(RunSnapshotReceptionKind.RequestDungeonSnapshot, switchDecision.Kind);
        Assert.True(switchDecision.SwitchedRun);
        Assert.Equal(run2, state.ActiveRunId);
        Assert.Equal(2, state.LastHeaderRevision);
        Assert.Null(state.LastProjectedContentRevision);

        // run2 的低版本 2 首帧不得被 run1 的最大版本 20 挡掉。
        var snapRun2 = CreateSnapshot(run2, turnCount: 0, heroCell: 4, feedback: []);
        Assert.Equal(
            DungeonSnapshotReceptionKind.ApplyProjection,
            state.ProcessDungeonSnapshotReady(token, new DungeonSnapshotReadyEvent(snapReq2, run2, 2, snapRun2)).Kind);
        Assert.Equal(2, state.LastProjectedContentRevision);

        var intentRun2 = RequestId.NewId();
        Assert.True(state.TryBeginIntentRequest(intentRun2));

        // 来自 run1 的高版本推送 / 结果 / 保存事件必须全部忽略，不能覆盖 run2、不能清 run2 请求、不能消费反馈。
        var snapRun1Later = CreateSnapshot(run1, turnCount: 25, heroCell: 18, feedback: [new DungeonFeedbackEvent(DungeonFeedbackKind.HeroAttackHit, 12, 13, 9)]);
        Assert.Equal(
            DungeonStateUpdateReceptionKind.Ignored,
            state.ProcessDungeonStateUpdated(token, new DungeonStateUpdatedEvent(intentRun2, run1, 25, snapRun1Later)).Kind);
        Assert.Equal(
            RunRequestResultReceptionKind.Ignored,
            state.ProcessRunRequestResult(token, CreateRequestResult(run1, intentRun2, RunRequestStatus.Rejected, 25)).Kind);
        Assert.False(state.ProcessRunStateChanged(token, CreateRunStateChanged(run1, 20, 25)).Accepted);

        Assert.Equal(intentRun2, state.PendingIntentRequestId);
        Assert.Equal(2, state.LastProjectedContentRevision);
        Assert.Equal(2, state.LastHeaderRevision);
        Assert.Equal(0, state.ConsumedFeedbackKeyCount);
        Assert.Same(snapRun2, state.CurrentSnapshot);
    }

    [Fact]
    public void FV05_StaleResponses_CompleteOwnMatchingRequestsWithoutRegressingOrClearingOtherRequests()
    {
        var state = new DungeonViewSessionState();
        var runId = RunId.NewId();
        var token = InitializeActiveRun(state, runId, headerRevision: 5, out var snapReq1);

        var snap5 = CreateSnapshot(runId, turnCount: 5, heroCell: 20, feedback: []);
        Assert.Equal(
            DungeonSnapshotReceptionKind.ApplyProjection,
            state.ProcessDungeonSnapshotReady(token, new DungeonSnapshotReadyEvent(snapReq1, runId, 5, snap5)).Kind);

        // 同时挂起一个意图请求 intentA 与一个快照查询请求 snapRefreshB。
        var intentA = RequestId.NewId();
        var snapRefreshB = RequestId.NewId();
        Assert.True(state.TryBeginIntentRequest(intentA));
        Assert.True(state.TryBeginDungeonSnapshotRequest(snapRefreshB));

        // 1. 旧版本（rev 4 < 5）的 DungeonSnapshotReadyEvent 匹配 snapRefreshB：
        // 结束 snapRefreshB，保留 intentA，不回退内容 5，不消费历史反馈。
        var snap4WithFb = CreateSnapshot(runId, turnCount: 4, heroCell: 19, feedback: [new DungeonFeedbackEvent(DungeonFeedbackKind.SecretFound, 19, 20)]);
        var staleSnapDecision = state.ProcessDungeonSnapshotReady(
            token,
            new DungeonSnapshotReadyEvent(snapRefreshB, runId, 4, snap4WithFb));
        Assert.Equal(DungeonSnapshotReceptionKind.CompletedStaleContent, staleSnapDecision.Kind);
        Assert.True(staleSnapDecision.ClearedSnapshotRequest);
        Assert.Null(state.PendingDungeonSnapshotRequestId);
        Assert.Equal(intentA, state.PendingIntentRequestId);
        Assert.Equal(5, state.LastProjectedContentRevision);
        Assert.Equal(0, state.ConsumedFeedbackKeyCount);

        // 2. 旧版本（rev 4 < 5）的 DungeonStateUpdatedEvent 匹配 intentA 且含未消费反馈：
        // 结束 intentA，不回退内容 5，并消费该未消费反馈一次。
        var fb = new DungeonFeedbackEvent(DungeonFeedbackKind.HeroSurpriseHit, 19, 20, Amount: 6, Label: "突袭 -6!");
        var staleUpdateSnap = CreateSnapshot(runId, turnCount: 4, heroCell: 19, feedback: [fb]);
        var staleUpdateDecision = state.ProcessDungeonStateUpdated(
            token,
            new DungeonStateUpdatedEvent(intentA, runId, 4, staleUpdateSnap));
        Assert.Equal(DungeonStateUpdateReceptionKind.ConsumeFeedbackOnly, staleUpdateDecision.Kind);
        Assert.True(staleUpdateDecision.ClearedInFlightIntent);
        Assert.Null(state.PendingIntentRequestId);
        Assert.Equal(5, state.LastProjectedContentRevision);
        Assert.Same(snap5, state.CurrentSnapshot);
        Assert.Equal(fb, Assert.Single(staleUpdateDecision.UnconsumedFeedback));

        // 再次到达同一旧更新事件：反馈不再重复。
        var dupStaleUpdate = state.ProcessDungeonStateUpdated(
            token,
            new DungeonStateUpdatedEvent(intentA, runId, 4, staleUpdateSnap));
        Assert.Equal(DungeonStateUpdateReceptionKind.CompletedOrNoOp, dupStaleUpdate.Kind);
        Assert.Empty(dupStaleUpdate.UnconsumedFeedback);
    }

    [Fact]
    public void FV05_MultiItemFeedbackDeduplicationKey_TracksEachIndexOnceAndClearsOnExit()
    {
        var state = new DungeonViewSessionState();
        var runId = RunId.NewId();
        var token1 = InitializeActiveRun(state, runId, headerRevision: 3, out var snapReq1);
        Assert.Equal(
            DungeonSnapshotReceptionKind.ApplyProjection,
            state.ProcessDungeonSnapshotReady(token1, new DungeonSnapshotReadyEvent(snapReq1, runId, 3, CreateSnapshot(runId, 1, 5, []))).Kind);

        var fb0 = new DungeonFeedbackEvent(DungeonFeedbackKind.HeroMoved, 5, 6);
        var fb1 = new DungeonFeedbackEvent(DungeonFeedbackKind.HeroAttackHit, 6, 7, Amount: 5, Label: "-5");
        var reqA = RequestId.NewId();
        var snap4 = CreateSnapshot(runId, turnCount: 2, heroCell: 6, feedback: [fb0, fb1]);

        var first = state.ProcessDungeonStateUpdated(token1, new DungeonStateUpdatedEvent(reqA, runId, 4, snap4));
        Assert.Equal(DungeonStateUpdateReceptionKind.ApplyProjection, first.Kind);
        Assert.Equal([fb0, fb1], first.UnconsumedFeedback.AsEnumerable());
        Assert.Equal(2, state.ConsumedFeedbackKeyCount);

        // 同 RequestId/StateRevision 重复到达：全部去重。
        var duplicate = state.ProcessDungeonStateUpdated(token1, new DungeonStateUpdatedEvent(reqA, runId, 4, snap4));
        Assert.Equal(DungeonStateUpdateReceptionKind.CompletedOrNoOp, duplicate.Kind);
        Assert.Empty(duplicate.UnconsumedFeedback);

        // 相同 StateRevision 但不同 RequestId 的另一笔未消费反馈：不重绘内容，但该笔反馈消费一次。
        var reqB = RequestId.NewId();
        var fbOther = new DungeonFeedbackEvent(DungeonFeedbackKind.TrapTriggered, 6, 6, Label: "触发陷阱!");
        var snap4Other = CreateSnapshot(runId, turnCount: 2, heroCell: 6, feedback: [fbOther]);
        var otherUpdate = state.ProcessDungeonStateUpdated(token1, new DungeonStateUpdatedEvent(reqB, runId, 4, snap4Other));
        Assert.Equal(DungeonStateUpdateReceptionKind.ConsumeFeedbackOnly, otherUpdate.Kind);
        Assert.Equal(fbOther, Assert.Single(otherUpdate.UnconsumedFeedback));
        Assert.Equal(3, state.ConsumedFeedbackKeyCount);

        // 退出并开启新会话后，旧去重表已清空。
        state.InvalidateSession();
        Assert.Equal(0, state.ConsumedFeedbackKeyCount);
    }

    [Fact]
    public void NonPlayableLifecycle_DoesNotEstablishActiveRunIdOrAcceptUnsolicitedPushes()
    {
        var state = new DungeonViewSessionState();
        var token = state.BeginSession();
        var runSnapReq = RequestId.NewId();
        Assert.True(state.TryCompleteInitialization(token, runSnapReq));

        var endedRunId = RunId.NewId();
        var decision = state.ProcessRunSnapshotReady(
            token,
            CreateRunSnapshotReady(runSnapReq, endedRunId, RunLifecycle.Ended, revision: 9));

        Assert.Equal(RunSnapshotReceptionKind.NonPlayableLifecycle, decision.Kind);
        Assert.Null(state.ActiveRunId);
        Assert.Null(state.LastHeaderRevision);
        Assert.Null(state.LastProjectedContentRevision);

        var snap = CreateSnapshot(endedRunId, turnCount: 9, heroCell: 10, feedback: [new DungeonFeedbackEvent(DungeonFeedbackKind.HeroDied, 10, 10)]);
        Assert.Equal(
            DungeonStateUpdateReceptionKind.Ignored,
            state.ProcessDungeonStateUpdated(token, new DungeonStateUpdatedEvent(RequestId.NewId(), endedRunId, 10, snap)).Kind);
        Assert.False(state.ProcessRunStateChanged(token, CreateRunStateChanged(endedRunId, 9, 10)).Accepted);
        Assert.Equal(0, state.ConsumedFeedbackKeyCount);
    }

    [Fact]
    public void SaveAndRequestResultEvents_RespectRunIdRequestIdAndSessionIsolation()
    {
        var state = new DungeonViewSessionState();
        var runId = RunId.NewId();
        var token = InitializeActiveRun(state, runId, headerRevision: 3, out var snapReq);
        var snap3 = CreateSnapshot(runId, turnCount: 1, heroCell: 6, feedback: []);
        Assert.Equal(
            DungeonSnapshotReceptionKind.ApplyProjection,
            state.ProcessDungeonSnapshotReady(token, new DungeonSnapshotReadyEvent(snapReq, runId, 3, snap3)).Kind);

        var saveReq = RequestId.NewId();
        Assert.True(state.TryBeginSaveRequest(saveReq, suspendAfterSave: true, silent: false));

        // 成功保存但 RunId 为 null 或异局，不能触发挂起。
        Assert.Equal(
            RunSaveReceptionKind.Ignored,
            state.ProcessRunSaveCompleted(token, new RunSaveCompletedEvent(saveReq, null, "slot_1", true, SaveErrorCode.None, null, "")).Kind);
        Assert.Equal(
            RunSaveReceptionKind.Ignored,
            state.ProcessRunSaveCompleted(token, new RunSaveCompletedEvent(saveReq, RunId.NewId(), "slot_1", true, SaveErrorCode.None, null, "")).Kind);
        Assert.Equal(saveReq, state.PendingSuspendAfterSaveRequestId);

        // 匹配 RunId 与 RequestId 的保存成功推进到 PendingSuspendRunRequestId。
        var suspendReq = RequestId.NewId();
        var saveOk = state.ProcessRunSaveCompleted(
            token,
            new RunSaveCompletedEvent(saveReq, runId, "slot_1", true, SaveErrorCode.None, null, ""),
            () => suspendReq);
        Assert.Equal(RunSaveReceptionKind.SuspendAfterSaveSucceeded, saveOk.Kind);
        Assert.Equal(suspendReq, saveOk.SuspendRequestId);
        Assert.Null(state.PendingSuspendAfterSaveRequestId);
        Assert.Equal(suspendReq, state.PendingSuspendRunRequestId);

        // 异局或错误 RequestId 结果不得结束挂起请求；真实 SuspendRunToMenu 成功回包携带 RunId=null 且匹配 RequestId。
        Assert.Equal(
            RunRequestResultReceptionKind.Ignored,
            state.ProcessRunRequestResult(token, CreateRequestResult(RunId.NewId(), suspendReq, RunRequestStatus.Accepted, 4)).Kind);
        Assert.Equal(
            RunRequestResultReceptionKind.Ignored,
            state.ProcessRunRequestResult(token, CreateRequestResult(null, RequestId.NewId(), RunRequestStatus.Accepted, 0)).Kind);
        Assert.Equal(suspendReq, state.PendingSuspendRunRequestId);

        var suspendAccepted = state.ProcessRunRequestResult(
            token,
            CreateRequestResult(null, suspendReq, RunRequestStatus.Accepted, 0));
        Assert.Equal(RunRequestResultReceptionKind.SuspendAccepted, suspendAccepted.Kind);
        Assert.Null(state.PendingSuspendRunRequestId);

        // EndRun Accepted 仍要求明确的匹配 RunId，拒绝 null RunId。
        var endReq = RequestId.NewId();
        Assert.True(state.TryBeginEndRunRequest(endReq));
        Assert.Equal(
            RunRequestResultReceptionKind.Ignored,
            state.ProcessRunRequestResult(token, CreateRequestResult(null, endReq, RunRequestStatus.Accepted, 5)).Kind);
        Assert.Equal(endReq, state.PendingEndRunRequestId);
        Assert.Equal(
            RunRequestResultReceptionKind.EndRunAccepted,
            state.ProcessRunRequestResult(token, CreateRequestResult(runId, endReq, RunRequestStatus.Accepted, 5)).Kind);
        Assert.Null(state.PendingEndRunRequestId);
    }

    [Fact]
    public void ArchitectureGuard_DungeonViewSessionState_IsGodotFreeAndDoesNotAccessModelsOrSystems()
    {
        var type = typeof(DungeonViewSessionState);
        var referencedTypes = new HashSet<Type>();

        foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static))
            referencedTypes.Add(field.FieldType);
        foreach (var prop in type.GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static))
            referencedTypes.Add(prop.PropertyType);
        foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
        {
            referencedTypes.Add(method.ReturnType);
            foreach (var p in method.GetParameters())
                referencedTypes.Add(p.ParameterType);
        }

        foreach (var referenced in referencedTypes)
        {
            var fullName = referenced.FullName ?? referenced.Name;
            Assert.DoesNotContain("Godot.", fullName, StringComparison.Ordinal);
            Assert.DoesNotContain(".scripts.system.", fullName, StringComparison.Ordinal);
            Assert.DoesNotContain("DungeonModel", fullName, StringComparison.Ordinal);
            Assert.DoesNotContain("RunModel", fullName, StringComparison.Ordinal);
        }
    }

    private static long InitializeActiveRun(
        DungeonViewSessionState state,
        RunId runId,
        long headerRevision,
        out RequestId dungeonSnapshotRequestId)
    {
        var token = state.BeginSession();
        var runSnapReq = RequestId.NewId();
        Assert.True(state.TryCompleteInitialization(token, runSnapReq));

        var followUpReq = RequestId.NewId();
        var decision = state.ProcessRunSnapshotReady(
            token,
            CreateRunSnapshotReady(runSnapReq, runId, RunLifecycle.Active, headerRevision),
            () => followUpReq);
        Assert.Equal(RunSnapshotReceptionKind.RequestDungeonSnapshot, decision.Kind);
        dungeonSnapshotRequestId = followUpReq;
        return token;
    }

    private static RunSnapshotReadyEvent CreateRunSnapshotReady(
        RequestId requestId,
        RunId runId,
        RunLifecycle lifecycle,
        long revision)
    {
        var header = new RunSnapshotHeader
        {
            RunId = runId,
            StateRevision = revision,
            Lifecycle = lifecycle,
            CurrentFloorId = lifecycle == RunLifecycle.Active ? new FloorId(1, 0) : null,
            VisitedFloors = [new FloorId(1, 0)],
            RootSeed = 20260401L
        };
        return new RunSnapshotReadyEvent
        {
            RequestId = requestId,
            Result = RunSnapshotQueryResult.FromHeader(header)
        };
    }

    private static RunStateChangedEvent CreateRunStateChanged(RunId runId, long previousRevision, long stateRevision)
    {
        var header = new RunSnapshotHeader
        {
            RunId = runId,
            StateRevision = stateRevision,
            Lifecycle = RunLifecycle.Active,
            CurrentFloorId = new FloorId(1, 0),
            VisitedFloors = [new FloorId(1, 0)],
            RootSeed = 20260401L
        };
        return new RunStateChangedEvent
        {
            RunId = runId,
            RequestId = RequestId.NewId(),
            PreviousRevision = previousRevision,
            StateRevision = stateRevision,
            Snapshot = header
        };
    }

    private static RunRequestResultEvent CreateRequestResult(
        RunId? runId,
        RequestId requestId,
        RunRequestStatus status,
        long revision)
    {
        return new RunRequestResultEvent
        {
            RunId = runId,
            RequestId = requestId,
            Status = status,
            ReasonCode = status == RunRequestStatus.Accepted ? "none" : "rejected_test",
            StateRevision = revision
        };
    }

    private static DungeonViewSnapshot CreateSnapshot(
        RunId runId,
        int turnCount,
        int heroCell,
        ImmutableArray<DungeonFeedbackEvent> feedback)
    {
        var size = new GridSize(8, 8);
        var length = size.Length;
        var terrain = ImmutableArray.CreateRange(Enumerable.Repeat(TerrainType.Empty, length));
        var variance = ImmutableArray.CreateRange(Enumerable.Repeat((byte)0, length));
        var visible = ImmutableArray.CreateRange(Enumerable.Repeat(true, length));
        var visited = ImmutableArray.CreateRange(Enumerable.Repeat(true, length));

        var hero = new HeroSnapshot(
            ActorId: new ActorId(1),
            HeroClassId: "warrior",
            NameZh: "战士",
            Cell: heroCell,
            FacingLeft: false,
            Hp: 20,
            MaxHp: 20,
            Level: 1,
            Exp: 0,
            MaxExp: 10,
            Strength: 10,
            Gold: 0,
            ArmorTier: 1,
            WeaponNameZh: "破旧短剑",
            WeaponMin: 1,
            WeaponMax: 10,
            DewCharges: 0,
            MaxDewCharges: 20,
            HealingPotions: 0,
            Rations: 1,
            IsAlive: true,
            StrengthPotions: 0,
            UpgradeScrolls: 0,
            IdentifyScrolls: 0,
            WeaponStrReq: 10,
            WeaponReach: 1,
            ArmorNameZh: "布甲",
            ArmorDrMin: 0,
            ArmorDrMax: 2,
            ArmorStrReq: 10,
            EquippedWeapon: null,
            EquippedArmor: null,
            Backpack: [],
            BackpackCapacity: 20,
            HungerStatus: HungerStatus.Satisfied,
            HungerLevel: 0,
            HungerStarvingThreshold: 450,
            Buffs: [],
            MissileCount: 3,
            PrimaryMissileDefinitionId: null);

        return new DungeonViewSnapshot(
            RunId: runId,
            FloorId: new FloorId(1, 0),
            Depth: 1,
            FloorSeed: 20260401L,
            Size: size,
            EntranceCell: 1,
            ExitCell: 62,
            TurnCount: turnCount,
            IsGameOver: false,
            DeathCauseZh: null,
            Hero: hero,
            Terrain: terrain,
            TileVariance: variance,
            Visible: visible,
            Visited: visited,
            VisibleMobs: [],
            KnownItems: [],
            RecentLogs: ["测试日志"],
            Feedback: feedback);
    }
}
