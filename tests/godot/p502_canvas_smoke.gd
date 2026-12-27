extends "res://tests/godot/desktop_ui_smoke.gd"


func _verify_live_dungeon_and_save_return(page: Node) -> Dictionary:
	var entry := page.get_node("Interlevel") as Control
	for i in range(300):
		await process_frame
		if page.get("HasLiveDungeonSnapshot") and _find_button(entry, "Continue").is_visible_in_tree():
			break
	await _click_control(_find_button(entry, "Continue"))
	for i in range(120):
		await process_frame
		if not entry.visible:
			break
	if entry.visible:
		_fail("Entry blocked the canvas")
		return {}
	var canvas := page.get_node("DungeonCanvas") as Control
	var hero := int(page.get("LiveHeroCell"))
	var turn := int(page.get("LiveTurnCount"))
	canvas.call("SetDefaultZoom", 2)
	canvas.call("AdjustZoom", 2 - int(canvas.get("TileZoom")))
	canvas.call("RecenterOnHero")
	# 地图固定为 2 倍，界面仍自适应。背包占据中心时视野会向上移。
	var hud := page.get_node("DungeonHud") as Control
	var lift := 0.0
	if hud.get_node("Dock/InventoryPane").is_visible_in_tree():
		lift = maxf(0.0, minf(300.0 - hud.size.y, 460.0 - hud.size.x))
	var center := (canvas.size / 2 + Vector2(0, 11 - lift)).round()
	print("P502 viewport=", canvas.size, " hero=", hero, " center=", center)
	if canvas.call("CellCenter", hero) != center or canvas.call("CellAtPoint", center) != hero:
		_fail("Incorrect 2x camera anchor, expected %s, got %s" % [center, canvas.call("CellCenter", hero)])
		return {}
	if canvas.call("CellAtPoint", center + Vector2(15, 0)) != hero or canvas.call("CellAtPoint", center + Vector2(16, 0)) != hero + 1:
		_fail("Tile boundaries are not half-open")
		return {}
	if canvas.call("CellAtPoint", center - Vector2(0, 23)) != hero or canvas.call("CellAtPoint", center - Vector2(0, 25)) == hero:
		_fail("Raised sprite selected outside its four-pixel allowance")
		return {}
	# 种子 20260401，入口 1037 正上方第 5 格为墙 872，下方地面 905。
	var wall := center - Vector2(0, 160)
	if canvas.call("CellAtPoint", wall + Vector2(0, 7)) != 872 or canvas.call("CellAtPoint", wall + Vector2(0, 8)) != 905:
		_fail("Wall assist changed before or after its quarter-tile boundary")
		return {}
	canvas.call("FocusCell", 0)
	if canvas.call("CellAtPoint", center) != 0 or canvas.call("CellAtPoint", center - Vector2(17, 0)) != -1:
		_fail("Map edge wrapped to a neighbouring cell")
		return {}
	canvas.call("RecenterOnHero")
	for point in [Vector2(-1, 0), Vector2(0, -1), canvas.size, Vector2(canvas.size.x, 0)]:
		if canvas.call("CellAtPoint", point) != -1:
			_fail("Canvas accepted out-of-bounds point %s" % point)
			return {}
	_move(center + Vector2(17, 0))
	if canvas.get("HoveredCell") != hero + 1:
		_fail("Hover missed adjacent tile")
		return {}
	for i in range(3):
		_button(center + Vector2(17, 0), true, MOUSE_BUTTON_WHEEL_UP)
		_button(center + Vector2(17, 0), false, MOUSE_BUTTON_WHEEL_UP)
	if canvas.get("TileZoom") != 3 or canvas.get("HoveredCell") != hero:
		_fail("Fractional wheel zoom did not refresh hover")
		return {}
	for zoom in [4, 1, 2]:
		canvas.call("AdjustZoom", 40 if zoom == 4 else (-40 if zoom == 1 else 1))
		var actual: Vector2 = canvas.call("CellCenter", hero)
		if canvas.get("TileZoom") != zoom or canvas.call("CellAtPoint", actual + Vector2(8 * zoom, 0)) != hero + 1:
			_fail("Zoom clamp or tile lookup failed at %dx" % zoom)
			return {}

	for key in [MOUSE_BUTTON_LEFT, MOUSE_BUTTON_RIGHT, MOUSE_BUTTON_MIDDLE]:
		_move(center)
		_button(center, true, key)
		for distance in [15, 16, 17]:
			_move(center + Vector2(distance, 0))
			if canvas.call("CellCenter", hero) != center:
				_fail("Camera jumped on the drag threshold at %d" % distance)
				return {}
		_move(center + Vector2(81, 0))
		_button(center + Vector2(81, 0), false, key)
		await _wait_frames(3)
		if canvas.call("CellCenter", hero) != center + Vector2(64, 0) or canvas.call("CellAtPoint", center) != hero - 2:
			_fail("Drag failed for mouse button %d" % key)
			return {}
		canvas.call("RecenterOnHero")

	_move(center)
	_button(center, true)
	canvas.notification(NOTIFICATION_APPLICATION_FOCUS_OUT)
	_button(center, false)
	_button(center, true)
	canvas.size -= Vector2(18, 10)
	_button(center, false)
	if canvas.call("CellCenter", hero) != center - Vector2(9, 5):
		_fail("Resized viewport used stale camera origin")
		return {}
	canvas.size += Vector2(18, 10)
	_button(center, true)
	canvas.call("CancelGesture")
	_button(center, false)
	_button(center, true, MOUSE_BUTTON_LEFT, true)
	_button(center, false)
	await _wait_frames(6)
	if page.get("LiveTurnCount") != turn or page.get("HasPendingIntentRequest") or page.get("HasAutoWalkTarget"):
		_fail("Interrupted or repeated pointer event submitted a turn")
		return {}
	var target := center + Vector2(32, 0)
	_move(target)
	_button(target, true)
	await _wait_frames(3)
	if page.get("LiveTurnCount") != turn:
		_fail("Click committed before release")
		return {}
	_button(target, false)
	if not await _wait_for_turn_at_least(page, turn + 1):
		return {}
	# 镜头已经跟随英雄。这里验证同一格不会重复行动，同一屏幕位置续步由 P5-07 repeat 覆盖。
	target = canvas.call("CellCenter", hero + 1)
	_button(target, true, MOUSE_BUTTON_LEFT, true)
	_button(target, false)
	await _wait_frames(6)
	if page.get("LiveTurnCount") != turn + 1 or page.get("LiveHeroCell") != hero + 1:
		_fail("Double-click on the reached cell submitted an extra turn")
		return {}
	print("P5-02 CANVAS PASS")
	quit(0)
	return {}


func _move(point: Vector2) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = point
	motion.global_position = point
	motion.relative = point - root.get_mouse_position()
	root.push_input(motion, true)


func _button(point: Vector2, down: bool, key := MOUSE_BUTTON_LEFT, double := false) -> void:
	var event := InputEventMouseButton.new()
	event.button_index = key
	event.position = point
	event.global_position = point
	event.pressed = down
	event.double_click = double
	root.push_input(event, true)
