extends "res://tests/godot/seed_actions_smoke.gd"

# SewerLab 固定样本 301004、深度 1、Empty、三瓶同种合剂、action none。
func _run() -> void:
	var args := OS.get_cmdline_user_args()
	var folder := ProjectSettings.globalize_path("res://artifacts/smoke-potion-actions")
	var slot := folder.path_join("slot_1.json")
	if args.is_empty() or not FileAccess.file_exists(args[0]):
		_fail("Expected the isolated potion SewerLab save path.")
		return
	DirAccess.make_dir_recursive_absolute(folder)
	_clear_directory(folder)
	if DirAccess.copy_absolute(args[0], slot) != OK:
		_fail("Cannot prepare the potion action test slot.")
		return
	var source: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(slot))
	var hero: Dictionary = source.dungeon.hero
	var id: String = hero.backpack[3].definitionId
	var dragon := id == "potion_of_dragons_breath"
	var mastery := id == "potion_of_mastery"
	OS.set_environment("SPD_SAVE_DIR", folder)
	if change_scene_to_file(TITLE_SCENE_PATH) != OK:
		_fail("Cannot load title page for potion test.")
		return
	var page := await _continue_seed_slot()
	if page == null:
		return
	await _drink(page)
	var picker := page.find_child("SelectionPrompt", true, false) as Label
	for i in 300:
		await process_frame
		if (mastery and picker.visible) or (dragon and page.get("IsAimingMode")) or page.find_child("PotionChoice", true, false):
			break
	await _wait_frames(5)
	if page.get("LiveTurnCount") != 0 or (mastery and not picker.visible) or (dragon and not page.get("IsAimingMode")):
		_fail("Unknown potion failed to open a choice before turn advancement.")
		return
	if page.get_node("DungeonCanvas").get("ActivePopupCount") != 0:
		_fail("Identifying a potion before target selection must not spawn floating text.")
		return
	await _capture_save(id)
	if mastery or dragon:
		if dragon: await _click_control(_find_button(page, "CancelThrow"))
		else: _close_top()
		await _wait_frames(5)
		var confirm := page.find_child("PotionDiscardConfirm", true, false)
		if not confirm or page.get("LiveTurnCount") != 0:
			_fail("Spent potion needs an explicit discard confirmation.")
			return
		await _click_control(_find_button(confirm, "KeepPotion"))
		await _wait_frames(5)
	var key := "Equipment0" if mastery else "Inspire1"
	if not dragon:
		var target := _find_button(page, key)
		if not target or not _check_in_bounds(target, key): return
		if target.disabled:
			_fail("Expected an enabled potion target.")
			return
		if mastery and (not picker.visible or not _find_button(page, "Items3").disabled):
			_fail("Mastery selector failed to exclude the potion.")
			return
		await _click_control(target)
		await _wait_frames(4)
	if dragon:
		if not page.get("IsAimingMode"):
			_fail("Expected a direction picker.")
			return
		await _capture_save("potion-breath-aim")
		var canvas := page.find_child("DungeonCanvas", true, false) as Control
		var pos := canvas.get_global_rect().get_center() - Vector2.ONE * 16 * int(canvas.get("TileZoom"))
		for pressed in [true, false]:
			var event := InputEventMouseButton.new()
			event.button_index = MOUSE_BUTTON_LEFT
			event.position = pos
			event.global_position = pos
			event.pressed = pressed
			root.push_input(event, true)
	if not await _settled(page, 1):
		return
	await _click_control(_find_button(page, "Items3"))
	await _wait_frames(5)
	await _click_control(_find_button(page, "ActionThrow"))
	await _wait_frames(5)
	var warning := page.find_child("PotionConfirm", true, false)
	if not warning or page.get("IsAimingMode") or page.get("LiveTurnCount") != 1:
		_fail("Known beneficial potion must warn before targeting.")
		return
	await _click_control(_find_button(warning, "CancelPotion"))
	await _wait_frames(5)
	await _drink(page)
	await _wait_frames(5)
	if dragon:
		if not page.get("IsAimingMode"):
			_fail("Known dragon breath skipped aiming.")
			return
		await _click_control(_find_button(page, "CancelThrow"))
	else:
		if (mastery and not picker.visible) or (not mastery and not page.find_child("PotionChoice", true, false)) or not _find_button(page, key).disabled:
			_fail("Repeated mastery or inspiration should be unavailable.")
			return
		_close_top()
	await _wait_frames(5)
	if page.get("LiveTurnCount") != 1 or picker.visible or page.get("IsAimingMode") or page.find_child("PotionChoice", true, false) or page.find_child("PotionDiscardConfirm", true, false):
		_fail("Cancellation left an active picker or consumed a turn.")
		return
	if not await _save_slot(page):
		return
	var saved: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(slot))
	hero = saved.dungeon.hero
	if hero.has("pendingPotion") or hero.backpack[3].quantity != 2 or (mastery and not hero.equippedWeapon.bonuses.mastered) or (not mastery and not dragon and hero.warrior.inspiredTiers != 1):
		_fail("Unexpected potion outcome after save.")
		return
	page = await _continue_seed_slot()
	if not page or page.get("LiveTurnCount") != 1 or page.find_child("PotionChoice", true, false):
		_fail("Potion result did not resume cleanly.")
		return
	await _close_dungeon_sample(str("POTION ACTIONS SMOKE PASS: ", id, " identify, choose, cancel, save and resume."))


func _drink(page: Node) -> void:
	await _click_control(_find_button(page, "Items3"))
	await _wait_frames(5)
	var detail := page.find_child("ItemDetail", true, false)
	if not detail or not detail.find_child("ActionThrow", true, false):
		_fail("Potion detail or throw action is missing.")
		return
	await _click_control(_find_button(detail, "ActionUse"))
