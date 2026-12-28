extends "res://tests/godot/p502_hud_smoke.gd"

var scenario: String
var dest: String
var page: Node


func _run() -> void:
	scenario = OS.get_cmdline_user_args()[0]
	dest = OS.get_environment("SPD_SAVE_DIR")
	page = await _open_test_slot(dest)
	if not page or not await _check_state(page, 0, 1037): return
	if scenario in ["dark-bow", "edge-bow", "dark-wand"]:
		await _manual_aim()
		return
	if scenario in ["frost", "edges"]:
		await _prompt()
		return
	if scenario == "refill":
		await _refill()
		return
	var quick := scenario in ["tab", "plain", "quick", "angle", "blocked", "death"]
	var far := scenario in ["tab", "tab-bag", "angle", "angle-bag", "blocked"]
	var bag := _find_button(page, "Items2")
	var target := 1075 if far else 1041
	if scenario == "blocked": target = 1042
	var request := 1110 if scenario in ["angle", "angle-bag"] else target
	if far: await _sewer_key(KEY_TAB)
	if quick:
		await _sewer_key(KEY_1)
	elif scenario == "primary":
		await _click_control(bag, MOUSE_BUTTON_MIDDLE)
	else:
		await _click_control(bag)
		var action := _find_button(page, "ActionThrow")
		if not action: return
		await _click_control(action)
	await create_timer(.35).timeout
	if far:
		for i in 180:
			if abs(page.get_node("DungeonCanvas").call("CellCenter", target).x - 480) <= 3: break
			await process_frame
	if not _observe("aim", target, quick, 0): return
	var aim := page.get_node("DungeonCanvas")
	print("P508 target ", target, " requested ", aim.get("AimRequestCell"))
	if aim.get("AimRequestCell") != request:
		_fail("Wrong auto-aim request, expected " + str(request))
		return
	match scenario:
		"tab", "plain", "quick", "angle", "blocked", "death": await _sewer_key(KEY_1)
		"alt": await _click_control(_find_button(page, "Items1"))
		"empty": await _click_control(_find_button(page, "Items3"))
		"middle": await _click_control(bag, MOUSE_BUTTON_MIDDLE)
		"right": await _click_control(bag, MOUSE_BUTTON_RIGHT)
		"escape": await _sewer_key(KEY_ESCAPE)
		_: await _click_control(bag)
	var retained := scenario in ["right", "empty"]
	var turns := 0 if retained or scenario in ["escape", "alt"] else 1
	if not await _check_state(page, turns, 1037): return
	if not _observe("end", target if retained else -1, quick, turns, scenario == "alt"): return
	var impact := 1041 if scenario == "blocked" else target
	print("P508 impact ", page.get("LastProjectileCell"))
	if turns and page.get("LastProjectileCell") != impact:
		_fail("Unexpected impact, expected " + str(impact))
		return
	if scenario == "death":
		await _sewer_key(KEY_1)
		if page.get("LiveVisibleMobCount") != 1 or aim.get("AimTargetCell") != 1075:
			_fail("Dead enemy remained selected")
			return
		await _sewer_key(KEY_ESCAPE)
		if page.get("IsAimingMode") or aim.get("AimRequestCell") != -1:
			_fail("Aim survived cancellation")
			return
	await _close_dungeon_sample("P508 PASS " + scenario)


func _manual_aim() -> void:
	var canvas := page.get_node("DungeonCanvas") as Control
	var edge := scenario == "edge-bow"
	var cell := 1137 if edge else 1079
	var point: Vector2 = canvas.call("CellCenter", cell)
	if edge:
		point.y += 2 * 16 * int(canvas.get("TileZoom"))
		if canvas.call("CellAtPoint", point) != -1:
			_fail("Ordinary clicks should reject the outside of the map")
			return
	await _sewer_key(KEY_1)
	await _wait_frames(5)
	print("Manual aim ", scenario, " point=", point, " tile=", canvas.call("CellAtPoint", point),
		" automatic=", canvas.get("AimRequestCell"))
	if not page.get("IsAimingMode") or canvas.call("CellAtPoint", point) != cell:
		_fail("Aiming did not select the expected direction")
		return
	if page.get("LiveVisibleMobCount") != 1:
		_fail("The rat must be visible before the shot")
		return
	if not edge and canvas.get("AimRequestCell") != -1:
		_fail("The three-wall shot must require a manual aim")
		return
	if scenario == "dark-bow":
		Input.emulate_mouse_from_touch = true
		for down in [true, false]:
			var finger := InputEventScreenTouch.new()
			finger.position = canvas.get_screen_transform() * point
			finger.pressed = down
			Input.parse_input_event(finger)
			Input.flush_buffered_events()
			await process_frame
	else:
		await _tap(point)
	if not await _check_state(page, 1, 1037): return
	if page.get("IsAimingMode") or canvas.call("CellAtPoint", point) != (-1 if edge else cell):
		_fail("A shot left the canvas in aiming mode")
		return
	if scenario == "dark-wand" and page.get("LiveVisibleMobCount") != 0:
		_fail("Magic missile missed the one-HP rat")
		return
	if scenario != "dark-wand" and page.get("LastProjectileCell") != (1104 if edge else 1076):
		_fail("Manual shot missed the expected intercept")
		return
	await _close_dungeon_sample("P508 PASS " + scenario)


func _observe(phase: String, target: int, quick: bool, turns: int, popup := false) -> bool:
	var canvas := page.get_node("DungeonCanvas")
	var slot := _find_button(page, "QuickSlotButton_1")
	var bag := _find_button(page, "Items2")
	var active := target != -1
	var seen := [canvas.get("AimTargetCell"), page.get("IsAimingMode"),
		page.get_node("DungeonHud/ThrowPrompt").is_visible_in_tree(),
		bag.get_node("AimSource").is_visible_in_tree(), slot.get_node("AimSource").is_visible_in_tree(),
		page.get("LiveHeroMissileCount"), bag.get_node("Badge").text, slot.get_node("Badge").text,
		page.find_child("ItemPopupLayer", true, false) != null,
		page.get("LiveTurnCount"), page.get("HasPendingIntentRequest"), page.get("IsPresenting")]
	var want := [target, active, active, active and not quick, active and quick,
		3 - turns, str(3 - turns), str(3 - turns), popup, turns, false, false]
	print("P508 ", phase, " ", seen)
	if seen != want:
		_fail("Inventory aim mismatch, expected " + str(want))
		return false
	if active and target == 1075 and abs(canvas.call("CellCenter", target).x - 480) > 3:
		_fail("Item details lost the Tab camera target")
		return false
	if root.get_texture().get_image().save_png(dest.path_join(phase + ".png")) != OK:
		_fail("Cannot capture " + phase)
		return false
	return true


func _refill() -> void:
	var slot := _find_button(page, "QuickSlotButton_1")
	var target: Vector2 = page.get_node("DungeonCanvas").call("CellCenter", 1041)
	await _sewer_key(KEY_1)
	await _sewer_key(KEY_1)
	if not await _check_state(page, 1, 1037): return
	var icon := slot.get_node("Glyph") as TextureRect
	if page.get("LiveHeroMissileCount") != 0 or not icon.visible or icon.modulate.a >= 1:
		_fail("Missing spent stack placeholder")
		return
	await _sewer_key(KEY_1)
	await _wait_frames(4)
	var picker := page.find_child("SelectionPrompt", true, false)
	if page.get("IsAimingMode") or page.get("LiveTurnCount") != 1 or not picker.is_visible_in_tree():
		_fail("Spent slot must offer reassignment without firing")
		return
	await _tap(target)
	if not await _check_state(page, 1, 1037): return
	if picker.visible or not icon.visible or icon.modulate.a >= 1:
		_fail("Outside click must only close selection and keep the placeholder")
		return
	await _tap(target)
	if not await _check_state(page, 6, 1041): return
	if page.get("LiveHeroMissileCount") != 1 or not icon.visible or icon.modulate.a < 1 or slot.get_node("Badge").text != "1":
		_fail("Pickup did not refill the same shortcut")
		return
	await _sewer_key(KEY_1)
	if not page.get("IsAimingMode") or page.get_node("DungeonCanvas").get("AimTargetCell") != -1:
		_fail("Reclaimed stone targeted a dead enemy")
		return
	await _sewer_key(KEY_ESCAPE)
	await _close_dungeon_sample("P508 PASS " + scenario)


func _prompt() -> void:
	var frost := scenario == "frost"
	var button := _find_button(page, "Items3" if frost else "Items2")
	var prompt := page.get_node("DungeonHud/ThrowPrompt")
	var cancel := _find_button(page, "CancelThrow")
	var dock := page.get_node("DungeonHud/Dock")
	var canvas := page.get_node("DungeonCanvas")
	if frost and not button.get_global_rect().has_point(Vector2(720, 517)):
		_fail("Frost potion should appear immediately after the waterskin")
		return
	for point in [Vector2(529, 492), Vector2(550, 513)]:
		await _click_control(button, MOUSE_BUTTON_MIDDLE)
		await _wait_frames(4)
		print("P508 prompt ", prompt.get_global_rect(), " cancel ", cancel.get_global_rect())
		if not prompt.visible or button.get_node("AimSource").visible == frost or canvas.get("AimTargetCell") != (-1 if frost else 1041) \
				or not cancel.get_global_rect().is_equal_approx(Rect2(529, 492, 22, 22)) \
				or not prompt.get_global_rect().is_equal_approx(Rect2(397, 480, 166, 46)):
			_fail("Unexpected prompt geometry or targeting")
			return
		await _tap(point)
		if page.get("IsAimingMode") or prompt.visible:
			_fail("Visible cancel edge retained targeting")
			return
		if not await _check_state(page, 0, 1037): return
	if not frost:
		var turn := 0
		for point in [Vector2(528, 499), Vector2(551, 499)]:
			await _sewer_key(KEY_1)
			await _tap(point)
			turn += 1
			if not await _check_state(page, turn, 1037): return
			if page.get("LiveHeroMissileCount") != 3 - turn:
				_fail("Click outside cancel button did not throw")
				return
	else:
		await _click_control(button, MOUSE_BUTTON_MIDDLE)
		var at: Vector2 = canvas.call("CellCenter", 1041)
		_move(at)
		_button(at, true)
		_button(at, false)
		for i in 240:
			await process_frame
			if page.get("FlyingProjectiles") == 1: break
		if page.get("FlyingProjectiles") != 1 or not page.get("IsPresenting") or not _bag_matches(dock, button, true) \
				or prompt.visible or button.get_node("AimSource").visible or button.get_node("Badge").text != "2":
			_fail("Flight did not preserve the locked pre-impact inventory")
			return
		var other := _find_button(page, "Items1").get_global_rect().get_center()
		_move(other)
		_button(other, true)
		_button(other, false)
		if not await _check_state(page, 1, 1037): return
		if page.get("LastProjectileCell") != 1041 or page.get("LiveHeroMissileCount") != 3 \
				or button.get_node("Badge").text != "" or not _bag_matches(dock, button, false) \
				or page.find_child("ItemPopupLayer", true, false):
			_fail("Flight input reached the bag or committed the wrong item")
			return
	await _close_dungeon_sample("P508 PASS " + scenario)


func _bag_matches(dock: Control, item: Button, locked: bool) -> bool:
	var pane := dock.get_node("InventoryPane") as Control
	var expected := 0.3 if locked else 1.0
	for icon in [pane.get_node("Coin"), pane.get_node("GoldLabel"), pane.get_node("MainBag/Glyph"),
			item.get_node("Glyph"), item.get_node("Badge")]:
		if not is_equal_approx(icon.self_modulate.a, expected):
			return false
	return dock.modulate == Color.WHITE and pane.modulate == Color.WHITE and item.modulate == Color.WHITE \
			and item.get_node("Background").self_modulate == Color.WHITE
