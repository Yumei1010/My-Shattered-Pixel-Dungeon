extends "res://tests/godot/seed_actions_smoke.gd"


func _run() -> void:
	var args := OS.get_cmdline_user_args()
	if args.is_empty() or not FileAccess.file_exists(args[0]):
		_fail("Expected the isolated SewerLab shard save.")
		return
	var raw := FileAccess.get_file_as_string(args[0])
	var hero: Dictionary = JSON.parse_string(raw).dungeon.hero
	if hero.backpack.back().definitionId != "shard_of_oblivion" or hero.equippedWeapon.definitionId != "worn_shortsword":
		_fail("Expected a warrior with a shard and starter sword.")
		return
	# 仅改隔离副本，保留长整型种子与状态。
	var start := raw.find('"equippedWeapon": {')
	var end := raw.find('"equippedArmor": {', start)
	if start < 0 or end <= start:
		_fail("Missing starter equipment.")
		return
	var weapon := raw.substr(start, end - start).replace('"identified": true', '"identified": false')
	weapon = weapon.replace('"identificationReady": false', '"identificationReady": true')
	var folder := ProjectSettings.globalize_path("res://artifacts/smoke-trinket")
	DirAccess.make_dir_recursive_absolute(folder)
	_clear_directory(folder)
	var slot := folder.path_join("slot_1.json")
	var writer := FileAccess.open(slot, FileAccess.WRITE)
	if not writer:
		_fail("Cannot create isolated shard slot.")
		return
	writer.store_string(raw.left(start) + weapon + raw.substr(end))
	writer.close()
	OS.set_environment("SPD_SAVE_DIR", folder)
	if change_scene_to_file(TITLE_SCENE_PATH) != OK:
		_fail("Cannot open title page.")
		return
	var page := await _continue_seed_slot()
	if not page:
		return
	for attempt in 2:
		for key in ["Items3", "ActionIdentify"]:
			var button := _find_button(page, key)
			if not button or not _check_in_bounds(button, key):
				return
			await _click_control(button)
			await _wait_frames(6)
		var choice := _find_button(page, "Identify%d" % hero.equippedWeapon.itemId)
		if not choice or not _check_in_bounds(choice, "Identify"):
			return
		if attempt == 0:
			await _capture_save("shard-choice")
			await _close_top()
		else:
			await _click_control(choice)
		if not await _settled(page, 0):
			return
		if page.find_child("ShardChoice", true, false):
			_fail("The shard picker stayed open.")
			return
	if not await _save_slot(page):
		return
	var saved: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(slot)).dungeon.hero
	if not saved.equippedWeapon.identified or saved.equippedWeapon.identificationReady or saved.backpack.back().itemId != hero.backpack.back().itemId:
		_fail("Identification was lost or consumed the shard.")
		return
	page = await _continue_seed_slot()
	if page and await _settled(page, 0):
		print("TRINKET ACTIONS SMOKE PASS")
		quit(0)
