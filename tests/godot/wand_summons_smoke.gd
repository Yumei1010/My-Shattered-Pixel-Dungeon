extends "res://tests/godot/seed_actions_smoke.gd"

# 同一 301004 一层样本。莲花和哨卫由实验室施放，灵壤在桌面施放两次。
func _run() -> void:
	var args := OS.get_cmdline_user_args()
	if args.is_empty() or not FileAccess.file_exists(args[0]):
		_fail("Expected SewerLab summon fixture.")
		return
	var raw := FileAccess.get_file_as_string(args[0])
	var initial: Dictionary = JSON.parse_string(raw)
	var wand: Dictionary = initial.dungeon.hero.backpack.back()
	var kind: String = {"wand_of_regrowth": "lotus", "wand_of_warding": "ward", "wand_of_living_earth": "earth_guardian"}.get(wand.definitionId, "")
	if kind == "":
		_fail("Unknown wand fixture.")
		return
	var folder := ProjectSettings.globalize_path("res://artifacts/smoke-summon-" + kind)
	var slot := folder.path_join("slot_1.json")
	DirAccess.make_dir_recursive_absolute(folder)
	_clear_directory(folder)
	if kind == "earth_guardian":
		# 只替换指定对象，避免 JSON 浮点转换丢失随机流高位。
		var rat: Dictionary = initial.dungeon.floors[0].mobs[0]
		if rat.kindId != "rat" or wand.level != 0 or initial.dungeon.hero.cell != 908:
			_fail("Unexpected Earth fixture. Expected a level zero wand and a rat.")
			return
		rat.cell = 868
		rat.hp = 200
		rat.maxHp = 200
		rat.attackSkill = 0
		var binding: Dictionary = initial.dungeon.hero.quickSlots[5]
		binding.kindId = "item"
		binding.itemId = wand.itemId
		binding.definitionId = wand.definitionId
		raw = _replace_record(raw, '"slotIndex": 5', binding)
		raw = _replace_record(raw, '"kindId": "rat"', rat)
	var writer := FileAccess.open(slot, FileAccess.WRITE)
	writer.store_string(raw)
	writer.close()
	OS.set_environment("SPD_SAVE_DIR", folder)
	if change_scene_to_file(TITLE_SCENE_PATH) != OK:
		_fail("Cannot load title page.")
		return
	var page := await _continue_seed_slot()
	if not page:
		return
	if kind == "earth_guardian":
		for turn in [1, 2]:
			await _click_control(_find_button(page, "QuickSlotButton_6"))
			await _wait_frames(4)
			if not page.get("IsAimingMode"):
				_fail("Missing earth wand aiming.")
				return
			_click_summon_cell(page, 868)
			if not await _settled(page, turn):
				return
	if page.get("LiveVisibleMobCount") < 1:
		_fail("Expected a visible summon.")
		return
	await _capture_save("summon-" + kind)
	if not await _save_slot(page):
		return
	var saved: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(slot))
	var results: Array = saved.dungeon.floors[0].mobs.filter(func(m): return m.kindId == kind)
	if results.size() != 1 or results[0].hp <= 0 or results[0].summon.level != wand.level:
		_fail("Missing or invalid summon " + kind)
		return
	page = await _continue_seed_slot()
	if not page or page.get("LiveVisibleMobCount") < 1:
		_fail("No visible summon after resume.")
		return
	if kind == "ward":
		if results[0].cell != 868 or saved.dungeon.hero.cell != 908:
			_fail("Expected adjacent ward.")
			return
		var turn := int(page.get("LiveTurnCount"))
		var visible := int(page.get("LiveVisibleMobCount"))
		for confirm in [false, true]:
			_click_summon_cell(page, int(results[0].cell))
			await _wait_frames(6)
			var key := "ConfirmDismissWard" if confirm else "CancelDismissWard"
			var button := _find_button(page, key)
			if not button or not _check_in_bounds(button, key):
				_fail("Missing ward dismissal choice.")
				return
			if not confirm:
				await _capture_save("ward-dismiss")
			await _click_control(button)
			await _wait_frames(6)
			if not await _settled(page, turn):
				return
			if page.find_child("WardDismissal", true, false) or page.get("LiveVisibleMobCount") != visible - int(confirm):
				_fail("Dismissal did not apply exactly once.")
				return
		if not await _save_slot(page):
			return
		var after: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(slot))
		if after.dungeon.floors[0].mobs.any(func(m): return m.kindId == "ward"):
			_fail("Dismissed ward remained in save.")
			return
	await _close_dungeon_sample("WAND SUMMONS SMOKE PASS: " + kind + " visible, saved, resumed.")


func _replace_record(raw: String, key: String, value: Dictionary) -> String:
	for property in value:
		if typeof(value[property]) == TYPE_FLOAT and value[property] == int(value[property]):
			value[property] = int(value[property])
	var anchor := raw.find(key)
	var start := raw.rfind("{", anchor)
	var end := raw.find("}", anchor)
	return raw.left(start) + JSON.stringify(value) + raw.substr(end + 1)


func _click_summon_cell(page: Node, cell: int) -> void:
	var canvas := page.find_child("DungeonCanvas", true, false) as Control
	var pos: Vector2 = canvas.get_global_transform_with_canvas() * canvas.call("CellCenter", cell)
	for pressed in [true, false]:
		var event := InputEventMouseButton.new()
		event.button_index = MOUSE_BUTTON_LEFT
		event.position = pos
		event.global_position = pos
		event.pressed = pressed
		root.push_input(event, true)
