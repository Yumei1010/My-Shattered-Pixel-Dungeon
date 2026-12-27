extends "res://tests/godot/seed_actions_smoke.gd"

# SewerLab 301004 / mage / wand +2 / identified / action none
func _run() -> void:
	var args := OS.get_cmdline_user_args()
	var folder := ProjectSettings.globalize_path("res://artifacts/smoke-staff-actions")
	var slot := folder.path_join("slot_1.json")
	if args.is_empty() or not FileAccess.file_exists(args[0]):
		_fail("Expected a mage SewerLab fixture.")
		return
	DirAccess.make_dir_recursive_absolute(folder)
	_clear_directory(folder)
	if DirAccess.copy_absolute(args[0], slot) != OK:
		_fail("Cannot copy staff fixture to the isolated slot.")
		return
	var initial: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(slot)).dungeon.hero
	var sources: Array = initial.backpack.filter(func(i): return i.definitionId in ["wand_frost", "wand_fireblast", "wand_of_regrowth", "wand_disintegration"])
	if sources.size() != 1 or initial.equippedWeapon.get("imbuedWandId") != "wand_magic_missile":
		_fail("Wrong mage starter or wand.")
		return
	var spell := str(sources[0].definitionId)
	var cost := 2 if spell in ["wand_fireblast", "wand_of_regrowth"] else 1
	OS.set_environment("SPD_SAVE_DIR", folder)
	if change_scene_to_file(TITLE_SCENE_PATH) != OK:
		_fail("Cannot open title page.")
		return
	var page := await _continue_seed_slot()
	if not page:
		return
	for step in ["picker", "confirm", "apply"]:
		if not await _press_staff_button(page, "Equipment0") or not await _press_staff_button(page, "ActionImbue"):
			return
		var picker := page.find_child("SelectionPrompt", true, false) as Label
		if not picker or not picker.is_visible_in_tree() or not _find_button(page, "Items0").disabled:
			_fail("Missing staff picker or invalid target enabled.")
			return
		if step == "picker":
			_close_top()
			await _wait_frames(5)
		else:
			if not await _press_staff_button(page, "Items3"):
				return
			var confirm := page.find_child("StaffConfirm", true, false)
			if not confirm:
				_fail("Missing staff confirmation.")
				return
			if step == "confirm":
				await _capture_save("staff-confirm")
			if not await _press_staff_button(confirm, "CancelImbue" if step == "confirm" else "ConfirmImbue"):
				return
		if not await _settled(page, 0):
			return
		if page.find_child("StaffConfirm", true, false) or picker.visible or page.get("IsAimingMode"):
			_fail("Staff choice did not close cleanly.")
			return
		if step == "confirm":
			if not await _save_slot(page):
				return
			var canceled: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(slot)).dungeon.hero
			if canceled.equippedWeapon != initial.equippedWeapon or canceled.backpack != initial.backpack:
				_fail("Cancel mutated inventory.")
				return
			page = await _continue_seed_slot()
			if not page:
				return
	if not await _press_staff_button(page, "Equipment0"):
		return
	await _capture_save("staff-detail")
	if not await _press_staff_button(page, "ActionZap"):
		return
	for expected in [false, true]:
		if page.get("IsAimingMode") == expected or not await _press_staff_button(page, "QuickSlotButton_7"):
			_fail("Weapon and shortcut did not share the same aim.")
			return
		if page.get("IsAimingMode") != expected or page.get("LiveTurnCount") != 0:
			_fail("Wrong aim or turn after using staff shortcut.")
			return
	var canvas := page.find_child("DungeonCanvas", true, false) as Control
	var pos := canvas.get_global_rect().get_center() - Vector2.ONE * 16 * int(canvas.get("TileZoom"))
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	root.push_input(motion, true)
	await _wait_frames(4)
	var prompt := page.get_node("DungeonHud/ThrowPrompt/Prompt") as Label
	if not prompt.is_visible_in_tree() or prompt.text.is_empty() or page.get_node("AimBannerPanel").visible:
		_fail("Aiming a staff should only show the compact target prompt.")
		return
	await _capture_save("staff-aim-" + spell)
	for pressed in [true, false]:
		var event := InputEventMouseButton.new()
		event.button_index = MOUSE_BUTTON_LEFT
		event.position = pos
		event.global_position = pos
		event.pressed = pressed
		root.push_input(event, true)
	if not await _settled(page, 1) or not await _save_slot(page):
		return
	var saved: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(slot)).dungeon.hero
	var staff: Dictionary = saved.equippedWeapon
	if staff.itemId != initial.equippedWeapon.itemId or staff.imbuedWandId != spell or staff.level != 2 or staff.maxCharges != 5 or staff.curCharges != 5 - cost or staff.partialCharge <= 0:
		_fail("Incorrect charge, level, identity or spell after one zap.")
		return
	if saved.quickSlots[6].itemId != staff.itemId or saved.backpack.any(func(i): return i.itemId == sources[0].itemId):
		_fail("Stale shortcut or duplicated wand.")
		return
	page = await _continue_seed_slot()
	if not page or page.get("LiveTurnCount") != 1 or not await _press_staff_button(page, "QuickSlotButton_7") or not page.get("IsAimingMode"):
		_fail("Committed staff did not resume.")
		return
	await _close_dungeon_sample(str("STAFF ACTIONS SMOKE PASS: ", spell, " cancel, confirm, weapon, shortcut, zap, save and resume."))


func _press_staff_button(scope: Node, key: String) -> bool:
	var button := _find_button(scope, key)
	if not button or not _check_in_bounds(button, key):
		return false
	await _click_control(button)
	await _wait_frames(6)
	return true
