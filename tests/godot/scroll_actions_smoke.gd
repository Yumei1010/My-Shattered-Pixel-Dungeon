extends "res://tests/godot/seed_actions_smoke.gd"

# SewerLab 固定样本 301004、深度 1、Empty、三张同种卷轴、action none。
func _run() -> void:
	var args := OS.get_cmdline_user_args()
	var folder := ProjectSettings.globalize_path("res://artifacts/smoke-scroll-actions")
	var slot := folder.path_join("slot_1.json")
	if args.is_empty() or not FileAccess.file_exists(args[0]):
		_fail("Expected the isolated scroll SewerLab save path.")
		return
	DirAccess.make_dir_recursive_absolute(folder)
	_clear_directory(folder)
	if DirAccess.copy_absolute(args[0], slot) != OK:
		_fail("Cannot prepare the scroll action test slot.")
		return
	var source: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(slot))
	var hero: Dictionary = source.dungeon.hero
	var id: String = hero.backpack[3].definitionId
	var song := id == "scroll_of_sirens_song"
	var enchant := id == "scroll_of_enchantment"
	var morph := id == "scroll_of_metamorphosis"
	if song:
		# 只移动首只老鼠到左上相邻空格，保留 64 位随机流原文。
		var raw := FileAccess.get_file_as_string(slot)
		var floor_data: Dictionary = source.dungeon.floors[0]
		var rat: Dictionary = floor_data.mobs[0]
		var original := '"cell": %d,' % rat.cell
		if rat.kindId != "rat" or raw.count(original) != 1 or floor_data.mobs.any(func(m): return m.cell == 868):
			_fail("Unexpected rat fixture.")
			return
		var writer := FileAccess.open(slot, FileAccess.WRITE)
		writer.store_string(raw.replace(original, '"cell": 868,'))
		writer.close()
	OS.set_environment("SPD_SAVE_DIR", folder)
	if change_scene_to_file(TITLE_SCENE_PATH) != OK:
		_fail("Cannot load title page for scroll test.")
		return
	var page := await _continue_seed_slot()
	if page == null:
		return
	await _read_scroll(page)
	var modal: Node
	var picker := page.find_child("SelectionPrompt", true, false) as Label
	var inventory := not song and not morph
	for i in 300:
		await process_frame
		modal = (page if picker.visible else null) if inventory else page.find_child("ScrollChoice", true, false)
		if modal:
			break
	if not modal or page.get("LiveTurnCount") != 0:
		_fail("Unknown scroll failed to open a choice before turn advancement.")
		return
	await _wait_frames(5)
	await _capture_save(id)
	_close_top()
	await _wait_frames(5)
	var confirm := page.find_child("ScrollDiscardConfirm", true, false)
	if not confirm or page.get("LiveTurnCount") != 0:
		_fail("Spent scroll needs an explicit discard confirmation.")
		return
	await _click_control(_find_button(confirm, "KeepChoosing"))
	await _wait_frames(5)
	modal = (page if picker.visible else null) if inventory else page.find_child("ScrollChoice", true, false)
	if not modal or page.get("LiveTurnCount") != 0:
		_fail("Failed to return to pending scroll.")
		return
	var key := "TalentSlot1" if morph else ("AimSong" if song else "Equipment0")
	var button := _find_button(modal, key)
	if not button or not _check_in_bounds(button, key):
		return
	await _click_control(button)
	await _wait_frames(4)
	if id == "scroll_upgrade":
		await _click_control(_find_button(page, "ConfirmUpgrade"))
		if not await _settled(page, 1): return
		for i in 120:
			await process_frame
			if page.find_child("ConfirmUpgrade", true, false): break
		var back := _find_button(page, "UpgradeBack")
		if not back: return
		await _click_control(back)
		await _wait_frames(5)
		if not picker.visible:
			_fail("Returning from the second upgrade did not restore selection")
			return
		_close_top()
		await _wait_frames(5)
	if song:
		if not page.get("IsAimingMode"):
			_fail("Expected a direction picker.")
			return
		await _capture_save("scroll-song-aim")
		var canvas := page.find_child("DungeonCanvas", true, false) as Control
		var pos := canvas.get_global_rect().get_center() - Vector2.ONE * 16 * int(canvas.get("TileZoom"))
		for pressed in [true, false]:
			var event := InputEventMouseButton.new()
			event.button_index = MOUSE_BUTTON_LEFT
			event.position = pos
			event.global_position = pos
			event.pressed = pressed
			root.push_input(event, true)
	if morph or enchant:
		for i in 300:
			await process_frame
			if page.find_child("ScrollOption0", true, false):
				break
		await _wait_frames(5)
		var option := _find_button(page, "ScrollOption0")
		if not option or not _check_in_bounds(option, "ScrollOption0"):
			return
		if enchant:
			var info := _find_button(page, "ScrollOption0Info")
			if not info: return
			await _click_control(info)
			await _wait_frames(5)
			var explanation := page.find_child("ItemOptionInfo", true, false)
			if not explanation or page.get("LiveTurnCount") != 0:
				_fail("Viewing an enchantment must not select it.")
				return
			if explanation.find_child("CloseInfo", true, false) or not explanation.find_child("Message", true, false):
				_fail("Enchantment info should show a message without a confirmation action.")
				return
			_close_top()
			await _wait_frames(5)
			if not is_instance_valid(option) or not option.is_visible_in_tree():
				_fail("Enchantment choices were lost after viewing details.")
				return
		await _capture_save(id + "-options")
		await _click_control(option)
	if not await _settled(page, 1):
		return
	await _read_scroll(page)
	await _wait_frames(5)
	if song:
		if not page.get("IsAimingMode"):
			_fail("Known siren song skipped aiming.")
			return
		await _click_control(page.find_child("DungeonCanvas", true, false))
	else:
		modal = (page if picker.visible else null) if inventory else page.find_child("ScrollChoice", true, false)
		if not modal or not modal.find_child(key, true, false):
			_fail("Known scroll target selection is missing.")
			return
		_close_top()
	await _wait_frames(5)
	if page.get("LiveTurnCount") != 1 or page.get("IsAimingMode") or picker.visible or page.find_child("ScrollChoice", true, false):
		_fail("Cancellation left an active picker or consumed a turn.")
		return
	if not await _save_slot(page):
		return
	var saved: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(slot))
	hero = saved.dungeon.hero
	var applied: bool = hero.equippedWeapon.level == 1
	if enchant:
		applied = hero.equippedWeapon.has("modifier")
	elif morph:
		applied = not hero.warrior.get("replacements", {}).is_empty()
	elif song:
		applied = saved.dungeon.floors[0].mobs[0].buffs.any(func(buff): return buff.kindId == "enthralled")
	if hero.has("pendingScroll") or hero.backpack[3].quantity != 2 or not applied:
		_fail("Unexpected scroll outcome after save.")
		return
	page = await _continue_seed_slot()
	if not page or page.get("LiveTurnCount") != 1 or page.find_child("ScrollChoice", true, false):
		_fail("Scroll result did not resume cleanly.")
		return
	await _close_dungeon_sample(str("SCROLL ACTIONS SMOKE PASS: ", id, " identify, choose, cancel, save and resume."))


func _read_scroll(page: Node) -> void:
	await _click_control(_find_button(page, "Items3"))
	await _wait_frames(5)
	var detail := page.find_child("ItemDetail", true, false)
	if not detail or not detail.find_child("ActionThrow", true, false):
		_fail("Scroll detail or throw action is missing.")
		return
	await _click_control(_find_button(detail, "ActionUse"))
