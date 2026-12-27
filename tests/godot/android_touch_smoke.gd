extends "res://tests/godot/desktop_ui_smoke.gd"


# 通过触屏事件走输入分发，避免直接发 pressed 信号掩盖首触或双发问题。
func _run() -> void:
	var folder := ProjectSettings.globalize_path("res://artifacts/android-touch")
	if DirAccess.make_dir_recursive_absolute(folder) != OK:
		_fail("Cannot create isolated touch save directory.")
		return
	_clear_directory(folder)
	# 无窗口运行时没有 Android 窗口尺寸，通过同一偏好入口设置 1080p 的 5 倍布局。
	var prefs := FileAccess.open(folder.path_join("desktop.json"), FileAccess.WRITE)
	if prefs == null:
		_fail("Cannot configure touch layout.")
		return
	prefs.store_string(JSON.stringify({"Zoom": 5}))
	prefs.close()
	OS.set_environment("SPD_SAVE_DIR", folder)
	preload("res://tests/godot/profile_fixture.gd").unlocked(folder)
	Input.emulate_mouse_from_touch = true
	Input.emulate_touch_from_mouse = false
	root.content_scale_size = Vector2i.ZERO
	root.size = Vector2i(2400, 1080)
	if change_scene_to_file(TITLE_SCENE_PATH) != OK:
		_fail("Cannot load title page.")
		return
	var title := await _wait_for_scene_name("TitlePage", 360)
	if title == null:
		return
	await create_timer(.65).timeout
	if title.get_node("UiLayer").scale.x != 5 or root.get_visible_rect().size != Vector2(2400, 1080):
		_fail("Unexpected phone viewport or menu zoom.")
		return
	if not await _tap(title, "PlayButton"):
		return
	var heroes := await _wait_for_scene_name("HeroSelectPage", 360)
	if heroes == null:
		return
	await create_timer(.5).timeout
	if not await _tap(heroes, "HeroBtn_warrior"):
		return
	await create_timer(.4).timeout
	for target in ["OptionsButton", "SeedOption"]:
		if not await _tap(heroes, target):
			return
		await _wait_frames(3)
	var seed_edit := heroes.find_child("CustomSeedEdit", true, false) as LineEdit
	if seed_edit == null:
		_fail("Custom seed input missing.")
		return
	seed_edit.text = "20260401"
	if not await _tap(heroes, "ApplySeedButton"):
		return
	await create_timer(.3).timeout
	if not await _tap(heroes, "StartButton"):
		return
	var dungeon := await _wait_for_scene_name("DungeonPage", 360)
	if dungeon == null:
		return
	for i in range(360):
		await process_frame
		if dungeon.get("HasLiveDungeonSnapshot") == true:
			break
	if dungeon.get("HasLiveDungeonSnapshot") != true:
		_fail("Missing live dungeon snapshot.")
		return
	await create_timer(.5).timeout
	# 4.8 的双向生长会在重设尺寸时移动缩放层，必须覆盖整个视口。
	for layer in ["Interlevel/Overlay", "DungeonHud"]:
		var control := dungeon.get_node(layer) as Control
		if not control.get_global_rect().is_equal_approx(root.get_visible_rect()):
			_fail("Misaligned scaled layer: " + layer)
			return
	if not await _tap(dungeon.get_node("Interlevel"), "Continue"):
		return
	await create_timer(.4).timeout
	var turn := int(dungeon.get("LiveTurnCount"))
	if not await _tap(dungeon, "WaitToolButton"):
		return
	if not await _wait_for_turn_at_least(dungeon, turn + 1):
		_fail("Touch did not advance turn.")
		return
	await create_timer(.35).timeout
	if int(dungeon.get("LiveTurnCount")) != turn + 1:
		_fail("Touch advanced more than one turn.")
		return
	var canvas := dungeon.get_node("DungeonCanvas") as Control
	if not await _check_pinch(canvas, dungeon, turn + 1):
		return
	var point: Vector2 = canvas.get_screen_transform() * canvas.call("CellCenter", 1038)
	await _touch(point)
	if not await _wait_for_turn_at_least(dungeon, turn + 2) or dungeon.get("LiveHeroCell") != 1038:
		_fail("First map tap did not reach 1038.")
		return
	await create_timer(.5).timeout
	var anchor: Vector2 = canvas.get_screen_transform() * canvas.call("CellCenter", 1038)
	await _touch(anchor, Vector2(80, 0))
	await create_timer(.25).timeout
	var after_drag: Vector2 = canvas.get_screen_transform() * canvas.call("CellCenter", 1038)
	if anchor == after_drag or dungeon.get("LiveTurnCount") != turn + 2:
		_fail("Drag must pan the camera without advancing a turn.")
		return
	for target in ["PauseMenuButton", "SaveAndReturnButton"]:
		if not await _tap(dungeon, target):
			return
		await _wait_frames(4)
	title = await _wait_for_scene_name("TitlePage", 360)
	if title == null:
		return
	for i in range(240):
		await process_frame
		if title.get("HasCachedSave") == true:
			break
	if title.get("HasCachedSave") != true:
		_fail("Save missing after return to title.")
		return
	for target in ["PlayButton", "SavedRun_slot_1", "ContinueSavedRunButton"]:
		if not await _tap(title, target):
			return
		await _wait_frames(5)
	dungeon = await _wait_for_scene_name("DungeonPage", 360)
	if dungeon == null:
		return
	if not await _wait_for_turn_at_least(dungeon, turn + 2) or dungeon.get("LiveHeroCell") != 1038 or dungeon.get("LiveTurnCount") != turn + 2:
		_fail("Touch resume changed position or turn.")
		return
	current_scene.queue_free()
	await _wait_frames(8)
	print("PASS android touch: warrior -> wait -> pinch -> move -> drag -> save -> resume, viewport=", root.get_visible_rect())
	quit(0)


func _check_pinch(canvas: Control, dungeon: Node, turn: int) -> bool:
	var zoom := int(canvas.get("TileZoom"))
	var center: Vector2 = canvas.get_screen_transform() * canvas.call("CellCenter", 1038)
	var span := Vector2(16 * zoom, 0)
	# 主指停在相邻可走格，第二指短暂落下也必须撤销原来的点击。
	await _finger(0, center, true)
	await _finger(1, center + span, true)
	await _finger(1, center + span, false)
	await _finger(0, center, false)
	await _wait_frames(3)
	if dungeon.get("LiveTurnCount") != turn or dungeon.get("HasPendingIntentRequest"):
		_fail("Two-finger tap issued a move.")
		return false
	# 先松主指，再反过来松。两指都在地图内，放大后还应指向同一格。
	for spread in [true, false]:
		var start := span if spread else span * 2
		var finish := span * 2 if spread else span
		await _finger(0, center - start, true)
		await _finger(1, center + start, true)
		await _slide(0, center - start, center - finish)
		await _slide(1, center + start, center + finish)
		await _finger(0 if spread else 1, center - finish if spread else center + finish, false)
		await _finger(1 if spread else 0, center + finish if spread else center - finish, false)
		await _wait_frames(3)
		var expected := zoom * 2 if spread else zoom
		var after: Vector2 = canvas.get_screen_transform() * canvas.call("CellCenter", 1038)
		if canvas.get("TileZoom") != expected or after.distance_to(center) > 1:
			_fail("Pinch lost zoom or midpoint. Expected %d, got %s at %s" % [expected, canvas.get("TileZoom"), after])
			return false
		if dungeon.get("LiveTurnCount") != turn or dungeon.get("LiveHeroCell") != 1037:
			_fail("Pinch submitted a map tap.")
			return false
	return true


func _finger(index: int, point: Vector2, pressed: bool) -> void:
	var event := InputEventScreenTouch.new()
	event.index = index
	event.pressed = pressed
	event.position = point
	Input.parse_input_event(event)
	Input.flush_buffered_events()
	await process_frame


func _slide(index: int, start: Vector2, finish: Vector2) -> void:
	var drag := InputEventScreenDrag.new()
	drag.index = index
	drag.position = finish
	drag.relative = finish - start
	Input.parse_input_event(drag)
	Input.flush_buffered_events()
	await process_frame


func _tap(page: Node, target: String) -> bool:
	var button := _find_button(page, target)
	if button == null:
		return false
	if not button.is_visible_in_tree() or button.disabled:
		_fail("Touch target unavailable: " + target)
		return false
	if not _check_in_bounds(button, target):
		return false
	await _touch(button.get_screen_transform() * (button.size * .5))
	return true


func _touch(point: Vector2, drag_step := Vector2.ZERO) -> void:
	await _finger(0, point, true)
	if drag_step != Vector2.ZERO:
		for i in range(2):
			await _slide(0, point, point + drag_step)
			point += drag_step
	await _finger(0, point, false)
