extends "res://tests/godot/menu_layers_smoke.gd"

const TITLE := "res://scenes/ui/spd/title_page.tscn"
const BAD_SAVE := "{broken"

func _key(code: Key) -> void:
	for down in [true, false]:
		var event := InputEventKey.new()
		event.keycode = code
		event.pressed = down
		root.push_input(event, true)
	await _frames()

func _find(id: String) -> Node:
	return current_scene.find_child(id, true, false)

func _check(value: bool, message: String) -> bool:
	if not value:
		push_error("P5-01: " + message)
		quit(1)
	return value

func _until(id: String) -> bool:
	for frame in 300:
		if current_scene and (current_scene.name == id or _find(id)):
			await _frames()
			return true
		await process_frame
	return _check(false, "Missing " + id)

func _run() -> void:
	var folder := ProjectSettings.globalize_path("res://artifacts/p5/nav-test")
	DirAccess.make_dir_recursive_absolute(folder)
	OS.set_environment("SPD_SAVE_DIR", folder)
	preload("res://tests/godot/profile_fixture.gd").unlocked(folder)
	var cold := "--cold" in OS.get_cmdline_user_args()
	var broken := folder.path_join("slot_1.json")
	var config := folder.path_join("desktop.json")
	if not cold:
		for path in [broken, config]:
			if FileAccess.file_exists(path) and DirAccess.remove_absolute(path) != OK:
				_check(false, "Cannot reset isolated fixture")
				return
		var invalid := FileAccess.open(config, FileAccess.WRITE)
		invalid.store_string("{")
		invalid.close()
	change_scene_to_file(TITLE)
	await scene_changed
	# 首帧连点时六槽摘要尚未交付。第二次选择应取消上一次意图。
	_find("PlayButton").pressed.emit()
	_find("SettingsButton").pressed.emit()
	await _frames(40)
	if not _check(current_scene.name == "TitlePage" and _find("SettingsMenu") != null and not _find("StartMenu"), "Late play opened through settings"):
		return
	var display := _find("DisplayPanel")
	var brightness: HSlider = display.get_node("%brightness").get_node("%Track")
	if not _check(brightness.value == (1 if cold else 0), "Bad settings fallback or restart"):
		return
	brightness.value = 1
	await _key(KEY_TAB)
	if not _check(_find("InterfacePanel").is_visible_in_tree(), "Tab did not advance"):
		return
	await _click("Tab4")
	var audio := _find("AudioPanel")
	var volume: HSlider = audio.get_node("%music_vol").get_node("%Track")
	if cold:
		if not _check(volume.value == 3, "Music setting missing after restart"):
			return
		await _back()
		await _click("PlayButton")
		if not await _until("SavedRun_slot_1"): return
		await _click("SavedRun_slot_1")
		if not await _until("DeleteCorruptSaveButton"): return
		await _back()
		if not _check(_find("StartMenu") != null and not _find("DeleteCorruptSaveButton"), "Escape closed the wrong layer"): return
		await _click("SavedRun_slot_1")
		await _click("DeleteCorruptSaveButton")
		await _click("CancelButton")
		await _click("NewAdventureButton")
		if not await _until("HeroSelectPage"): return
		await _back()
		if not await _until("TitlePage"): return
		if not _check(FileAccess.get_file_as_string(broken) == BAD_SAVE and not FileAccess.file_exists(folder.path_join("slot_2.json")), "Cancellation changed saves"): return
		print("P5-01 COLD CORRUPT PASS")
		quit()
		return
	volume.value = 3
	await _back()
	for button in ["AboutButton", "ChangesButton", "NewsButton"]:
		await _click(button)
		if not _check(_find("NewsPage" if button == "NewsButton" else "SpdChromeWindow") != null, "Missing " + button): return
		await _back()
		if not _check(root.gui_get_focus_owner() == null and _find("PlayButton").is_visible_in_tree(), "Focus leaked from " + button): return
	await _click("NewsButton")
	for article in ["SewersNews", "SavesNews"]:
		await _click(article)
		if not _check(_find("NewsDetail") != null, "Missing article"): return
		await _back()
		if not _check(_find("NewsPage") != null and not _find("NewsDetail"), "News lost after Escape"): return
	await _back()
	for pair in [["AssetPreviewButton","AssetPreviewPage"], ["ProjectStatusButton","ProjectPage"]]:
		await _click("NewsButton")
		await _click(pair[0])
		if not await _until(pair[1]): return
		await _key(KEY_ESCAPE)
		if not await _until("TitlePage"): return
	await _click("PlayButton")
	if not await _until("HeroSelectPage"): return
	if not _check(not _find("StartButton").is_visible_in_tree(), "Preselected hero"): return
	await _click("HeroBtn_warrior")
	await _click("HideHeroUi")
	await create_timer(.55).timeout
	await _click("StartButton")
	await _click("StartButton")
	await create_timer(.55).timeout
	if not _check(current_scene.name == "HeroSelectPage" and not FileAccess.file_exists(broken), "Double click during hero UI restore started a run"): return
	await _key(KEY_H)
	if not _check(_find("SpdChromeWindow") != null, "Missing hero detail"): return
	await _back()
	await _click("OptionsButton")
	await _click("SeedOption")
	_find("CustomSeedEdit").text = "987"
	await _click("ApplySeedButton")
	await _key(KEY_ESCAPE)
	if not await _until("TitlePage"): return
	await _click("PlayButton")
	if not await _until("HeroSelectPage"): return
	await _click("HeroBtn_warrior")
	if not _check(not _find("SeedHintLabel").text.contains("987") and not FileAccess.file_exists(broken), "Cancelled seed leaked into new game"): return
	await _key(KEY_ESCAPE)
	if not await _until("TitlePage"): return
	var file := FileAccess.open(broken, FileAccess.WRITE)
	file.store_string(BAD_SAVE)
	file.close()
	print("P5-01 RAPID NAVIGATION PASS")
	quit()
