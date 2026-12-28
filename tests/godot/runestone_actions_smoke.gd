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
	for cancel in [true, false]:
		await _click_control(_find_button(page, "SeedPouch"))
		await _wait_frames(5)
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
			var prompt := page.find_child("SelectionPrompt", true, false) as Label
			if not prompt or not prompt.is_visible_in_tree() or prompt.text.is_empty() or not _find_button(page, "Items0").disabled:
				_fail("Missing stone bag prompt or invalid waterskin target enabled.")
				return
			var target := _find_button(page, "Items1" if intuition else "Equipment0")
			if target.disabled or not _check_in_bounds(target, "Stone target"):
				_fail("Stone target was unavailable.")
				return
			if intuition or augment:
				await _click_control(target)
				await _wait_frames(5)
				var modal := page.find_child("StoneOption", true, false)
				if not modal or prompt.visible:
					_fail("Expected a second choice for " + id)
					return
				if intuition:
					target = _find_button(modal, "ConfirmGuess")
					if not target.disabled or target.visible or modal.find_child("Guess_potion_healing", true, false):
						_fail("Premature confirmation or already known warrior healing potion offered.")
						return
					var previous := ""
					for guess in ["potion_frost", "potion_strength"]:
						var candidate := _find_button(modal, "Guess_" + guess)
						if not candidate.get_node("TypeIcon").texture or not _check_in_bounds(candidate, guess):
							_fail("Missing guess icon or offscreen choice.")
							return
						await _click_control(candidate)
						await _wait_frames(3)
						var label := target.get_node("GuessName") as Label
						if page.get("LiveTurnCount") != 0 or target.disabled or not target.is_visible_in_tree() or label.text.is_empty() or label.text == previous:
							_fail("Changing a guess did not update its preview or consumed a turn.")
							return
						previous = label.text
				else:
					target = _find_button(modal, "AugmentSpeed")
				if not _check_in_bounds(target, "Stone option"):
					return
			if cancel:
				await _capture_save(id)
				await _sewer_key(KEY_ESCAPE)
				if augment:
					await _wait_frames(5)
					if not prompt.is_visible_in_tree() or page.get("LiveTurnCount") != 0:
						_fail("Backing out of the augment choice should resume equipment selection.")
						return
					await _sewer_key(KEY_ESCAPE)
			else:
				await _click_control(target)
		await _wait_frames(5)
		if cancel and (page.get("LiveTurnCount") != 0 or page.get("IsAimingMode") or page.find_child("SelectionPrompt", true, false).visible or page.find_child("StoneOption", true, false)):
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
	await _close_dungeon_sample(str("RUNESTONE ACTIONS SMOKE PASS: ", id, " cancel, apply, save and resume."))
