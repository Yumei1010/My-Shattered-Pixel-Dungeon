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
	# 树脂样本从施法后的免费选择开始，施法抽样另由托管测试覆盖。
	if args.has("--resin"):
		var pending := {"itemId": int(hero.backpack.back().itemId), "definitionId": "scroll_of_metamorphosis",
			"targetId": 0, "talentSlot": 0, "options": [], "fromResin": true}
		raw = raw.replace('"shard_of_oblivion"', '"wondrous_resin"')
		writer.store_string(raw.replace('"hero": {', '"hero": {"pendingScroll":' + JSON.stringify(pending) + ','))
	else:
		writer.store_string(raw.left(start) + weapon + raw.substr(end))
	writer.close()
	OS.set_environment("SPD_SAVE_DIR", folder)
	if change_scene_to_file(TITLE_SCENE_PATH) != OK:
		_fail("Cannot open title page.")
		return
	var page := await _continue_seed_slot()
	if not page:
		return
	if args.has("--resin"):
		await _resin_choice(page, slot, args.has("--discard"))
		return
	for attempt in 2:
		for key in ["Items3", "ActionIdentify"]:
			var button := _find_button(page, key)
			if not button or not _check_in_bounds(button, key):
				return
			await _click_control(button)
			await _wait_frames(6)
		var choice := _find_button(page, "Equipment0")
		var prompt := page.find_child("SelectionPrompt", true, false) as Label
		if not choice or not _check_in_bounds(choice, "Identify"):
			return
		if not prompt.is_visible_in_tree() or choice.disabled or not _find_button(page, "Items3").disabled:
			_fail("Shard picker did not filter the live bag.")
			return
		if attempt == 0:
			await _capture_save("shard-choice")
			await _close_top()
		else:
			await _click_control(choice)
		if not await _settled(page, 0):
			return
		if prompt.is_visible_in_tree():
			_fail("The shard picker stayed open.")
			return
	if not await _save_slot(page):
		return
	var saved: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(slot)).dungeon.hero
	if not saved.equippedWeapon.identified or saved.equippedWeapon.identificationReady or saved.backpack.back().itemId != hero.backpack.back().itemId:
		_fail("Identification was lost or consumed the shard.")
		return
	page = await _continue_seed_slot()
	if not page or not await _settled(page, 0):
		return
	# 按正常流程释放恢复后的地牢会话，再退出引擎。
	if not await _save_slot(page):
		return
	await _close_saved_sample("TRINKET ACTIONS SMOKE PASS")


func _resin_choice(page: Node, slot: String, discard: bool) -> void:
	var keys := ["TalentSlot1", "ConfirmDiscard", "DiscardScroll"] if discard else ["TalentSlot1", "ScrollOption0"]
	for key in keys:
		var button := _find_button(page, key)
		if not button or not _check_in_bounds(button, key):
			return
		if key == "DiscardScroll" and not button.find_children("*", "Label", true, false).any(func(label): return label.text == "放弃免费蜕变"):
			_fail("The resin cancellation displayed a scroll time cost.")
			return
		await _click_control(button)
		if not await _settled(page, 0):
			return
		await _wait_frames(8)
	if page.find_child("ScrollChoice", true, false) or page.find_child("ScrollDiscardConfirm", true, false):
		_fail("The resin choice stayed open.")
		return
	if not await _save_slot(page):
		return
	var saved: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(slot)).dungeon.hero
	if saved.get("pendingScroll") or saved.backpack.back().definitionId != "wondrous_resin" or saved.warrior.has("replacements") == discard:
		_fail("Incorrect resin choice after saving.")
		return
	await _close_saved_sample("RESIN ACTIONS SMOKE PASS")


func _close_saved_sample(marker: String) -> void:
	# 存档摘要齐备后走窗口关闭流程，由 DesktopExit 停播并释放资源。
	var title := current_scene
	for _i in 300:
		if title.get("HasCachedSave"):
			await _close_dungeon_sample(marker)
			return
		await process_frame
	_fail("Saved trinket run missing on return to title.")
