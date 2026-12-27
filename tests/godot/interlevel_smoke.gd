extends "res://tests/godot/p502_hud_smoke.gd"

# 接受一层的 SewerLab 存档。仅调整隔离副本中角色的格子，保留 64 位随机状态原文。
func _run() -> void:
	var args := OS.get_cmdline_user_args()
	if args.is_empty() or not FileAccess.file_exists(args[0]):
		_fail("Expected an isolated depth-one SewerLab save.")
		return
	var raw := FileAccess.get_file_as_string(args[0])
	var dungeon: Dictionary = JSON.parse_string(raw).dungeon
	var exit_cell: int = dungeon.floors[0].exitCell
	var offset := raw.find('"hero": {')
	var cell := '"cell": %d' % dungeon.hero.cell
	var at := raw.find(cell, offset)
	if offset < 0 or at < 0 or dungeon.currentFloor.depth != 1:
		_fail("Unexpected hero or starting floor.")
		return
	var folder := ProjectSettings.globalize_path("res://artifacts/smoke-interlevel")
	DirAccess.make_dir_recursive_absolute(folder)
	_clear_directory(folder)
	var slot := FileAccess.open(folder.path_join("slot_1.json"), FileAccess.WRITE)
	slot.store_string(raw.left(at) + ('"cell": %d' % exit_cell) + raw.substr(at + cell.length()))
	slot.close()
	var page := await _open_test_slot(folder)
	if not page: return
	# 等待一回合，以实际视野更新出口周围的地形。
	await _click_control(_find_button(page, "WaitToolButton"))
	if not await _check_state(page, dungeon.turnCount + 1, exit_cell): return
	var entry := page.get_node("Interlevel") as Control
	var canvas := page.get_node("DungeonCanvas") as Control
	for depth in [2, 1, 2]:
		await _tap_stairs(page, canvas)
		for i in 240:
			await process_frame
			if page.get("LiveDepth") == depth: break
		var caption := entry.get_node("Overlay/Loading") as Label
		if page.get("LiveDepth") != depth or not entry.visible or not page.get("IsPresenting") \
			or entry.get_node("Overlay/Story").visible or not caption.text.begins_with("上楼中" if depth == 1 else "下楼中"):
			_fail("Missing stairs transition for floor %d." % depth)
			return
		var turn: int = page.get("LiveTurnCount")
		await _sewer_key(KEY_SPACE)
		await _tap_stairs(page, canvas)
		for i in 480:
			await process_frame
			if not entry.visible: break
		if entry.visible or page.get("IsPresenting") or page.get("LiveDepth") != depth or page.get("LiveTurnCount") != turn:
			_fail("Transition blocked input too long or let a second action through.")
			return
	await _close_dungeon_sample("INTERLEVEL PASS descent, ascent, revisit and input isolation")


func _tap_stairs(page: Node, canvas: Control) -> void:
	var point: Vector2 = canvas.get_global_transform() * canvas.call("CellCenter", page.get("LiveHeroCell"))
	for pressed in [true, false]:
		var event := InputEventMouseButton.new()
		event.button_index = MOUSE_BUTTON_LEFT
		event.position = point
		event.global_position = point
		event.pressed = pressed
		root.push_input(event, true)
	await process_frame
