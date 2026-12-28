extends "res://tests/godot/p507_combat_smoke.gd"


func _run() -> void:
	var mode := OS.get_cmdline_user_args()[0].trim_prefix("--")
	if mode in ["magic", "overlap"] and DisplayServer.get_name() == "headless":
		_fail("A graphical window is required for " + mode)
		return
	if mode == "touch":
		Input.emulate_mouse_from_touch = true
		Input.emulate_touch_from_mouse = false
		root.content_scale_size = Vector2i.ZERO
		root.size = Vector2i(960, 600)
	var sample := "multi"
	if mode in ["walk", "hold"]: sample = "walk"
	if mode in ["overlap", "magic"]: sample = mode
	var base := ProjectSettings.globalize_path("res://artifacts/p5/P5-07-R9/")
	output = base.path_join("check-" + mode)
	var source := base.path_join("samples/" + sample + "/slot_1.json")
	if DirAccess.make_dir_recursive_absolute(output) != OK or DirAccess.copy_absolute(source, output.path_join("slot_1.json")) != OK:
		_fail("Missing interrupt fixture " + source)
		return
	var prefs := FileAccess.open(output.path_join("desktop.json"), FileAccess.WRITE)
	if not prefs:
		_fail("Cannot write preferences")
		return
	prefs.store_string(JSON.stringify({"Language": "zhs", "Zoom": 2, "Follow": 4, "MusicMuted": true}))
	prefs.close()
	var page := await _open_test_slot(output)
	if not page: return
	var canvas := page.get_node("DungeonCanvas")
	var hp := page.find_child("HpLabel", true, false) as Label
	var pause := _find_button(page, "PauseMenuButton")
	await create_timer(.4).timeout
	if mode == "touch" and not await _check_backpack_focus(page, canvas): return
	if sample == "magic":
		Engine.time_scale = .45
		await _sewer_key(KEY_1)
		await _sewer_key(KEY_1)
		for frame in 360:
			await process_frame
			if canvas.get("ActivePopupCount") > 0: break
		if canvas.get("ActivePopupCount") == 0:
			_fail("Missing magic hit")
			return
		# 读取命中帧并写 PNG 可能占用一次完整的追击步长。只在取样期间放慢演出。
		Engine.time_scale = .2
		if not await _shot("magic"): return
		var impact := Vector2i(canvas.CellCenter(709))
		var image := root.get_texture().get_image()
		var blue := 0
		var white := 0
		for y in range(-48, 0):
			for x in range(-16, 16):
				var pixel := image.get_pixelv(impact + Vector2i(x, y)).to_html(false)
				if pixel == "3499ff": blue += 1
				if y > -28 and pixel == "ffffff": white += 1
		print("P507 magic impact ", impact, " blue=", blue, " white=", white)
		# 4.0.4 的零级魔弹在目标中心散出两颗 4×4 白粒子，不触发近战全身闪白。
		# 首帧两个粒子重叠，2 倍缩放时单颗覆盖约 64 像素。保留清晰可见的红色甲壳。
		var shell := 0
		for y in range(-23, 1):
			for x in range(-15, 16):
				var c := image.get_pixelv(impact + Vector2i(x, y))
				if c.r > .6 and c.r > 1.25 * c.g and c.g > .18: shell += 1
		if blue < 20 or white < 48 or shell < 24:
			_fail("Missing magic impact particles, icon or visible crab shell")
			return
		# 画布按当前精灵位置命中，返回快照中的终点。用中间格左右两点排除仅擦边的帧。
		var crossed := false
		for frame in 180:
			await process_frame
			var mid: Vector2 = canvas.CellCenter(708)
			if canvas.CellAtPoint(mid - Vector2(9, 0)) == 707 and canvas.CellAtPoint(mid + Vector2(9, 0)) == 707:
				crossed = true
				print("P507 crab crossed 708 on frame ", frame)
				break
			if not page.get("IsPresenting"): break
		if not crossed:
			_fail("Crab did not cross 708 on its way to 707")
			return
		if not await _shot("chase"): return
		Engine.time_scale = 1.0
		if not await _check_state(page, 1, 706): return
		if not await _shot("arrived"): return
		# 终点空格也会命中 707，另读受伤巨蟹的红绿血条。2× 下普通条与目标条共用这两行。
		var arrived := Vector2i(canvas.CellCenter(707))
		image = root.get_texture().get_image()
		for y in [-32, -31]:
			var colors := []
			for x in range(-16, 16):
				var color := image.get_pixelv(arrived + Vector2i(x, y)).to_html(false)
				if color in ["00ee00", "aa0000"]: colors.append(color)
			if colors.size() < 20 or colors.front() != "00ee00" or colors.back() != "aa0000":
				_fail("Missing damaged crab health bar at 707")
				return
		print("P507 magic chase 709 -> 708 -> 707")
	elif sample == "walk":
		if mode == "hold":
			_key_event(KEY_D, true)
		else:
			var dest: Vector2 = canvas.CellCenter(709)
			_move(dest)
			_button(dest, true)
			_button(dest, false)
		if not await _wait_for_turn_at_least(page, 1, 300): return
		await create_timer(1.0).timeout
		if mode == "hold": _key_event(KEY_D, false)
		if not await _shot("stop"): return
		if not await _check_state(page, 1, 707): return
		var resume := _find_button(page, "ResumeButton")
		if resume.is_visible_in_tree() != (mode == "walk"):
			_fail("Only interrupted travel can resume")
			return
		if mode == "walk":
			await _sewer_key(KEY_R)
			if not await _wait_for_turn_at_least(page, 2, 300): return
			await create_timer(1.1).timeout
			if not await _shot("resume"): return
			if not await _check_state(page, 3, 709): return
	else:
		Engine.time_scale = .35
		var held_point := Vector2.ZERO
		var inventory := page.get_node("DungeonHud/Dock/InventoryPane") as Control
		var before := inventory.visible
		if mode == "touch":
			var bag := _find_button(page, "BackpackToolButton")
			held_point = bag.get_screen_transform() * (bag.size * .5)
			await _finger(0, held_point, true)
			if not bag.button_pressed:
				_fail("First finger did not hold the backpack before waiting")
				return
			var clock := _find_button(page, "WaitToolButton")
			var wait_point := clock.get_screen_transform() * (clock.size * .5)
			await _finger(1, wait_point, true)
			await _finger(1, wait_point, false)
		else:
			await _sewer_key(KEY_KP_5)
		var trigger := 2 if mode == "overlap" else 1
		for frame in 600:
			await process_frame
			if page.get("IsPresenting") and canvas.get("ActivePopupCount") == trigger: break
		if not page.get("IsPresenting") or canvas.get("ActivePopupCount") != trigger:
			_fail("Did not reach the first contact")
			return
		var consumed: int = page.get("FeedbackItemConsumedCount")
		var revision: int = page.get("LiveContentRevision")
		var point := pause.get_global_rect().get_center()
		if not await _shot("hit"): return
		match mode:
			"menu", "save", "touch":
				if mode == "touch":
					await _finger(0, held_point, false)
					if inventory.visible != before or _find_button(page, "BackpackToolButton").button_pressed:
						_fail("Backpack press survived the second finger's wait action")
						return
					if not await _check_combat_touch(page, canvas, pause): return
				else:
					await _click_control(pause)
				if not page.has_node("GameMenu") or not page.get("IsPresenting"):
					_fail("HUD menu did not open during the attack")
					return
				if not await _shot("menu"): return
				if mode == "save":
					await _click_control(_find_button(page, "SaveAndReturnButton"))
					Engine.time_scale = 1.0
					if not await _wait_for_scene_name("TitlePage", 360): return
					page = await _open_test_slot(output)
					if not page: return
					pause = _find_button(page, "PauseMenuButton")
					canvas = page.get_node("DungeonCanvas")
					hp = page.find_child("HpLabel", true, false)
					consumed = 0
					revision = page.get("LiveContentRevision")
			"focus", "drag":
				_move(point)
				_button(point, true)
				if mode == "focus":
					for notice in [NOTIFICATION_APPLICATION_FOCUS_OUT, NOTIFICATION_APPLICATION_FOCUS_IN]:
						page.notification(notice)
						canvas.notification(notice)
				else:
					point = canvas.CellCenter(706)
					_move(point)
				_button(point, false)
				if page.has_node("GameMenu"):
					_fail("A cancelled menu press opened a window")
					return
			"skip":
				_key_event(KEY_SPACE, true)
				_key_event(KEY_SPACE, false)
				if page.get("IsPresenting") or canvas.get("ActivePopupCount") != 0 or page.get_node("DamageFlash").visible or hp.text != "2/20":
					_fail("Skip retained a partial health value or stale effect")
					return
			"overlap":
				var tag := _find_button(page, "AttackButton")
				if not tag.is_visible_in_tree() or not is_equal_approx(tag.get_node("Glyph").self_modulate.a, 0.3):
					_fail("Attack tag should keep its background and dim its target during combat")
					return
				for frame in 300:
					await process_frame
					if canvas.get("ActivePopupCount") == 3: break
				if canvas.get("ActivePopupCount") != 3:
					_fail("Missing three simultaneous popups above the rat")
					return
				if not await _shot("stack"): return
				var center := Vector2i(canvas.CellCenter(667))
				var stack_image := root.get_texture().get_image()
				for y in [-30, -29]:
					for x in range(-11, 11):
						var expected_color := "00ee00" if x < 0 else "aa0000"
						var actual := stack_image.get_pixelv(center + Vector2i(x, y)).to_html(false)
						if actual != expected_color:
							_fail("Rat health bar obscured at %s, got %s" % [center + Vector2i(x, y), actual])
							return
				print("P507 rat bar 44 pixels intact ", center)
			_:
				_fail("Unknown interrupt mode")
				return
		Engine.time_scale = 1.0
		for frame in 360:
			await process_frame
			if not page.get("IsPresenting"): break
		if mode in ["menu", "touch"]:
			if not page.has_node("GameMenu"):
				_fail("Menu closed on the final hit")
				return
			if not await _shot("menu-end"): return
			await _sewer_key(KEY_ESCAPE)
		await create_timer(1.2).timeout
		if not await _shot("settled"): return
		if mode == "overlap":
			var restored := _find_button(page, "AttackButton")
			if not restored.is_visible_in_tree() or not is_equal_approx(restored.get_node("Glyph").self_modulate.a, 1.0):
				_fail("Attack tag did not return to its ready state")
				return
		var expected := "7/20" if mode == "overlap" else "2/20"
		if page.has_node("GameMenu") or page.get("IsPresenting") or hp.text != expected or canvas.get("ActivePopupCount") != 0:
			_fail("Unexpected result or stale presentation")
			return
		if page.get("LiveContentRevision") != revision or page.get("FeedbackItemConsumedCount") != consumed:
			_fail("Turn resubmitted or feedback replayed")
			return
		if not await _check_state(page, 1, 706): return
		await _click_control(pause)
		if not page.has_node("GameMenu"):
			_fail("First menu click after release was lost")
			return
	current_scene.queue_free()
	await _wait_frames(12)
	print("P507 INTERRUPT PASS ", mode)
	quit(0)


func _finger(index: int, point: Vector2, down: bool) -> void:
	var event := InputEventScreenTouch.new()
	event.index = index
	event.position = point
	event.pressed = down
	Input.parse_input_event(event)
	Input.flush_buffered_events()
	await process_frame


func _check_backpack_focus(page: Node, canvas: Control) -> bool:
	var bag := _find_button(page, "BackpackToolButton")
	var pane := page.get_node("DungeonHud/Dock/InventoryPane") as Control
	var before := pane.visible
	var point := bag.get_screen_transform() * (bag.size * .5)
	var cell: Vector2 = canvas.get_screen_transform() * canvas.CellCenter(706)
	await _finger(0, cell, true)
	await _finger(1, point, true)
	if not bag.button_pressed:
		_fail("Second finger did not reach the idle backpack")
		return false
	for notice in [NOTIFICATION_APPLICATION_FOCUS_OUT, NOTIFICATION_APPLICATION_FOCUS_IN]:
		page.notification(notice)
		canvas.notification(notice)
	await _finger(1, point, false)
	await _finger(0, cell, false)
	if bag.button_pressed or pane.visible != before:
		_fail("Stale touch toggled the backpack after focus loss")
		return false
	for expected in [not before, before]:
		# 收起背包会让工具栏贴到屏幕底部。每次点击重新取中心。
		point = bag.get_screen_transform() * (bag.size * .5)
		await _finger(0, point, true)
		await _finger(0, point, false)
		await _wait_frames(2)
		print("P507 backpack at ", point, " visible=", pane.visible, " expected=", expected)
		if pane.visible != expected:
			_fail("Fresh backpack touch was lost or duplicated")
			return false
	return await _check_state(page, 0, 706)


func _check_combat_touch(page: Node, canvas: Control, pause: Button) -> bool:
	var bag := _find_button(page, "BackpackToolButton")
	var pane := page.get_node("DungeonHud/Dock/InventoryPane") as Control
	var before := pane.visible
	var point := bag.get_screen_transform() * (bag.size * .5)
	var cell: Vector2 = canvas.get_screen_transform() * canvas.CellCenter(706)
	for index in [0, 1]:
		if index == 1: await _finger(0, cell, true)
		await _finger(index, point, true)
		var pressed := bag.button_pressed
		await _finger(index, point, false)
		if index == 1: await _finger(0, cell, false)
		if pressed or pane.visible != before or not page.get("IsPresenting"):
			_fail("Backpack touch during attack, finger %d" % index)
			return false
	point = pause.get_screen_transform() * (pause.size * .5)
	await _finger(0, point, true)
	await _finger(0, point, false)
	return true


func _key_event(code: Key, down: bool) -> void:
	var event := InputEventKey.new()
	event.keycode = code
	event.pressed = down
	root.push_input(event)
