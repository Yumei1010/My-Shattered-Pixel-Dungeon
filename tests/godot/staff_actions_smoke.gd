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
	var sources: Array = initial.backpack.filter(func(i): return i.definitionId in ["wand_frost", "wand_fireblast", "wand_of_regrowth", "wand_disintegration", "wand_of_warding"])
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
	if spell == "wand_of_warding":
		await _check_warding(page, sources[0])
		return
	var wand_name := {"wand_frost": "冰霜", "wand_fireblast": "焰浪",
		"wand_of_regrowth": "再生", "wand_disintegration": "解离"}
	if cost == 2 and not sources[0].identified:
		if not await _press_staff_button(page, "Items3"):
			return
		var popup := page.find_child("ItemDetail", true, false)
		var desc := (popup.get_node("Body/Description") as RichTextLabel).get_parsed_text()
		if popup.get_node("Body/Header/Title").text != wand_name[spell] + "法杖" or not desc.contains("消耗2点充能") \
				or (spell == "wand_fireblast" and not desc.contains("2~8点伤害")) or desc.contains("24点充能"):
			_fail("Unknown wand must show the next cost and base effect only: " + desc)
			return
		_close_top()
		await _wait_frames(5)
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
				var message := (confirm.find_child("Message", true, false) as RichTextLabel).get_parsed_text()
				var level_hint := "会变为2级" if sources[0].identified else "至少会变为0级"
				if confirm.find_child("ItemTitle", true, false).text != wand_name[spell] + "法杖" or not message.contains(level_hint):
					_fail("Staff confirmation must separate the wand name and the known level: " + message)
					return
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
	var detail := page.find_child("ItemDetail", true, false)
	var title := detail.get_node("Body/Header/Title") as Label
	var text := (detail.get_node("Body/Description") as RichTextLabel).get_parsed_text()
	var effect := {"wand_frost": "4~18", "wand_fireblast": "6~16",
		"wand_of_regrowth": "2点充能", "wand_disintegration": "4~16"}
	if title.text != wand_name[spell] + "魔杖 +2" or not text.contains(wand_name[spell] + "法杖") \
			or not text.contains(effect[spell]) or not text.contains("近战武器") or text.contains("%"):
		_fail("Incorrect imbued staff description: " + title.text + " / " + text)
		return
	await _capture_save("staff-detail")
	if not await _press_staff_button(page, "ActionZap"):
		return
	for expected in [false, true]:
		if page.get("IsAimingMode") == expected or not await _press_staff_button(page, "QuickSlotButton_1"):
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
	if saved.quickSlots[0].itemId != staff.itemId or saved.backpack.any(func(i): return i.itemId == sources[0].itemId):
		_fail("Stale shortcut or duplicated wand.")
		return
	page = await _continue_seed_slot()
	if not page or page.get("LiveTurnCount") != 1 or not await _press_staff_button(page, "QuickSlotButton_1") or not page.get("IsAimingMode"):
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


# 真实等级 +2，未鉴定时只显示基础维持能量，不泄露等级、实际充能或隐藏诅咒。
func _check_warding(page: Node, source: Dictionary) -> void:
	if source.level != 2:
		_fail("Expected a +2 warding wand fixture.")
		return
	var known := bool(source.get("identified", false))
	var slot := _find_button(page, "Items3")
	var expected_bg := "474a41" if known else "7c4a77"
	if (slot.get_node("Background") as ColorRect).color.to_html(false) != expected_bg:
		_fail("Incorrect inventory tint for warding wand.")
		return
	if not known and (slot.get_node("Badge").text != "" or slot.get_node("UpgradeBadge").text != ""):
		_fail("Unknown wand exposed its charge or level in the inventory.")
		return
	if not await _press_staff_button(page, "Items3"):
		return
	var detail := page.find_child("ItemDetail", true, false)
	var title := detail.get_node("Body/Header/Title") as Label
	var body := detail.get_node("Body/Description") as RichTextLabel
	var text := body.get_parsed_text()
	if body.horizontal_alignment != HORIZONTAL_ALIGNMENT_LEFT or body.get_theme_font_size("normal_font_size") != 6 \
			or title.get_theme_font_size("font_size") != 9 or body.get_theme_color("font_outline_color") != Color.BLACK:
		_fail("Unexpected item detail typography.")
		return
	if title.get_theme_color("font_color").to_html(false) != ("44ff44" if known else "ffff44"):
		_fail("Incorrect title color for warding wand.")
		return
	var energy := "4点能量" if known else "2点能量"
	if title.text != ("哨卫法杖 +2" if known else "哨卫法杖") or not text.contains(energy) \
			or not text.contains("悬空浮动") or not text.contains("哨卫元素与哨卫结晶") \
			or text.contains("%") or text.contains("攻击 ") or text.contains("?/?") \
			or (not known and (text.contains("4点能量") or text.contains("+2"))):
		_fail("Incorrect warding detail: " + title.text + " / " + text)
		return
	await _capture_save("warding-" + ("known" if known else "unknown"))
	var summary := "WARDING DETAIL PASS " + title.text + " " + text
	_close_top()
	await _wait_frames(5)
	await _click_control(slot, MOUSE_BUTTON_RIGHT)
	await _wait_frames(6)
	var context := page.find_child("ItemContext", true, false)
	if not context or context.get_node("Body/Header/Title").text != "哨卫法杖":
		_fail("Warding context menu must show the plain name.")
		return
	await _close_dungeon_sample(summary)
