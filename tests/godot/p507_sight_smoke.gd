extends "res://tests/godot/p502_hud_smoke.gd"

var output: String
var canvas: Control


func _run() -> void:
	var args := OS.get_cmdline_user_args()
	var variant := args[0].trim_prefix("--") if args else ""
	if variant not in ["door", "grass", "sight", "mind", "expired"] or DisplayServer.get_name() == "headless":
		_fail("Expected a graphical sight test with --door, --grass, --sight, --mind or --expired")
		return
	var base := ProjectSettings.globalize_path("res://artifacts/p5/P5-07-R7/")
	var source := base.path_join("samples").path_join("memory" if variant == "door" else variant)
	output = base.path_join("view").path_join(variant)
	if DirAccess.make_dir_recursive_absolute(output) != OK or DirAccess.copy_absolute(
			source.path_join("slot_1.json"), output.path_join("slot_1.json")) != OK:
		_fail("Missing sight fixture " + source)
		return
	var prefs := FileAccess.open(output.path_join("desktop.json"), FileAccess.WRITE)
	if not prefs:
		_fail("Cannot set sight preferences")
		return
	prefs.store_string(JSON.stringify({"Language":"zhs", "SystemFont":true, "Zoom":2,
		"Follow":4, "MusicMuted":true, "EffectsMuted":true}))
	prefs.close()
	var page := await _open_test_slot(output)
	if not page: return
	canvas = page.get_node("DungeonCanvas")
	await create_timer(.5).timeout
	match variant:
		"door":
			if not await _check_state(page, 0, 615) or not _capture("outside", {394:153, 541:153}): return
			await _sewer_key(KEY_UP)
			if not await _check_state(page, 1, 578) or not _capture("on-door", {541:0, 615:0}): return
			await _sewer_key(KEY_UP)
			if not await _check_state(page, 2, 541) or not _capture("inside", {578:0, 615:153}): return
			await _sewer_key(KEY_DOWN)
			if not await _check_state(page, 3, 578): return
			await _sewer_key(KEY_DOWN)
			if not await _check_state(page, 4, 615) or not _capture("returned", {394:153, 541:153}): return
		"grass":
			if not await _check_state(page, 1, 706) or not _capture("before", {707:0, 708:153}): return
			await _sewer_key(KEY_RIGHT)
			if not await _check_state(page, 2, 707): return
			await _sewer_key(KEY_RIGHT)
			if not await _check_state(page, 3, 708) or not _capture("after", {706:0, 707:0, 708:0}): return
		"sight":
			if not await _check_state(page, 1, 752) or not _capture("unlit", {756:0, 757:255, 758:255}): return
			await _click_control(_find_button(page, "Items4"))
			await _wait_frames(12)
			var use := _find_button(page, "ActionUse")
			if not use: return
			await _click_control(use)
			if not await _check_state(page, 2, 752) or not _capture("lit", {756:0, 757:0, 758:255}): return
		"mind", "expired":
			var active := variant == "mind"
			if not await _check_state(page, 1 if active else 20, 278): return
			# 同一镜头比较药效前后，在背包外查看水池。
			var start := Vector2(434, 288)
			_move(start)
			_button(start, true, MOUSE_BUTTON_MIDDLE)
			# 越过拖动阈值的第一帧只记录起点。
			_move(start - Vector2(20, 14))
			_move(start - Vector2(180, 110))
			_button(start - Vector2(180, 110), false, MOUSE_BUTTON_MIDDLE)
			await create_timer(.32).timeout
			if canvas.CellCenter(394).distance_to(canvas.size * .5) > 24:
				_fail("Pool is outside the inspection area")
				return
			var expected := 0 if active else 153
			if not _capture("pool", {394:expected, 395:expected, 396:255}): return
			await _click_control(_find_button(page, "SearchToolButton"))
			await _wait_frames(10)
			if not page.get("IsExamining"):
				_fail("Expected examination mode")
				return
			await _tap(canvas.CellCenter(394))
			await _wait_frames(14)
			var panel := page.find_child("ItemDetail", true, false)
			if not panel or panel.get_node("Body/Header/Title").text != ("巨型食人鱼" if active else "浑浊水潭"):
				_fail("Remote pool inspection disagrees with mind vision")
				return
			if not _capture("inspect", {394:expected}): return
	current_scene.queue_free()
	await _wait_frames(12)
	print("P507 SIGHT PASS ", variant)
	quit(0)


func _capture(label: String, expected: Dictionary) -> bool:
	RenderingServer.force_draw(false)
	var fog := (canvas.get_node("FogOfWar") as Sprite2D).texture.get_image()
	@warning_ignore("integer_division")
	var width := fog.get_width() / 2
	for cell: int in expected:
		@warning_ignore("integer_division")
		var top := Vector2i(cell % width, cell / width) * 2
		for offset in [Vector2i.ZERO, Vector2i.RIGHT, Vector2i.DOWN, Vector2i.ONE]:
			var color := fog.get_pixelv(top + offset)
			if color.to_rgba32() != expected[cell]:
				_fail("%s cell %d expected fog %d, got %s" % [label, cell, expected[cell], color])
				return false
	print("Sight ", label, " ", expected)
	if root.get_texture().get_image().save_png(output.path_join(label + ".png")) != OK:
		_fail("Could not write sight capture " + label)
		return false
	return true
