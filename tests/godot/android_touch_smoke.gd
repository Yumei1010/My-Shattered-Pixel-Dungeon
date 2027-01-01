extends "res://tests/godot/desktop_ui_smoke.gd"


# 通过触屏事件走输入分发，避免直接发 pressed 信号掩盖首触或双发问题。
func _run() -> void:
	var folder := ProjectSettings.globalize_path("res://artifacts/android-touch")
	if DirAccess.make_dir_recursive_absolute(folder) != OK:
		_fail("Cannot create isolated touch save directory.")
		return
	_clear_directory(folder)
	# 使用旧版 5 倍偏好进入游戏，随后通过局内滑杆切换到自适应布局。
	var prefs := FileAccess.open(folder.path_join("desktop.json"), FileAccess.WRITE)
	if prefs == null:
		_fail("Cannot configure touch layout.")
		return
	prefs.store_string(JSON.stringify({"Zoom": 5}))
	prefs.close()
	OS.set_environment("SPD_SAVE_DIR", folder)
	preload("res://tests/godot/profile_fixture.gd").unlocked(folder)
	Input.emulate_mouse_from_touch = true
	Input.emulate_touch_from_mouse = false
	root.content_scale_size = Vector2i.ZERO
	root.size = Vector2i(2400, 1080)
	if change_scene_to_file(TITLE_SCENE_PATH) != OK:
		_fail("Cannot load title page.")
		return
	var title := await _wait_for_scene_name("TitlePage", 360)
	if title == null:
		return
	await create_timer(.65).timeout
	var expected_scale := 5.4 if OS.has_feature("android") else 5.0
	if not is_equal_approx(title.get_node("UiLayer").scale.x, expected_scale) or root.get_visible_rect().size != Vector2(2400, 1080):
		_fail("Unexpected phone viewport or menu zoom.")
		return
	if not await _check_catalog(title, true):
		return
	if not await _tap(title, "PlayButton"):
		return
	var heroes := await _wait_for_scene_name("HeroSelectPage", 360)
	if heroes == null:
		return
	await create_timer(.5).timeout
	if not await _tap(heroes, "HeroBtn_warrior"):
		return
	await create_timer(.4).timeout
	for target in ["OptionsButton", "SeedOption"]:
		if not await _tap(heroes, target):
			return
		await _wait_frames(3)
	var seed_edit := heroes.find_child("CustomSeedEdit", true, false) as LineEdit
	if seed_edit == null:
		_fail("Custom seed input missing.")
		return
	seed_edit.text = "20260401"
	if not await _tap(heroes, "ApplySeedButton"):
		return
	await create_timer(.3).timeout
	if not await _tap(heroes, "StartButton"):
		return
	var dungeon := await _wait_for_scene_name("DungeonPage", 360)
	if dungeon == null:
		return
	for i in range(360):
		await process_frame
		if dungeon.get("HasLiveDungeonSnapshot") == true:
			break
	if dungeon.get("HasLiveDungeonSnapshot") != true:
		_fail("Missing live dungeon snapshot.")
		return
	await create_timer(.5).timeout
	# 4.8 的双向生长会在重设尺寸时移动缩放层，必须覆盖整个视口。
	for layer in ["Interlevel/Overlay", "DungeonHud"]:
		var control := dungeon.get_node(layer) as Control
		if not control.get_global_rect().is_equal_approx(root.get_visible_rect()):
			_fail("Misaligned scaled layer: " + layer)
			return
	if not await _tap(dungeon.get_node("Interlevel"), "Continue"):
		return
	await create_timer(.4).timeout
	var turn := int(dungeon.get("LiveTurnCount"))
	if not await _check_quick_views(dungeon, turn):
		return
	if not await _tap(dungeon, "WaitToolButton"):
		return
	if not await _wait_for_touch_turn(dungeon, turn + 1):
		_fail("Touch did not advance turn.")
		return
	await create_timer(.35).timeout
	if int(dungeon.get("LiveTurnCount")) != turn + 1:
		_fail("Touch advanced more than one turn.")
		return
	var canvas := dungeon.get_node("DungeonCanvas") as Control
	if not await _check_offset_pinch(dungeon, canvas, turn + 1):
		return
	if not await _check_pinch(canvas, dungeon, turn + 1):
		return
	var point: Vector2 = canvas.get_screen_transform() * canvas.call("CellCenter", 1038)
	await _touch(point)
	if not await _wait_for_touch_turn(dungeon, turn + 2) or dungeon.get("LiveHeroCell") != 1038:
		_fail("First map tap did not reach 1038.")
		return
	await create_timer(.5).timeout
	var anchor: Vector2 = canvas.get_screen_transform() * canvas.call("CellCenter", 1038)
	await _touch(anchor, Vector2(80, 0))
	await create_timer(.25).timeout
	var after_drag: Vector2 = canvas.get_screen_transform() * canvas.call("CellCenter", 1038)
	if anchor == after_drag or dungeon.get("LiveTurnCount") != turn + 2:
		_fail("Drag must pan the camera without advancing a turn.")
		return
	if not await _check_ui_scale(dungeon, canvas, folder):
		return
	if not await _check_catalog(dungeon, false):
		return
	for target in ["PauseMenuButton", "SaveAndReturnButton"]:
		if not await _tap(dungeon, target):
			return
		await _wait_frames(4)
	title = await _wait_for_scene_name("TitlePage", 360)
	if title == null:
		return
	for i in range(240):
		await process_frame
		if title.get("HasCachedSave") == true:
			break
	if title.get("HasCachedSave") != true:
		_fail("Save missing after return to title.")
		return
	for target in ["PlayButton", "SavedRun_slot_1", "ContinueSavedRunButton"]:
		if not await _tap(title, target):
			return
		await _wait_frames(5)
	dungeon = await _wait_for_scene_name("DungeonPage", 360)
	if dungeon == null:
		return
	if not await _wait_for_touch_turn(dungeon, turn + 2) or dungeon.get("LiveHeroCell") != 1038 or dungeon.get("LiveTurnCount") != turn + 2:
		_fail("Touch resume changed position or turn.")
		return
	current_scene.queue_free()
	await _wait_frames(8)
	print("PASS android touch: catalog -> warrior -> shortcuts -> wait -> pinch -> move -> drag -> UI scale -> journal -> save -> resume, viewport=", root.get_visible_rect())
	quit(0)


func _check_quick_views(dungeon: Node, turn: int) -> bool:
	# 长按松手后选物仍应打开，触摸窗外取消不能传到地图。
	var prompt := dungeon.find_child("SelectionPrompt", true, false) as Control
	if prompt == null:
		_fail("Missing inventory selection prompt.")
		return false
	for target in ["QuickSlotButton_1", "BackpackToolButton"]:
		var button := _find_button(dungeon, target)
		if button == null or not _check_in_bounds(button, target): return false
		var point := button.get_screen_transform() * (button.size * .5)
		await _finger(0, point, true)
		await create_timer(.65).timeout
		await _finger(0, point, false)
		await _wait_frames(5)
		if target == "QuickSlotButton_1":
			if not prompt.is_visible_in_tree() and not dungeon.has_node("InventoryWindow"):
				_fail("Touch hold did not open shortcut binding.")
				return false
		else:
			var slot := _find_button(dungeon, "QuickBagSlot0")
			if slot == null or not _check_in_bounds(slot, "QuickBagSlot0"): return false
			if not slot.is_visible_in_tree() or slot.size != Vector2(16, 20) or slot.get_node("Background").size != slot.size:
				_fail("Quick bag touch bounds do not match the slot background.")
				return false
		await _touch(Vector2(60, 60))
		await _wait_frames(6)
		if prompt.is_visible_in_tree() or dungeon.has_node("InventoryWindow") or dungeon.has_node("QuickBag") \
				or dungeon.get("LiveTurnCount") != turn or dungeon.get("IsAimingMode") or dungeon.get("HasAutoWalkTarget"):
			_fail("Touch cancellation leaked an action or left a picker open: " + target)
			return false
	return true


func _check_catalog(page: Control, title: bool) -> bool:
	if not await _tap(page, "JournalButton" if title else "HudJournalButton"): return false
	await _wait_frames(3)
	var journal := page.get_node_or_null("JournalPage" if title else "DungeonJournal")
	if not journal:
		_fail("Journal did not open.")
		return false
	if not await _tap(journal, "Tab1" if title else "Tab3"): return false
	await _wait_frames(3)
	var scroll := journal.find_children("*", "ScrollContainer", true, false).front() as ScrollContainer
	var samples := ["worn_shortsword", "potion_healing"]
	if not title: samples.append("rat") # 主菜单的怪物图鉴可能整页放下。
	for section in samples.size():
		if section > 0:
			if not await _tap(journal, "Section" + str(section)): return false
			await _wait_frames(3)
		var entry := _find_button(journal, "Catalog_" + samples[section])
		if not scroll or not entry or scroll.scroll_vertical != 0:
			_fail("Catalog did not start at the top.")
			return false
		# 指尖始终在同一格内，滑动也要取消点击，不能依靠移出按钮来避免误触。
		var point := entry.get_screen_transform() * Vector2(8, 13)
		var step := entry.get_screen_transform().basis_xform(Vector2(0, -4))
		await _touch(point, step)
		if scroll.scroll_vertical <= 0 or page.has_node("CatalogDetail"):
			_fail("Drag on a catalog icon did not scroll cleanly: " + str(entry.name))
			return false
	# 切回装备分区，手指轻微抖动仍算点按。
	if not await _tap(journal, "Section0"): return false
	await _wait_frames(3)
	var sword := _find_button(journal, "Catalog_worn_shortsword")
	await _touch(sword.get_global_rect().get_center(), Vector2(0, 1))
	await _wait_frames(3)
	if not page.has_node("CatalogDetail"):
		_fail("Catalog tap stopped opening details after scrolling.")
		return false
	await _touch(Vector2(8, 8))
	await _wait_frames(3)
	if title:
		if not await _tap(journal, "BackButton"): return false
	else:
		if not await _tap(journal, "Tab1"): return false
		await _wait_frames(3)
		var guide := journal.find_children("*", "ScrollContainer", true, false).front() as ScrollContainer
		await _touch(guide.get_global_rect().get_center(), Vector2(0, -90))
		if guide.scroll_vertical <= 0 or page.has_node("Story"):
			_fail("Swiping a guide chapter opened a story or failed to scroll.")
			return false
		await _touch(Vector2(8, 8))
	await _wait_frames(3)
	return true


func _detail_fits(detail: Control, hud: Control) -> bool:
	if not detail or not _check_in_bounds(detail, "ItemDetail"): return false
	var bounds := detail.get_global_rect()
	var screen := root.get_visible_rect().size
	var actions := detail.get_node("Body/Actions") as Control
	return detail.get_global_transform().get_scale().is_equal_approx(hud.scale) \
		and bounds.size.x <= screen.x * .41 and bounds.size.y <= screen.y * .72 + 2 \
		and bounds.encloses(actions.get_global_rect())


func _check_ui_scale(page: Control, canvas: Control, folder: String) -> bool:
	var hud := page.get_node("DungeonHud") as Control
	var zoom := int(canvas.get("TileZoom"))
	var initial := hud.scale.x
	for target in ["PauseMenuButton", "DungeonSettingsButton", "Tab1"]:
		if not await _tap(page, target): return false
		await _wait_frames(3)
	var menu := page.find_child("SettingsMenu", true, false) as Control
	if not menu:
		_fail("Settings did not open.")
		return false
	var slider := menu.get_node("%InterfacePanel").get_node("%scale").get_node("%Track") as HSlider
	if not slider.editable or not slider.is_visible_in_tree():
		_fail("In-game interface scale is unavailable.")
		return false
	var rect := slider.get_global_rect()
	var start := rect.get_center()
	var end := Vector2(rect.position.x + rect.size.x * .2, start.y)
	await _finger(0, start, true)
	await _slide(0, start, end)
	if hud.scale.x >= initial or not slider.get_global_rect().is_equal_approx(rect):
		_fail("Preview must resize HUD without moving the active slider.")
		return false
	await _finger(0, end, false)
	await _wait_frames(3)
	var smaller := menu.get_global_rect().size
	rect = slider.get_global_rect()
	await _touch(Vector2(rect.end.x - 1, rect.get_center().y))
	await _wait_frames(4)
	var saved = JSON.parse_string(FileAccess.get_file_as_string(folder.path_join("desktop.json")))
	if slider.value != slider.max_value or not saved is Dictionary or saved.get("UiScalePercent") != 100 \
			or not is_equal_approx(hud.scale.x, 5.4) \
			or menu.get_global_rect().size.x <= smaller.x or not slider.is_visible_in_tree():
		_fail("Scale was not applied and saved while settings stayed open.")
		return false
	if canvas.get("TileZoom") != zoom or not _check_in_bounds(menu, "SettingsMenu"):
		_fail("UI scaling changed map zoom or clipped settings.")
		return false
	await _touch(Vector2(8, 8))
	await _wait_frames(3)
	if not await _tap(page, "Items2"): return false
	await _wait_frames(5)
	var detail := page.find_child("ItemDetail", true, false) as Control
	if not _detail_fits(detail, hud):
		_fail("Item detail missing, oversized or clipped after adjusting the UI.")
		return false
	var width := detail.size.x
	root.size = Vector2i(1280, 800)
	await _wait_frames(6)
	var action := detail.find_child("ActionThrow", true, false) as Button
	if not action or detail.size.x >= width or not hud.get_global_rect().is_equal_approx(root.get_visible_rect()) \
			or not _detail_fits(detail, hud) or not _check_in_bounds(action, "ActionThrow"):
		_fail("Open item details did not reflow after resizing.")
		return false
	await _touch(Vector2(8, 8))
	root.size = Vector2i(2400, 1080)
	await _wait_frames(4)
	return true


func _check_offset_pinch(dungeon: Node, canvas: Control, turn: int) -> bool:
	var hud := dungeon.get_node("DungeonHud") as Control
	var hud_transform := hud.get_screen_transform()
	# 首指落在可走邻格。双指中点偏离屏幕中心，能识别错误的缩放锚点。
	var point: Vector2 = canvas.get_screen_transform() * canvas.call("CellCenter", 1038)
	var center := point + Vector2(100, 0)
	var radius := Vector2(100, 0)
	await _finger(0, point, true)
	await _finger(1, center + radius, true)
	# 半间距 136 px 对应 6.8 倍取整，依次越过上下限后恢复初始距离。
	for step: Vector2i in [Vector2i(136, 7), Vector2i(220, 10), Vector2i(12, 1), Vector2i(100, 5)]:
		var next := Vector2(step.x, 0)
		await _slide(0, center - radius, center - next)
		await _slide(1, center + radius, center + next)
		radius = next
		var actual: Vector2 = canvas.get_screen_transform() * canvas.call("CellCenter", 1038)
		var expected := center + (point - center) * (step.y / 5.0)
		if canvas.get("TileZoom") != step.y or actual.distance_to(expected) > 2:
			_fail("Pinch zoom or midpoint drift at %dx: %s, expected %s." % [step.y, actual, expected])
			return false
		if not hud.get_screen_transform().is_equal_approx(hud_transform):
			_fail("Pinch changed the HUD transform.")
			return false
	await _finger(0, point, false)
	await _finger(1, center + radius, false)
	# 反序抬指，余下的首指越过拖动阈值再回到邻格，仍应吞掉这次手势。
	await _finger(0, point, true)
	await _finger(1, center + radius, true)
	await _finger(1, center + radius, false)
	await _slide(0, point, point + radius)
	await _slide(0, point + radius, point)
	await _finger(0, point, false)
	await create_timer(.35).timeout
	var after: Vector2 = canvas.get_screen_transform() * canvas.call("CellCenter", 1038)
	if canvas.get("TileZoom") != 5 or after.distance_to(point) > 2:
		_fail("A remaining finger moved or zoomed the map.")
		return false
	if dungeon.get("LiveHeroCell") != 1037 or dungeon.get("LiveTurnCount") != turn:
		_fail("Pinch triggered a map action.")
		return false
	return true


func _check_pinch(canvas: Control, dungeon: Node, turn: int) -> bool:
	var zoom := int(canvas.get("TileZoom"))
	var center: Vector2 = canvas.get_screen_transform() * canvas.call("CellCenter", 1038)
	var span := Vector2(16 * zoom, 0)
	# 主指停在相邻可走格，第二指短暂落下也必须撤销原来的点击。
	await _finger(0, center, true)
	await _finger(1, center + span, true)
	await _finger(1, center + span, false)
	await _finger(0, center, false)
	await _wait_frames(3)
	if dungeon.get("LiveTurnCount") != turn or dungeon.get("HasPendingIntentRequest"):
		_fail("Two-finger tap issued a move.")
		return false
	# 先松主指，再反过来松。两指都在地图内，放大后还应指向同一格。
	for spread in [true, false]:
		var start := span if spread else span * 2
		var finish := span * 2 if spread else span
		await _finger(0, center - start, true)
		await _finger(1, center + start, true)
		await _slide(0, center - start, center - finish)
		await _slide(1, center + start, center + finish)
		await _finger(0 if spread else 1, center - finish if spread else center + finish, false)
		await _finger(1 if spread else 0, center + finish if spread else center - finish, false)
		await _wait_frames(3)
		var expected := zoom * 2 if spread else zoom
		var after: Vector2 = canvas.get_screen_transform() * canvas.call("CellCenter", 1038)
		if canvas.get("TileZoom") != expected or after.distance_to(center) > 1:
			_fail("Pinch lost zoom or midpoint. Expected %d, got %s at %s" % [expected, canvas.get("TileZoom"), after])
			return false
		if dungeon.get("LiveTurnCount") != turn or dungeon.get("LiveHeroCell") != 1037:
			_fail("Pinch submitted a map tap.")
			return false
	# 缩小后横滑一格的距离可能还不到默认倍率下的半格，不能把松手当成寻路。
	canvas.call("AdjustZoom", 1 - zoom)
	await _wait_frames(2)
	var start_point: Vector2 = canvas.get_screen_transform() * canvas.call("CellCenter", 1037)
	var next_point: Vector2 = canvas.get_screen_transform() * canvas.call("CellCenter", 1038)
	await _touch(start_point, (next_point - start_point) / 2)
	await _wait_frames(4)
	if dungeon.get("LiveTurnCount") != turn or dungeon.get("HasPendingIntentRequest"):
		_fail("One-tile swipe at minimum zoom issued a move.")
		return false
	canvas.call("AdjustZoom", zoom - 1)
	await _wait_frames(2)
	return true


func _finger(index: int, point: Vector2, pressed: bool) -> void:
	var event := InputEventScreenTouch.new()
	event.index = index
	event.pressed = pressed
	event.position = point
	Input.parse_input_event(event)
	Input.flush_buffered_events()
	await process_frame


func _slide(index: int, start: Vector2, finish: Vector2) -> void:
	var drag := InputEventScreenDrag.new()
	drag.index = index
	drag.position = finish
	drag.relative = finish - start
	Input.parse_input_event(drag)
	Input.flush_buffered_events()
	await process_frame


# 无头运行时 120 帧可能短于一次异步提交。只等表现完成，不重发输入。
func _wait_for_touch_turn(page: Node, target_turn: int) -> bool:
	var deadline := Time.get_ticks_msec() + 15000
	while Time.get_ticks_msec() < deadline:
		if await _wait_for_turn_at_least(page, target_turn, 1):
			return true
	return false


func _tap(page: Node, target: String) -> bool:
	var button := _find_button(page, target)
	if button == null:
		return false
	if not button.is_visible_in_tree() or button.disabled:
		_fail("Touch target unavailable: " + target)
		return false
	if not _check_in_bounds(button, target):
		return false
	await _touch(button.get_screen_transform() * (button.size * .5))
	return true


func _touch(point: Vector2, drag_step := Vector2.ZERO) -> void:
	await _finger(0, point, true)
	if drag_step != Vector2.ZERO:
		for i in range(2):
			await _slide(0, point, point + drag_step)
			point += drag_step
	await _finger(0, point, false)
