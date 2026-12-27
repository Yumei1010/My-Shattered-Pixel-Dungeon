extends "res://tests/godot/seed_actions_smoke.gd"

# SewerLab，301004 / 一层 / 战士 / backpack / none。护符另设 charges=100。
const ACTIONS := {
	"chalice_of_blood": "Prick",
	"horn_of_plenty": "Store",
	"timekeepers_hourglass": "Activate",
	"holy_tome": "Cast",
	"dried_rose": "Outfit",
	"talisman_of_foresight": "Scry"
}


func _run() -> void:
	var args := OS.get_cmdline_user_args()
	if args.is_empty() or not FileAccess.file_exists(args[0]):
		_fail("Expected a SewerLab artifact save.")
		return
	var raw := FileAccess.get_file_as_string(args[0])
	var initial: Dictionary = JSON.parse_string(raw).dungeon.hero
	var source: Dictionary = initial.backpack.back()
	var id: String = source.definitionId
	if id not in ACTIONS or initial.cell != 908 or initial.heroClassId != "warrior" or source.level != 0:
		_fail("Unexpected artifact fixture: " + id)
		return
	if id == "dried_rose":
		# 仅对隔离副本设定任务前置，保留长整型随机状态。
		raw = raw.replace('"hero": {', '"hero": {"ghostQuestCompleted": true,')
	var folder := ProjectSettings.globalize_path("res://artifacts/smoke-artifact-" + id)
	DirAccess.make_dir_recursive_absolute(folder)
	_clear_directory(folder)
	var slot := folder.path_join("slot_1.json")
	var writer := FileAccess.open(slot, FileAccess.WRITE)
	if not writer:
		_fail("Cannot create isolated artifact slot.")
		return
	writer.store_string(raw)
	writer.close()
	OS.set_environment("SPD_SAVE_DIR", folder)
	if change_scene_to_file(TITLE_SCENE_PATH) != OK:
		_fail("Cannot open title page.")
		return
	var page := await _continue_seed_slot()
	if not page or not await _press_all(page, ["Items3", "ActionEquip"]) or not await _settled(page, 1):
		return
	if not await _press_all(page, ["Equipment2", "ActionBind"]):
		return
	if "--touch" in args and not await _swipe_slots(page):
		return
	if not await _press_all(page, ["PickQuickSlot_3"]) or not await _settled(page, 1):
		return
	if not await _press_all(page, ["Equipment2", "Action" + ACTIONS[id]]):
		return
	if id == "holy_tome" and not await _press_all(page, ["ChooseGuidingLight"]):
		return
	await _capture_save("artifact-" + id + "-choice")
	if id in ["holy_tome", "talisman_of_foresight"]:
		if not page.get("IsAimingMode"):
			_fail("Missing artifact aiming for " + id)
			return
		await _click_control(page.find_child("DungeonCanvas", true, false), MOUSE_BUTTON_RIGHT)
	elif id == "horn_of_plenty":
		if not page.find_child("SelectionPrompt", true, false).is_visible_in_tree() or not _find_button(page, "Equipment0").disabled:
			_fail("Horn storage did not start a filtered bag selection.")
			return
		await _close_top()
		await _wait_frames(4)
	elif not await _press_all(page, ["CancelArtifact"]):
		return
	if not await _settled(page, 1):
		return
	if page.get("IsAimingMode") or page.find_child("ArtifactChoice", true, false) or page.find_child("ArtifactPicker", true, false) \
			or page.find_child("SelectionPrompt", true, false).is_visible_in_tree():
		_fail("Cancel did not close the selection for " + id)
		return
	if not await _save_slot(page):
		return
	var before: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(slot)).dungeon.hero
	var worn: Dictionary = before.equippedArtifact1
	if worn.itemId != source.itemId or not worn.identified or worn.level != 0 or worn.curCharges != source.curCharges \
			or before.quickSlots[2].itemId != source.itemId or before.backpack.size() != initial.backpack.size() - 1:
		_fail("Equip, bind or cancel changed the wrong item for " + id)
		return
	page = await _continue_seed_slot()
	if not page or not await _press_all(page, ["QuickSlotButton_3"]):
		return
	var turn := 2
	match id:
		"chalice_of_blood":
			if not await _press_all(page, ["ChoosePrick1"]):
				return
		"horn_of_plenty":
			if not await _press_all(page, ["ActionStore", "Items1"]):
				return
		"timekeepers_hourglass":
			if not await _press_all(page, ["ChooseFreeze0"]):
				return
			turn = 1
		"holy_tome":
			if not await _press_all(page, ["ChooseHolyWard0"]):
				return
			turn = 1
		"dried_rose":
			if not await _settled(page, turn) or not await _press_all(page, ["QuickSlotButton_3"]):
				return
			if not page.get("IsAimingMode") or page.get("LiveVisibleMobCount") < 1:
				_fail("Summoning did not switch the rose to direct mode.")
				return
			await _click_control(page.find_child("DungeonCanvas", true, false))
		"talisman_of_foresight":
			if not page.get("IsAimingMode"):
				_fail("The talisman shortcut should aim before scrying.")
				return
			_aim_northwest(page)
	if not await _settled(page, turn) or not await _save_slot(page):
		return
	var saved: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(slot)).dungeon
	var hero: Dictionary = saved.hero
	var result: Dictionary = hero.equippedArtifact1
	var applied := false
	match id:
		"chalice_of_blood":
			applied = result.level == 1 and hero.hp < before.hp
		"horn_of_plenty":
			applied = result.level > 0 and not hero.backpack.any(func(i): return i.definitionId == "ration")
		"timekeepers_hourglass":
			applied = result.artifact.active and result.curCharges == worn.curCharges - 1
		"holy_tome":
			applied = result.curCharges == worn.curCharges - 1 and hero.buffs.any(func(b): return b.kindId == "holy_ward")
		"dried_rose":
			applied = result.curCharges == 0 and saved.floors[0].mobs.filter(func(m): return m.kindId == "ghost_hero").size() == 1
		"talisman_of_foresight":
			applied = result.curCharges < worn.curCharges
	if not applied or result.itemId != source.itemId:
		_fail("Incorrect saved artifact state for %s: %s" % [id, result])
		return
	page = await _continue_seed_slot()
	if not page or page.get("LiveTurnCount") != turn or page.get("IsAimingMode"):
		_fail("Artifact did not resume cleanly for " + id)
		return
	await _capture_save("artifact-" + id + "-resumed")
	if id == "timekeepers_hourglass":
		if not await _press_all(page, ["QuickSlotButton_3"]) or not await _settled(page, turn):
			return
		if not await _press_all(page, ["Equipment2", "ActionUnequip"]) or not await _settled(page, turn + 1):
			return
		if not await _save_slot(page):
			return
		var removed: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(slot)).dungeon.hero
		if removed.has("equippedArtifact1") or not removed.backpack.any(func(i): return i.itemId == source.itemId and not i.artifact.active):
			_fail("Hourglass remained active after deactivation and removal.")
			return
	print("ARTIFACT ACTIONS SMOKE PASS ", id)
	quit(0)


func _swipe_slots(page: Node) -> bool:
	Input.emulate_mouse_from_touch = true
	var button := _find_button(page, "PickQuickSlot_3")
	var scroll := button.get_parent().get_parent() as ScrollContainer
	# 整个滑动都在同一按钮内，确保取消点击由滚动容器负责。
	var point := button.get_screen_transform() * (button.size * Vector2(.5, .75))
	var touch := InputEventScreenTouch.new()
	touch.pressed = true
	touch.position = point
	Input.parse_input_event(touch)
	await process_frame
	for i in 3:
		var drag := InputEventScreenDrag.new()
		drag.relative = button.get_screen_transform().basis_xform(Vector2(0, -6))
		point += drag.relative
		drag.position = point
		Input.parse_input_event(drag)
		await process_frame
	var release := InputEventScreenTouch.new()
	release.position = point
	Input.parse_input_event(release)
	await _wait_frames(5)
	if not is_instance_valid(scroll) or scroll.scroll_vertical <= 0 or page.get("HasPendingIntentRequest"):
		_fail("Swiping on a slot must scroll without binding.")
		return false
	return true


func _press_all(page: Node, keys: Array) -> bool:
	for key in keys:
		var button := _find_button(page, key)
		if not button:
			return false
		if button.disabled or not button.is_visible_in_tree() or not _check_in_bounds(button, key):
			_fail("Unavailable artifact control: " + key)
			return false
		await _click_control(button)
		await _wait_frames(6)
	return true


func _aim_northwest(page: Node) -> void:
	var canvas := page.find_child("DungeonCanvas", true, false) as Control
	var pos := canvas.get_global_rect().get_center() - Vector2.ONE * 16 * int(canvas.get("TileZoom"))
	for pressed in [true, false]:
		var event := InputEventMouseButton.new()
		event.position = pos
		event.global_position = pos
		event.pressed = pressed
		event.button_index = MOUSE_BUTTON_LEFT
		root.push_input(event, true)
