extends "res://tests/godot/desktop_ui_smoke.gd"

# --resolution WxH --script res://tests/godot/p505_desktop_smoke.gd -- --lang=eng --size=WxH [--capture] [--review] [--p510]
const TITLES := {"eng": "Enter the Dungeon", "zhs": "进入地牢", "zht": "進入地下城"}
const SEED := "20260401"
var output: String
var language := "zhs"
var combined := false
var layout_errors: Array[String] = []


func _run() -> void:
	var size := Vector2i(1152, 720) if DisplayServer.get_name() == "headless" else root.size
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--lang="):
			language = arg.trim_prefix("--lang=")
		elif arg.begins_with("--size="):
			var dimensions := arg.trim_prefix("--size=").split("x")
			if dimensions.size() != 2:
				_fail("Expected --size=WxH")
				return
			size = Vector2i(int(dimensions[0]), int(dimensions[1]))
	if size.x < 720 or size.y < 400:
		_fail("Desktop sample is smaller than 720x400")
		return
	if not TITLES.has(language):
		_fail("Unsupported language " + language)
		return
	if DisplayServer.get_name() == "headless":
		if "--capture" in OS.get_cmdline_user_args():
			_fail("Screenshots require a graphical display")
			return
		root.content_scale_size = size
	elif root.size != size:
		_fail("Client size mismatch: expected %s, got %s" % [size, root.size])
		return
	combined = "--p510" in OS.get_cmdline_user_args()
	var sample := "%dx%d-%s" % [size.x, size.y, language]
	var folder := "P5-05-R1" if "--review" in OS.get_cmdline_user_args() else "P5-05-A-01"
	if "--p506" in OS.get_cmdline_user_args(): folder = "P5-06"
	if combined: folder = "P5-10"
	output = ProjectSettings.globalize_path("res://artifacts/p5/" + folder + "/godot/" + sample)
	var saves := output.path_join("saves")
	if DirAccess.make_dir_recursive_absolute(saves) != OK:
		_fail("Cannot prepare " + saves)
		return
	_clear_directory(saves)
	OS.set_environment("SPD_SAVE_DIR", saves)
	preload("res://tests/godot/profile_fixture.gd").unlocked(saves)
	var settings := FileAccess.open(saves.path_join("desktop.json"), FileAccess.WRITE)
	if not settings:
		_fail("Cannot write test preferences")
		return
	var requested := 3 if combined and size == Vector2i(960, 600) else 2
	settings.store_string(JSON.stringify({"Language": language, "Zoom": requested, "SystemFont": true}))
	if combined: print("P510 requested=", requested, " sample=", sample)
	settings.close()
	print("P505 sample=", sample, " seed=", SEED, " display=", DisplayServer.get_name())
	if change_scene_to_file(TITLE_SCENE_PATH) != OK:
		_fail("Cannot load title scene")
		return
	if not await _new_warrior(): return
	var page := await _dungeon(true)
	if not page or not await _explore(page): return
	var saved := _identity(page)
	if not await _press("PauseMenuButton"): return
	if not await _record("09-pause"): return
	var menu := page.find_child("GameMenu", true, false)
	if not menu or menu.find_children("*", "Button", true, false).size() != 2:
		_fail("Expected settings and main menu only")
		return
	for action in ["DungeonSettingsButton", "SaveAndReturnButton"]:
		var button := _find_button(menu, action)
		if not button or not _check_in_bounds(button, action): return
		var expected: Vector2 = page.size / 2 + Vector2(0, -22 if action == "DungeonSettingsButton" else 22)
		if not button.get_global_rect().has_point(expected):
			layout_errors.append("Pause action missed reference point: " + action)
	if not await _press("SaveAndReturnButton"): return
	var title := await _wait_for_scene_name("TitlePage", 600)
	if not title: return
	for i in 600:
		await process_frame
		if title.get("HasCachedSave"): break
	if not title.get("HasCachedSave"):
		_fail("Saved run not detected")
		return
	if not await _press("PlayButton"): return
	if not await _record("10-list"): return
	if not await _press("SavedRun_slot_1"): return
	if not await _record("11-details"): return
	if not await _press("ContinueSavedRunButton"): return
	page = await _dungeon(false)
	if not page or not await _state(page, 4, 1005, 3): return
	if _identity(page) != saved or page.get("FeedbackItemConsumedCount") != 0:
		_fail("Resume changed identity or replayed feedback: %s -> %s" % [saved, _identity(page)])
		return
	if not await _record("12-resumed"): return
	if not await _press("WaitToolButton"): return
	if not await _state(page, 5, 1005, 3): return
	if not layout_errors.is_empty():
		_fail("Layout mismatches: " + ", ".join(layout_errors))
		return
	if auto_accept_quit:
		_fail("Missing page exit handler")
		return
	root.close_requested.emit()
	for player in page.find_children("*", "AudioStreamPlayer", true, false):
		if player.playing:
			_fail("Playback survived window close")
			return
	print("P5-10 DESKTOP PASS " if combined else "P5-05 DESKTOP PASS ", sample)
	await create_timer(1.0).timeout
	_fail("Window close timed out")


func _new_warrior(seed_text: String = SEED) -> bool:
	var title := await _wait_for_scene_name("TitlePage", 600)
	if not title: return false
	await _wait_frames(6)
	var caption := title.get_node("UiLayer/%PlayButton/%Caption") as Label
	if not caption or caption.text != TITLES[language]:
		_fail("Play caption did not match " + language)
		return false
	if not await _record("01-title"): return false
	if not await _press("AboutButton") or not await _record("01-about"): return false
	var modal := title.find_child("SpdChromeWindow", true, false)
	if not modal:
		_fail("About dialog did not open")
		return false
	var panels := modal.find_children("*", "PanelContainer", true, false)
	if panels.is_empty() or not root.get_visible_rect().encloses(panels[0].get_global_rect()):
		layout_errors.append("About dialog outside viewport")
	await _sewer_key(KEY_ESCAPE)
	await _wait_frames(4)
	if title.find_child("SpdChromeWindow", true, false):
		_fail("Esc did not dismiss About")
		return false
	if not await _press("PlayButton"): return false
	var hero := await _wait_for_scene_name("HeroSelectPage", 600)
	if not hero: return false
	if not await _press("HeroBtn_warrior"): return false
	if not await _record("02-warrior"): return false
	if not await _press("OptionsButton") or not await _press("SeedOption"): return false
	var edit := hero.find_child("CustomSeedEdit", true, false) as LineEdit
	if not edit or not edit.is_visible_in_tree():
		_fail("Custom seed dialog did not open")
		return false
	edit.text = seed_text
	if not await _press("ApplySeedButton"): return false
	if not await _record("02-seeded"): return false
	var hint := hero.find_child("SeedHintLabel", true, false) as Label
	if not hint or not hint.text.contains(seed_text):
		_fail("Seed did not apply")
		return false
	var descriptions := hint.get_parent().find_children("*", "RichTextLabel", true, false)
	if descriptions.size() != 1:
		_fail("Expected one warrior description")
		return false
	var body := descriptions[0] as RichTextLabel
	print("P505 warrior=", body.get_global_rect(), " seed=", hint.get_global_rect())
	if body.get_content_height() > body.size.y or body.get_global_rect().intersects(hint.get_global_rect()):
		layout_errors.append("Warrior text clipped or overlapping seed")
	return await _press("StartButton")


func _dungeon(fresh: bool) -> Node:
	var page := await _wait_for_scene_name("DungeonPage", 600)
	if not page: return null
	var entry := page.get_node("Interlevel") as Control
	for i in 600:
		await process_frame
		if page.get("HasLiveDungeonSnapshot") and (entry.find_child("Continue", true, false).is_visible_in_tree() if fresh else not entry.visible):
			break
	if not page.get("HasLiveDungeonSnapshot") or page.get("LiveDepth") != 1 or entry.visible != fresh:
		_fail("Unexpected floor or entry state")
		return null
	if fresh:
		await _wait_frames(4)
		var story := entry.find_child("StoryText", true, false) as Label
		if not story or not story.is_visible_in_tree() or not _check_in_bounds(story, "StoryText"):
			_fail("Sewers introduction missing or clipped")
			return null
		print("P505 story=", story.get_global_rect(), " lines=", story.get_line_count(), " visible=", story.get_visible_line_count())
		if story.get_line_count() > story.get_visible_line_count() or story.get_global_rect().intersects(entry.find_child("Continue", true, false).get_global_rect()):
			_fail("Story lines clipped or overlapping Continue")
			return null
		if not await _record("03-story"): return null
		var next := _find_button(page, "Continue")
		if not next or not _check_in_bounds(next, "Continue"): return null
		# 实测继续按钮的位置随三语介绍的换行数变化。
		var clicks := {
			Vector2(720, 400): {"eng": Vector2(360, 288), "zhs": Vector2(354, 295), "zht": Vector2(360, 287)},
			Vector2(1152, 720): {"eng": Vector2(579, 465), "zhs": Vector2(582, 448), "zht": Vector2(575, 445)},
			Vector2(1280, 720): {"eng": Vector2(635, 465), "zhs": Vector2(641, 453), "zht": Vector2(639, 442)}
		}
		var reference: Vector2 = clicks.get(root.get_visible_rect().size, {}).get(language, next.get_global_rect().get_center())
		print("P505 Continue ", next.get_global_rect(), " reference=", reference)
		var original := Vector2(358, 306) if language == "eng" and root.get_visible_rect().size == Vector2(720, 400) else reference
		if not next.get_global_rect().has_point(reference) or not next.get_global_rect().has_point(original):
			_fail("Steam Continue click outside button")
			return null
		if not await _check_story_controls(page, entry, next): return null
		_tap_point(reference)
		await _after_story_fade(.35)
		if entry.visible:
			_fail("Story blocked floor input")
			return null
	print("P505 HUD scale=", page.get_node("DungeonHud").scale, " tile zoom=", page.get_node("DungeonCanvas").get("TileZoom"))
	return page


func _after_story_fade(seconds: float) -> void:
	await create_timer(seconds).timeout
	# 同一帧内 SceneTreeTimer 先于 Tween 回调。等回调更新可见性与点击遮罩。
	await process_frame


func _check_story_controls(page: Node, entry: Control, next: Button) -> bool:
	var fold := _find_button(entry, "Fold")
	var overlay := entry.get_node("Overlay") as Control
	var turn: int = page.get("LiveTurnCount")
	# 迟到的松开事件没有配对按下，不能消费本次介绍。
	var stale := InputEventKey.new()
	stale.keycode = KEY_ENTER
	root.push_input(stale)
	for via_key in [false, true]:
		await _click_control(fold)
		_tap_point(next.get_global_rect().get_center())
		await _after_story_fade(.56)
		if next.is_visible_in_tree() or fold.is_visible_in_tree() or overlay.get_node("Loading").is_visible_in_tree():
			_fail("Fold left story controls visible")
			return false
		if not via_key and not await _record("03-folded"): return false
		if via_key:
			await _sewer_key(KEY_ENTER)
		else:
			_tap_point(Vector2(96, 78))
		await _after_story_fade(.56)
		if not entry.visible or not next.is_visible_in_tree() or not fold.is_visible_in_tree() or not overlay.get_node("Loading").is_visible_in_tree():
			_fail("Restore skipped the story or failed to show controls")
			return false
		if page.get("LiveTurnCount") != turn or page.get("HasPendingIntentRequest") or page.get("IsAimingMode"):
			_fail("Restoring story leaked input")
			return false
	return await _record("03-restored")


func _explore(page: Node) -> bool:
	if not await _state(page, 0, 1037, 3): return false
	for slot in ["Equipment0", "Equipment1", "Items2"]:
		var button := _find_button(page, slot)
		if not button: return false
		var strength := button.get_node("StrengthBadge") as Label
		var amount := button.get_node("Badge") as Label
		var expected := ":9" if slot == "Items2" else ":10"
		if strength.text != expected or not strength.is_visible_in_tree() or strength.get_theme_font("font") != amount.get_theme_font("font"):
			_fail("Missing strength or bitmap font in " + slot)
			return false
		if amount.text != ("3" if slot == "Items2" else "") or strength.get_theme_constant("outline_size") != 0:
			_fail("Stack count or outline overprinted in " + slot)
			return false
	if not await _record("04-start"): return false
	if combined and not await _combined_edges(page): return false
	var hud := page.get_node("DungeonHud") as Control
	var canvas := page.get_node("DungeonCanvas") as Control
	var bag := hud.get_node("Dock/InventoryPane") as Control
	if hud.scale != Vector2(2, 2) or canvas.get("TileZoom") != 2 or not _check_in_bounds(bag, "InventoryPane"):
		_fail("Expected a 2x desktop HUD and map")
		return false
	if bag.get_global_rect().intersects(hud.get_node("StatusPane").get_global_rect()):
		layout_errors.append("Inventory overlaps status")
	if root.get_visible_rect().size == Vector2(720, 400):
		if not await _press("BackpackToolButton"): return false
		if bag.visible or canvas.call("CellCenter", 1037) != Vector2(360, 211):
			_fail("Camera did not return to the center after folding the bag")
			return false
		if not await _press("BackpackToolButton"): return false
		if not bag.visible or canvas.call("CellCenter", 1037) != Vector2(360, 111):
			_fail("Reopening inventory did not restore the camera")
			return false
	if not await _press("SearchToolButton") or not await _record("04-examine"): return false
	var examine := hud.get_node("ExaminePrompt") as Control
	var hint := examine.get_node("Prompt") as Label
	if not examine.is_visible_in_tree():
		_fail("Examine did not open")
		return false
	if not _check_in_bounds(examine, "ExaminePrompt"): return false
	var box := examine.get_global_rect()
	print("P505 examine=", box, " lines=", hint.get_line_count(), " visible=", hint.get_visible_line_count())
	if hint.get_visible_line_count() < hint.get_line_count() or hint.get_global_rect().intersects(examine.get_node("CancelExamine").get_global_rect()):
		layout_errors.append("Examine prompt clipped or overlapping CancelExamine")
	for other in [bag, hud.get_node("StatusPane"), hud.get_node("GameLogPanel/GameLogLabel")]:
		if box.intersects(other.get_global_rect()):
			layout_errors.append("Examine prompt overlaps " + str(other.name))
	if not await _press("CancelExamine"): return false
	if page.get("IsExamining") or page.get("LiveTurnCount") != 0 or page.get("HasPendingIntentRequest"):
		_fail("Cancel examination consumed an action")
		return false
	if not _tap_cell(page, 1038) or not await _state(page, 1, 1038, 3): return false
	if not await _press("QuickSlotButton_1"): return false
	if not page.get("IsAimingMode") or not page.get_node("DungeonHud/ThrowPrompt").is_visible_in_tree():
		_fail("Quick slot did not open throw targeting")
		return false
	var prompt := page.get_node("DungeonHud/ThrowPrompt/Prompt") as Label
	print("P505 prompt=", prompt.get_global_rect(), " text=", prompt.text, " visible lines=", prompt.get_visible_line_count(), " lines=", prompt.get_line_count())
	if not await _record("05-aim"): return false
	var prompt_box := hud.get_node("ThrowPrompt").get_global_rect() as Rect2
	for other in [bag, hud.get_node("StatusPane"), hud.get_node("GameLogPanel/GameLogLabel")]:
		if prompt_box.intersects(other.get_global_rect()):
			layout_errors.append("Throw prompt overlaps " + str(other.name))
	var cancel := _find_button(page, "CancelThrow")
	if not cancel or not _check_in_bounds(cancel, "CancelThrow"): return false
	if prompt.get_line_count() > prompt.get_visible_line_count() or prompt.get_global_rect().intersects(cancel.get_global_rect()):
		layout_errors.append("Throw prompt clipped or overlapping CancelThrow")
	if root.get_visible_rect().size == Vector2(720, 400):
		var point := Vector2(303, 303)
		if not cancel.get_global_rect().has_point(point):
			_fail("Steam cancel point missed " + str(cancel.get_global_rect()))
			return false
		_tap_point(point)
	else:
		await _sewer_key(KEY_ESCAPE)
	if not await _state(page, 1, 1038, 3): return false
	if page.get_node("DungeonHud/ThrowPrompt").visible or page.get("FeedbackItemConsumedCount") != 1:
		_fail("Cancel left a throw prompt or submitted an action")
		return false
	if not await _record("06-cancel"): return false
	await _sewer_key(KEY_1)
	if not page.get("IsAimingMode"):
		_fail("Keyboard could not re-enter targeting")
		return false
	if not _tap_cell(page, 1005) or not await _state(page, 2, 1038, 2): return false
	if not await _record("07-thrown"): return false
	if not _tap_cell(page, 1005) or not await _state(page, 4, 1005, 3): return false
	if combined:
		var log_label := page.find_child("GameLogLabel", true, false) as RichTextLabel
		var text := log_label.get_parsed_text()
		var expected := {"eng": "You picked up: throwing stone.", "zhs": "你获得了：投石。", "zht": "你獲得了:石子。"}
		print("P510 recovered log=", text.replace("\n", " / "))
		if text.count(expected[language]) != 1 or text.contains("掷向了远处"):
			layout_errors.append("Ground throw and pickup text: " + text)
	return await _record("08-recovered")


func _combined_edges(page: Node) -> bool:
	var size := root.get_visible_rect().size
	var first := _find_button(page, "QuickSlotButton_1")
	var last := _find_button(page, "QuickSlotButton_6")
	var prompt := page.find_child("SelectionPrompt", true, false) as Label
	var hint := page.find_child("ItemHint", true, false) as Control
	var edge := size - Vector2(350, 190)
	if not first or not last or not prompt or not hint or last.get_global_rect().end.x != size.x - 128:
		_fail("Missing six-slot toolbar")
		return false
	print("P510 first=", first.get_global_rect(), " last=", last.get_global_rect())
	_tap_point(size - Vector2(129, 190))
	await _wait_frames(5)
	if not prompt.is_visible_in_tree() or not await _record("edge-last"):
		_fail("Last visible shortcut missed")
		return false
	await _sewer_key(KEY_ESCAPE)
	await _wait_frames(5)
	for dx in [0, 1]:
		# 同一槽内平移不会再次发出 MouseEntered。每次从空白处移入。
		if DisplayServer.get_name() != "headless":
			root.warp_mouse(edge - Vector2(32, 0))
			await _wait_frames(5)
		var point := edge + Vector2(dx, 0)
		var motion := InputEventMouseMotion.new()
		motion.position = point
		motion.global_position = point
		motion.relative = point - root.get_mouse_position()
		if DisplayServer.get_name() != "headless":
			root.warp_mouse(point)
			await _wait_frames(5)
		root.push_input(motion, true)
		await create_timer(.5).timeout
		var hints := {"eng": "Throwing Stone (1)", "zhs": "投石 (1)", "zht": "石子 (1)"}
		var caption := (hint.get_node("Caption") as Label).text
		if not hint.is_visible_in_tree() or caption != hints[language]:
			layout_errors.append("Wrong hover hint %s: %s" % [point, caption])
		if not await _record("hover-" + str(dx)): return false
		_tap_point(point)
		await create_timer(.48).timeout
		if not page.get("IsAimingMode") or prompt.is_visible_in_tree():
			_fail("First shortcut missed at " + str(point))
			return false
		if hint.is_visible_in_tree(): layout_errors.append("Hover hint survived aim click " + str(point))
		if not await _record("edge-" + str(dx)): return false
		await _sewer_key(KEY_ESCAPE)
		await _wait_frames(5)
		if page.get("IsAimingMode"):
			_fail("Escape did not cancel aim")
			return false
		if not await _state(page, 0, 1037, 3): return false
	if not await _press("Items2"): return false
	await _wait_frames(8)
	var detail := page.find_child("ItemDetail", true, false) as Control
	if not detail or not _check_in_bounds(detail, "ItemDetail"): return false
	var scale := detail.get_global_transform().get_scale()
	var title := (detail.get_node("Body/Header/Title") as Label).text
	var description := (detail.get_node("Body/Description") as RichTextLabel).get_parsed_text()
	var names := {"eng": "Throwing Stone x3", "zhs": "投石 x3", "zht": "石子 x3"}
	print("P510 detail=", detail.get_global_rect(), " scale=", scale, " title=", title)
	if scale != Vector2(2, 2) or title != names[language] or not "5/5" in description:
		layout_errors.append("Unexpected item scale, stack title or uses: " + title)
	if language == "eng" and not "to use. Because of your excess strength" in description:
		layout_errors.append("Joined sentences: " + description)
	if not await _record("stone"): return false
	await _sewer_key(KEY_ESCAPE)
	await _wait_frames(5)
	if page.find_child("ItemDetail", true, false):
		_fail("Escape did not close the item window")
		return false
	return await _state(page, 0, 1037, 3)


func _identity(page: Node) -> Array:
	return [page.get("ActiveRunIdText"), page.get("LiveDepth"), page.get("LiveHeroHungerLevel"),
		page.get("LiveVisibleTileCount"), page.get("LiveBoundQuickSlotCount")]


func _state(page: Node, turn: int, cell: int, stones: int) -> bool:
	await _wait_for_turn_at_least(page, turn, 500)
	await _wait_frames(4)
	var actual := [page.get("LiveTurnCount"), page.get("LiveHeroCell"), page.get("LiveHeroMissileCount")]
	print("P505 state=", actual, " identity=", _identity(page), " feedback=", page.get("FeedbackItemConsumedCount"))
	if (actual != [turn, cell, stones] or page.get("HasAutoWalkTarget") or page.get("IsPresenting")
			or page.get("HasPendingIntentRequest") or page.get("IsAimingMode")):
		_fail("Unsettled state or expected %s" % [[turn, cell, stones]])
		return false
	for key in ["Items2", "QuickSlotButton_1"]:
		var button := _find_button(page, key)
		if not button or not button.is_visible_in_tree() or not _check_in_bounds(button, key) or button.get_node("Badge").text != str(stones):
			_fail("Incorrect stone badge or hidden slot " + key)
			return false
	return true


func _tap_cell(page: Node, cell: int) -> bool:
	var canvas := page.get_node("DungeonCanvas") as Control
	var center: Vector2 = canvas.call("CellCenter", cell)
	if canvas.call("CellAtPoint", center) != cell:
		_fail("Canvas projection mismatch")
		return false
	var point := canvas.get_global_transform() * center
	# 用 Steam 实机点击位置独立验格，防止绘制和逆变换一起漂移。
	var samples := {
		Vector2(720, 400): [Vector2(392, 113), Vector2(360, 74)],
		Vector2(1152, 720): [Vector2(608, 372), Vector2(576, 336)],
		Vector2(1280, 720): [Vector2(672, 371), Vector2(640, 338)]
	}
	var size := root.get_visible_rect().size
	if samples.has(size):
		point = samples[size][0 if cell == 1038 else 1]
		if canvas.call("CellAtPoint", canvas.get_global_transform().affine_inverse() * point) != cell:
			_fail("Steam pointer %s missed cell %d" % [point, cell])
			return false
	print("P505 tap cell=", cell, " at=", point)
	_tap_point(point)
	return true


func _tap_point(point: Vector2) -> void:
	for down in [true, false]:
		var event := InputEventMouseButton.new()
		event.button_index = MOUSE_BUTTON_LEFT
		event.position = point
		event.global_position = point
		event.pressed = down
		root.push_input(event, true)


func _press(key: String) -> bool:
	await _wait_frames(4)
	var button := _find_button(current_scene, key)
	if not button or not button.is_visible_in_tree() or button.disabled or not _check_in_bounds(button, key):
		_fail("Cannot click " + key)
		return false
	print("P505 press ", key, " ", button.get_global_rect())
	await _click_control(button)
	return true


func _record(id: String) -> bool:
	await _wait_frames(4)
	if "--capture" in OS.get_cmdline_user_args():
		await RenderingServer.frame_post_draw
		var shot := root.get_texture().get_image()
		if not shot or shot.get_size() != root.size or shot.save_png(output.path_join(id + ".png")) != OK:
			_fail("Capture failed for " + id)
			return false
	return true
