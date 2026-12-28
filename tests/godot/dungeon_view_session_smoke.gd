extends SceneTree

const TITLE_SCENE_PATH := "res://scenes/ui/spd/title_page.tscn"
const DUNGEON_SCENE_PATH := "res://scenes/ui/spd/dungeon_page.tscn"
const PROBE_SCRIPT_PATH := "res://tools/verify/dungeon_view/DungeonViewSessionProbe.cs"
const START_MENU_PATH := "res://scenes/ui/menu/start_menu/start_menu.tscn"

var _scene_ids := {}
var _probe: Node = null
# 运行头、状态、结果，地牢快照与增量，单局存档和跨局进度。
const SESSION_HANDLERS := 8
var _smoke_save_dir: String = ""


func _initialize() -> void:
	_run.call_deferred()


func _run() -> void:
	_smoke_save_dir = ProjectSettings.globalize_path("res://artifacts/smoke-saves-view-session")
	_clear_directory(_smoke_save_dir)
	OS.set_environment("SPD_SAVE_DIR", _smoke_save_dir)
	preload("res://tests/godot/profile_fixture.gd").unlocked(_smoke_save_dir)

	var probe_script := load(PROBE_SCRIPT_PATH)
	if probe_script == null:
		_fail("Failed to load DungeonViewSessionProbe script.")
		return
	_probe = probe_script.new()
	_probe.name = "DungeonViewSessionProbe"
	root.add_child(_probe)

	if not await _wait_for_probe_capture():
		return

	# 首次切入前只记录 ID，不能由测试持有 PackedScene 来掩盖退场后的重新加载。
	for path in [TITLE_SCENE_PATH, START_MENU_PATH, DUNGEON_SCENE_PATH]:
		if not ResourceLoader.has_cached(path):
			_fail("Missing scene before first transition: " + path)
			return
		_scene_ids[path] = load(path).get_instance_id()
	print("Navigation scenes before first transition: ", _scene_ids)

	# Phase 0: 走真实桌面流程创建 Run 1，捕获真实不可变事件与带 feedback 的更新快照。
	var live_page := await _start_real_run("20260401")
	if live_page == null:
		return

	var run1_id := str(live_page.get("ActiveRunIdText"))
	var init_rev := int(live_page.get("LiveContentRevision"))
	if run1_id.is_empty() or init_rev <= 0:
		_fail("FV-02: Initial Run 1 DungeonPage missing ActiveRunId or valid LiveContentRevision.")
		return
	if int(live_page.get("LiveHeaderRevision")) < init_rev:
		_fail("FV-02: Expected LiveHeaderRevision >= LiveContentRevision (%d >= %d)." % [int(live_page.get("LiveHeaderRevision")), init_rev])
		return
	if int(live_page.get("FeedbackItemConsumedCount")) != 0:
		_fail("FV-05: Initial query snapshot must not replay feedback, got %d." % int(live_page.get("FeedbackItemConsumedCount")))
		return

	# 执行两步真实行动，获取两笔严格递增且带真实反馈的不可变 DungeonStateUpdatedEvent。
	if not await _step_hero_real(live_page, 1):
		return
	if not await _step_hero_real(live_page, 2):
		return

	var idx_prev := int(_probe.call("FindCapturedUpdateWithFeedback", run1_id, 0))
	var idx_latest := int(_probe.call("FindCapturedUpdateWithFeedback", run1_id, 1))
	if idx_prev < 0 or idx_latest < 0:
		_fail("Phase 0: Expected at least 2 real captured DungeonStateUpdatedEvent with feedback for run %s." % run1_id)
		return

	var info_prev: Dictionary = _probe.call("GetCapturedUpdateInfo", run1_id, idx_prev)
	var info_latest: Dictionary = _probe.call("GetCapturedUpdateInfo", run1_id, idx_latest)
	var rev_prev := int(info_prev["revision"])
	var rev_latest := int(info_latest["revision"])
	var turn_latest := int(info_latest["turn"])
	var fb_prev_len := int(info_prev["feedback_count"])
	var fb_latest_len := int(info_latest["feedback_count"])
	if rev_latest <= rev_prev or turn_latest <= int(info_prev["turn"]) or fb_prev_len <= 0 or fb_latest_len <= 0:
		_fail("Phase 0: Invalid captured update pair prev=%s latest=%s." % [str(info_prev), str(info_latest)])
		return

	# Phase 1A (FV-01 live page): 已消费过 N-1 与 N 的活跃页面重放 N-1 与 N，不得倒退也不得重播。
	var apply_before := int(live_page.get("SnapshotApplyCount"))
	var fb_before := int(live_page.get("FeedbackItemConsumedCount"))
	_probe.call("InjectCapturedUpdateExact", "FV-01-live-stale", run1_id, idx_prev, false)
	await _wait_frames(3)
	if not _assert_eq("FV-01 live stale rev", int(live_page.get("LiveContentRevision")), rev_latest):
		return
	if not _assert_eq("FV-01 live stale turn", int(live_page.get("LiveTurnCount")), turn_latest):
		return
	if not _assert_eq("FV-01 live stale canvas turn", int(live_page.get("CanvasSnapshotTurnCount")), turn_latest):
		return
	if not _assert_eq("FV-01 live stale apply count", int(live_page.get("SnapshotApplyCount")), apply_before):
		return
	if not _assert_eq("FV-01 live stale feedback count", int(live_page.get("FeedbackItemConsumedCount")), fb_before):
		return

	_probe.call("InjectCapturedUpdateExact", "FV-01-live-dup", run1_id, idx_latest, false)
	await _wait_frames(3)
	if not _assert_eq("FV-01 live dup apply count", int(live_page.get("SnapshotApplyCount")), apply_before):
		return
	if not _assert_eq("FV-01 live dup feedback count", int(live_page.get("FeedbackItemConsumedCount")), fb_before):
		return

	# Phase 1B (FV-02 + FV-01 + FV-05 on fresh session):
	if not await _verify_fv01_fv02_fv05_fresh_page(run1_id, idx_prev, idx_latest, info_prev, info_latest):
		return

	# Phase 2 (FV-03): RequestId 相关性、null RunId 拒绝、null Snapshot 保护与无 pending 拒绝。
	if not await _verify_fv03_request_isolation(run1_id, idx_latest, rev_latest, turn_latest):
		return

	# Phase 3 (FV-04): 已排队回调跨退场/重入、销毁换页、延迟初始化令牌保护、新 RunId 激活与无 active RunId 隔离。
	if not await _verify_fv04_lifecycle_and_new_run(live_page, run1_id, idx_latest, rev_latest):
		return

	for path in _scene_ids:
		if not ResourceLoader.has_cached(path) or load(path).get_instance_id() != _scene_ids[path]:
			_fail("Scene changed after second run: " + path)
			return
	print("INJECTION TRACE (%d events):\n%s" % [int(_probe.call("GetInjectionLogCount")), str(_probe.call("GetInjectionLogJoined"))])
	_cleanup_probe()
	await _wait_frames(2)
	_clear_directory(_smoke_save_dir)
	print("DUNGEON VIEW SESSION SMOKE PASS: FV-01, FV-02, FV-03, FV-04, FV-05 verified via real production subscriptions and deferred main-thread callbacks.")
	quit(0)


func _verify_fv01_fv02_fv05_fresh_page(
	run1_id: String,
	idx_prev: int,
	idx_latest: int,
	info_prev: Dictionary,
	info_latest: Dictionary
) -> bool:
	var rev_latest := int(info_latest["revision"])
	var turn_latest := int(info_latest["turn"])
	var fb_prev_len := int(info_prev["feedback_count"])
	var fb_latest_len := int(info_latest["feedback_count"])

	# FV-02: 新页挂载到已激活的 Run 1：RunSnapshotReady 先带入状态头版本 N，随后首次地牢内容 N 必须正常显示。
	var page := _instantiate_dungeon_page()
	root.add_child(page)
	if not await _wait_for_live_snapshot(page):
		return false
	if not _assert_eq("FV-02 resumed header rev", int(page.get("LiveHeaderRevision")), rev_latest):
		return false
	if not _assert_eq("FV-02 resumed content rev", int(page.get("LiveContentRevision")), rev_latest):
		return false
	if not _assert_eq("FV-02 resumed turn", int(page.get("LiveTurnCount")), turn_latest):
		return false
	if not _assert_eq("FV-05 resumed query feedback count", int(page.get("FeedbackItemConsumedCount")), 0):
		return false

	# FV-05: 显式查询快照即使携带带真实 feedback 的不可变快照，也不得补播历史反馈。
	var req_query := str(_probe.call("BeginDungeonSnapshotRequest", page))
	if req_query.is_empty():
		_fail("FV-05: Failed to begin deterministic dungeon snapshot request.")
		return false
	_probe.call("InjectCapturedDungeonSnapshot", "FV-05-query-no-replay", run1_id, idx_latest, "explicit", req_query, rev_latest + 1, false, false)
	await _wait_frames(3)
	if not _assert_eq("FV-05 query rev advanced", int(page.get("LiveContentRevision")), rev_latest + 1):
		return false
	if not _assert_eq("FV-05 query pending cleared", bool(page.get("HasPendingDungeonSnapshotRequest")), false):
		return false
	if not _assert_eq("FV-05 query still zero feedback", int(page.get("FeedbackItemConsumedCount")), 0):
		return false

	# FV-01 + FV-05: 在内容版本 N+3 上验证 N -> N-1 -> N：
	# 1) 到达 N+3（真实快照 latest）-> 应用并消费一次 feedback
	# 2) 到达 N+2（真实快照 prev，未消费反馈）-> 不回退内容，仅消费一次 feedback
	# 3) 再次到达 N+2 -> 反馈不再重复
	# 4) 再次到达 N+3 -> 不重应用也不重播反馈
	var rev_n := rev_latest + 3
	var rev_n_minus_1 := rev_latest + 2
	# P5-03-B：新投影使旧选格失效，即使两版中的物品和坐标相同。
	var entry := page.get_node("Interlevel") as Control
	var next := _find_button(entry, "Continue")
	if next and next.is_visible_in_tree():
		next.emit_signal("pressed")
	for frame in 180:
		if not entry.visible:
			break
		await process_frame
	var source := _find_button(page, "QuickSlotButton_1")
	var prompt := page.get_node("DungeonHud/ThrowPrompt") as Control
	source.emit_signal("pressed")
	if not _assert_eq("P5-03-B aim entered", page.get("IsAimingMode") and prompt.visible, true):
		return false
	var apply_before_n := int(page.get("SnapshotApplyCount"))
	var req_n := str(_probe.call("InjectCapturedUpdate", "FV-01-apply-N", run1_id, idx_latest, "new", "", rev_n, false))
	await _wait_frames(3)
	if not _assert_eq("P5-03-B aim invalidated", page.get("IsAimingMode") or prompt.visible or source.get_node("AimSource").visible, false):
		return false
	if not _assert_eq("FV-01 apply N rev", int(page.get("LiveContentRevision")), rev_n):
		return false
	if not _assert_eq("FV-01 apply N applyCount", int(page.get("SnapshotApplyCount")), apply_before_n + 1):
		return false
	if not _assert_eq("FV-01 apply N fbCount", int(page.get("FeedbackItemConsumedCount")), fb_latest_len):
		return false

	var req_n1 := str(_probe.call("InjectCapturedUpdate", "FV-05-stale-unconsumed", run1_id, idx_prev, "new", "", rev_n_minus_1, false))
	await _wait_frames(3)
	if not _assert_eq("FV-01/05 stale rev kept N", int(page.get("LiveContentRevision")), rev_n):
		return false
	if not _assert_eq("FV-01/05 stale turn kept N", int(page.get("LiveTurnCount")), turn_latest):
		return false
	if not _assert_eq("FV-01/05 stale canvas turn kept N", int(page.get("CanvasSnapshotTurnCount")), turn_latest):
		return false
	if not _assert_eq("FV-01/05 stale applyCount unchanged", int(page.get("SnapshotApplyCount")), apply_before_n + 1):
		return false
	if not _assert_eq("FV-05 stale unconsumed fb consumed once", int(page.get("FeedbackItemConsumedCount")), fb_latest_len + fb_prev_len):
		return false

	# 重放相同 N-1：反馈不得再次消费
	_probe.call("InjectCapturedUpdate", "FV-05-stale-dup", run1_id, idx_prev, "explicit", req_n1, rev_n_minus_1, false)
	await _wait_frames(3)
	if not _assert_eq("FV-05 stale dup fb unchanged", int(page.get("FeedbackItemConsumedCount")), fb_latest_len + fb_prev_len):
		return false

	# 重放相同 N（完成 N -> N-1 -> N）：不重应用、不重播反馈
	_probe.call("InjectCapturedUpdate", "FV-01-dup-N", run1_id, idx_latest, "explicit", req_n, rev_n, false)
	await _wait_frames(3)
	if not _assert_eq("FV-01 dup N applyCount unchanged", int(page.get("SnapshotApplyCount")), apply_before_n + 1):
		return false
	if not _assert_eq("FV-01 dup N fbCount unchanged", int(page.get("FeedbackItemConsumedCount")), fb_latest_len + fb_prev_len):
		return false

	# FV-05: 匹配旧版本响应可结束自己的 pending 请求，且不误清其他 in-flight 请求、不回退内容。
	var pending_intent := str(_probe.call("BeginIntentRequest", page))
	var pending_snap := str(_probe.call("BeginDungeonSnapshotRequest", page))
	if pending_intent.is_empty() or pending_snap.is_empty():
		_fail("FV-05: Failed to register concurrent pending intent and snapshot requests.")
		return false
	var fb_before_stale_reqs := int(page.get("FeedbackItemConsumedCount"))

	_probe.call("InjectCapturedDungeonSnapshot", "FV-05-stale-snap-completes-self", run1_id, idx_prev, "explicit", pending_snap, rev_latest, false, false)
	await _wait_frames(3)
	if not _assert_eq("FV-05 stale snap cleared self", bool(page.get("HasPendingDungeonSnapshotRequest")), false):
		return false
	if not _assert_eq("FV-05 stale snap kept intent", bool(page.get("HasPendingIntentRequest")), true):
		return false
	if not _assert_eq("FV-05 stale snap kept rev N", int(page.get("LiveContentRevision")), rev_n):
		return false
	if not _assert_eq("FV-05 stale snap zero fb", int(page.get("FeedbackItemConsumedCount")), fb_before_stale_reqs):
		return false

	_probe.call("InjectCapturedUpdate", "FV-05-stale-intent-completes-self", run1_id, idx_prev, "explicit", pending_intent, rev_latest, false)
	await _wait_frames(3)
	if not _assert_eq("FV-05 stale intent cleared self", bool(page.get("HasPendingIntentRequest")), false):
		return false
	if not _assert_eq("FV-05 stale intent kept rev N", int(page.get("LiveContentRevision")), rev_n):
		return false
	if not _assert_eq("FV-05 stale intent applyCount unchanged", int(page.get("SnapshotApplyCount")), apply_before_n + 1):
		return false

	page.queue_free()
	await _wait_frames(2)
	return true


func _verify_fv03_request_isolation(
	run1_id: String,
	idx_latest: int,
	rev_latest: int,
	turn_latest: int
) -> bool:
	var page := _instantiate_dungeon_page()
	root.add_child(page)
	if not await _wait_for_live_snapshot(page):
		return false

	var rev_before := int(page.get("LiveContentRevision"))
	var apply_before := int(page.get("SnapshotApplyCount"))

	# 1. 待处理地牢快照请求 A：不匹配响应 B 忽略且不清 A；null RunId 非空快照拒绝且不清 A。
	var req_a := str(_probe.call("BeginDungeonSnapshotRequest", page))
	if req_a.is_empty():
		_fail("FV-03: Failed to begin pending dungeon snapshot request A.")
		return false

	_probe.call("InjectCapturedDungeonSnapshot", "FV-03-mismatch-B", run1_id, idx_latest, "new", "", rev_latest + 10, false, false)
	await _wait_frames(3)
	if not _assert_eq("FV-03 mismatch B kept pending A", bool(page.get("HasPendingDungeonSnapshotRequest")), true):
		return false
	if not _assert_eq("FV-03 mismatch B kept rev", int(page.get("LiveContentRevision")), rev_before):
		return false
	if not _assert_eq("FV-03 mismatch B kept applyCount", int(page.get("SnapshotApplyCount")), apply_before):
		return false

	_probe.call("InjectCapturedDungeonSnapshot", "FV-03-null-runid-bypass", run1_id, idx_latest, "explicit", req_a, rev_latest + 10, true, false)
	await _wait_frames(3)
	if not _assert_eq("FV-03 null RunId rejected and kept A", bool(page.get("HasPendingDungeonSnapshotRequest")), true):
		return false
	if not _assert_eq("FV-03 null RunId kept rev", int(page.get("LiveContentRevision")), rev_before):
		return false

	# 2. 匹配 A 但 Snapshot=null：结束 A 并提示诊断，不清空现有有效投影、不推进内容版本。
	_probe.call("InjectCapturedDungeonSnapshot", "FV-03-null-snapshot-match-A", run1_id, idx_latest, "explicit", req_a, rev_latest + 15, false, true)
	await _wait_frames(3)
	if not _assert_eq("FV-03 null snapshot cleared A", bool(page.get("HasPendingDungeonSnapshotRequest")), false):
		return false
	if not _assert_eq("FV-03 null snapshot kept projection", bool(page.get("HasLiveDungeonSnapshot")), true):
		return false
	if not _assert_eq("FV-03 null snapshot kept rev", int(page.get("LiveContentRevision")), rev_before):
		return false
	if not _assert_eq("FV-03 null snapshot kept turn", int(page.get("LiveTurnCount")), turn_latest):
		return false
	if not str(page.get("LastLocalHint")).contains("载入失败"):
		_fail("FV-03: Expected diagnostic hint after matching null Snapshot, got '%s'." % str(page.get("LastLocalHint")))
		return false

	# 3. 有效请求 A2 正常完成；无 pending 时旧响应不再重新生效。
	var req_a2 := str(_probe.call("BeginDungeonSnapshotRequest", page))
	if req_a2.is_empty():
		_fail("FV-03: Failed to begin pending dungeon snapshot request A2.")
		return false
	_probe.call("InjectCapturedDungeonSnapshot", "FV-03-valid-A2", run1_id, idx_latest, "explicit", req_a2, rev_latest + 1, false, false)
	await _wait_frames(3)
	if not _assert_eq("FV-03 valid A2 cleared pending", bool(page.get("HasPendingDungeonSnapshotRequest")), false):
		return false
	if not _assert_eq("FV-03 valid A2 applied rev", int(page.get("LiveContentRevision")), rev_latest + 1):
		return false
	if not _assert_eq("FV-03 valid A2 applyCount", int(page.get("SnapshotApplyCount")), apply_before + 1):
		return false

	# 无 pending 时重放旧快照（即使版本更高），不得生效。
	_probe.call("InjectCapturedDungeonSnapshot", "FV-03-no-pending-stale", run1_id, idx_latest, "explicit", req_a2, rev_latest + 30, false, false)
	await _wait_frames(3)
	if not _assert_eq("FV-03 no-pending rev unchanged", int(page.get("LiveContentRevision")), rev_latest + 1):
		return false
	if not _assert_eq("FV-03 no-pending applyCount unchanged", int(page.get("SnapshotApplyCount")), apply_before + 1):
		return false

	# 4. RunSnapshot 请求相关性：挂起 R_A 时，不匹配响应 R_B 忽略且不清 R_A。
	var run_req_a := str(_probe.call("BeginRunSnapshotRequest", page))
	if run_req_a.is_empty():
		_fail("FV-03: Failed to begin pending run snapshot request.")
		return false
	_probe.call("InjectCapturedRunSnapshot", "FV-03-runsnap-mismatch-B", run1_id, 0, "new", "")
	await _wait_frames(3)
	if not _assert_eq("FV-03 run snapshot mismatch B kept R_A", bool(page.get("HasPendingRunSnapshotRequest")), true):
		return false

	page.queue_free()
	await _wait_frames(2)
	return true


func _verify_fv04_lifecycle_and_new_run(
	live_page: Node,
	run1_id: String,
	idx_latest: int,
	rev_latest: int
) -> bool:
	# FV-04A: 已排队响应后同实例页面退出与重入（同帧 remove_child -> add_child），旧令牌回调必须失效。
	var initial_focus := _music_focus_counts()
	var audible := DisplayServer.get_name() != "headless"
	var attached_focus := initial_focus + Vector2i.ONE if audible else initial_focus
	var page_reentry := _instantiate_dungeon_page()
	root.add_child(page_reentry)
	if not await _wait_for_live_snapshot(page_reentry):
		return false
	if not _assert_eq("music attaches once", _music_focus_counts(), attached_focus):
		return false
	var music := page_reentry.get_node("DungeonMusicPlayer") as AudioStreamPlayer
	if not _assert_eq("music starts on entry", music.playing, audible):
		return false
	var token1 := int(page_reentry.get("ViewSessionToken"))
	var old_intent := str(_probe.call("BeginIntentRequest", page_reentry))
	_probe.call("SetPageAutoWalkAndAiming", page_reentry, 12, 99)
	if not _assert_eq("FV-04A pre-exit aiming", bool(page_reentry.get("IsAimingMode")), true):
		return false
	if not _assert_eq("FV-04A pre-exit autowalk", bool(page_reentry.get("HasAutoWalkTarget")), true):
		return false

	# 先在总线上发布事件使其进入 deferred 队列（捕获 token1），随后同帧退场并重入。
	_probe.call("InjectCapturedUpdate", "FV-04A-queued-before-exit", run1_id, idx_latest, "explicit", old_intent, rev_latest + 50, false)
	_probe.call("InjectRunRequestResult", "FV-04A-queued-result-before-exit", run1_id, false, old_intent, false, rev_latest + 50, "stale_reject", false)
	root.remove_child(page_reentry)
	if not _assert_eq("music stops on exit", music.playing, false):
		return false
	if not _assert_eq("music detaches on exit", _music_focus_counts(), initial_focus):
		return false

	if not _assert_eq("FV-04A exit deactivated session", bool(page_reentry.get("HasActiveViewSession")), false):
		return false
	if not _assert_eq("FV-04A exit cleared pending intent", bool(page_reentry.get("HasPendingIntentRequest")), false):
		return false
	if not _assert_eq("FV-04A exit cleared aiming", bool(page_reentry.get("IsAimingMode")), false):
		return false
	if not _assert_eq("FV-04A exit cleared autowalk", bool(page_reentry.get("HasAutoWalkTarget")), false):
		return false
	if not _assert_eq("FV-04A exit unregistered handlers", int(page_reentry.get("RegisteredEventHandlerCount")), 0):
		return false
	if not _assert_eq("FV-04A exit cleared dedup keys", int(page_reentry.get("ConsumedFeedbackKeyCount")), 0):
		return false

	root.add_child(page_reentry)
	if not _assert_eq("music restarts on reentry", music.playing, audible):
		return false
	if not _assert_eq("music reattaches on entry", _music_focus_counts(), attached_focus):
		return false
	var token2 := int(page_reentry.get("ViewSessionToken"))
	if token2 <= token1:
		_fail("FV-04A: Expected incremented ViewSessionToken after reentry (%d -> %d)." % [token1, token2])
		return false
	if not await _wait_for_live_snapshot(page_reentry):
		return false
	await _wait_frames(3)
	if not _assert_eq("FV-04A reentry ignored queued rev+50", int(page_reentry.get("LiveContentRevision")), rev_latest):
		return false
	if not _assert_eq("FV-04A reentry zero stale feedback", int(page_reentry.get("FeedbackItemConsumedCount")), 0):
		return false
	if not _assert_eq("FV-04A reentry single handler set", int(page_reentry.get("RegisteredEventHandlerCount")), SESSION_HANDLERS):
		return false
	page_reentry.queue_free()
	await _wait_frames(2)
	if not _assert_eq("music detaches after reentry", _music_focus_counts(), initial_focus):
		return false

	# FV-04B: 已排队响应后销毁旧页并挂载新页实例。
	var page_old := _instantiate_dungeon_page()
	root.add_child(page_old)
	if not await _wait_for_live_snapshot(page_old):
		return false
	_probe.call("InjectCapturedUpdate", "FV-04B-queued-before-free", run1_id, idx_latest, "new", "", rev_latest + 60, false)
	page_old.queue_free()
	var page_new := _instantiate_dungeon_page()
	root.add_child(page_new)
	if not await _wait_for_live_snapshot(page_new):
		return false
	await _wait_frames(3)
	if not _assert_eq("FV-04B new page unaffected by queued old update", int(page_new.get("LiveContentRevision")), rev_latest):
		return false
	if not _assert_eq("FV-04B new page zero stale feedback", int(page_new.get("FeedbackItemConsumedCount")), 0):
		return false
	page_new.queue_free()
	await _wait_frames(2)

	# FV-04C: 延迟初始化受会话令牌保护（覆盖退场重入 + 销毁两种路径）。
	var page_delay := _instantiate_dungeon_page()
	var gate1 := int(_probe.call("AttachDelayedInitGate", page_delay))
	root.add_child(page_delay)
	await _wait_frames(2)
	if not _assert_eq("FV-04C delayed init not initialized", bool(page_delay.get("IsViewInitialized")), false):
		return false
	if not _assert_eq("FV-04C delayed init zero handlers", int(page_delay.get("RegisteredEventHandlerCount")), 0):
		return false
	var delay_token1 := int(page_delay.get("ViewSessionToken"))

	root.remove_child(page_delay)
	_probe.call("ClearDelayedInitGate", page_delay)
	root.add_child(page_delay)
	if not await _wait_for_live_snapshot(page_delay):
		return false
	var delay_token2 := int(page_delay.get("ViewSessionToken"))
	var delay_apply := int(page_delay.get("SnapshotApplyCount"))
	if delay_token2 <= delay_token1:
		_fail("FV-04C: Delayed reentry did not advance ViewSessionToken.")
		return false

	# 在页面仍在树内且有效时释放旧会话的延迟初始化任务：必须被会话令牌拦截。
	_probe.call("CompleteDelayedInitGate", gate1)
	await _wait_frames(5)
	if not _assert_eq("FV-04C stale delayed init kept token2", int(page_delay.get("ViewSessionToken")), delay_token2):
		return false
	if not _assert_eq("FV-04C stale delayed init no dup handlers", int(page_delay.get("RegisteredEventHandlerCount")), SESSION_HANDLERS):
		return false
	if not _assert_eq("FV-04C stale delayed init no pending run snap", bool(page_delay.get("HasPendingRunSnapshotRequest")), false):
		return false
	if not _assert_eq("FV-04C stale delayed init applyCount unchanged", int(page_delay.get("SnapshotApplyCount")), delay_apply):
		return false
	page_delay.queue_free()
	await _wait_frames(2)

	var page_delay_freed := _instantiate_dungeon_page()
	var gate2 := int(_probe.call("AttachDelayedInitGate", page_delay_freed))
	root.add_child(page_delay_freed)
	await _wait_frames(2)
	page_delay_freed.queue_free()
	await _wait_frames(2)
	_probe.call("CompleteDelayedInitGate", gate2)
	await _wait_frames(5)

	# FV-04D: 挂起 Run 1 并启动真实 Run 2，旧 Run 1 回调（含更高版本号及后台线程投递）不得污染 Run 2。
	if not await _suspend_run_from_page(live_page):
		return false
	var page_run2 := await _start_real_run("20260402", "huntress")
	if page_run2 == null:
		return false
	if not await _check_bow_aim(page_run2):
		return false
	var run2_id := str(page_run2.get("ActiveRunIdText"))
	if run2_id.is_empty() or run2_id == run1_id:
		_fail("FV-04D: Expected distinct RunId for Run 2, got run1='%s' run2='%s'." % [run1_id, run2_id])
		return false
	var run2_rev := int(page_run2.get("LiveContentRevision"))
	var run2_turn := int(page_run2.get("LiveTurnCount"))
	var run2_apply := int(page_run2.get("SnapshotApplyCount"))
	var run2_fb := int(page_run2.get("FeedbackItemConsumedCount"))

	var run2_pending := str(_probe.call("BeginIntentRequest", page_run2))
	if run2_pending.is_empty():
		_fail("FV-04D: Failed to begin pending intent on Run 2.")
		return false

	# 在后台线程向真实总线投递旧 Run 1 的高版本更新、状态头与拒绝结果（甚至借用 Run 2 的 RequestId）。
	_probe.call("InjectCapturedUpdate", "FV-04D-old-run1-bg-update", run1_id, idx_latest, "explicit", run2_pending, rev_latest + 100, true)
	_probe.call("InjectCapturedRunStateChanged", "FV-04D-old-run1-bg-header", run1_id, rev_latest, rev_latest + 100, true)
	_probe.call("InjectRunRequestResult", "FV-04D-old-run1-bg-result", run1_id, false, run2_pending, false, rev_latest + 100, "stale_run1", true)
	_probe.call("InjectCapturedDungeonSnapshot", "FV-04D-old-run1-snap", run1_id, idx_latest, "explicit", run2_pending, rev_latest + 100, false, false)
	await _wait_frames(5)

	if not _assert_eq("FV-04D Run2 kept active RunId", str(page_run2.get("ActiveRunIdText")), run2_id):
		return false
	if not _assert_eq("FV-04D Run2 kept pending intent", bool(page_run2.get("HasPendingIntentRequest")), true):
		return false
	if not _assert_eq("FV-04D Run2 kept content rev", int(page_run2.get("LiveContentRevision")), run2_rev):
		return false
	if not _assert_eq("FV-04D Run2 kept header rev", int(page_run2.get("LiveHeaderRevision")), run2_rev):
		return false
	if not _assert_eq("FV-04D Run2 kept turn", int(page_run2.get("LiveTurnCount")), run2_turn):
		return false
	if not _assert_eq("FV-04D Run2 kept applyCount", int(page_run2.get("SnapshotApplyCount")), run2_apply):
		return false
	if not _assert_eq("FV-04D Run2 zero Run1 feedback", int(page_run2.get("FeedbackItemConsumedCount")), run2_fb):
		return false

	# 只有当前局自己的请求完成后才能打开菜单，避免把上一帧存入磁盘。
	_find_button(page_run2, "PauseMenuButton").emit_signal("pressed")
	await _wait_frames(2)
	if page_run2.find_child("GameMenu", true, false):
		_fail("FV-04D: Pause opened before Run 2's pending intent resolved.")
		return false
	_probe.call("InjectRunRequestResult", "FV-04D-current-rejection", run2_id, false, run2_pending, false, run2_rev, "invalid_target", false)
	await _wait_frames(5)
	if page_run2.get("HasPendingIntentRequest") or not page_run2.find_child("GameMenu", true, false):
		_fail("FV-04D: Current rejection did not release the queued pause.")
		return false

	# 挂起 Run 2 后验证无 active RunId 时拒绝无请求的地牢推送与状态头推送。
	if not await _suspend_run_from_page(page_run2):
		return false
	var page_norun := _instantiate_dungeon_page()
	root.add_child(page_norun)
	var settled := false
	for _i in range(180):
		await process_frame
		if bool(page_norun.get("IsViewInitialized")) and not bool(page_norun.get("HasPendingRunSnapshotRequest")):
			settled = true
			break
	if not settled:
		_fail("FV-04D: NoRun DungeonPage did not complete initial RunSnapshot.")
		return false
	if not _assert_eq("FV-04D NoRun activeRunId empty", str(page_norun.get("ActiveRunIdText")), ""):
		return false

	_probe.call("InjectCapturedUpdate", "FV-04D-norun-unsolicited-update", run1_id, idx_latest, "new", "", rev_latest + 120, false)
	_probe.call("InjectCapturedRunStateChanged", "FV-04D-norun-unsolicited-header", run1_id, rev_latest, rev_latest + 120, false)
	await _wait_frames(3)
	if not _assert_eq("FV-04D NoRun still no snapshot", bool(page_norun.get("HasLiveDungeonSnapshot")), false):
		return false
	if not _assert_eq("FV-04D NoRun header rev -1", int(page_norun.get("LiveHeaderRevision")), -1):
		return false
	if not _assert_eq("FV-04D NoRun content rev -1", int(page_norun.get("LiveContentRevision")), -1):
		return false
	if not _assert_eq("FV-04D NoRun zero feedback", int(page_norun.get("FeedbackItemConsumedCount")), 0):
		return false

	page_norun.queue_free()
	await _wait_frames(2)
	return true


func _music_focus_counts() -> Vector2i:
	return Vector2i(root.focus_entered.get_connections().size(), root.focus_exited.get_connections().size())


func _check_bow_aim(page: Node) -> bool:
	var turn := int(page.get("LiveTurnCount"))
	var slot := _find_button(page, "QuickSlotButton_1")
	if not slot or not _assert_eq("bow initial binding", page.call("LiveQuickSlotDefinitionAt", 0), "spirit_bow"):
		return false
	# Match the actual bow icon. The starting pouch also occupies a backpack slot.
	var bow := slot.get_node("Glyph").texture as AtlasTexture
	var bag: Button
	for button in page.find_children("Items*", "Button", true, false):
		var glyph := button.get_node_or_null("Glyph") as TextureRect
		if glyph == null or button.disabled:
			continue
		var icon := glyph.texture as AtlasTexture
		if bow and icon and icon.atlas == bow.atlas and icon.region == bow.region:
			if bag:
				_fail("Multiple backpack slots match the bound bow.")
				return false
			bag = button
	if not bag:
		_fail("Bound bow is missing from the backpack.")
		return false
	var cell := int(page.get("LiveHeroCell"))
	slot.emit_signal("pressed")
	if not _assert_eq("bow quick aim", page.get("IsAimingMode"), true):
		return false
	slot.emit_signal("pressed")
	if not _assert_eq("bow quick cancel", page.get("IsAimingMode"), false):
		return false
	bag.emit_signal("pressed")
	await _wait_frames(3)
	if not _find_button(page, "ActionThrow") or not _find_button(page, "ActionShoot"):
		return false
	_find_button(page, "ActionShoot").emit_signal("pressed")
	await _wait_frames(3)
	if not _assert_eq("bow bag aim", page.get("IsAimingMode"), true):
		return false
	page.call("OnCanvasCellClicked", cell)
	if not _assert_eq("bow self cancel", page.get("IsAimingMode"), false):
		return false
	if not _assert_eq("bow cancel has no time cost", page.get("LiveTurnCount"), turn):
		return false
	for source in ["quick", "bag"]:
		if source == "quick":
			slot.emit_signal("pressed")
		else:
			bag.emit_signal("pressed")
			await _wait_frames(3)
			_find_button(page, "ActionShoot").emit_signal("pressed")
			await _wait_frames(3)
		page.call("OnCanvasCellClicked", cell + 1)
		for _i in range(180):
			await process_frame
			if int(page.get("LiveTurnCount")) > turn and not bool(page.get("HasPendingIntentRequest")) and not page.get("IsPresenting"):
				break
		turn += 1
		if not _assert_eq("bow " + source + " fires once", page.get("LiveTurnCount"), turn):
			return false
		if not _assert_eq("bow " + source + " stays bound", page.call("LiveQuickSlotDefinitionAt", 0), "spirit_bow"):
			return false
	bag.emit_signal("pressed")
	await _wait_frames(3)
	_find_button(page, "ActionThrow").emit_signal("pressed")
	await _wait_frames(3)
	page.call("OnCanvasCellClicked", cell + 1)
	for _i in range(180):
		await process_frame
		if int(page.get("LiveTurnCount")) > turn and not bool(page.get("HasPendingIntentRequest")) and not page.get("IsPresenting"):
			break
	if not _assert_eq("bow explicit throw", page.get("LiveTurnCount"), turn + 1):
		return false
	if not _assert_eq("bow throw removes binding", page.call("LiveQuickSlotDefinitionAt", 0), ""):
		return false
	print("P3-02 bow quick slot, inventory, cancel, retained binding and explicit throw passed")
	return true


func _start_real_run(seed_text: String, hero_id := "warrior") -> Node:
	var err := change_scene_to_file(TITLE_SCENE_PATH)
	if err != OK:
		_fail("Failed to load TitlePage: err=%d" % err)
		return null
	var title_page := await _wait_for_scene_name("TitlePage", 180)
	if title_page == null:
		return null
	await _wait_frames(5)

	var play_btn := _find_button(title_page, "PlayButton")
	if play_btn == null:
		return null
	play_btn.emit_signal("pressed")
	for i in 180:
		await process_frame
		if current_scene != title_page: break
		var new_run := title_page.find_child("NewAdventureButton", true, false) as Button
		if new_run and new_run.is_visible_in_tree():
			new_run.pressed.emit()
			break

	var hero_page := await _wait_for_scene_name("HeroSelectPage", 180)
	if hero_page == null:
		return null
	await _wait_frames(5)

	_find_button(hero_page, "HeroBtn_" + hero_id).emit_signal("pressed")
	await _wait_frames(1)
	_find_button(hero_page, "OptionsButton").emit_signal("pressed")
	await _wait_frames(2)
	_find_button(hero_page, "SeedOption").emit_signal("pressed")
	await _wait_frames(2)
	var opt_modal := hero_page.find_child("SpdChromeWindow", true, false)
	if opt_modal == null:
		_fail("HeroSelectPage did not open custom seed modal.")
		return null
	var seed_edit := opt_modal.find_child("CustomSeedEdit", true, false) as LineEdit
	if seed_edit == null:
		_fail("Missing CustomSeedEdit.")
		return null
	seed_edit.text = seed_text
	_find_button(opt_modal, "ApplySeedButton").emit_signal("pressed")
	await _wait_frames(2)
	_find_button(hero_page, "StartButton").emit_signal("pressed")

	var dungeon_page := await _wait_for_scene_name("DungeonPage", 300)
	if dungeon_page == null:
		return null
	if not await _wait_for_live_snapshot(dungeon_page):
		return null
	await _wait_frames(3)
	var entry := dungeon_page.get_node("Interlevel") as Control
	var continue_btn := _find_button(entry, "Continue")
	if continue_btn != null and continue_btn.is_visible_in_tree():
		continue_btn.emit_signal("pressed")
		await create_timer(0.32).timeout
	return dungeon_page


func _step_hero_real(page: Node, expected_min_turn: int) -> bool:
	var stepped := bool(page.call("TryStepTowardFirstOpenNeighbor"))
	if not stepped:
		_fail("Failed to step hero toward an open neighbor.")
		return false
	for _i in range(180):
		await process_frame
		if int(page.get("LiveTurnCount")) >= expected_min_turn and not bool(page.get("HasPendingIntentRequest")) and not page.get("IsPresenting"):
			await _wait_frames(2)
			return true
	_fail("Timed out waiting for hero step to reach turn %d (current=%d)." % [expected_min_turn, int(page.get("LiveTurnCount"))])
	return false


func _suspend_run_from_page(page: Node) -> bool:
	if not page.find_child("GameMenu", true, false):
		var pause_btn := _find_button(page, "PauseMenuButton")
		if pause_btn == null:
			return false
		pause_btn.emit_signal("pressed")
		await _wait_frames(2)
	var end_btn := _find_button(page, "SaveAndReturnButton")
	if end_btn == null:
		return false
	end_btn.emit_signal("pressed")
	var title := await _wait_for_scene_name("TitlePage", 300)
	if title == null:
		return false
	await _wait_frames(5)
	return true


func _instantiate_dungeon_page() -> Node:
	var packed := load(DUNGEON_SCENE_PATH) as PackedScene
	if packed == null:
		_fail("Failed to load DungeonPage PackedScene.")
		return null
	print("Dungeon scene on direct load: ", packed.get_instance_id())
	if packed.get_instance_id() != _scene_ids[DUNGEON_SCENE_PATH]:
		_fail("Dungeon scene changed during page reentry.")
		return null
	return packed.instantiate()


func _wait_for_probe_capture() -> bool:
	for _i in range(300):
		await process_frame
		if bool(_probe.call("StartCapture")):
			return true
	_fail("Timed out waiting for GameEntryPoint.Architecture to initialize probe capture.")
	return false


func _wait_for_live_snapshot(page: Node, max_frames: int = 300) -> bool:
	for _i in range(max_frames):
		await process_frame
		if bool(page.get("HasLiveDungeonSnapshot")):
			return true
	_fail("Timed out waiting for DungeonPage live snapshot (activeRun='%s', headerRev=%d, contentRev=%d)." % [
		str(page.get("ActiveRunIdText")),
		int(page.get("LiveHeaderRevision")),
		int(page.get("LiveContentRevision"))
	])
	return false


func _wait_for_scene_name(expected_name: String, max_frames: int = 180) -> Node:
	for _i in range(max_frames):
		await process_frame
		if current_scene != null and current_scene.name == expected_name:
			return current_scene
	_fail("Timed out waiting for scene '%s' (current=%s)." % [expected_name, str(current_scene)])
	return null


func _find_button(root_node: Node, btn_name: String) -> Button:
	var btn := root_node.find_child(btn_name, true, false) as Button
	if btn == null:
		_fail("Missing expected Button '%s' under '%s'." % [btn_name, root_node.name])
	return btn


func _assert_eq(label: String, actual: Variant, expected: Variant) -> bool:
	if actual != expected:
		_fail("FIRST DIFF [%s]: expected=%s actual=%s" % [label, str(expected), str(actual)])
		return false
	return true


func _wait_frames(count: int) -> void:
	for _i in range(count):
		await process_frame


func _cleanup_probe() -> void:
	if _probe != null and is_instance_valid(_probe):
		_probe.call("StopCapture")
		_probe.queue_free()
		_probe = null


func _clear_directory(path: String) -> void:
	if path.is_empty():
		return
	var dir := DirAccess.open(path)
	if dir == null:
		return
	dir.list_dir_begin()
	var name := dir.get_next()
	while name != "":
		if not dir.current_is_dir():
			dir.remove(name)
		name = dir.get_next()
	dir.list_dir_end()


func _fail(message: String) -> void:
	if _probe != null and is_instance_valid(_probe):
		push_error("Injection trace before failure:\n%s" % str(_probe.call("GetInjectionLogJoined")))
	push_error(message)
	_cleanup_probe()
	quit(1)
