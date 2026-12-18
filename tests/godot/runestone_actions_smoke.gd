extends "res://tests/godot/seed_actions_smoke.gd"

# 301004 / depth 1 / Empty / quantity 3 / action none。只调整隔离槽中的候选，保留随机流原文。
func _run() -> void:
	var args := OS.get_cmdline_user_args()
	var folder := ProjectSettings.globalize_path("res://artifacts/smoke-runestone-actions")
	var slot := folder.path_join("slot_1.json")
	if args.is_empty() or not FileAccess.file_exists(args[0]):
		_fail("Expected the isolated runestone SewerLab save path.")
		return
	DirAccess.make_dir_recursive_absolute(folder)
	_clear_directory(folder)
	var raw := FileAccess.get_file_as_string(args[0])
	var source: Dictionary = JSON.parse_string(raw)
	var hero: Dictionary = source.dungeon.hero
	var id: String = hero.backpack[3].definitionId
	var intuition := id == "stone_of_intuition"
	var detect := id == "stone_of_detect_magic"
	var augment := id == "stone_of_augmentation"
	var flock := id == "stone_of_flock"
	if intuition or detect:
		var first := raw.find('"definitionId": "ration"' if intuition else '"definitionId": "worn_shortsword"')
		var last := raw.find('"missileSetId"', first)
		if first < 0 or last < first:
			_fail("Unexpected inventory fixture.")
			return
		var item := raw.substr(first, last - first)
		if intuition:
			item = item.replace('"ration"', '"potion_strength"').replace('"identified": true', '"identified": false')
		else:
			item = item.replace('"cursedKnown": true', '"cursedKnown": false')
		raw = raw.left(first) + item + raw.substr(last)
	var writer := FileAccess.open(slot, FileAccess.WRITE)
	writer.store_string(raw)
	writer.close()
	OS.set_environment("SPD_SAVE_DIR", folder)
	if change_scene_to_file(TITLE_SCENE_PATH) != OK:
		_fail("Cannot load title page for runestone test.")
		return
	var page := await _continue_seed_slot()
	if not page:
		return
	await _click_control(_find_button(page, "SeedPouch"))
	await _wait_frames(5)
	for cancel in [true, false]:
		await _click_control(_find_button(page, "Items1"))
		await _wait_frames(5)
		var detail := page.find_child("ItemDetail", true, false)
		if not detail or not detail.find_child("ActionThrow", true, false) or (flock and detail.find_child("ActionUse", true, false)):
			_fail("Runestone detail is missing or has unexpected actions.")
			return
		await _click_control(_find_button(detail, "ActionThrow" if flock else "ActionUse"))
		await _wait_frames(5)
		if flock:
			if not page.get("IsAimingMode"):
				_fail("Expected stone aiming.")
				return
			var canvas := page.find_child("DungeonCanvas", true, false) as Control
			if cancel:
				await _click_control(canvas)
			else:
				var pos := canvas.get_global_rect().get_center() - Vector2.ONE * 16 * int(canvas.get("TileZoom"))
				for pressed in [true, false]:
					var event := InputEventMouseButton.new()
					event.button_index = MOUSE_BUTTON_LEFT
					event.position = pos
					event.global_position = pos
					event.pressed = pressed
					root.push_input(event, true)
		else:
			var modal := page.find_child("StoneChoice", true, false)
			if not modal:
				_fail("Missing stone item picker.")
				return
			var key := "StoneTarget%d" % (hero.backpack[1].itemId if intuition else hero.equippedWeapon.itemId)
			if intuition or augment:
				await _click_control(_find_button(modal, key))
				await _wait_frames(5)
				modal = page.find_child("StoneOption", true, false)
				key = "Guess_potion_strength" if intuition else "AugmentSpeed"
			if not modal:
				_fail("Expected a second choice for " + id)
				return
			if not _check_in_bounds(_find_button(modal, key), key):
				return
			if cancel:
				await _capture_save(id)
			await _click_control(_find_button(modal, "ModalCloseButton" if cancel else key))
		await _wait_frames(5)
		if cancel and (page.get("LiveTurnCount") != 0 or page.get("IsAimingMode") or page.find_child("StoneChoice", true, false) or page.find_child("StoneOption", true, false)):
			_fail("Cancelling a stone action changed the turn or left the picker open.")
			return
	if not await _settled(page, 1) or not await _save_slot(page):
		return
	var saved: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(slot))
	hero = saved.dungeon.hero
	var applied: bool = hero.equippedWeapon.has("modifier")
	if intuition:
		applied = hero.get("intuitionUsed", false) and hero.backpack[1].identified
	elif detect:
		applied = hero.equippedWeapon.cursedKnown
	elif augment:
		applied = hero.equippedWeapon.get("augment", 0) == 1
	elif flock:
		applied = saved.dungeon.floors[0].mobs.any(func(m): return m.kindId == "sheep" and m.cell == 868)
	if not applied or hero.backpack[3].quantity != (3 if intuition else 2):
		_fail("Unexpected stone effect or quantity after save.")
		return
	page = await _continue_seed_slot()
	if not page or page.get("LiveTurnCount") != 1 or page.get("IsAimingMode"):
		_fail("Runestone action failed to resume.")
		return
	if flock:
		if page.get("LiveVisibleMobCount") < 1:
			_fail("Flock absent from the visible snapshot.")
			return
		await _capture_save(id)
	print("RUNESTONE ACTIONS SMOKE PASS: ", id, " cancel, apply, save and resume.")
	quit(0)
