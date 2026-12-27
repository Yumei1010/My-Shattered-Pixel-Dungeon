extends "res://tests/godot/p505_desktop_smoke.gd"

# Steam 一区 #8，CJN-SKV-JPY。检查实际合成帧，雾图本身无法反映下层地形被硬裁切。
func _run() -> void:
	if DisplayServer.get_name() == "headless" or root.size != Vector2i(960, 600):
		_fail("Requires a 960x600 graphical client")
		return
	output = ProjectSettings.globalize_path("res://artifacts/p5/P5-07-R4/verify")
	var saves := output.path_join("saves")
	if DirAccess.make_dir_recursive_absolute(saves) != OK:
		_fail("Cannot prepare test saves")
		return
	_clear_directory(saves)
	OS.set_environment("SPD_SAVE_DIR", saves)
	preload("res://tests/godot/profile_fixture.gd").unlocked(saves)
	var prefs := FileAccess.open(saves.path_join("desktop.json"), FileAccess.WRITE)
	if not prefs:
		_fail("Cannot write test settings")
		return
	prefs.store_string(JSON.stringify({"Language": "zhs", "Zoom": 2, "SystemFont": true}))
	prefs.close()
	if change_scene_to_file(TITLE_SCENE_PATH) != OK:
		_fail("Cannot load title scene")
		return
	if not await _new_warrior("494175135946"): return
	var page := await _dungeon(true)
	if not page: return
	await create_timer(1.0).timeout
	if page.get("LiveHeroCell") != 476 or page.get("LiveVisibleTileCount") != 47:
		_fail("Different entrance or field of view")
		return
	var canvas := page.get_node("DungeonCanvas")
	var fog := canvas.get_node("FogOfWar") as Sprite2D
	var mask := fog.texture.get_image()
	if mask.save_png(output.path_join("mask.png")) != OK:
		_fail("Cannot save fog mask")
		return
	for zoom: int in [2, 3]:
		if zoom == 3:
			canvas.AdjustZoom(1)
			await _wait_frames(20)
		await RenderingServer.frame_post_draw
		if fog.scale != Vector2.ONE * (8 * zoom) or fog.texture.get_image().get_data() != mask.get_data():
			_fail("Zoom changed the visibility mask or detached the fog")
			return
		var frame := root.get_texture().get_image()
		if frame.save_png(output.path_join("04-start.png" if zoom == 2 else "zoom.png")) != OK:
			_fail("Cannot save fog frame")
			return
		# 水面下缘、草丛左缘，各取边界内外 1/4 格及更远的全黑点。
		for cell: int in [433, 474]:
			var center: Vector2 = canvas.CellCenter(cell)
			var outwards := Vector2i.DOWN if cell == 433 else Vector2i.LEFT
			var edge := Vector2i(center) - outwards * (8 * zoom)
			var levels: Array[int] = []
			for distance: int in [-4, -1, 1, 3, 5]:
				var total := 0
				for t in range(-4 * zoom, 4 * zoom):
					var at := edge + outwards * (distance * zoom) + Vector2i(outwards.y, outwards.x) * t
					total += frame.get_pixelv(at).g8
				levels.append(roundi(total / (8.0 * zoom)))
			print("Fog edge ", cell, " zoom ", zoom, " green ", levels)
			if not (levels[0] > levels[1] and levels[1] > levels[2] and levels[2] > levels[3] and levels[3] > 0 and levels[4] == 0):
				_fail("Expected a continuous fade into black")
				return
	current_scene.queue_free()
	await _wait_frames(12)
	print("P507 FOG PASS")
	quit(0)
