extends "res://tests/godot/p502_hud_smoke.gd"

var scenario: String
var dest: String
var page: Node


func _run() -> void:
	scenario = OS.get_cmdline_user_args()[0]
	dest = OS.get_environment("SPD_SAVE_DIR")
	page = await _open_test_slot(dest)
	if not page or not await _check_state(page, 0, 1037): return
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
	if page.get("IsAimingMode") or page.get("LiveTurnCount") != 1:
		_fail("Placeholder fired an item")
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
