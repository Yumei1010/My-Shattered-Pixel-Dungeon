extends "res://tests/godot/p502_canvas_smoke.gd"

const FOLDER = "res://artifacts/p5/P5-02-A-01/test-saves"


func _run() -> void:
	if not FileAccess.file_exists(FOLDER + "/slot_1.json"):
		_fail("Prepare the test slot with p502_room.py first.")
		return
	var auto_stack := "--auto-stack" in OS.get_cmdline_user_args()
	var stacked := "--stack" in OS.get_cmdline_user_args()
	var keypad := "--keypad" in OS.get_cmdline_user_args()
	var selection := "--selection" in OS.get_cmdline_user_args()
	var wounded := "--wounded" in OS.get_cmdline_user_args()
	var slot_dir := ProjectSettings.globalize_path(FOLDER)
	if wounded or stacked or auto_stack:
		var variant := "wounded" if wounded else ("auto" if auto_stack else "stack")
		slot_dir = slot_dir.path_join(variant)
		DirAccess.make_dir_recursive_absolute(slot_dir)
		if DirAccess.copy_absolute(ProjectSettings.globalize_path(FOLDER + "/" + variant + ".json"), slot_dir.path_join("slot_1.json")) != OK:
			_fail("Could not prepare the test slot")
			return
		# 点击坐标按样本的二倍缩放记录，变体也必须使用同一份显示设置。
		var prefs := ProjectSettings.globalize_path(FOLDER + "/desktop.json")
		if DirAccess.copy_absolute(prefs, slot_dir.path_join("desktop.json")) != OK:
			_fail("Could not prepare the test zoom")
			return
	var page := await _open_test_slot(slot_dir)
	if not page: return
	var search := _find_button(page, "SearchToolButton")
	var wait := _find_button(page, "WaitToolButton")
	var loot := _find_button(page, "LootButton")
	var danger := _find_button(page, "DangerButton")
	var badge := page.get_node("DungeonHud/Dock/InventoryPane/Items/Items1/Badge") as Label
	if not badge:
		_fail("Missing ration badge")
		return
	if not await _check_state(page, 0, 1037): return
	if wounded:
		await _check_interrupt(page, wait)
		return
	if selection:
		await _click_control(search)
		await _sewer_key(KEY_KP_6)
		if page.get("IsExamining") or not await _check_state(page, 0, 1037):
			_fail("Direction key should only cancel examination")
			return
		await _click_control(_find_button(page, "QuickSlotButton_1"))
		if not page.get("IsAimingMode"):
			_fail("Expected the throwing stone to start aiming")
			return
		await _sewer_key(KEY_KP_4)
		if page.get("IsAimingMode") or not await _check_state(page, 0, 1037):
			_fail("Direction key should only cancel aiming")
			return
		await _sewer_key(KEY_KP_4)
		if not await _check_state(page, 1, 1036): return
		print("P5-02 SELECTION PASS")
		quit(0)
		return
	# No enemies. Two walking turns and one distinct collection.
	await _tap(Vector2(544, 306))
	if not await _check_state(page, 3, 1039): return
	if auto_stack:
		if badge.text != "2" or danger.visible or not loot.visible:
			_fail("Automatic pickup should leave the lower potion")
			return
		await _tap(Vector2(937, 360))
		if not await _check_state(page, 4, 1039): return
		if loot.visible:
			_fail("Explicit pickup should clear the remaining potion")
			return
		print("P5-02 AUTO STACK PASS")
		quit(0)
		return
	if badge.text != "2" or danger.visible or loot.visible:
		_fail("Expected two rations without danger or loot tags. Badge " + badge.text)
		return
	await _tap(Vector2(672, 306))
	if not await _check_state(page, 6, 1042): return
	if not danger.visible or loot.visible or badge.text != "2":
		_fail("Walk did not stop on discovering the rat")
		return
	if keypad:
		for i in 3:
			await _sewer_key(KEY_KP_6)
			if not await _check_state(page, 7 + i, 1043 + i): return
	else:
		await _tap(Vector2(576, 306))
	if not await _check_state(page, 9, 1045): return
	if not loot.visible or badge.text != "2" or not loot.get_global_rect().has_point(Vector2(937, 360)):
		_fail("Visible enemy must leave the ration for explicit pickup " + str(loot.get_global_rect()))
		return
	await _tap(Vector2(937, 360))
	if not await _check_state(page, 10, 1045): return
	if stacked:
		if not loot.visible or badge.text != "3":
			_fail("Expected the lower potion to remain after picking up the ration")
			return
		var food := (badge.get_node("../Glyph").texture as AtlasTexture).region
		var potion := (loot.get_node("Glyph").texture as AtlasTexture).region
		await _sewer_key(KEY_ENTER)
		if not await _check_state(page, 11, 1045): return
		# The inventory is sorted again after picking up the potion.
		var contents := {}
		for slot in badge.get_parent().get_parent().get_children():
			var icon := slot.get_node("Glyph").texture as AtlasTexture
			if icon: contents[icon.region] = slot.get_node("Badge").text
		print("P502 stack loot=", loot.visible, " food=", contents.get(food), " potion=", contents.has(potion))
		if loot.visible or contents.get(food) != "3" or not contents.has(potion):
			_fail("The second pickup should clear the tag and preserve both inventory entries")
			return
		print("P5-02 STACK PASS")
		quit(0)
		return
	if loot.visible or badge.text != "3":
		_fail("The blue loot tag failed to collect exactly once")
		return
	print("P5-02 PICKUP PASS")
	await _click_control(search)
	var cancel := _find_button(page, "CancelExamine")
	if not cancel or not cancel.get_global_rect().has_point(Vector2(543, 506)):
		_fail("Examine cancel missed its reference point")
		return
	await _click_control(cancel)
	if page.get("IsExamining"):
		_fail("Examine cancel was ignored")
		return
	if not await _check_state(page, 10, 1045): return
	await _click_control(search)
	await _tap(Vector2(640, 303))
	if not page.find_child("CellInfo", true, false) or page.get("IsExamining"):
		_fail("Examining the rat did not open its detail")
		return
	await _sewer_key(KEY_KP_6)
	_close_top()
	await _wait_frames(5)
	await _tap(Vector2(640, 303), MOUSE_BUTTON_RIGHT)
	if not page.find_child("CellPrimary", true, false):
		_fail("Rat right-click menu missing")
		return
	_close_top()
	await _wait_frames(5)
	if not await _check_state(page, 10, 1045): return
	await _click_control(wait)
	if not await _check_state(page, 11, 1045): return
	await _hold(search)
	if not await _check_state(page, 12, 1045): return
	if search.button_pressed:
		_fail("Search remained pressed after holding and releasing during feedback")
		return
	await _hold(_find_button(page, "QuickSlotButton_1"))
	if page.get("IsAimingMode") or not page.find_child("SelectionPrompt", true, false).is_visible_in_tree():
		_fail("Long-press did not isolate the quickslot binder")
		return
	_close_top()
	await _wait_frames(4)
	var pos := wait.get_global_rect().get_center()
	_move(pos)
	_button(pos, true)
	page.notification(NOTIFICATION_APPLICATION_FOCUS_OUT)
	_button(pos, false)
	if not await _check_state(page, 12, 1045): return
	await _hold(wait)
	if not await _check_state(page, 13, 1045) or page.get("IsResting"):
		_fail("Visible enemy did not interrupt rest")
		return
	await _click_control(search)
	if not page.get("IsExamining") or page.get("LiveTurnCount") != 13:
		_fail("First tap after holding the tools should examine without spending a turn")
		return
	var lens := search.get_global_rect().get_center()
	_button(lens, true, MOUSE_BUTTON_LEFT, true)
	_button(lens, false)
	if not await _check_state(page, 14, 1045): return
	print("P5-02 HUD PASS")
	quit(0)


func _check_interrupt(page: Node, wait: Button) -> void:
	await _sewer_key(KEY_KP_4)
	if not await _check_state(page, 1, 1036): return
	await _click_control(wait)
	if not await _check_state(page, 2, 1036): return
	await _hold(wait)
	if not page.get("IsResting") or page.get("LiveTurnCount") < 3:
		_fail("Holding Wait did not start interruptible rest")
		return
	_close_top()
	await _wait_frames(10)
	var stopped := int(page.get("LiveTurnCount"))
	if page.get("IsResting") or page.find_child("SaveAndReturnButton", true, false) or stopped >= 10:
		_fail("Esc leaked through continuous rest or rest ran to completion")
		return
	if not await _check_state(page, stopped, 1036): return
	await _sewer_key(KEY_KP_6)
	if not await _check_state(page, stopped + 1, 1037): return
	print("P5-02 REST INTERRUPT PASS")
	quit(0)


func _tap(pos: Vector2, key := MOUSE_BUTTON_LEFT) -> void:
	_move(pos)
	_button(pos, true, key)
	_button(pos, false, key)
	await _wait_frames(5)


func _hold(button: Button) -> void:
	var pos := button.get_global_rect().get_center()
	_move(pos)
	_button(pos, true)
	await create_timer(.62).timeout
	_button(pos, false)
	await _wait_frames(5)


func _check_state(page: Node, turn: int, cell: int) -> bool:
	for i in 300:
		await process_frame
		if not page.get("IsPresenting") and not page.get("HasPendingIntentRequest") and not page.get("HasAutoWalkTarget"):
			break
	await create_timer(.32).timeout
	var state := [page.get("LiveTurnCount"), page.get("LiveHeroCell")]
	print("P502 state ", state, " expected ", [turn, cell])
	if state != [turn, cell] or page.get("HasAutoWalkTarget") or page.get("HasPendingIntentRequest"):
		_fail("Wrong action count or landing cell")
		return false
	return true


func _open_test_slot(slot_dir: String) -> Node:
	OS.set_environment("SPD_SAVE_DIR", slot_dir)
	if change_scene_to_file(TITLE_SCENE_PATH) != OK:
		_fail("Cannot open title for test slot: " + slot_dir)
		return null
	var title := await _wait_for_scene_name("TitlePage")
	if not title: return null
	# 存档摘要来自异步查询，帧数随渲染后端和限帧变化。
	var deadline := Time.get_ticks_msec() + 10000
	while not title.get("HasCachedSave"):
		if Time.get_ticks_msec() >= deadline:
			_fail("Timed out waiting for cached save: " + slot_dir)
			return null
		await process_frame
	for action in ["PlayButton", "SavedRun_slot_1", "ContinueSavedRunButton"]:
		var btn := _find_button(title, action)
		if not btn: return null
		await _click_control(btn)
		await _wait_frames(5)
	var page := await _wait_for_scene_name("DungeonPage", 300)
	if not page: return null
	for i in 300:
		await process_frame
		if not page.get_node("Interlevel").visible:
			break
	return page
