extends "res://tests/godot/p502_hud_smoke.gd"


func _run() -> void:
	var variant := OS.get_cmdline_user_args()[0].trim_prefix("--")
	var folder := ProjectSettings.globalize_path("res://artifacts/p5/P5-07-R2/" + ("burning" if variant == "examine" else variant))
	var page := await _open_test_slot(folder)
	if not page: return
	var canvas := page.get_node("DungeonCanvas")
	var layer := canvas.get_node("EnvironmentFields")
	var fog := canvas.get_node("FogOfWar") as Sprite2D
	if not fog.texture or fog.texture_filter != CanvasItem.TEXTURE_FILTER_LINEAR:
		_fail("Missing filtered fog")
		return
	await create_timer(1.3).timeout
	if variant == "examine":
		await _examine_after_focus(page, canvas)
		return
	if variant.begins_with("fog-"):
		var bright := variant == "fog-bright"
		var mask := fog.texture.get_image()
		var expected := {1099: 0x000000ff, 1100: 0x00000077 if bright else 0x00000099,
			1101: 0x19338877 if bright else 0x19336699, 1425: 0}
		for cell: int in expected:
			@warning_ignore("integer_division")
			var pixel := Vector2i(cell % 35, cell / 35) * 2
			for offset in [Vector2i.ZERO, Vector2i.RIGHT, Vector2i.DOWN, Vector2i.ONE]:
				if mask.get_pixelv(pixel + offset).to_rgba32() != expected[cell]:
					_fail("Incorrect fog RGBA at cell %d, offset %s" % [cell, offset])
					return
		if mask.save_png(folder.path_join("mask.png")) != OK:
			_fail("Cannot save fog mask")
			return
		await _capture_room(folder, "room")
		current_scene.queue_free()
		await _wait_frames(12)
		print("P507 VISUAL PASS ", variant)
		quit(0)
		return
	var hp := page.find_child("HpLabel", true, false) as Label
	var badge := page.find_child("Badge", true, false) as Label
	var log_text := page.find_child("GameLogLabel", true, false) as RichTextLabel
	if not hp or not badge or not log_text or hp.get_theme_font("font") != badge.get_theme_font("font") or hp.get_theme_font("font").fixed_size != 8:
		_fail("HUD is missing the original bitmap font")
		return
	var body := log_text.get_theme_font("normal_font") as FontVariation
	if not body or not body.base_font.resource_path.ends_with("droid_sans_fallback.ttf") or body.variation_embolden <= 0:
		_fail("Chinese log did not use the desktop text font")
		return
	if body.base_font.hinting != TextServer.HINTING_NONE or body.base_font.oversampling != 2.0 or log_text.get_theme_constant("outline_size") != 2:
		_fail("Incorrect 2x desktop text rasterization")
		return
	if variant == "corridor":
		await _tap(canvas.CellCenter(1038), MOUSE_BUTTON_MIDDLE)
		if not await _check_state(page, 1, 1038): return
		await _tap(canvas.CellCenter(1044))
		if not await _check_state(page, 5, 1042): return
	if variant == "fields":
		for profile in ["toxic", "paralysis_gas", "corrosion_gas", "stench", "confusion", "storm", "smokescreen", "blizzard", "inferno", "snow", "spark", "flame"]:
			var active := layer.find_children(profile + "_*", "Node2D", false, false)
			if active.size() != 1 or not active[0].playing or active[0].particle_snapshot().is_empty():
				_fail("Broken environmental effect: " + profile)
				return
	var flames := layer.find_children("elmo_*", "Node2D", false, false)
	print("Flame emitters ", flames.size(), " / ", layer.get_child_count())
	if (variant in ["burning", "fields"] and flames.size() != 7) or (variant == "extinguished" and not flames.is_empty()):
		_fail("Fire wall mismatch")
		return
	for flame in flames:
		var cell := String(flame.name).get_slice("_", 1).to_int()
		if layer.has_node("flame_" + str(cell)) or not flame.playing or flame.particle_snapshot().is_empty():
			_fail("Missing, stopped or duplicated fire")
			return
	await _capture_room(folder, "room")
	if variant in ["burning", "extinguished", "fields"]:
		var cell := 1355 if variant == "fields" else 1462
		var turn: int = page.get("LiveTurnCount")
		await _click_control(_find_button(page, "SearchToolButton"))
		await _wait_frames(16)
		if not page.get("IsExamining"):
			_fail("Search button did not enter examine mode")
			return
		await _tap(canvas.CellCenter(cell))
		await _wait_frames(20)
		var details := page.find_child("ItemDetail", true, false)
		if not details or details.get_node("Body/Header/Title").text != "地板":
			_fail("Missing inspected floor at cell %d" % cell)
			return
		var body_text: RichTextLabel = details.get_node("Body/Description")
		var description := body_text.get_parsed_text()
		var expected := "这里没什么有趣的东西。"
		if variant == "burning":
			expected = "这里竖立着一面似乎由魔法生成的亮绿色致密火墙。这面火墙足够致密以至于你无法通过，它还会点燃任何过于靠近的物体。火墙没有任何会自然熄灭的迹象，你得用点什么东西才能熄灭它。"
		elif variant == "fields":
			expected = "这里盘绕着一片发绿的毒气。"
		await _capture_room(folder, "inspect")
		if description != expected or body_text.get_content_height() > body_text.size.y + 1:
			_fail("Wrong or clipped cell description: " + description)
			return
		await _sewer_key(KEY_ESCAPE)
		await _wait_frames(20)
		if page.get("LiveTurnCount") != turn or page.find_child("CellInfo", true, false):
			_fail("Inspection advanced the turn or remained open")
			return
	if variant == "burning":
		var turn_before: int = page.get("LiveTurnCount")
		var first_id := flames[0].get_instance_id()
		var age: float = flames[0].elapsed_seconds
		await _sewer_key(KEY_SPACE)
		if not await _check_state(page, 1 + turn_before, 1425): return
		var current := layer.find_children("elmo_*", "Node2D", false, false)
		if current.size() != 7 or current[0].get_instance_id() != first_id or current[0].elapsed_seconds <= age:
			_fail("New snapshot restarted an unchanged fire wall")
			return
		canvas.AdjustZoom(1)
		await _wait_frames(4)
		for flame in flames:
			var cell := String(flame.name).get_slice("_", 1).to_int()
			if flame.to_global(Vector2(8, 8)).distance_to(canvas.CellCenter(cell)) > 1 or fog.position != layer.position:
				_fail("Environment detached on zoom")
				return
		await _capture_room(folder, "zoom")
		await _sewer_key(KEY_H)
		await _wait_frames(12)
		await _capture_room(folder, "hero")
		await _sewer_key(KEY_ESCAPE)
		await _wait_frames(20)
		# 960×600 简中样本中水袋排在药剂前，点第四格再取消投掷。
		await _tap(Vector2(720, 518))
		var popup := page.find_child("ItemDetail", true, false)
		if not popup or not popup.get_node("Body/Description").get_parsed_text().begins_with("瓶子里装着些不断打旋"):
			_fail("Unexpected unidentified potion description")
			return
		await _capture_room(folder, "details")
		await _click_control(_find_button(page, "ActionThrow"))
		await _wait_frames(12)
		if not page.get("IsAimingMode"):
			_fail("Missing potion aiming prompt")
			return
		await _capture_room(folder, "aim")
		await _sewer_key(KEY_ESCAPE)
		await _wait_frames(8)
		if page.get("IsAimingMode"):
			_fail("Potion target still active after Escape, focus=" + str(root.gui_get_focus_owner()))
			return
		if page.get("LiveTurnCount") != turn_before + 1:
			_fail("Cancelling potion aim changed the turn to " + str(page.get("LiveTurnCount")))
			return
	current_scene.queue_free()
	await _wait_frames(12)
	print("P507 VISUAL PASS ", variant)
	quit(0)


func _examine_after_focus(page: Node, canvas: Node) -> void:
	var search := _find_button(page, "SearchToolButton")
	var turn: int = page.get("LiveTurnCount")
	var hero: int = page.get("LiveHeroCell")
	var target: Vector2 = canvas.CellCenter(1462)
	for phase in ["button", "selected", "map", "resize"]:
		var at := search.get_global_rect().get_center()
		_move(at)
		_button(at, true)
		if phase == "button":
			page.notification(NOTIFICATION_APPLICATION_FOCUS_OUT)
			page.notification(NOTIFICATION_APPLICATION_FOCUS_IN)
			_button(at, false)
			if page.get("IsExamining"):
				_fail("Stale search button release entered examine mode")
				return
			continue
		_button(at, false)
		await _wait_frames(3)
		if not page.get("IsExamining"):
			_fail("Search click not accepted before " + phase)
			return
		if phase == "map":
			_move(target)
			_button(target, true)
		if phase == "resize":
			page.resized.emit()
		else:
			page.notification(NOTIFICATION_APPLICATION_FOCUS_OUT)
			page.notification(NOTIFICATION_APPLICATION_FOCUS_IN)
		if phase == "map":
			_button(target, false)
			if page.find_child("CellInfo", true, false):
				_fail("Stale map release selected a cell")
				return
		await _tap(target)
		await _wait_frames(10)
		var info := page.find_child("ItemDetail", true, false)
		if not info or not info.get_node("Body/Description").get_parsed_text().contains("亮绿色致密火墙") or page.get("IsExamining"):
			_fail("Expected fire inspection after " + phase)
			return
		if page.get("LiveTurnCount") != turn or page.get("LiveHeroCell") != hero or page.get("HasAutoWalkTarget") or page.get("HasPendingIntentRequest"):
			_fail("Inspection sent a movement request")
			return
		await _sewer_key(KEY_ESCAPE)
		await _wait_frames(12)
	await _click_control(search)
	await _sewer_key(KEY_ESCAPE)
	if page.get("IsExamining") or page.get("LiveTurnCount") != turn:
		_fail("Explicit cancel failed after focus changes")
		return
	current_scene.queue_free()
	await _wait_frames(12)
	print("P507 VISUAL PASS examine")
	quit(0)


func _capture_room(folder: String, label: String) -> void:
	if DisplayServer.get_name() == "headless": return
	await RenderingServer.frame_post_draw
	if root.get_texture().get_image().save_png(folder.path_join(label + ".png")) != OK:
		_fail("Cannot save visual evidence")
