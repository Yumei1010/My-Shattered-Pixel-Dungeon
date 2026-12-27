extends "res://tests/godot/seed_actions_smoke.gd"

# 只复制实验室存档到隔离槽，保留长整型随机状态。奥术炸弹样本同时覆盖致死复活。
func _run() -> void:
	var args := OS.get_cmdline_user_args()
	if args.is_empty() or not FileAccess.file_exists(args[0]):
		_fail("Expected isolated utility fixture.")
		return
	var folder := ProjectSettings.globalize_path("res://artifacts/smoke-utility")
	DirAccess.make_dir_recursive_absolute(folder)
	_clear_directory(folder)
	var slot := folder.path_join("slot_1.json")
	var raw := FileAccess.get_file_as_string(args[0])
	var data: Dictionary = JSON.parse_string(raw)
	var hero: Dictionary = data.dungeon.hero
	var id: String = hero.backpack[3].definitionId
	var revive := id == "arcane_bomb"
	var aim := revive or id == "bomb" or id == "honeypot"
	if revive:
		var end := raw.find('"floors":')
		raw = raw.left(end).replace('"hp": 20,', '"hp": 1,').replace('"definitionId": "ration"', '"definitionId": "ankh"') + raw.substr(end)
	if id == "ankh":
		raw = raw.replace('"dewCharges": 0', '"dewCharges": 20')
	var writer := FileAccess.open(slot, FileAccess.WRITE)
	writer.store_string(raw)
	writer.close()
	OS.set_environment("SPD_SAVE_DIR", folder)
	if change_scene_to_file(TITLE_SCENE_PATH) != OK:
		_fail("Cannot load title page for utility test.")
		return
	var page := await _continue_seed_slot()
	if not page:
		return
	for cancel in [true, false]:
		await _click_control(_find_button(page, "Items3"))
		await _wait_frames(5)
		var detail := page.find_child("ItemDetail", true, false)
		var action: String = {"stylus":"Inscribe", "torch":"Use", "ankh":"Bless", "honeypot":"Throw"}.get(id, "LightThrow")
		if not detail or not detail.find_child("Action" + action, true, false) or not detail.find_child("ActionThrow", true, false):
			_fail("Missing utility actions for " + id)
			return
		if cancel and not aim and id != "stylus":
			await _click_control(page.find_child("DungeonCanvas", true, false))
		else:
			await _click_control(_find_button(detail, "Action" + action))
			await _wait_frames(5)
			if aim:
				if not page.get("IsAimingMode"):
					_fail("Aiming did not start.")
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
			elif id == "stylus":
				var prompt := page.find_child("SelectionPrompt", true, false) as Label
				var armor := _find_button(page, "Equipment1")
				if not prompt or not prompt.is_visible_in_tree() or prompt.text.is_empty() or armor.disabled \
						or not _find_button(page, "Equipment0").disabled or not _find_button(page, "Items3").disabled:
					_fail("The stylus should select armor in the open inventory.")
					return
				if cancel:
					await _sewer_key(KEY_ESCAPE)
				else:
					await _click_control(armor)
				if prompt.visible:
					_fail("Stylus selection stayed open.")
					return
		await _wait_frames(6)
		if cancel and (page.get("LiveTurnCount") != 0 or page.get("IsAimingMode") or page.find_child("ItemDetail", true, false)):
			_fail("Cancel changed the turn or left a modal open.")
			return
	var turn := 1
	if not await _settled(page, turn) or not await _save_slot(page):
		return
	data = JSON.parse_string(FileAccess.get_file_as_string(slot))
	hero = data.dungeon.hero
	var floor_data: Dictionary = data.dungeon.floors[0]
	var applied := false
	match id:
		"ankh":
			applied = hero.dewCharges == 0 and hero.backpack[3].definitionId == "ankh__blessed"
		"torch":
			applied = hero.buffs.any(func(b): return b.kindId == "light")
		"stylus":
			applied = hero.equippedArmor.has("glyph") and data.run.simulationNow == 2 \
					and not hero.backpack.any(func(item): return item.definitionId == "stylus")
		"honeypot":
			applied = floor_data.mobs.any(func(m): return m.kindId == "bee" and m.potCell == 868)
		_:
			applied = floor_data.items.any(func(i): return i.get("fuseTurns", 0) == 1 and i.cell == 868)
	if not applied:
		_fail("Missing effect after saving " + id)
		return
	page = await _continue_seed_slot()
	if not page or page.get("LiveTurnCount") != turn or page.get("IsAimingMode"):
		_fail("Failed to resume " + id)
		return
	if id == "honeypot" and page.get("LiveVisibleMobCount") < 1:
		_fail("Missing bee in resumed snapshot.")
		return
	if DisplayServer.get_name() != "headless":
		await _capture_save(id)
	if revive or id == "bomb":
		await _click_control(_find_button(page, "WaitToolButton"))
		if not await _settled(page, 2):
			return
		if revive:
			var modal := page.find_child("ResurrectionChoice", true, false)
			if not modal:
				_fail("Missing resurrection after lethal blast.")
				return
			if DisplayServer.get_name() != "headless":
				await _capture_save("resurrection")
			var confirm := _find_button(modal, "ConfirmResurrection")
			if confirm.text != "" or not modal.find_child("KeepSlot2", true, false):
				_fail("Missing resurrection slots or duplicate caption.")
				return
			await _click_control(_find_button(modal, "KeepSlot1"))
			await _wait_frames(4)
			var picker := page.find_child("InventoryWindow", true, false)
			if not picker or not _find_button(picker, "Keep%d" % hero.backpack[1].itemId).disabled:
				_fail("Resurrection must exclude the ankh.")
				return
			await _click_control(_find_button(picker, "Keep%d" % hero.backpack[2].itemId))
			await _wait_frames(4)
			await _click_control(_find_button(modal, "ConfirmResurrection"))
			await _wait_frames(12)
			if not await _settled(page, 2) or not await _save_slot(page):
				return
			data = JSON.parse_string(FileAccess.get_file_as_string(slot))
			hero = data.dungeon.hero
			if hero.hp != hero.maxHp or hero.equippedWeapon != null or hero.backpack.size() != 1 or hero.backpack[0].definitionId != "throwing_stone" or not data.dungeon.floors[0].heaps.any(func(h): return h.kindId == "lost_backpack"):
				_fail("Incorrect resurrection selection.")
				return
			if not await _continue_seed_slot():
				return
	await _close_dungeon_sample("UTILITY ACTIONS SMOKE PASS " + id)
