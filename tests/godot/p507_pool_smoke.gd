extends "res://tests/godot/p502_hud_smoke.gd"

# 由 PiranhaPoolTests 导出种子 0 的同一鱼池。三个槽分别检查可见、仅记忆和相邻咬击。
func _run() -> void:
	var variant := OS.get_cmdline_user_args()[0].trim_prefix("--")
	if variant not in ["visible", "memory", "attack"]:
		_fail("Unknown pool variant")
		return
	var folder := ProjectSettings.globalize_path("res://artifacts/p5/P5-07-Pool/" + variant)
	var page := await _open_test_slot(folder)
	if not page: return
	await create_timer(.55).timeout
	var canvas := page.get_node("DungeonCanvas")
	var memory := variant == "memory"
	var hero := 615 if memory else 543
	var count := 0 if memory else 3
	var danger := _find_button(page, "DangerButton")
	if (page.get("LiveHeroCell") != hero or page.get("LiveVisibleMobCount") != count
			or not danger or danger.is_visible_in_tree() != (count > 0)
			or (count > 0 and danger.get_node("Count").text != str(count)) or canvas.get("RippleCount") != 0):
		_fail("Unexpected pool visibility, danger tag or stale ripple")
		return
	if not await _shot(folder, "pool"): return
	if variant != "attack" and DisplayServer.get_name() != "headless":
		var frame := root.get_texture().get_image()
		var badges := 0
		var bars := 0
		for cell in [394, 505, 507]:
			var center := Vector2i(canvas.CellCenter(cell))
			# 睡眠蓝字与目标绿条在水面上方。容许睡眠图标在 1 到 1.2 倍间缩放。
			var blue := 0
			var green := 0
			for y in range(-42, -16):
				for x in range(-13, 25):
					var color := frame.get_pixelv(center + Vector2i(x, y))
					if color.r8 < 32 and color.g8 >= 70 and color.g8 < 130 and color.b8 > 165: blue += 1
					if color.r8 < 32 and color.g8 > 215 and color.b8 < 32: green += 1
			if blue > 8: badges += 1
			if green > 8: bars += 1
		print("Pool sleep markers ", badges, " target bars ", bars)
		if badges != count or bars != (0 if memory else 1):
			_fail("Unexpected sleep markers or target bars")
			return
	if variant == "attack":
		# 生成时鱼在 t=1 入队，同一时刻英雄先行动。
		await _sewer_key(KEY_SPACE)
		if not await _check_state(page, 1, hero): return
		await _sewer_key(KEY_SPACE)
		var deadline := Time.get_ticks_msec() + 8000
		while canvas.get("RippleCount") == 0 and Time.get_ticks_msec() < deadline:
			await process_frame
		if canvas.get("RippleCount") != 1:
			_fail("Expected one ripple after a piranha attack")
			return
		await create_timer(.23).timeout
		if not await _shot(folder, "ripple"): return
		await create_timer(.4).timeout
		if canvas.get("RippleCount") != 0 or page.get("LiveTurnCount") != 2:
			_fail("Ripple did not expire or changed the turn")
			return
	else:
		await _click_control(_find_button(page, "SearchToolButton"))
		await _wait_frames(12)
		if not page.get("IsExamining"):
			_fail("Search did not enter examination mode")
			return
		await _tap(canvas.CellCenter(394))
		await _wait_frames(15)
		var panel := page.find_child("ItemDetail", true, false)
		if not panel:
			_fail("Missing pool inspection")
			return
		var title: String = panel.get_node("Body/Header/Title").text
		var description: String = panel.get_node("Body/Description").get_parsed_text()
		var expected := "浑浊水潭" if memory else "巨型食人鱼"
		var text := "进入水潭中可熄灭身上的火焰。" if memory else "这些食肉的鱼类是为了专门保护水涝区域而培育的。它们的撕咬相当致命，避免与它们正面对峙为上。"
		if title != expected or description != text:
			_fail("Unexpected pool description: " + title + " " + description)
			return
		if not await _shot(folder, "inspect"): return
		await _sewer_key(KEY_ESCAPE)
		await _wait_frames(20)
		if (page.find_child("CellInfo", true, false) or page.get("IsExamining")
				or page.get("LiveHeroCell") != hero or page.get("LiveTurnCount") != 0):
			_fail("Inspection remained open, moved the hero or spent a turn")
			return
	current_scene.queue_free()
	await _wait_frames(12)
	print("P507 POOL PASS ", variant)
	quit(0)


func _shot(folder: String, label: String) -> bool:
	if DisplayServer.get_name() == "headless": return true
	await RenderingServer.frame_post_draw
	if root.get_texture().get_image().save_png(folder.path_join(label + ".png")) != OK:
		_fail("Cannot save pool screenshot")
		return false
	return true
