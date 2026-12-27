extends "res://tests/godot/p509_pickup.gd"

var folder: String
var slot: String
var stage := ""


func _run() -> void:
	folder = OS.get_environment("SPD_SAVE_DIR")
	if folder.is_empty() or not DirAccess.dir_exists_absolute(folder):
		_fail("Expected isolated SPD_SAVE_DIR.")
		return
	slot = folder.path_join("slot_1.json")
	var args := OS.get_cmdline_user_args()
	var lang := args[0] if not args.is_empty() else "zhs"
	if "--pickup" in args or "--read" in args:
		if not FileAccess.file_exists(slot):
			_fail("Missing previous process save")
			return
		change_scene_to_file(TITLE_SCENE_PATH)
		var resumed := await _continue_seed_slot()
		if not resumed: return
		if "--pickup" in args:
			await _collect(resumed, lang)
		else:
			await _read(resumed, lang)
		return
	if not DirAccess.get_files_at(folder).is_empty() or not DirAccess.get_directories_at(folder).is_empty():
		_fail("An empty isolated SPD_SAVE_DIR is required.")
		return
	var update := "--update" in args
	if update or lang != "zhs":
		var config := FileAccess.open(folder.path_join("desktop.json"), FileAccess.WRITE)
		config.store_string(JSON.stringify({"Language":lang, "Zoom":3 if "--triple" in args else 2, "Version":1 if update else 0}))
		config.close()
	change_scene_to_file(TITLE_SCENE_PATH)
	if not await _wait_for_scene_name("TitlePage", 240): return
	if not await _eventually("WelcomeContinue"): return
	await _wait_frames(4)
	await _capture_stage("update" if update else "welcome")
	if not _welcome_layout(update): return
	if update:
		if not await _tap("WelcomeChanges") or not await _eventually("SpdChromeWindow"): return
		await _capture_stage("changes")
		await _sewer_key(KEY_ESCAPE)
		if not await _eventually("PlayButton"): return
		if _has("Welcome") or JSON.parse_string(FileAccess.get_file_as_string(folder.path_join("desktop.json"))).Version != 2:
			_fail("Upgrade notice was not acknowledged.")
			return
		root.close_requested.emit()
		print("P509 PASS update " + lang)
		await create_timer(1.0).timeout
		_fail("Update screen exit timed out")
		return
	if _has("PlayButton") or _has("WelcomeChanges"):
		_fail("First launch exposed the returning player menu.")
		return
	if not await _tap("WelcomeContinue"): return
	if not await _wait_for_scene_name("HeroSelectPage", 240): return
	await _wait_frames(12)
	if _has("ExitButton") or _has("OptionsButton"):
		_fail("Tutorial can accidentally skip selection.")
		return
	for role in ["mage", "rogue", "huntress", "duelist", "cleric"]:
		if not await _tap("HeroBtn_" + role): return
		if not _has("SpdChromeWindow") or _has("StartButton"):
			_fail("Expected locked class " + role)
			return
		await _capture_stage("lock-" + role)
		await _sewer_key(KEY_BACKSPACE)
		await _wait_frames(6)
	if not await _tap("HeroBtn_warrior"): return
	var desc := current_scene.find_child("HeroDescription", true, false) as RichTextLabel
	var start := current_scene.find_child("StartButton", true, false) as Button
	if (not desc or desc.get_content_height() < 1 or desc.get_content_height() > desc.size.y
			or desc.size.x != 80 or desc.get_global_rect().end.y > start.get_global_rect().position.y):
		_fail("Wrong hero text layout: %s" % [desc.get_global_rect() if desc else "missing"])
		return
	await _capture_stage("warrior")
	if lang == "eng" and desc.get_line_count() != 7:
		_fail("English warrior text expected seven lines, got %d" % desc.get_line_count())
		return
	if not await _tap("HeroBtn_warrior"): return
	if not _has("Tab1") or _has("Tab2"):
		_fail("First visit must expose exactly two class tabs.")
		return
	await _capture_stage("two-tabs")
	if not await _tap("Tab1"): return
	await _capture_stage("locked-talents")
	if not _has("Talent_hearty_meal") or _has("Talent_iron_stomach") or not _has("TierUnlockHint"):
		_fail("The first warrior preview must hide tier two and explain the level six requirement.")
		return
	var blocker := current_scene.find_child("TierLock", true, false) as ColorRect
	var hint := current_scene.find_child("TierUnlockHint", true, false) as Label
	if not blocker or blocker.size.y < 20 or blocker.color.to_html(false) != "222222" or not hint or hint.size != blocker.size:
		_fail("The locked tier must fill the remaining talent preview.")
		return
	await _sewer_key(KEY_ESCAPE)
	await _wait_frames(5)
	if not await _tap("StartButton"): return
	var game := await _wait_for_scene_name("DungeonPage", 500)
	if not game: return
	for i in 600:
		await process_frame
		if game.get("HasLiveDungeonSnapshot") and FileAccess.file_exists(slot) and not game.get("HasPendingSaveRequest"): break
	if not FileAccess.file_exists(slot):
		_fail("No fresh autosave.")
		return
	await _capture_stage("intro")
	if not await _tap("Continue"): return
	await create_timer(.6).timeout
	var saved := _dungeon()
	var doors: Array = saved.hero.milestones.tutorialDoors
	if doors.is_empty() or _has("Dock") or _has("HeroBarsButton") or not _has("HudJournalButton"):
		_fail("Initial tutorial HUD or entrance doors missing.")
		return
	var book := -1
	for item in saved.floors[0].items:
		if item.definitionId == "guidebook": book = int(item.cell)
	for cell in doors:
		if saved.floors[0].terrain[int(cell)] != 16:
			_fail("Entrance is not concealed.")
			return
	if book < 0 or not saved.floors[0].visible[book] or book == saved.hero.cell:
		_fail("Missing or obscured entrance guide.")
		return
	await _capture_stage("map")
	await _sewer_key(KEY_ESCAPE)
	if not await _eventually("SaveAndReturnButton"): return
	var disabled := _find_button(game, "SaveAndReturnButton")
	if not disabled.disabled or _has("RestartMenuButton") or not _has("DungeonSettingsButton"):
		_fail("Unsafe tutorial pause menu")
		return
	if not _tutorial_button_dimmed(disabled):
		await _capture_stage("tutorial-menu")
		_fail("Tutorial action should dim only the icon and caption to 30 percent.")
		return
	await _click_control(disabled)
	await _wait_frames(4)
	if not _tutorial_button_dimmed(disabled):
		_fail("Hovering a disabled save action made it appear available.")
		return
	var away := InputEventMouseMotion.new()
	away.position = Vector2(12, 12)
	away.global_position = away.position
	root.push_input(away, true)
	await _wait_frames(2)
	if not _tutorial_button_dimmed(disabled):
		_fail("Leaving the disabled save action reset its appearance.")
		return
	if not _has("GameMenu") or game.get("HasPendingSaveRequest"):
		_fail("Disabled menu option was activated")
		return
	await _capture_stage("tutorial-menu")
	await _sewer_key(KEY_ESCAPE)
	await _wait_frames(5)
	await _close_dungeon_sample("P509 PASS map " + lang)


func _tutorial_button_dimmed(button: Button) -> bool:
	if not button.disabled or button.modulate != Color.WHITE or button.self_modulate != Color.WHITE: return false
	var icon := false
	var caption := false
	for child in button.get_children():
		if child is TextureRect: icon = is_equal_approx(child.modulate.a, .3)
		if child is Label: caption = is_equal_approx(child.modulate.a, .3)
	return icon and caption


func _collect(game: Node, lang: String) -> void:
	var book := -1
	for item in _dungeon().floors[0].items:
		if item.definitionId == "guidebook": book = int(item.cell)
	if book < 0 or _has("Dock"):
		_fail("Initial state did not survive restart")
		return
	var canvas := game.get_node("DungeonCanvas") as Control
	var center: Vector2 = canvas.call("CellCenter", book)
	var hero: Vector2 = canvas.call("CellCenter", game.get("LiveHeroCell"))
	await _capture_stage("before-pickup")
	if not Rect2(Vector2.ZERO, canvas.size).has_point(center) or hero.y < canvas.size.y / 2:
		_fail("Tutorial camera obscures the hero or guide: hero=%s guide=%s size=%s" % [hero, center, canvas.size])
		return
	print("P509 VIEWPORT hero=%s guide=%s size=%s" % [hero, center, canvas.size])
	for pressed in [true, false]:
		var mouse := InputEventMouseButton.new()
		mouse.position = center
		mouse.global_position = center
		mouse.pressed = pressed
		mouse.button_index = MOUSE_BUTTON_LEFT
		root.push_input(mouse, true)
	if not await _verify_flight(game, "HudJournalButton", true): return
	for i in 700:
		await process_frame
		if game.get("LiveHeroCell") == book and not game.get("IsPresenting") and not game.get("HasPendingIntentRequest") and not game.get("HasPendingSaveRequest") and _dungeon().hero.quests.pages == 127: break
	if _dungeon().hero.quests.pages != 127 or _has("Dock"):
		_fail("Entrance book was not collected at %d (%s)." % [book, center])
		return
	var message := game.find_child("GameLogLabel", true, false) as RichTextLabel
	if lang == "eng" and not message.get_parsed_text().begins_with("You picked up: tome of dungeon mastery."):
		_fail("Unexpected guidebook pickup text: " + message.get_parsed_text())
		return
	await _capture_stage("pickup")
	await _close_dungeon_sample("P509 PASS pickup " + lang)


func _read(game: Node, lang: String) -> void:
	var saved := _dungeon()
	var doors: Array = saved.hero.milestones.tutorialDoors
	var turn := int(game.get("LiveTurnCount"))
	var flash := current_scene.find_child("HudJournalButton", true, false).get_node("Journal") as Control
	var start := flash.modulate.a
	await create_timer(.19).timeout
	if _has("StatusPane") or abs(flash.modulate.a - start) < .001:
		_fail("Unread tutorial did not resume with the journal flashing.")
		return
	await _sewer_key(KEY_J)
	if not await _eventually("Story"): return
	await _capture_stage("story")
	await _sewer_key(KEY_ESCAPE)
	if not await _eventually("StatusPane") or not await _settled(game, turn): return
	if _has("Dock"):
		_fail("Toolbar was revealed before status.")
		return
	await _capture_stage("status")
	await create_timer(2.1).timeout
	if not _has("Dock") or _dungeon().hero.milestones.readPages != 1:
		_fail("Reading did not reveal toolbar or persist page.")
		return
	saved = _dungeon()
	for cell in doors:
		if saved.floors[0].terrain[int(cell)] != 5:
			_fail("Entrance door was not revealed.")
			return
	await _capture_stage("read")
	await _sewer_key(KEY_J)
	if not await _eventually("Pagejournal_document_adventurers_guide_intro"): return
	await _capture_stage("guide")
	var rune := str(saved.hero.identification.scrollLabels.scroll_identify).to_lower()
	var error := preload("res://tests/godot/p509_guide.gd").check(game, true, rune)
	if not error.is_empty():
		_fail(error)
		return
	var missing := _find_button(game, "Pagejournal_document_adventurers_guide_searching")
	var scroll := missing.get_parent().get_parent().get_parent() as ScrollContainer
	for i in 3:
		await _click_control(scroll, MOUSE_BUTTON_WHEEL_DOWN)
	await _wait_frames(4)
	await _capture_stage("missing-page")
	print("P509 GUIDE 3 wheel steps = %d" % scroll.scroll_vertical)
	if scroll.scroll_vertical != 30:
		_fail("Expected 30 logical pixels after three wheel steps")
		return
	# 对照原版三格滚动后相同的点击位置。缺页下缘允许被裁切，中心必须可点击。
	var defeat := _find_button(game, "Pagejournal_document_adventurers_guide_dieing")
	var target := scroll.get_global_transform() * Vector2(100, 105)
	if not defeat or not defeat.get_global_rect().has_point(target):
		_fail("Wrong chapter under the pointer after scrolling the guide")
		return
	if not scroll.get_global_rect().has_point(missing.get_global_rect().get_center()):
		_fail("Missing page click would fall outside the visible list")
		return
	await _click_control(missing)
	await _wait_frames(4)
	if _has("Story") or not _has("DungeonJournal") or _dungeon().hero.milestones.readPages != 1:
		_fail("Unavailable guide page opened a story or changed progress")
		return
	for i in 3:
		await _click_control(scroll, MOUSE_BUTTON_WHEEL_UP)
	await _wait_frames(4)
	if scroll.scroll_vertical != 0:
		_fail("Reverse wheel input did not restore the guide")
		return
	var examining := _find_button(game, "Pagejournal_document_adventurers_guide_examining")
	var motion := InputEventMouseMotion.new()
	motion.position = examining.get_global_rect().get_center()
	motion.global_position = motion.position
	motion.relative = motion.position - root.get_mouse_position()
	root.push_input(motion, true)
	await _wait_frames(3)
	if not examining.is_hovered() or examining.modulate != Color.WHITE:
		_fail("Guide chapter should keep its original colors on hover")
		return
	if not await _tap("Pagejournal_document_adventurers_guide_examining") or not _has("Story"):
		_fail("Missing nested guide story.")
		return
	await _sewer_key(KEY_ESCAPE)
	if not await _settled(game, turn): return
	if _has("Story") or not _has("DungeonJournal") or not _has("Tab4") or _has("Tab5"):
		_fail("Nested guide did not return to the five-tab journal.")
		return
	if examining.modulate != Color.WHITE:
		_fail("Guide chapter changed color after closing the story")
		return
	await _sewer_key(KEY_TAB)
	if not await _eventually("Section8"): return
	var unavailable := _find_button(game, "Section8")
	if not unavailable.disabled or unavailable.modulate != Color.WHITE:
		_fail("Unavailable alchemy chapter should keep its red background.")
		return
	await _sewer_key(KEY_J)
	await _wait_frames(5)
	if _has("DungeonJournal"):
		_fail("Repeated journal key did not dismiss.")
		return
	await _sewer_key(KEY_J)
	if not await _eventually("Section8"): return
	await _sewer_key(KEY_ESCAPE)
	await _wait_frames(6)
	if not await _save_slot(game): return
	game = await _continue_seed_slot()
	if not game: return
	if not _has("Dock") or _dungeon().hero.milestones.readPages != 3 or game.get("LiveTurnCount") != turn:
		_fail("Read state, turn or toolbar lost after reload.")
		return
	await _sewer_key(KEY_J)
	if not await _eventually("DungeonJournal"): return
	if _has("Story") or _has("Section8"):
		_fail("Reload retained a stale guide target or session tab.")
		return
	if not await _tap("Tab3") or not await _eventually("CatalogCount"): return
	var count := game.find_child("CatalogCount", true, false) as Label
	if not count or not count.text.ends_with("(6/171)"):
		_fail("Initial equipment discoveries did not survive a fresh launch")
		return
	await _capture_stage("equipment")
	if not await _tap("Section1"): return
	count = game.find_child("CatalogCount", true, false) as Label
	var healing := game.find_child("Catalog_potion_healing", true, false)
	var unknown := game.find_child("Catalog_potion_strength", true, false)
	if (not count or not count.text.ends_with("(4/164)") or not healing or not unknown
			or not healing.has_node("TypeIcon") or unknown.has_node("TypeIcon") or game.get("LiveTurnCount") != turn):
		_fail("Catalog changed the turn, leaked an unidentified potion or lost starter discoveries")
		return
	await _capture_stage("consumables")
	await _sewer_key(KEY_ESCAPE)
	await _wait_frames(8)
	await _close_dungeon_sample("P509 PASS intro " + lang)


func _has(name_: String) -> bool:
	for control in current_scene.find_children(name_, "Control", true, false):
		if control.is_visible_in_tree(): return true
	return false


func _welcome_layout(update: bool) -> bool:
	var layer := current_scene.get_node("UiLayer") as Control
	var zoom := layer.scale.y
	var expected := roundf(minf(layer.size.y * .45 + 60, layer.size.y - 24)) + 10
	var names := ["WelcomeContinue", "WelcomeChanges"] if update else ["WelcomeContinue"]
	for id in names:
		var button := layer.find_child(id, true, false) as Button
		if not button or absf(button.get_global_rect().get_center().y - expected * zoom) > 1:
			_fail("Unexpected %s vertical placement at %s, expected y=%s" % [id,
					button.get_global_rect() if button else "missing", expected * zoom])
			return false
		if update and id == "WelcomeContinue": continue
		var label: Label
		var icon: TextureRect
		for child in button.get_children():
			if child is TextureRect: icon = child
			if child is Label: label = child
		if not label or not icon or (icon.position.x + icon.size.x + 1 > label.position.x
				or label.position.x + label.size.x > button.size.x or icon.position.x < 0
				or label.get_theme_font("font").get_string_size(label.text, HORIZONTAL_ALIGNMENT_LEFT,
						-1, label.get_theme_font_size("font_size")).x > label.size.x):
			_fail("Overlapping or truncated welcome caption on " + id)
			return false
	var notice := layer.find_child("WelcomeText", true, false) as ScrollContainer
	if not notice or notice.get_v_scroll_bar().visible:
		_fail("Welcome notice was clipped.")
		return false
	return true


func _eventually(name_: String) -> bool:
	for i in 240:
		await process_frame
		if _has(name_): return true
	_fail("Missing " + name_ + " after " + stage)
	return false


func _tap(name_: String) -> bool:
	if not await _eventually(name_): return false
	var b := current_scene.find_child(name_, true, false) as Button
	if b.disabled or not _check_in_bounds(b, name_):
		_fail("Inaccessible control " + name_)
		return false
	await _click_control(b)
	await _wait_frames(6)
	return true


func _dungeon() -> Dictionary:
	return JSON.parse_string(FileAccess.get_file_as_string(slot)).dungeon


func _capture_stage(tag: String) -> void:
	stage = tag
	if DisplayServer.get_name() == "headless": return
	await _wait_frames(3)
	await RenderingServer.frame_post_draw
	if root.get_texture().get_image().save_png(folder.path_join(tag + ".png")) != OK:
		_fail("Cannot record " + tag)
