extends "res://tests/godot/p502_hud_smoke.gd"

# Steam 307–310：饮药本身不巡览，点击骷髅或按 Tab 才跟随所选目标。
func _run() -> void:
	var folder := ProjectSettings.globalize_path("res://artifacts/p5/P5-07-Pool/mind")
	var page := await _open_test_slot(folder)
	if not page: return
	var canvas := page.get_node("DungeonCanvas") as Control
	var danger := _find_button(page, "DangerButton")
	await create_timer(.5).timeout
	var home: Vector2 = canvas.CellCenter(278)
	print("Mind camera initial ", home, " viewport ", canvas.size, " count ", danger.get_node("Count").text,
			" turn ", page.get("LiveTurnCount"), " cell ", page.get("LiveHeroCell"))
	if (page.get("LiveHeroCell") != 278 or page.get("LiveTurnCount") != 1 or home.distance_to(canvas.size * .5) > 20
			or not danger.is_visible_in_tree() or danger.get_node("Count").text != "11"):
		_fail("Mind vision reload changed camera or enemy count")
		return
	var fog := canvas.get_node("FogOfWar").texture.get_image() as Image
	if fog.get_pixel(48, 20).a8 != 0 or fog.get_pixel(52, 20).a8 != 255:
		_fail("Unexpected remote sight around cell 394")
		return
	if not await _shot(folder, "hero"): return
	await _click_control(danger)
	await create_timer(.08).timeout
	var middle: Vector2 = canvas.CellCenter(507)
	if middle.distance_to(canvas.size * .5) < 25 or home.distance_to(canvas.CellCenter(278)) < 8:
		_fail("Expected a camera pan, not a jump or a stationary camera")
		return
	if not await _settle(canvas, 507): return
	if not await _shot(folder, "first"): return
	await _sewer_key(KEY_TAB)
	if not await _settle(canvas, 394): return
	if not await _shot(folder, "second"): return
	await _sewer_key(KEY_J)
	await _wait_frames(24)
	if home.distance_to(canvas.CellCenter(278)) > 1:
		_fail("Modal failed to cancel enemy follow")
		return
	await _sewer_key(KEY_ESCAPE)
	await _wait_frames(20)
	await _click_control(danger)
	if not await _settle(canvas, 494): return
	canvas.notification(NOTIFICATION_APPLICATION_FOCUS_OUT)
	await create_timer(.3).timeout
	if home.distance_to(canvas.CellCenter(278)) > 1 or page.get("LiveTurnCount") != 1:
		_fail("Focus loss failed to reset follow or inspection advanced a turn")
		return
	await _click_control(danger)
	if not await _settle(canvas, 568): return
	await _sewer_key(KEY_RIGHT)
	if not await _check_state(page, 2, 279): return
	if home.distance_to(canvas.CellCenter(279)) > 2:
		_fail("Movement did not restore hero follow")
		return
	if not await _shot(folder, "return"): return
	current_scene.queue_free()
	await _wait_frames(12)
	print("P507 MIND PASS")
	quit(0)


func _settle(canvas: Control, cell: int) -> bool:
	var deadline := Time.get_ticks_msec() + 3000
	while Time.get_ticks_msec() < deadline:
		await process_frame
		var distance: Vector2 = (canvas.CellCenter(cell) - canvas.size * .5).abs()
		if distance.x <= 1 and distance.y <= 15:
			print("Mind camera target ", cell, " offset ", distance)
			return true
	_fail("Did not follow enemy at %d, center %s" % [cell, canvas.CellCenter(cell)])
	return false


func _shot(folder: String, label: String) -> bool:
	if DisplayServer.get_name() == "headless": return true
	await RenderingServer.frame_post_draw
	if root.get_texture().get_image().save_png(folder.path_join(label + ".png")) != OK:
		_fail("Cannot save camera capture")
		return false
	return true
