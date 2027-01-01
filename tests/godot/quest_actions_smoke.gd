extends "res://tests/godot/seed_actions_smoke.gd"


func _run() -> void:
	var args := OS.get_cmdline_user_args()
	if args.is_empty() or not FileAccess.file_exists(args[0]):
		_fail("Expected an isolated warrior quest item save.")
		return
	var folder := ProjectSettings.globalize_path("res://artifacts/smoke-quest-actions")
	DirAccess.make_dir_recursive_absolute(folder)
	_clear_directory(folder)
	var slot := folder.path_join("slot_1.json")
	if DirAccess.copy_absolute(args[0], slot) != OK:
		_fail("Cannot prepare the quest slot.")
		return
	var data: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(slot))
	var id: String = data.dungeon.hero.backpack.back().definitionId
	OS.set_environment("SPD_SAVE_DIR", folder)
	if change_scene_to_file(TITLE_SCENE_PATH) != OK:
		_fail("Cannot load title page.")
		return
	var page := await _continue_seed_slot()
	if not page:
		return
	var turn := int(page.get("LiveTurnCount"))
	if args.has("--journal"):
		for key in ["HudJournalButton", "Tab1", "Pagejournal_document_adventurers_guide_intro"]:
			if not await _press_choice(page, key):
				return
		if not page.get_node_or_null("Story") or not page.get_node("Story").is_visible_in_tree():
			_fail("Guide story did not open")
			return
		await _sewer_key(KEY_ESCAPE)
		await _wait_frames(12)
		if not page.find_child("DungeonJournal", true, false):
			_fail("Closing the story lost the journal")
			return
		await _sewer_key(KEY_J)
		await _wait_frames(8)
	elif id == "amulet":
		if not await _press_choice(page, "QuestStay"):
			return
	elif id == "seal_shard":
		if not await _press_choice(page, "Items3") or not await _press_choice(page, "ActionUse"):
			return
		turn += 1
	else:
		var option := "Questberserker" if id == "tengus_mask" else "QuestHeroicLeap"
		for key in ["Items3", "ActionQuest", "QuestCancel", "Items3", "ActionQuest", "QuestRandom", "DeclineAbility", option + "Info"]:
			if key == "QuestCancel":
				await _capture_save("quest-" + id)
			if not await _press_choice(page, key):
				return
		var talent := "Talent_endless_rage" if id == "tengus_mask" else "Talent_body_slam"
		if not page.find_child(talent, true, false):
			_fail("Hero choice information lost the talent preview.")
			return
		await _sewer_key(KEY_ESCAPE)
		await _wait_frames(6)
		for key in [option, "DeclineAbility", option, "ConfirmAbility"]:
			if not await _press_choice(page, key):
				return
		turn += 1
	if not await _settled(page, turn) or not await _save_slot(page):
		return
	var saved: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(slot)).dungeon.hero
	if args.has("--journal"):
		if saved.quests.pages != 127 or saved.milestones.readPages != 1:
			_fail("Guide pages lost.")
			return
	elif id == "amulet":
		if saved.quests.amulet != 2:
			_fail("Amulet decision lost.")
			return
	elif saved.backpack.any(func(i): return i.definitionId == id) or (id == "tengus_mask" and saved.quests.subclass != "berserker") or (id == "kings_crown" and saved.armorAbility != 1) or (id == "seal_shard" and saved.warrior.barrier <= 0):
		_fail("Quest item effect did not survive saving.")
		return
	page = await _continue_seed_slot()
	if not page or not await _settled(page, turn) or not await _save_slot(page):
		return
	await _wait_frames(10)
	await _close_dungeon_sample("QUEST ACTIONS SMOKE PASS")


func _press_choice(page: Node, key: String) -> bool:
	var button := _find_button(page, key)
	if not button or not _check_in_bounds(button, key):
		_fail("Missing or clipped quest control: " + key)
		return false
	await _click_control(button)
	await _wait_frames(8)
	return true
