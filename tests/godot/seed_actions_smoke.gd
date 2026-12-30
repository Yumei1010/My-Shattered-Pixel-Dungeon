extends "res://tests/godot/desktop_ui_smoke.gd"

# 参数是 301004 / seed_starflower x3 / action none 生成的实验室存档。
func _run() -> void:
	var args := OS.get_cmdline_user_args()
	var folder := ProjectSettings.globalize_path("res://artifacts/smoke-seed-actions")
	var slot := folder.path_join("slot_1.json")
	if args.is_empty() or not FileAccess.file_exists(args[0]):
		_fail("Expected the isolated starflower SewerLab save path.")
		return
	DirAccess.make_dir_recursive_absolute(folder)
	_clear_directory(folder)
	if DirAccess.copy_absolute(args[0], slot) != OK:
		_fail("Cannot prepare the seed action test slot.")
		return
	OS.set_environment("SPD_SAVE_DIR", folder)
	if change_scene_to_file(TITLE_SCENE_PATH) != OK:
		_fail("Cannot load title page for seed test.")
		return
	var page := await _continue_seed_slot()
	if page == null:
		return
	var here := int(page.get("LiveHeroCell"))
	if here != 908 or page.get("LiveTurnCount") != 0:
		_fail("Unexpected seed fixture. Check seed, depth and action.")
		return
	await _click_control(_find_button(page, "SeedPouch"))
	await _wait_frames(3)
	if not await _use_seed(page, "Plant", false):
		return
	if not await _settled(page, 1):
		return
	_find_button(page, "WaitToolButton").emit_signal("pressed")
	if not await _settled(page, 2):
		return
	if not await _use_seed(page, "Throw", true):
		return
	_click_sample_cell(page, here)
	await _wait_frames(3)
	if page.get("IsAimingMode") or page.get("LiveTurnCount") != 2:
		_fail("Throw cancellation consumed a turn or remained in aim mode.")
		return
	if not await _save_slot(page):
		return
	if not _check_save(slot, here, 2, false):
		return
	page = await _continue_seed_slot()
	if page == null:
		return
	await _capture_save("seed-planted")
	_click_sample_cell(page, here)
	if not await _settled(page, 3):
		return
	await _click_control(_find_button(page, "SeedPouch"))
	await _wait_frames(3)
	if not await _use_seed(page, "Throw", false):
		return
	# 固定样本中目标格 868 位于英雄 908 左上一格。
	_click_sample_cell(page, 868)
	if not await _settled(page, 4):
		return
	await _capture_save("seed-thrown")
	if not await _save_slot(page) or not _check_save(slot, 868, 1, true):
		return
	await _close_saved_sample("SEED ACTIONS SMOKE PASS: plant, wait, cancel, save, resume, trample, throw and verify.")


# 镜头跟随和 HUD 布局会让英雄偏离画布中心。按实际格心投递鼠标事件。
func _sample_cell_position(page: Node, cell: int) -> Vector2:
	var canvas := page.find_child("DungeonCanvas", true, false) as Control
	return canvas.get_global_transform_with_canvas() * canvas.call("CellCenter", cell)


func _click_sample_cell(page: Node, cell: int) -> void:
	var canvas := page.find_child("DungeonCanvas", true, false) as Control
	var pos := _sample_cell_position(page, cell)
	var local := canvas.get_global_transform_with_canvas().affine_inverse() * pos
	if canvas.call("CellAtPoint", local) != cell:
		_fail("Projected click missed the expected cell %d." % cell)
		return
	for pressed in [true, false]:
		var event := InputEventMouseButton.new()
		event.button_index = MOUSE_BUTTON_LEFT
		event.position = pos
		event.global_position = pos
		event.pressed = pressed
		root.push_input(event, true)


func _continue_seed_slot() -> Node:
	var title := await _wait_for_scene_name("TitlePage", 300)
	if not title:
		return null
	if not await _wait_sample_save(title):
		return null
	_find_button(title, "PlayButton").emit_signal("pressed")
	await _wait_frames(5)
	_find_button(title, "SavedRun_slot_1").emit_signal("pressed")
	await _wait_frames(5)
	_find_button(title, "ContinueSavedRunButton").emit_signal("pressed")
	var page := await _wait_for_scene_name("DungeonPage", 300)
	if not page:
		return null
	for i in 300:
		await process_frame
		if page.get("HasLiveDungeonSnapshot"):
			await create_timer(.35).timeout
			return page
	_fail("Missing live seed snapshot.")
	return null


func _settled(page: Node, turn: int) -> bool:
	for i in 240:
		await process_frame
		if page.get("LiveTurnCount") == turn and not page.get("IsPresenting") and not page.get("HasPendingIntentRequest"):
			await _wait_frames(5)
			return true
	_fail("Seed action expected turn %d, got %s." % [turn, page.get("LiveTurnCount")])
	return false


func _use_seed(page: Node, key: String, quick: bool) -> bool:
	await _click_control(_find_button(page, "Items1"), MOUSE_BUTTON_RIGHT if quick else MOUSE_BUTTON_LEFT)
	await _wait_frames(6)
	var popup := page.find_child("ItemContext" if quick else "ItemDetail", true, false)
	if not popup or not popup.find_child("ActionPlant", true, false) or not popup.find_child("ActionThrow", true, false):
		_fail("The seed menu must offer both planting and throwing.")
		return false
	await _capture_save("seed-" + ("context" if quick else "detail"))
	await _click_control(_find_button(popup, "Action" + key))
	await _wait_frames(3)
	if page.get("IsAimingMode") != (key == "Throw"):
		_fail("Wrong aim state after " + key)
		return false
	return true


func _save_slot(page: Node) -> bool:
	_find_button(page, "PauseMenuButton").emit_signal("pressed")
	await _wait_frames(3)
	_find_button(page, "SaveAndReturnButton").emit_signal("pressed")
	return await _wait_for_scene_name("TitlePage", 300) != null


func _check_save(slot: String, cell: int, count: int, blessed: bool) -> bool:
	var data: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(slot))
	var hero: Dictionary = data.dungeon.hero
	var seeds: Array = hero.backpack.filter(func(i): return i.definitionId == "seed_starflower")
	var plants: Array = data.dungeon.floors[0].plants.filter(func(p): return p.kindId == "starflower")
	var has_bless: bool = hero.buffs.any(func(b): return b.kindId == "bless")
	if seeds.size() != 1 or seeds[0].quantity != count or plants.size() != 1 or plants[0].cell != cell or has_bless != blessed:
		_fail("Wrong seed quantity, planted cell or blessing after save: %s / %s / %s" % [seeds, plants, hero.buffs])
		return false
	return true


func _wait_sample_save(title: Node) -> bool:
	# 槽位摘要涉及异步读盘。无头模式下 300 帧可能早于最后一个请求返回。
	var deadline := Time.get_ticks_msec() + 15000
	while Time.get_ticks_msec() < deadline:
		await process_frame
		if not is_instance_valid(title) or current_scene != title:
			_fail("Title changed while reading the sample save.")
			return false
		if title.get("HasCachedSave"):
			return true
	_fail("Saved run missing after waiting for the title page slot summaries.")
	return false


func _close_saved_sample(marker: String) -> void:
	if await _wait_sample_save(current_scene):
		await _close_dungeon_sample(marker)
