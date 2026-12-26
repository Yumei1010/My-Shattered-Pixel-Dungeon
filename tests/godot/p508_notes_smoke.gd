extends "res://tests/godot/p508_inventory_smoke.gd"

const TITLES := ["Worn_7[color=red]甲", "Spare", "Share"]
const SLOTS := ["Equipment1", "Items4", "Items1"]


func _run() -> void:
	scenario = OS.get_cmdline_user_args()[0]
	dest = OS.get_environment("SPD_SAVE_DIR")
	page = await _open_test_slot(dest)
	if not page or not await _check_state(page, 0, 1037): return
	var reload := scenario.ends_with("-reload")
	for index in 3:
		await _click_control(_btn(SLOTS[index]))
		await _wait_frames(4)
		if not reload:
			if index == 0:
				await _journal()
				await _capture("input")
				if not _check(_btn("NoteConfirm").disabled, "Blank note rejected"): return
				await _key(KEY_ESCAPE)
				if not _check(_description() != "" and not page.find_child("NoteInput", true, false), "Cancel keeps item open"): return
			await _journal()
			if not await _title(TITLES[index]): return
		var description := _description()
		if not _check(description.contains(TITLES[index]) and description.contains("这类" if index == 2 else "这件"),
				"Correct item title and note scope"): return
		await _capture(scenario + "-" + str(index))
		if index == 1:
			await _journal()
			if reload:
				if not _check(page.find_child("NoteBody", true, false).text == "一行\n二行", "Body retained"): return
				await _click_control(_btn("NoteEdit"))
				if not await _title("Updated"): return
				await _key(KEY_ESCAPE)
				if not _check(_description().contains("Updated"), "Reopen after edit"): return
			else:
				await _click_control(_btn("NoteWrite"))
				var body := page.find_child("NoteInput", true, false) as TextEdit
				body.text = "一行\n二行"
				await _click_control(_btn("NoteConfirm"))
				if not await _check_state(page, 0, 1037): return
				await _capture("body")
				await _key(KEY_ESCAPE)
		if index == 2 and reload:
			await _journal()
			await _click_control(_btn("NoteDelete"))
			await _click_control(_btn("NoteCancel"))
			if not _check(page.find_child("ItemNote", true, false) != null, "Cancel delete"): return
			await _click_control(_btn("NoteDelete"))
			await _click_control(_btn("NoteConfirm"))
			if not await _check_state(page, 0, 1037): return
			if not _check(_description() != "" and not _description().contains("Share"), "Only food note removed"): return
		await _key(KEY_ESCAPE)
	await _click_control(_btn("PauseMenuButton"))
	await _click_control(_btn("SaveAndReturnButton"))
	if not await _wait_for_scene_name("TitlePage", 360): return
	var data: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(dest.path_join("slot_1.json")))
	var notes: Array = data.dungeon.hero.itemNotes
	if not _check(data.run.simulationNow == 0 and data.dungeon.turnCount == 0 and notes.size() == (2 if reload else 3)
			and notes[0].itemId == 13 and notes[1].itemId == 21 and (reload or notes[2].itemId == 0),
			"Notes persisted without spending a turn"): return
	await _close_dungeon_sample("P508 PASS " + scenario)


func _journal() -> void:
	var popup := page.find_child("ItemPopupLayer", true, false)
	await _click_control(popup.find_child("Journal", true, false))
	await _wait_frames(3)


func _description() -> String:
	var popup := page.find_child("ItemPopupLayer", true, false)
	if not popup: return ""
	return popup.find_child("Description", true, false).get_parsed_text()


func _title(value: String) -> bool:
	var line := page.find_child("NoteInput", true, false) as LineEdit
	if not _check(line != null and line.has_focus(), "Focused text field"): return false
	line.select_all()
	for character in value:
		var event := InputEventKey.new()
		event.unicode = character.unicode_at(0)
		event.keycode = event.unicode
		event.pressed = true
		root.push_input(event, true)
	await _wait_frames(3)
	if not _check(line.text == value and not _btn("NoteConfirm").disabled, "Entered title"): return false
	await _key(KEY_ENTER)
	return await _check_state(page, 0, 1037)
