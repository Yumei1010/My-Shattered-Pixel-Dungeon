extends "res://tests/godot/p502_hud_smoke.gd"

var output: String


func _run() -> void:
	var variant := OS.get_cmdline_user_args()[0].trim_prefix("--")
	var slots := {"slam": "P5-07-R6/slam", "pickup": "P5-06/pickup", "surprise": "P5-04/near"}
	if not slots.has(variant):
		_fail("Expected --slam, --pickup or --surprise")
		return
	output = ProjectSettings.globalize_path("res://artifacts/p5/P5-07-R6/check-" + variant)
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
	match variant:
		"slam":
			var layer := canvas.get_node("EnvironmentFields")
			if not _check_goo_bar(page, 97, 1, true): return
			if not await _shot("first"): return
			if not await _play_sewer_route(page, true, 301, 301): return
			await create_timer(.25).timeout
			if not await _shot("second"): return
			# 与绕柱的第 302 步相反，在原地等猛击落下。
			await _sewer_key(KEY_KP_5)
			var released := false
			for frame in 300:
				await process_frame
				var bursts := layer.find_children("slam_*", "Node2D", false, false)
				if bursts.is_empty() or bursts[0].particle_snapshot().is_empty(): continue
				if not layer.find_children("goo_*", "Node2D", false, false).is_empty():
					_fail("Goo warning still active during impact")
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
			var target := _find_button(page, "BackpackToolButton").get_global_rect().get_center()
			var distance := item.global_position.distance_to(target)
			var scale := item.scale.x
			await create_timer(.19).timeout
			if not await _shot("flight"): return
			if not item.visible or item.scale.x >= scale or item.global_position.distance_to(target) >= distance:
				_fail("Pickup failed to shrink toward the backpack")
				return
			if not await _check_state(page, 1, 1038): return
			if item.visible:
				_fail("Pickup survived its half-second flight")
				return
		"surprise":
			await _sewer_key(KEY_1)
			await _sewer_key(KEY_1)
			for frame in 240:
				await process_frame
				if page.get("DisplayedTurn") == 1: break
			await create_timer(.08).timeout
			if not await _shot("hit"): return
			if not await _check_state(page, 1, 1037): return
	current_scene.queue_free()
	await _wait_frames(12)
	print("P507 COMBAT PASS ", variant)
	quit(0)


func _shot(label: String) -> bool:
	if DisplayServer.get_name() == "headless": return true
	RenderingServer.force_draw(false)
	if root.get_texture().get_image().save_png(output.path_join(label + ".png")) == OK: return true
	_fail("Capture failed: " + label)
	return false
