extends "res://tests/godot/desktop_ui_smoke.gd"

const FOLDER = "res://artifacts/p5/P5-03-hero"
var page: Node


func _run() -> void:
	var slot := FileAccess.get_file_as_string(FOLDER + "/slot_1.json")
	if slot.is_empty():
		_fail("Prepare the test slot with p503_hero.py first")
		return
	var inventory: Array = JSON.parse_string(slot).dungeon.hero.backpack
	var target := "SealTarget%d" % inventory[3].itemId
	var cursed := "SealTarget%d" % inventory[4].itemId
	OS.set_environment("SPD_SAVE_DIR", ProjectSettings.globalize_path(FOLDER))
	change_scene_to_file(TITLE_SCENE_PATH)
	page = await _wait_for_scene_name("TitlePage")
	for i in 300:
		await process_frame
		if page.get("HasCachedSave"): break
	for action in ["PlayButton", "SavedRun_slot_1", "ContinueSavedRunButton"]:
		if not await _press_control(action): return
	page = await _wait_for_scene_name("DungeonPage", 300)
	if not page: return
	for i in 300:
		await process_frame
		if not page.get_node("Interlevel").visible: break

	var before := int(page.get("SnapshotApplyCount"))
	for action in ["HeroStatusButton", "TalentsTab", "Talent_backup_barrier"]:
		if not await _press_control(action): return
	await _escape_layer()
	if page.find_child("TalentDetail", true, false) or not page.find_child("TalentsTab", true, false):
		_fail("Talent cancellation lost the parent menu")
		return
	for id in ["iron_will", "runic_transference"]:
		var key: String = "Talent_" + id
		if not await _press_control(key): return
		if not await _press_control("TrainTalent"): return
		var rank := "+2" if id == "iron_will" else "+1"
		if not page.find_child(key, true, false).tooltip_text.ends_with(rank):
			_fail("Talent rank did not refresh: " + id)
			return
		if not await _press_control(key): return
		if page.find_child("TrainTalent", true, false):
			_fail("Maxed talent or empty tier allowed another upgrade")
			return
		await _escape_layer()
	await _capture_save("p503-talents")
	await _escape_layer()

	for action in ["Equipment1", "ActionTransferSeal", target]:
		if not await _press_control(action): return
	if not page.find_child("KeepSealGlyph", true, false):
		_fail("Transferring to different glyph did not prompt")
		return
	await _escape_layer()
	if not _find_button(page, cursed).disabled:
		_fail("Known cursed armor was selectable")
		return
	await _escape_layer()
	if page.find_child("SealPicker", true, false) or int(page.get("SnapshotApplyCount")) != before + 2:
		_fail("Cancelled transfer mutated the run or left the picker open")
		return

	for action in ["Equipment1", "ActionDetachSeal", "Items5", "ActionAffixSeal", target]:
		if not await _press_control(action): return
	await _capture_save("p503-seal")
	for action in ["KeepSealGlyph", "Items3"]:
		if not await _press_control(action): return
	if not page.find_child("ActionDetachSeal", true, false) or "迅捷" not in page.find_child("Description", true, false).text:
		_fail("Expected transferred seal and glyph on the selected armor")
		return
	await _escape_layer()
	if int(page.get("SnapshotApplyCount")) != before + 4 or int(page.get("LiveTurnCount")) != 0:
		_fail("Expected four mutations without a turn cost")
		return
	print("P5-03 HERO PASS")
	quit(0)


func _press_control(key: String) -> bool:
	var button := page.find_child(key, true, false) as BaseButton
	if not button or not button.is_visible_in_tree() or button.disabled:
		_fail("Expected an enabled control: " + key)
		return false
	await _click_control(button)
	await _wait_frames(6)
	for i in 300:
		if not page.get("IsPresenting") and not page.get("HasPendingIntentRequest"): return true
		await process_frame
	_fail("Timed out waiting for " + key)
	return false


func _escape_layer() -> void:
	_close_top()
	await _wait_frames(4)
