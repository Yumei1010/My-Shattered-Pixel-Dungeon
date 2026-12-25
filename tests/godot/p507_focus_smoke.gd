extends "res://tests/godot/p507_interrupt_smoke.gd"

# 由 p507_focus.py 在进程启动前隔离存档。桌面模式必须经过真实窗口事件。
var _mode: String
var _edges: Array[bool] = []


func _run() -> void:
	var args := OS.get_cmdline_user_args()
	if args.size() != 2 or args[0] not in ["native", "manual", "simulated"] or args[1] not in ["keys", "hold", "drag", "combo"]:
		_fail("Run this test via tests/godot/p507_focus.py")
		return
	_mode = args[0]
	var scenario := args[1]
	output = OS.get_environment("SPD_SAVE_DIR").replace("\\", "/").simplify_path()
	var base := ProjectSettings.globalize_path("res://artifacts/p5/P5-07-focus").simplify_path()
	if output.get_base_dir().get_base_dir() != base or output.get_file() != scenario \
			or not output.get_base_dir().get_file().begins_with(_mode + "-") \
			or not FileAccess.file_exists(output.path_join("slot_1.json")):
		_fail("Missing isolated focus sample")
		return
	if _mode != "simulated":
		if DisplayServer.get_name() == "headless":
			_fail("Desktop focus requires a window")
			return
		root.focus_exited.connect(_on_edge.bind(false))
		root.focus_entered.connect(_on_edge.bind(true))
	var page := await _open_test_slot(output)
	if not page: return
	if not await _check_state(page, 0, 706): return
	var handlers: int = page.get("RegisteredEventHandlerCount")
	if handlers <= 0:
		_fail("No dungeon event handlers registered")
		return
	match scenario:
		"keys":
			if not await _keys(page): return
		"hold":
			if not await _hold_direction(page): return
		"drag":
			if not await _drag(page): return
		"combo":
			if not await _combo(page): return
	if page.get("RegisteredEventHandlerCount") != handlers:
		_fail("Focus changed subscription count")
		return
	if not await _shot("settled"): return
	if scenario == "combo" and not await _save_and_resume(page): return
	current_scene.queue_free()
	await _wait_frames(12)
	print("P507 FOCUS PASS ", _mode, " ", scenario)
	quit(0)


func _on_edge(focused: bool) -> void:
	print("P507 window focus=", focused, " ticks=", Time.get_ticks_msec())
	# X11 还原窗口时可能再次通知失焦。保留原始日志，按状态变化核对完整顺序。
	if _edges.is_empty() or _edges.back() != focused:
		_edges.append(focused)


func _cycle(page: Node, index := 1) -> bool:
	if _mode == "simulated":
		page.propagate_notification(NOTIFICATION_APPLICATION_FOCUS_OUT)
		await process_frame
		page.propagate_notification(NOTIFICATION_APPLICATION_FOCUS_IN)
		return true

	if not root.has_focus() or root.mode != Window.MODE_WINDOWED:
		_fail("Expected a focused, windowed game before switching")
		return false
	_edges.clear()
	var manual := _mode == "manual"
	var deadline := Time.get_ticks_msec() + (20000 if manual else 5000)
	if manual:
		root.title = "P507 #%d: switch away, release keys, then return" % index
	else:
		root.mode = Window.MODE_MINIMIZED
	while Time.get_ticks_msec() < deadline and (_edges.is_empty() or root.has_focus() or (not manual and root.mode != Window.MODE_MINIMIZED)):
		await process_frame
	if _edges != [false] or root.has_focus() or (not manual and root.mode != Window.MODE_MINIMIZED):
		_fail("Did not observe a distinct window focus loss: " + str(_edges))
		return false
	if not manual:
		await _wait_frames(2)
		root.mode = Window.MODE_WINDOWED
		# 等窗口管理器完成恢复，避免在窗口尚未映射时重抢焦点。
		await _wait_frames(2)
		if not root.has_focus(): root.grab_focus()
	deadline = Time.get_ticks_msec() + (20000 if manual else 5000)
	while Time.get_ticks_msec() < deadline and (_edges.size() < 2 or not root.has_focus()):
		await process_frame
	await _wait_frames(2)
	if _edges != [false, true] or not root.has_focus() or root.mode != Window.MODE_WINDOWED:
		_fail("Expected one ordered focus cycle: " + str(_edges))
		return false
	if manual: root.title = "P507: checking..."
	print("P507 focus cycle ", index, " ", _mode)
	return true


func _keys(page: Node) -> bool:
	# 灵敏度关闭时只在松开时走一步。旧松键必须在任何受击停步之前被丢弃。
	var revision: int = page.get("LiveContentRevision")
	for i in 5:
		_key_event(KEY_D, true)
		await _wait_frames(2)
		if not await _cycle(page, i + 1): return false
		_key_event(KEY_D, false)
		if not await _check_state(page, 0, 706): return false
		if page.get("LiveContentRevision") != revision:
			_fail("A stale release changed the dungeon")
			return false
	await _sewer_key(KEY_D)
	return await _check_state(page, 1, 707)


func _hold_direction(page: Node) -> bool:
	# 在首步延时内切出，恢复后故意不向视口补发松键，验证长按状态是否清掉。
	Engine.time_scale = .001
	if _mode == "manual":
		root.title = "P507: hold D until the switch prompt"
		var deadline := Time.get_ticks_msec() + 20000
		while not Input.is_key_pressed(KEY_D):
			if Time.get_ticks_msec() >= deadline:
				_fail("Missing physical D press")
				return false
			await process_frame
	else:
		_key_event(KEY_D, true)
	if not await _cycle(page): return false
	Engine.time_scale = 1.0
	if not await _check_state(page, 0, 706): return false
	await _sewer_key(KEY_D)
	return await _check_state(page, 1, 707)


func _drag(page: Node) -> bool:
	var canvas := page.get_node("DungeonCanvas")
	var start: Vector2 = canvas.CellCenter(706)
	_move(start)
	_button(start, true, MOUSE_BUTTON_MIDDLE)
	_move(start + Vector2(20, 0))
	_move(start + Vector2(40, 0))
	var held: Vector2 = canvas.CellCenter(706)
	if held != start + Vector2(20, 0):
		_fail("Drag did not start before focus loss")
		return false
	if not await _cycle(page): return false
	var end := start + Vector2(60, 0)
	_move(end)
	_button(end, false, MOUSE_BUTTON_MIDDLE)
	if canvas.CellCenter(706) != held:
		_fail("Pointer motion continued a cancelled drag")
		return false
	_button(end, true, MOUSE_BUTTON_MIDDLE)
	_move(end - Vector2(20, 0))
	_move(end - Vector2(40, 0))
	_button(end - Vector2(40, 0), false, MOUSE_BUTTON_MIDDLE)
	if canvas.CellCenter(706) != start:
		_fail("First fresh drag failed")
		return false
	return await _check_state(page, 0, 706)


func _combo(page: Node) -> bool:
	var canvas := page.get_node("DungeonCanvas")
	var hp := page.find_child("HpLabel", true, false) as Label
	var button := _find_button(page, "PauseMenuButton")
	if not button: return false
	Engine.time_scale = .35
	await _sewer_key(KEY_KP_5)
	for frame in 600:
		await process_frame
		if page.get("IsPresenting") and canvas.get("ActivePopupCount") == 1: break
	if not page.get("IsPresenting") or hp.text != "7/20" or canvas.get("ActivePopupCount") != 1:
		_fail("Expected first hit before focus loss")
		return false
	var consumed: int = page.get("FeedbackItemConsumedCount")
	var revision: int = page.get("LiveContentRevision")
	var point := button.get_global_rect().get_center()
	Engine.time_scale = .001
	_move(point)
	_button(point, true)
	if not button.button_pressed:
		_fail("Pause button did not receive press")
		return false
	if not await _shot("pressed"): return false
	if not await _cycle(page): return false
	if button.button_pressed:
		_fail("Pause button remained pressed after focus loss")
		return false
	_button(point, false)
	Engine.time_scale = 1.0
	if not await _check_state(page, 1, 706): return false
	await create_timer(1.2).timeout
	if not _settled(page) or page.get("LiveContentRevision") != revision or page.get("FeedbackItemConsumedCount") != consumed:
		_fail("Cancelled menu press opened a window, replayed feedback or changed the turn")
		return false
	return true


func _settled(page: Node) -> bool:
	# 读档后的新页面在首次受击前尚未创建闪屏。
	var flash := page.get_node_or_null("DamageFlash") as ColorRect
	return not page.has_node("GameMenu") and not page.get("IsPresenting") \
		and page.find_child("HpLabel", true, false).text == "2/20" \
		and page.get_node("DungeonCanvas").get("ActivePopupCount") == 0 \
		and (not flash or not flash.visible)


func _save_and_resume(page: Node) -> bool:
	var pause := _find_button(page, "PauseMenuButton")
	if not pause: return false
	await _click_control(pause)
	if not page.has_node("GameMenu"):
		_fail("First fresh menu click was lost")
		return false
	var save := _find_button(page, "SaveAndReturnButton")
	if not save: return false
	await _click_control(save)
	if not await _wait_for_scene_name("TitlePage", 360): return false
	var loaded := await _open_test_slot(output)
	if not loaded or not await _check_state(loaded, 1, 706): return false
	if not _settled(loaded) or loaded.get("FeedbackItemConsumedCount") != 0:
		_fail("Stale effects or wrong health after reloading")
		return false
	return await _shot("reloaded")
