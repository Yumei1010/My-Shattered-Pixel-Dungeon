extends "res://tests/godot/p502_hud_smoke.gd"

var output: String


func _run() -> void:
	var variant := OS.get_cmdline_user_args()[0].trim_prefix("--")
	var slots := {"slam": "P5-07-R7/slam", "pickup": "P5-06/pickup", "surprise": "P5-04/near"}
	if not slots.has(variant):
		_fail("Expected --slam, --pickup or --surprise")
		return
	output = ProjectSettings.globalize_path("res://artifacts/p5/P5-07-R7/check-" + variant)
	var source := ProjectSettings.globalize_path("res://artifacts/p5/" + str(slots[variant]) + "/slot_1.json")
	if DirAccess.make_dir_recursive_absolute(output) != OK or DirAccess.copy_absolute(source, output.path_join("slot_1.json")) != OK:
		_fail("Cannot prepare combat slot " + source)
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
	await create_timer(.5).timeout
	if canvas.get("HeroInteraction") != "":
		_fail("Loading a slot replayed an interaction")
		return
	match variant:
		"slam":
			var layer := canvas.get_node("EnvironmentFields")
			if not _check_goo_bar(page, GOO_CHARGE_HP, 1, true): return
			if layer.find_children("goo_*", "Node2D", false, false).size() != 6:
				_fail("Incorrect first warning area on resume")
				return
			if not await _shot("first"): return
			if not await _play_sewer_route(page, true, GOO_CHARGE + 1, GOO_CHARGE + 1): return
			await create_timer(.25).timeout
			var warned := layer.find_children("goo_*", "Node2D", false, false).map(func(f): return f.position)
			if warned.size() != 13:
				_fail("Incorrect second warning area near the pillar")
				return
			if not await _shot("second"): return
			# 与撤离的第 276 步相反，在原地等猛击落下。
			await _sewer_key(KEY_KP_5)
			var released := false
			for frame in 300:
				await process_frame
				var bursts := layer.find_children("slam_*", "Node2D", false, false)
				if bursts.is_empty() or bursts[0].particle_snapshot().is_empty(): continue
				if not layer.find_children("goo_*", "Node2D", false, false).is_empty():
					_fail("Goo warning still active during impact")
					return
				if bursts.size() != warned.size() or not bursts.all(func(f): return f.position in warned and f.preset.burst_count == 10):
					_fail("Goo slam did not match the warned area")
					return
				print("P507 slam bursts ", bursts.size())
				if not await _shot("release"): return
				released = true
				break
			await create_timer(1.2).timeout
			if not released or not layer.find_children("slam_*", "Node2D", false, false).is_empty():
				_fail("Missing or stale Goo slam")
				return
		"pickup":
			await _sewer_key(KEY_C)
			for frame in 180:
				await process_frame
				if page.has_node("PickedUpItem"): break
			var item := page.get_node_or_null("PickedUpItem") as Sprite2D
			if not item or not item.visible or not item.texture:
				_fail("Missing pickup sprite")
				return
			if canvas.get("HeroInteraction") != "" or page.get("IsPresenting"):
				_fail("Pickup overrode the hero pose or blocked input")
				return
			var target := _find_button(page, "BackpackToolButton").get_global_rect().get_center()
			var distance := item.global_position.distance_to(target)
			var scale := item.scale.x
			await create_timer(.19).timeout
			if not await _shot("flight"): return
			if not item.visible or item.scale.x >= scale or item.global_position.distance_to(target) >= distance:
				_fail("Pickup failed to shrink toward the backpack")
				return
			if not await _check_state(page, 1, 1038): return
			if item.visible or canvas.get("HeroInteraction") != "":
				_fail("Pickup gesture or item survived its half-second flight")
				return
			await _sewer_key(KEY_E)
			await _sewer_key(KEY_E)
			for frame in 180:
				await process_frame
				if page.get("LiveTurnCount") == 2: break
			if canvas.get("HeroInteraction") != "Search" or canvas.get("ActiveHintCount") != 1 or page.get("IsPresenting"):
				_fail("Search gesture missing or blocking input")
				return
			# 在搜寻还未结束时直接走下一步，旧动作不能覆盖跑步或吞掉输入。
			await _sewer_key(KEY_KP_4)
			for frame in 180:
				await process_frame
				if page.get("LiveHeroCell") == 1037: break
			if canvas.get("HeroInteraction") != "" or page.get("LiveHeroCell") != 1037 or page.get("LiveTurnCount") != 3:
				_fail("Movement did not interrupt search cleanly")
				return
		"surprise":
			await _sewer_key(KEY_1)
			await _sewer_key(KEY_1)
			for frame in 240:
				await process_frame
				if page.get("DisplayedTurn") == 1: break
			await create_timer(.08).timeout
			if not await _shot("hit"): return
			if DisplayServer.get_name() != "headless":
				var center := Vector2i(canvas.CellCenter(1039))
				var hit := _surprise_pixels(center)
				if hit < 40:
					_fail("Missing surprise mark over the struck rat")
					return
				await create_timer(1.1).timeout
				if not await _shot("faded"): return
				var faded := _surprise_pixels(center)
				print("P507 surprise pixels hit=", hit, " faded=", faded)
				if faded != 0:
					_fail("Surprise mark did not fade")
					return
			if not await _check_state(page, 1, 1037): return
	current_scene.queue_free()
	await _wait_frames(12)
	print("P507 COMBAT PASS ", variant)
	quit(0)


func _surprise_pixels(center: Vector2i) -> int:
	RenderingServer.force_draw(false)
	var frame := root.get_texture().get_image()
	var yellow := 0
	# At 2x zoom the 6x9 impact sprite stretches vertically over the hit tile.
	# Sample its stem and dot, below the moving rat's separate alert icon.
	for y in range(-22, 8):
		for x in range(-8, 8):
			var color := frame.get_pixelv(center + Vector2i(x, y))
			if color.r8 > 180 and color.g8 > 170 and color.b8 < 65: yellow += 1
	return yellow


func _shot(label: String) -> bool:
	if DisplayServer.get_name() == "headless": return true
	RenderingServer.force_draw(false)
	if root.get_texture().get_image().save_png(output.path_join(label + ".png")) == OK: return true
	_fail("Capture failed: " + label)
	return false
